using System;
using UnityEngine;
using UnityEngine.UI;

public class DebtManager : MonoBehaviour
{
    [Header("UI Reference")] 
    public Sprite[] numbers;
    
    public Image[] currentDebts;
    public Button[] upButtons;
    public Image[] payOffDebts;
    public Button[] downButtons;
    public Image[] remainDebts;
    
    public Button payOffButton;

    [Tooltip("빚 갚기 창을 여는 버튼. 영업 중에는 못 누른다.")]
    [SerializeField] private Button openDebtButton;

    [Tooltip("빚 갚기 창. 영업이 시작되면 닫고, 빚을 다 갚으면 닫는다.")]
    [SerializeField] private GameObject payOffPanel;

    // 내부 계산용 변수들 (동적 할당으로 변경). 금액은 500억까지 담아야 해서 long
    private int[] payOffDigits; 
    private long[] multipliers;  
    private long currentPayOffAmount = 0;
    
    private int digitCount; // 자릿수를 저장할 변수

    private void Awake()
    {
        // 인스펙터에 등록된 배열의 길이를 기준으로 자릿수 설정
        // (UI 배열들의 길이가 모두 같다고 가정)
        digitCount = currentDebts.Length;
        
        payOffDigits = new int[digitCount];
        multipliers = new long[digitCount];

        // 자릿수에 맞춰 승수(multipliers) 동적 계산
        // 배열의 맨 끝(1의 자리)부터 1, 10, 100... 순으로 곱해줌
        long multiplier = 1;
        for (int i = digitCount - 1; i >= 0; i--)
        {
            multipliers[i] = multiplier;
            multiplier *= 10;
        }
    }

    private void Start()
    {
        for (int i = 0; i < digitCount; i++)
        {
            int index = i; 
            upButtons[i].onClick.AddListener(() => OnClickUp(index));
            downButtons[i].onClick.AddListener(() => OnClickDown(index));
        }

        payOffButton.onClick.AddListener(OnPayOffClicked);

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnDebtChanged += UpdateCurrentDebtUI;
            UpdateCurrentDebtUI(SaveManager.Instance.Debt);
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.OpenChanged += OnOpenChanged;
            OnOpenChanged(DayManager.Instance.IsOpen);
        }
    }

    // 영업 중에는 빚 갚기 창을 못 연다(열려 있던 창은 닫는다)
    private void OnOpenChanged(bool isOpen)
    {
        if (openDebtButton != null) openDebtButton.interactable = !isOpen;
        if (isOpen && payOffPanel != null) payOffPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnDebtChanged -= UpdateCurrentDebtUI;
        }
        if (DayManager.Instance != null) DayManager.Instance.OpenChanged -= OnOpenChanged;
    }

    // --- 버튼 클릭 로직 ---
    private void OnClickUp(int index)
    {
        if (payOffDigits[index] < 9)
        {
            long maxPayOff = Math.Min(SaveManager.Instance.Debt, SaveManager.Instance.Money);
            
            long nextExpectedAmount = currentPayOffAmount + multipliers[index];

            if (nextExpectedAmount <= maxPayOff)
            {
                payOffDigits[index]++;
                RecalculateTotalAmount();
                UpdatePayOffUI();
            }
        }
    }

    private void OnClickDown(int index)
    {
        if (payOffDigits[index] > 0)
        {
            payOffDigits[index]--;
            RecalculateTotalAmount();
            UpdatePayOffUI();
        }
    }

    // --- 금액 계산 로직 ---
    private void RecalculateTotalAmount()
    {
        currentPayOffAmount = 0;
        for (int i = 0; i < digitCount; i++)
        {
            currentPayOffAmount += payOffDigits[i] * multipliers[i];
        }
    }

    private void UpdateDigitsFromAmount()
    {
        long temp = currentPayOffAmount;
        for (int i = 0; i < digitCount; i++)
        {
            payOffDigits[i] = (int)(temp / multipliers[i]);
            temp %= multipliers[i];
        }
    }

    // --- UI 갱신 로직 ---
    private void UpdateCurrentDebtUI(long currentDebtValue)
    {
        SetImagesFromValue(currentDebts, currentDebtValue);
        
        long maxPayOff = Math.Min(SaveManager.Instance.Debt, SaveManager.Instance.Money);
        if (currentPayOffAmount > maxPayOff)
        {
            currentPayOffAmount = maxPayOff;
            UpdateDigitsFromAmount(); 
        }

        UpdatePayOffUI();
    }

    private void UpdatePayOffUI()
    {
        for (int i = 0; i < digitCount; i++)
        {
            payOffDebts[i].sprite = numbers[payOffDigits[i]];
        }
        
        long remainValue = SaveManager.Instance.Debt - currentPayOffAmount;
        SetImagesFromValue(remainDebts, remainValue);
    }

    private void SetImagesFromValue(Image[] imageArray, long value)
    {
        long temp = value;
        // 배열의 길이에 맞춰 끝에서부터 순회하도록 수정
        for (int i = imageArray.Length - 1; i >= 0; i--)
        {
            int digit = (int)(temp % 10);
            imageArray[i].sprite = numbers[digit];
            temp /= 10;
        }
    }

    // --- 빚 갚기 실행 ---
    private void OnPayOffClicked()
    {
        if (currentPayOffAmount > 0 && SaveManager.Instance.Money >= currentPayOffAmount)
        {
            SaveManager.Instance.AddMoney(-currentPayOffAmount);
            SaveManager.Instance.ModifyDebt(-currentPayOffAmount);
            
            currentPayOffAmount = 0;
            UpdateDigitsFromAmount();
            UpdatePayOffUI();

            // 다 갚았으면 창을 닫고, 마지막 날짜 이벤트가 지났으면 유카리가 와서 엔딩 대화
            if (SaveManager.Instance.Debt <= 0)
            {
                if (payOffPanel != null) payOffPanel.SetActive(false);
                if (DayManager.Instance != null) DayManager.Instance.TryStartEnding();
            }
        }
    }
}