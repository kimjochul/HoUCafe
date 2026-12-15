using System;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;
    
    [Header("UI References")]
    public TextMeshProUGUI moneyText;
    
    // 배열 대신 부모 역할을 할 GameObject 하나만 받습니다.
    public TextMeshProUGUI reputationText;
    public GameObject stars;

    [Header("왼쪽 위 날짜 (숫자 그림은 DayManager의 Numbers를 쓴다)")]
    [Tooltip("100의 자리 그림.")]
    public Image dayHundreds;
    [Tooltip("10의 자리 그림.")]
    public Image dayTens;
    [Tooltip("1의 자리 그림.")]
    public Image dayOnes;
    [Tooltip("켜면 앞자리 0은 숨긴다(1일차면 1만 보인다). 끄면 001처럼 보인다.")]
    public bool hideLeadingZeros = true;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void OnEnable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged += UpdateMoneyUI;
            SaveManager.Instance.OnReputationChanged += UpdateReputationUI;
        }
        
        if (DayManager.Instance != null)
        {
            DayManager.Instance.OnDayEnded += RefreshUI;
        }
    }
    
    private void Start()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged -= UpdateMoneyUI; 
            SaveManager.Instance.OnMoneyChanged += UpdateMoneyUI;
            
            SaveManager.Instance.OnReputationChanged -= UpdateReputationUI;
            SaveManager.Instance.OnReputationChanged += UpdateReputationUI;

            UpdateMoneyUI(SaveManager.Instance.Money);
            UpdateReputationUI(SaveManager.Instance.Reputation);
        }

        // OnEnable 때 DayManager가 아직 없었을 수도 있어 여기서 한 번 더(두 번 붙지 않게 빼고 붙인다)
        if (DayManager.Instance != null)
        {
            DayManager.Instance.OnDayEnded -= RefreshUI;
            DayManager.Instance.OnDayEnded += RefreshUI;
        }
        UpdateDayUI();
    }

    private void OnDisable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged -= UpdateMoneyUI;
            SaveManager.Instance.OnReputationChanged -= UpdateReputationUI;
        }
    }

    private void UpdateMoneyUI(long currentMoney)
    {
        moneyText.text = currentMoney.ToString("N0");
    }

    private void UpdateReputationUI(int currentReputation)
    {
        // 별 기준은 DayManager 인스펙터의 규칙(Star Reputation)에서 정한다. 정산 보너스, 최대 손님 수와 같은 기준
        int targetStarCount = DayManager.Rules.StarsOf(currentReputation);

        // stars 오브젝트 아래에 있는 자식 오브젝트의 총 개수를 가져옵니다.
        int childCount = stars.transform.childCount;

        for (int i = 0; i < childCount; i++)
        {
            // 인덱스 순서대로 자식 오브젝트에 접근하여 켜거나 끕니다.
            stars.transform.GetChild(i).gameObject.SetActive(i < targetStarCount);
        }
    }
    
    private void RefreshUI()
    {
        if (SaveManager.Instance != null)
        {
            UpdateMoneyUI(SaveManager.Instance.Money);
            UpdateReputationUI(SaveManager.Instance.Reputation);
        }
        UpdateDayUI();
    }

    // 왼쪽 위 날짜. 지금 맞이하는 날(시작하면 1일차, 하루가 끝나 영수증·대화까지 마치면 다음 날)
    private void UpdateDayUI()
    {
        DayManager dayManager = DayManager.Instance;
        if (dayManager == null || dayManager.numbers == null || dayManager.numbers.Length < 10) return;

        int shown = Mathf.Clamp(dayManager.IsOpen ? dayManager.day : dayManager.day + 1, 0, 999);
        SetDigit(dayHundreds, shown / 100, shown < 100);
        SetDigit(dayTens, shown / 10 % 10, shown < 10);
        SetDigit(dayOnes, shown % 10, false);
    }

    private void SetDigit(Image image, int digit, bool isLeadingZero)
    {
        if (image == null) return;

        bool hide = hideLeadingZeros && isLeadingZero;
        image.gameObject.SetActive(!hide);
        if (!hide) image.sprite = DayManager.Instance.numbers[digit];
    }
}