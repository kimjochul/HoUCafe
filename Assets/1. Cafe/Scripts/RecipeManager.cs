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

    // 레시피 해금 가격표. 번호(인덱스)가 곧 레시피 번호다(0 = 오므라이스). isOpened, 메뉴 UI 배열과 순서가 같다.
    // 예전에는 Dictionary<string, int>에 넣고 ElementAt(번호)로 꺼냈는데, Dictionary는 순서를 보장하지 않고
    // ElementAt은 처음부터 하나씩 세어 가는 LINQ라 배열로 바꿨다
    private static readonly (string name, int price)[] RecipePrices =
    {
        ("오므라이스", 1000),
        ("볶음밥", 3000),
        ("달걀 샌드위치", 20000),
        ("카레라이스", 10000),
        ("딸기 라떼", 2000),
        ("멜론소다", 10000),
        ("레몬에이드", 2000),
        ("연유 라떼", 5000),
        ("딸기 케이크", 30000),
        ("푸딩", 30000),
        ("파르페", 30000),
    };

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
    private string _recipeUnlockText;   // 레시피 해금 때 쓰는 원래 문구(다른 해금 알림이 바꿔 놓아도 되돌린다)
    private Action _onPopupClosed;      // 해금 창을 닫을 때 할 일(타임스톱 해금 등)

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
        if (fadeRecipeText != null) _recipeUnlockText = fadeRecipeText.text;

        if (closeRecipeButton != null) closeRecipeButton.onClick.AddListener(CloseRecipe);
        else Debug.LogWarning("[RecipeManager] Close Recipe Button이 비어 있어 해금 창을 닫을 수 없다.", this);
    }

    public void BuyRecipe(int index)
    {
        openRecipeText.transform.parent.gameObject.SetActive(true);
        openRecipeText.text = $"[{RecipePrices[index].name}] 레시피를 해금하시겠습니까? \n 비용 : {RecipePrices[index].price}원";
        _recipeIndex = index;
    }

    public void OpenRecipe()
    {
        int price = RecipePrices[_recipeIndex].price;

        if (SaveManager.Instance.Money < price)
        {
            notEnoughMoneyText.transform.parent.gameObject.SetActive(true);
        }
        else
        {
            SaveManager.Instance.AddMoney(-price);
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
        Open(index);
        ShowPopup(recipeSprites[index], _recipeUnlockText, null);
    }

    private void Open(int index)
    {
        isOpened[index] = true;

        openedMenus[index].SetActive(true);
        lockedMenus[index].SetActive(false);
        openedRecipes[index].SetActive(true);
        lockedRecipebuttons[index].SetActive(false);
    }

    /// <summary>열린 레시피 수.</summary>
    public int OpenedCount
    {
        get
        {
            int count = 0;
            foreach (bool opened in isOpened)
                if (opened) count++;
            return count;
        }
    }

    /// <summary>해금 창 없이 레시피만 연다(EventReward가 여러 개를 연 뒤 창을 차례로 띄울 때). 이미 열렸거나 없는 번호면 false.</summary>
    public bool OpenQuietly(int index)
    {
        if (index < 0 || index >= isOpened.Length || isOpened[index]) return false;
        Open(index);
        return true;
    }

    /// <summary>그 레시피의 해금 창을 띄운다(레시피 해금 문구). 닫으면 onClosed.</summary>
    public void ShowRecipePopup(int index, Action onClosed) =>
        ShowPopup(recipeSprites[index], _recipeUnlockText, onClosed);

    /// <summary>
    /// 레시피 해금 창을 다른 해금 알림에도 쓴다(타임스톱 등). 그림과 문구를 바꿔 띄우고,
    /// 닫기 버튼을 누르면 onClosed를 부른다. sprite나 text가 비어 있으면 그건 그대로 둔다.
    /// 대화의 On Next에서 불렀으면 닫을 때 다음 대사로 넘어간다(레시피 해금과 같다).
    /// </summary>
    public void ShowUnlockPopup(Sprite sprite, string text, Action onClosed) => ShowPopup(sprite, text, onClosed);

    private void ShowPopup(Sprite sprite, string text, Action onClosed)
    {
        _onPopupClosed = onClosed;
        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(FadeIn(sprite, text));
    }

    // 해금 창을 0.5초 동안 서서히 띄운다. 닫는 건 Close Recipe Button이 한다
    private IEnumerator FadeIn(Sprite sprite, string text)
    {
        fadeRecipeBackground.gameObject.SetActive(true);
        if (sprite != null) fadeRecipe.sprite = sprite;
        if (fadeRecipeText != null && text != null) fadeRecipeText.text = text;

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

        // 타임스톱 해금처럼 닫을 때 할 일이 있으면 한다
        Action closed = _onPopupClosed;
        _onPopupClosed = null;
        closed?.Invoke();

        // 닫을 때 할 일이 창을 또 띄웠으면(레시피 여러 개를 차례로 보여 줄 때) 대화는 마지막 창을 닫을 때 넘긴다
        if (fadeRecipeBackground.gameObject.activeSelf) return;

        // 버튼을 누른 그 클릭이 대사 넘기기로까지 처리되지 않게 한 프레임 뒤에 이어 간다.
        // 대화 중이 아니면(상점에서 산 경우) ContinueDialog는 아무 일도 하지 않는다
        if (dialogManager != null) StartCoroutine(ContinueDialogNextFrame());
    }

    private IEnumerator ContinueDialogNextFrame()
    {
        yield return null;
        dialogManager.ContinueDialog();
    }

    /// <summary>
    /// 열린 레시피 중 하나를 고르게 무작위로 고른다. 하나도 없으면 -1.
    /// 손님을 부를 때마다(그리고 부르기 전 확인으로 한 번 더) 불리므로 목록(List)을 새로 만들지 않고
    /// 한 번 훑으면서 고른다(저수지 샘플링: k번째 열린 레시피를 1/k 확률로 바꿔 든다).
    /// </summary>
    public int GetRandomOpenedRecipeIndex()
    {
        int picked = -1;
        int openedCount = 0;

        for (int i = 0; i < isOpened.Length; i++)
        {
            if (!isOpened[i]) continue;

            openedCount++;
            if (Random.Range(0, openedCount) == 0) picked = i;
        }

        return picked;
    }

    /// <summary>열린 레시피가 하나라도 있는지. 손님을 부르기 전 확인용(무작위를 돌리지 않는다).</summary>
    public bool HasOpenedRecipe()
    {
        for (int i = 0; i < isOpened.Length; i++)
            if (isOpened[i]) return true;
        return false;
    }
}