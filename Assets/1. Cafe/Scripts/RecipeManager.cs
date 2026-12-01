using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public class RecipeManager : MonoBehaviour
{
    public static RecipeManager Instance;
    
    private Dictionary<string, int> _price;

    [Header("열린 레시피")] 
    public bool[] isOpened;
    
    [Header("UI Text")]
    public TextMeshProUGUI openRecipeText;
    public TextMeshProUGUI notEnoughMoneyText;
    
    [Header("Fade In Out")]
    public Image fadeRecipe;
    public Image fadeRecipeBackground;
    public TextMeshProUGUI fadeRecipeText;
    public Sprite[] recipeSprites;

    [Tooltip("해금 창을 닫는 버튼. 누르면 창이 꺼진다. OnClick은 비워 둔다(코드에서 연결한다).")]
    [SerializeField] private Button closeRecipeButton;

    [Tooltip("대화 중에 해금했을 때 창을 닫으면 다음 대사로 넘길 대화창. 비워 두면 씬에서 찾는다.")]
    [SerializeField] private DayDialogManager dialogManager;

    private Coroutine _fade;

    [Header("열리는 음식")] 
    public GameObject[] lockedMenus;
    public GameObject[] openedMenus;
    public GameObject[] lockedRecipebuttons;
    public GameObject[] openedRecipes;
    private int _recipeIndex;

    public void Awake()
    {
        if (Instance == null)
            Instance = this;

        if (dialogManager == null) dialogManager = FindAnyObjectByType<DayDialogManager>();

        if (closeRecipeButton != null) closeRecipeButton.onClick.AddListener(CloseRecipe);
        else Debug.LogWarning("[RecipeManager] Close Recipe Button이 비어 있어 해금 창을 닫을 수 없다.", this);
        
        _price = new Dictionary<string, int>();
        _price.Add("오므라이스", 1000);
        _price.Add("볶음밥", 3000);
        _price.Add("달걀 샌드위치", 20000);
        _price.Add("카레라이스", 10000);
        _price.Add("딸기 라떼", 2000);
        _price.Add("멜론소다", 10000);
        _price.Add("레몬에이드", 2000);
        _price.Add("연유 라떼", 5000);
        _price.Add("딸기 케이크", 30000);
        _price.Add("푸딩", 30000);
        _price.Add("파르페", 30000);

    }

    public void BuyRecipe(int index)
    {
        openRecipeText.transform.parent.gameObject.SetActive(true);
        openRecipeText.text = $"[{_price.ElementAt(index).Key}] 레시피를 해금하시겠습니까? \n 비용 : {_price.ElementAt(index).Value}원";
        _recipeIndex = index;
    }

    public void OpenRecipe()
    {
        if (SaveManager.Instance.Money < _price.ElementAt(_recipeIndex).Value) 
        {
            notEnoughMoneyText.transform.parent.gameObject.SetActive(true);
        }
        else
        {
            SaveManager.Instance.AddMoney(-_price.ElementAt(_recipeIndex).Value); 
            Unlock(_recipeIndex);
        }
    }

    /// <summary>
    /// 돈을 받지 않고 레시피를 연다(대화 이벤트 보상 등). 해금 창도 뜬다.
    /// 번호는 위 가격표 순서(0 = 오므라이스). 이미 열려 있으면 아무 일도 없다.
    /// 대화의 On Next에 넣으면 해금 창의 닫기 버튼을 누를 때까지 다음 대사를 기다린다.
    /// </summary>
    public void UnlockRecipe(int index)
    {
        if (index < 0 || index >= isOpened.Length)
        {
            Debug.LogError($"[RecipeManager] {index}번 레시피가 없다.", this);
            SkipDialogWait();
            return;
        }

        if (isOpened[index])
        {
            SkipDialogWait();
            return;
        }

        Unlock(index);
    }

    // 해금 창을 안 띄울 때, 대화가 닫기 버튼을 기다리다 멈추지 않게 바로 넘긴다
    private void SkipDialogWait()
    {
        if (dialogManager != null) dialogManager.ContinueDialog();
    }

    // 레시피를 열고 메뉴/레시피 UI를 바꾼 뒤 해금 연출을 띄운다. 돈은 여기서 다루지 않는다
    private void Unlock(int index)
    {
        isOpened[index] = true;

        openedMenus[index].SetActive(true);
        lockedMenus[index].SetActive(false);
        openedRecipes[index].SetActive(true);
        lockedRecipebuttons[index].SetActive(false);

        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(FadeRecipe(index));
    }

    // 해금 창을 0.5초 동안 서서히 띄운다. 닫는 건 Close Recipe Button이 한다
    private IEnumerator FadeRecipe(int index)
    {
        fadeRecipeBackground.gameObject.SetActive(true);
        fadeRecipe.sprite = recipeSprites[index];

        const float fadeDuration = 0.5f;

        for (float elapsed = 0f; elapsed < fadeDuration; elapsed += Time.deltaTime)
        {
            SetFadeAlpha(elapsed / fadeDuration);
            yield return null;
        }

        SetFadeAlpha(1f);
        _fade = null;
    }

    private void SetFadeAlpha(float alpha)
    {
        SetAlpha(fadeRecipe, alpha);
        SetAlpha(fadeRecipeBackground, alpha);
        SetAlpha(fadeRecipeText, alpha);
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    /// <summary>해금 창을 닫는다. 대화 중에 연 거면 다음 대사로 넘어간다.</summary>
    public void CloseRecipe()
    {
        if (_fade != null)
        {
            StopCoroutine(_fade);
            _fade = null;
        }

        fadeRecipeBackground.gameObject.SetActive(false);

        // 버튼을 누른 그 클릭이 대사 넘기기로까지 처리되지 않게 한 프레임 뒤에 이어 간다.
        // 대화 중이 아니면(상점에서 산 경우) ContinueDialog는 아무 일도 하지 않는다
        if (dialogManager != null) StartCoroutine(ContinueDialogNextFrame());
    }

    private IEnumerator ContinueDialogNextFrame()
    {
        yield return null;
        dialogManager.ContinueDialog();
    }

    // Fan Interact에서 사용할, 열려 있는 레시피 중 하나를 가져와 주문. 
    public int GetRandomOpenedRecipeIndex()
    {
        List<int> openedList = new List<int>();

        for (int i = 0; i < isOpened.Length; i++)
        {
            if (isOpened[i])
            {
                openedList.Add(i);
            }
        }

        if (openedList.Count == 0)
        {
            return -1;
        }

        int randomIndex = Random.Range(0, openedList.Count);
        
        return openedList[randomIndex];
    }
}