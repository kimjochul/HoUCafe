using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하루 영업과 정산.
///   낮 동안 손님이 낸 돈은 "오늘 매출"에만 쌓이고 지갑에는 안 들어간다.
///   영업이 끝나면 정산 = 오늘 매출 × 일차 배율 × 별 보너스를 한 번에 지갑에 넣는다(규칙은 아래 Rules 칸).
///   영수증: 판매 금액(오늘 매출) / 명성(지금 명성) / 정산금 / 남은 빚
/// </summary>
public class DayManager : MonoBehaviour
{
    public static DayManager Instance;

    [Header("정산·손님 규칙")]
    [Tooltip("별 기준, 별 보너스, 별에 따른 최대 손님 수, 일차 배율. 경제 숫자는 전부 여기서 만진다.")]
    public CafeRules rules = new CafeRules();

    private static readonly CafeRules DefaultRules = new CafeRules();

    /// <summary>지금 씬의 규칙. DayManager가 없으면 기본값.</summary>
    public static CafeRules Rules => Instance != null ? Instance.rules : DefaultRules;

    [Header("영업 중 매출 표시 (선택)")]
    [Tooltip("영업 중 오늘 매출. 예: 오늘 매출 120,000. 비워 두면 안 쓴다.")]
    public TextMeshProUGUI todaySalesText;

    /// <summary>마지막 정산액.</summary>
    public long LastSettlement { get; private set; }

    [Header("UI Reference")] 
    public Sprite[] numbers;
    public GameObject adjustment;
    
    [Header("Day")]
    public int day;
    public Image[] days;
    public Button openButton;
    public Button closeButton;
    public int remainTime;
    public Image timeBarImage;

    [Header("Adjustment UI Reference")] 
    [Tooltip("오늘 매출(손님이 낸 돈의 합). 정산 전 값이다.")]
    public int totalGetPrice;
    public int getFame;
    public int totalGuset; 
    public long debt;
    public int leaveGuest;
    
    [Tooltip("영수증 '판매 금액' 칸. 오늘 음식으로 번 돈(정산 전).")]
    public Image[] totalGetPriceImage;
    [Tooltip("영수증 '명성' 칸. 지금 명성.")]
    public Image[] getFameImage;
    [Tooltip("영수증 '정산금' 칸. 판매 금액 × 일차 배율 × 별 보너스. 수백억까지 나오니 12칸 정도로.")]
    public Image[] settlementImage;
    [Tooltip("영수증 '남은 빚' 칸. 500억은 11자리라 11칸 이상으로.")]
    public Image[] debtImage;
    
    private int _totalGetPriceIndex;
    private int _totalGetFameIndex;

    // --- 영업 상태 관리 변수 ---
    private float _currentTimer;
    public float CurrentTimer => _currentTimer; 
    public bool IsOpen { get; private set; } = false;

    // 날짜 이벤트 대화가 끝나길 기다리는 중. 그동안 Open을 또 눌러도 무시한다
    private bool _waitingDayEvent;
    
    public event Action OnDayEnded;
    
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void Start()
    {
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);

