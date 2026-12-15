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
///
/// 영업이 끝나면(Close, 시간 다 됨)
///   1. 영수증이 뜨고 호유는 못 움직인다
///   2. 위 칸부터 차례로 슬롯머신처럼 숫자가 돌다가 1의 자리부터 하나씩 멈춘다
///   3. 도는 중에 OK → 숫자가 한 번에 다 나온다 / 다 나온 뒤 OK → 영수증(Adjustment)이 닫히고 호유가 풀린다
///   4. 그날 이벤트가 있으면 유카리가 와서 대화 → 끝나면 Open 버튼이 나오고 OnDayEnded(초대장 등)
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

    [Header("영수증 연출")]
    [Tooltip("영수증 OK 버튼. 숫자가 도는 중에 누르면 한 번에 다 나오고, 다 나온 뒤 누르면 영수증이 닫힌다. OnClick은 비워 둔다.")]
    public Button adjustmentOkButton;

    [Tooltip("숫자 한 자리가 멈추는 간격(초).")]
    public float digitStopSeconds = 0.1f;

    private Coroutine _receiptRoutine;   // 숫자가 도는 중
    private bool _playerLocked;
    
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

    // 오늘 매출로 받는 중. Open부터 정산 직전까지(영업이 끝난 뒤 마저 먹고 내는 돈도 포함)
    private bool _takingSales;
    
    public event Action OnDayEnded;

    /// <summary>영업을 열거나(true) 닫을 때(false). 빚 갚기 버튼 등이 본다.</summary>
    public event Action<bool> OpenChanged;

    private bool _endingStarted;        // 엔딩 대화를 시작했다(다음 날은 없다)
    private DayDialogManager _dialog;   // 대화 중에는 Close 버튼을 띄우지 않는다
    
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void Start()
    {
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);
        if (adjustmentOkButton != null) adjustmentOkButton.onClick.AddListener(OnAdjustmentOk);
        else Debug.LogWarning("[DayManager] Adjustment Ok Button이 비어 있어 영수증을 닫을 수 없다.", this);

        _dialog = FindAnyObjectByType<DayDialogManager>();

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
        // 영업하지 않을 때 낸 돈(유유코 보스전, Open 전에 테스트 키로 부른 손님)은 정산할 매출이 없으니 그 값 그대로 지갑으로
        if (!_takingSales)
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
    // 영수증을 띄우고 위 칸부터 숫자를 돌린다. 그동안 호유는 못 움직인다
    public void ShowAdjustmentUI()
    {
        adjustment.SetActive(true);
        debt = SaveManager.Instance.Debt;
        LockPlayer(true);

        // 아직 차례가 안 온 칸은 숨겨 둔다
        foreach ((long _, Image[] cells) in ReceiptRows())
            if (cells != null)
                foreach (Image cell in cells) cell.gameObject.SetActive(false);

        if (_receiptRoutine != null) StopCoroutine(_receiptRoutine);
        _receiptRoutine = StartCoroutine(ReceiptRoutine());
    }

    // 위에서부터: 판매 금액, 명성, 정산금, 남은 빚
    private (long value, Image[] cells)[] ReceiptRows() => new (long, Image[])[]
    {
        (totalGetPrice, totalGetPriceImage),
        (SaveManager.Instance.Reputation, getFameImage),
        (LastSettlement, settlementImage),
        (debt, debtImage),
    };

    private IEnumerator ReceiptRoutine()
    {
        foreach ((long value, Image[] cells) in ReceiptRows())
            yield return SpinRow(value, cells);
        _receiptRoutine = null;
    }

    // 한 칸: 모든 자리가 무작위로 돌다가 1의 자리부터 하나씩 진짜 숫자에서 멈춘다
    private IEnumerator SpinRow(long value, Image[] cells)
    {
        if (cells == null || cells.Length == 0) yield break;

        UpdateNumberUI(value, cells);   // 보일 자리를 켜고 진짜 숫자를 넣어 둔다
        Sprite[] final = new Sprite[cells.Length];
        for (int i = 0; i < cells.Length; i++) final[i] = cells[i].sprite;

        int first = 0;   // 맨 앞 자리(앞쪽 빈 칸은 꺼져 있다)
        while (first < cells.Length && !cells[first].gameObject.activeSelf) first++;

        float timer = 0f;
        for (int stop = cells.Length - 1; stop >= first; )
        {
            for (int i = first; i <= stop; i++) cells[i].sprite = numbers[UnityEngine.Random.Range(0, 10)];
            yield return null;

            timer += Time.unscaledDeltaTime;
            if (timer < digitStopSeconds) continue;

            timer = 0f;
            cells[stop].sprite = final[stop];
            stop--;
        }
    }

    // 영수증 OK: 도는 중이면 한 번에 다 보여 주고, 다 나왔으면 닫는다
    private void OnAdjustmentOk()
    {
        if (_receiptRoutine != null)
        {
            StopCoroutine(_receiptRoutine);
            _receiptRoutine = null;
            foreach ((long value, Image[] cells) in ReceiptRows()) UpdateNumberUI(value, cells);
            return;
        }

        if (!adjustment.activeSelf) return;
        adjustment.SetActive(false);
        LockPlayer(false);
        AfterReceipt();
    }

    private void LockPlayer(bool locked)
    {
        if (_playerLocked == locked) return;

        Player player = FindAnyObjectByType<Player>();
        if (player == null) return;

        _playerLocked = locked;
        if (locked) player.Lock();
        else player.Unlock();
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
    // 날짜 이벤트(유카리)는 영업이 끝날 때 나온다. 여기서는 바로 연다.
    public void Open()
    {
        if (IsOpen || _waitingDayEvent) return;
        BeginDay();
    }

    private void BeginDay()
    {
        IsOpen = true;
        _takingSales = true;
        day++;
        OpenChanged?.Invoke(true);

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
        closeButton.gameObject.SetActive(false);
        OpenChanged?.Invoke(false);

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

        timeBarImage.transform.parent.gameObject.SetActive(false);

        // 영수증을 닫고 이벤트가 끝날 때까지 다음 영업을 못 연다
        _waitingDayEvent = true;
        openButton.gameObject.SetActive(false);
        StartCoroutine(SettleWhenEmpty());
    }

    // 시간이 다 돼도 가게 안 손님은 마저 먹고 돈을 낸다(아직 못 받은 손님도 서빙할 수 있다).
    // 손님이 다 나가면 그 돈까지 오늘 매출로 쳐서 정산하고 영수증을 띄운다
    private IEnumerator SettleWhenEmpty()
    {
        if (FanManager.Instance != null)
            yield return new WaitUntil(() => FanManager.Instance.GuestsInside == 0);

        _takingSales = false;
        GameStats.RecordDayEnd(day);   // 엔딩 기록: 하루 최고 매출, 최다 손님
        Settle();
        ShowAdjustmentUI();
    }

    // 영수증을 닫은 뒤: 오늘이 이벤트가 있는 날이면 유카리가 와서 대화하고, 끝나면 다음 날 준비
    private void AfterReceipt()
    {
        if (DayEventManager.Instance != null && DayEventManager.Instance.HasEvent(day))
            DayEventManager.Instance.Play(day, FinishDay);
        else
            FinishDay();
    }

    // 다음 날 영업 버튼을 보이고 하루가 끝났다고 알린다(초대장 등)
    private void FinishDay()
    {
        _waitingDayEvent = false;
        if (TryStartEnding()) return;   // 빚을 다 갚았고 마지막 날짜 이벤트가 지났으면 엔딩

        openButton.gameObject.SetActive(true);
        OnDayEnded?.Invoke();
    }

    /// <summary>
    /// 엔딩 대화를 시작할 수 있으면 시작한다. 조건: 영업 중이 아님, 다른 대화/정산 중이 아님, 빚 0,
    /// 오늘이 마지막 날짜 이벤트 날보다 뒤(마지막 대화를 한 다음 날부터), Talks에 엔딩 대화가 있음.
    /// 하루가 끝날 때(영수증·유카리 대화 뒤)와 빚을 다 갚았을 때 부른다. 시작했으면 true.
    /// </summary>
    public bool TryStartEnding()
    {
        DayEventManager events = DayEventManager.Instance;
        if (_endingStarted || IsOpen || _waitingDayEvent || events == null || events.IsPlaying) return false;
        if (SaveManager.Instance == null || SaveManager.Instance.Debt > 0) return false;
        if (day <= events.LastEventDay || !events.HasEnding) return false;

        _endingStarted = true;
        _waitingDayEvent = true;   // 엔딩 뒤로는 영업을 못 연다
        openButton.gameObject.SetActive(false);
        closeButton.gameObject.SetActive(false);
        events.PlayEnding(null);
        return true;
    }

    /// <summary>
    /// Close 버튼 마우스 올리기/내리기(EventTrigger)에서 부른다. 영업 중이고 대화 중이 아닐 때만 보인다.
    /// </summary>
    public void ShowCloseButton(bool show)
    {
        bool talking = _dialog != null && _dialog.IsTalking;
        closeButton.gameObject.SetActive(show && IsOpen && !talking);
    }
}