        PlayStartEvent();
    }

    // 씬에 들어왔을 때 오늘(처음엔 0일차) 이벤트가 있으면 대화부터 한다. 대화가 끝나야 영업 시작 버튼이 나온다.
    private void PlayStartEvent()
    {
        if (DayEventManager.Instance == null || !DayEventManager.Instance.HasEvent(day)) return;

        _waitingDayEvent = true;
        openButton.gameObject.SetActive(false);

        DayEventManager.Instance.Play(day, () =>
        {
            _waitingDayEvent = false;
            openButton.gameObject.SetActive(true);
        });
    }

    // --- 데이터 누적용 메서드 ---
    public void AddIncomeData(int price, int fame)
    {
        // 정산이 끝난 뒤에 낸 돈(유유코 보스전, 영업 종료 뒤에 마저 먹고 나간 손님)은 오늘 매출에 못 넣으니 그 값 그대로 지갑으로
        if (!IsOpen)
        {
            SaveManager.Instance.AddMoney(price);
            return;
        }

        totalGetPrice += price;
        getFame += fame;
        RefreshTodaySales();
    }

    private void RefreshTodaySales()
    {
        if (todaySalesText != null) todaySalesText.text = $"오늘 매출 {totalGetPrice:N0}";
    }

    // 오늘 매출 × 일차 배율 × 별 보너스를 한 번에 지갑에 넣는다
    private void Settle()
    {
        int reputation = SaveManager.Instance.Reputation;
        int stars = rules.StarsOf(reputation);
        float dayMultiplier = rules.DayMultiplier(day);
        float starBonus = rules.StarBonus(stars);

        LastSettlement = rules.Settle(totalGetPrice, day, reputation);
        if (LastSettlement > 0) SaveManager.Instance.AddMoney(LastSettlement);

        Debug.Log($"[정산] {day}일차: 매출 {totalGetPrice:N0} × 일차 {dayMultiplier:0.##} × 별{stars}개 {starBonus:0.##} = {LastSettlement:N0}", this);
    }

    public void AddGuestCount() => totalGuset++;
    public void AddLeaveGuestCount() => leaveGuest++;

    // --- 하루 종료 시 정산 UI 출력 메서드 ---
    public void ShowAdjustmentUI()
    {
        adjustment.SetActive(true);
        
        debt = SaveManager.Instance.Debt;
        
        UpdateNumberUI(totalGetPrice, totalGetPriceImage);               // 판매 금액
        UpdateNumberUI(SaveManager.Instance.Reputation, getFameImage);   // 명성
        UpdateNumberUI(LastSettlement, settlementImage);                 // 정산금
        UpdateNumberUI(debt, debtImage);                                 // 남은 빚
    }

    private void UpdateNumberUI(long value, Image[] uiArray)
    {
        if (uiArray == null || uiArray.Length == 0) return;

        // 명성은 화난 손님 때문에 0 아래로 내려갈 수 있다. 숫자 이미지에는 -가 없어서 0으로 보여 준다
        if (value < 0) value = 0;

        string valStr = value.ToString(); 
        if (valStr.Length > uiArray.Length)
        {
            // 칸이 모자라면 아랫자리만 보여서 엉뚱한 숫자가 된다. 전부 9로 채우고 콘솔에 알린다
            Debug.LogWarning($"[DayManager] 숫자 이미지가 {uiArray.Length}칸이라 {value:N0}({valStr.Length}자리)을 다 못 보여 준다. 그 칸의 이미지를 {valStr.Length}칸 이상으로 늘릴 것.", this);
            valStr = new string('9', uiArray.Length);
        }

        int offset = uiArray.Length - valStr.Length;

        for (int i = 0; i < uiArray.Length; i++)
        {
            if (i < offset)
            {
                uiArray[i].gameObject.SetActive(false);
            }
            else
            {
                uiArray[i].gameObject.SetActive(true);
                int digit = valStr[i - offset] - '0'; 
                uiArray[i].sprite = numbers[digit];
            }
        }
    }

    // --- 영업 시작 ---
    // 오늘이 이벤트가 있는 날이면 대화를 먼저 하고, 대화가 끝나면 영업을 시작한다.
    public void Open()
    {
        if (IsOpen || _waitingDayEvent) return;

        int nextDay = day + 1;

        if (DayEventManager.Instance != null && DayEventManager.Instance.HasEvent(nextDay))
        {
            _waitingDayEvent = true;
            openButton.gameObject.SetActive(false);   // 대화 중에 또 누르지 못하게

            DayEventManager.Instance.Play(nextDay, () =>
            {
                _waitingDayEvent = false;
                BeginDay();
            });
            return;
        }

        BeginDay();
    }

    private void BeginDay()
    {
        IsOpen = true;
        day++;

        // 영수증 숫자는 그날 것만 센다
        totalGetPrice = getFame = totalGuset = leaveGuest = 0;
        RefreshTodaySales();
        
        UpdateNumberUI(day, days); 

        _currentTimer = remainTime;
        StartCoroutine(DayTimerRoutine());
        
        // 테스트용 자동 손님(FanManager의 Auto Spawn For Test를 켰을 때만). 평소 손님은 치지직 채팅으로만 온다
        if (FanManager.Instance != null)
        {
            FanManager.Instance.StartSpawning();
        }
    }

    // --- 타이머 코루틴 ---
    private IEnumerator DayTimerRoutine()
    {
        timeBarImage.transform.parent.gameObject.SetActive(true);
        
        while (_currentTimer > 0)
        {
            _currentTimer -= TimeStop.Delta;   // 타임스톱 중에는 하루 시간도 멈춘다
            
            // UI 게이지 감소 처리
            if (timeBarImage != null)
                timeBarImage.fillAmount = _currentTimer / remainTime;
                
            yield return null;
        }

        // 타이머가 0이 되면 자연스럽게 영업 종료
        EndDay(false);
    }

    // --- 강제 영업 종료 ---
    public void Close()
    {
        if (!IsOpen) return; 
        EndDay(true);
    }

    // --- 영업 종료 통합 처리 로직 ---
    private void EndDay(bool isForced)
    {
        IsOpen = false;
        StopAllCoroutines(); 

        // 멈춘 채로 끝나면 손님이 나가지 못한다. 먼저 푼다
        TimeStop.Release();
        
        if (timeBarImage != null) 
            timeBarImage.fillAmount = 0;

        // ★ 영업 종료 시 스폰 코루틴 확실하게 중지
        if (FanManager.Instance != null)
        {
            FanManager.Instance.StopSpawning();
        }

        if (isForced)
        {
            if (FanManager.Instance != null)
            {
                foreach (var chair in FanManager.Instance.chairs)
                {
                    if (chair.isUsed && chair.currentFan != null)
                    {
                        chair.currentFan.ForceKickOut(); 
                    }
                }
            }
        }

        GameStats.RecordDayEnd(day);   // 엔딩 기록: 하루 최고 매출, 최다 손님

        Settle();
        ShowAdjustmentUI();
        
        timeBarImage.transform.parent.gameObject.SetActive(false);
        openButton.gameObject.SetActive(true);
        
        OnDayEnded?.Invoke();
    }
}