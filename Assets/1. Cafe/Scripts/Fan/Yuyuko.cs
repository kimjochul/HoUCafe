using System;
using System.Collections.Generic;
using UnityEngine;

public class Yuyuko : FanBase
{
    // 보스는 동시에 하나만 존재
    public static Yuyuko Current { get; private set; }

    // ★ 라운드가 넘어갈 때 비워줄 애니메이터 트리거 목록
    private static readonly string[] AnimTriggers = { "Sit", "Success", "Happy", "Fail", "GetUp" };

    [Header("보스 설정")]
    public int maxRounds = 11;                        // 총 식사 횟수
    public float bossEatTime = 1f;                    // ★ 보스 전용 식사 시간 (FanBase의 eatTime을 덮어씀)
    [Range(0f, 1f)] public float cheerChance = 1f;    // 라운드마다 응원 요구 확률
    public float waitChairLimit = 20f;                // 빈 의자를 기다리는 최대 시간
    public bool leaveOnFail = false;                  // 실패하면 남은 라운드 포기하고 퇴장

    [Header("음식 기다리는 시간 (라운드마다 줄어든다)")]
    [Tooltip("1라운드에 음식을 기다리는 시간(초).")]
    public float firstDishTime = 60f;
    [Tooltip("라운드마다 줄어드는 시간(초). 60, 55, 50 …")]
    public float dishTimeStep = 5f;
    [Tooltip("이보다 짧아지지는 않는다(초).")]
    public float minDishTime = 5f;

    [Header("마지막 라운드")]
    [Tooltip("마지막 라운드에 주문할 아이템 번호(999 호유 파스타). 음식을 미리 다 만들어 둬도 마지막 한 접시는 따로 만들어야 한다. " +
             "-1이면 마지막 라운드도 무작위.")]
    public int lastOrderId = 999;

    [Header("등장 대화")]
    [Tooltip("들어와서 호유에게 다가가 할 대화(GreetState). DayEventManager의 Talks에 적은 Key와 같아야 한다.")]
    public string introTalkKey = "Yuyuko";

    [Tooltip("다 먹고(클리어) 일어나 호유에게 걸어와서 할 대화. 끝나면 나간다.")]
    public string clearTalkKey = "YuyukoClear";

    [Header("클리어 보상 (가진 돈 2배)")]
    [Tooltip("클리어 창(레시피 해금 창)에 띄울 그림.")]
    public Sprite clearSprite;
    public string clearMessage = "돈이 2배로 늘어났습니다!";

    public int CurrentRound { get; private set; }     // 1 ~ maxRounds
    public bool IsFinished { get; private set; }      // 더 이상 라운드를 진행하지 않음
    public bool HasNextRound => CurrentRound < maxRounds;
    public bool IsCleared => !IsFinished && !HasNextRound;   // 마지막 라운드까지 다 먹었다

    // 보스 전용 상태
    public BossRelocateState RelocateState { get; private set; }
    public GreetState IntroState { get; private set; }
    public BossClearState ClearState { get; private set; }

    // UI용 (예: "3 / 11")
    public event Action<int, int> OnRoundChanged;

    /// <summary>보스가 퇴장해 사라질 때. true면 모든 라운드를 마친 것(클리어), false면 중간에 끝남(실패 퇴장, 강제 퇴장).</summary>
    public static event Action<bool> BossEnded;

    /// <summary>유유코가 가게에 오거나(Current 생김) 떠날 때(Current 비움). 타임스톱 버튼이 보일지 다시 정한다.</summary>
    public static event Action CurrentChanged;

    // Domain Reload를 꺼 두면 이전 플레이의 구독이 남는다. 시작할 때 비운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        BossEnded = null;
        CurrentChanged = null;
    }

    private bool _failedThisRound;

    private void OnEnable()
    {
        Current = this;
        OnAngryExited += HandleRoundFailed;
        HideShopSigns();   // 보스가 있는 동안 OPEN/CLOSE 팻말을 숨긴다
        CurrentChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;   // 씬을 닫거나 게임을 끌 때는 보스전 결과가 아니다

        if (IsCleared) GiveClearReward();   // 클리어 대화가 끝나고 나간 뒤에 창이 뜬다
        BossEnded?.Invoke(IsCleared);
    }

    private void OnDisable()
    {
        ShowGauge(_gaugeChair, false);
        _gaugeChair = null;
        OnAngryExited -= HandleRoundFailed;
        if (Current == this) Current = null;
        RestoreShopSigns();
        CurrentChanged?.Invoke();
    }

    private void HandleRoundFailed(int penalty) => _failedThisRound = true;

    // 다 먹고 나가면 가진 돈이 2배가 되고, 민생 지원금처럼 해금 창을 띄운다
    private void GiveClearReward()
    {
        SaveManager.Instance.AddMoney(SaveManager.Instance.Money);
        if (RecipeManager.Instance != null) RecipeManager.Instance.ShowUnlockPopup(clearSprite, clearMessage, null);
    }

    protected override void InitializeStates()
    {
        base.InitializeStates();

        RelocateState = new BossRelocateState(this, StateMachine);
        IntroState = new GreetState(this, StateMachine, introTalkKey, () => WalkState);
        ClearState = new BossClearState(this, StateMachine);

        // ★ 일어난 직후 "퇴장 vs 자리 이동"을 결정하도록 StandUpState를 보스용으로 교체
        StandUpState = new BossStandUpState(this, StateMachine);
    }

    /// <summary>
    /// ★ 소비되지 않고 남아있는 애니메이터 트리거를 전부 비운다.
    /// SetTrigger는 해당 트리거를 쓰는 트랜지션이 실행될 때만 자동으로 꺼지는데,
    /// 보스는 같은 Animator를 여러 라운드 재사용하므로 찌꺼기가 다음 라운드에서 오발동한다.
    /// </summary>
    public void ResetAllAnimTriggers()
    {
        if (anim == null) return;

        for (int i = 0; i < AnimTriggers.Length; i++)
            anim.ResetTrigger(AnimTriggers[i]);
    }

    public override void SetupGuest(Chair seat)
    {
        CurrentRound = 1;
        IsFinished = false;
        _failedThisRound = false;
        forcedOrderIndex = IsLastRound(CurrentRound) ? lastOrderId : -1;

        base.SetupGuest(seat); // 의자 배정 + 주문 결정 + WalkState 시작

        // 첫 라운드는 바로 자리로 가지 않고, 호유에게 다가가 인사부터 한다
        if (StateMachine.CurrentState == WalkState) StateMachine.ChangeState(IntroState);

        eatTime = bossEatTime; // ★ 인스펙터의 eatTime 값보다 우선
        dishTime = DishTimeFor(CurrentRound);
        needCheer = UnityEngine.Random.value < cheerChance;

        OnRoundChanged?.Invoke(CurrentRound, maxRounds);
        Debug.Log($"<color=magenta>[Yuyuko] 1/{maxRounds} 라운드 시작 — {orderItem?.itemName} 주문</color>");
    }

    /// <summary>
    /// 빈 의자를 찾아 다음 라운드를 시작한다. 성공하면 즉시 WalkState로 전환.
    /// </summary>
    public bool TryStartNextRound()
    {
        if (IsFinished || !HasNextRound) return false;

        Chair next = FanManager.Instance.GetRandomEmptyChair();
        if (next == null) return false; // 빈 자리 없음 → 다음 프레임에 재시도

        int orderIndex = IsLastRound(CurrentRound + 1) ? lastOrderId : RecipeManager.Instance.GetRandomOpenedRecipeIndex();
        if (orderIndex == -1)
        {
            Debug.LogWarning("[Yuyuko] 열린 레시피가 없어 주문을 만들지 못했습니다.");
            return false;
        }

        // ★ 지난 라운드에서 소비되지 않고 남은 트리거 정리 (Sit 직후 Eat으로 튀는 현상 방지)
        ResetAllAnimTriggers();

        // 새 의자 배정 (SetupGuest와 동일한 처리, 상태 전환은 아래에서 직접)
        assignedChair = next;
        chairObject = next.gameObject;
        next.currentFan = this;
        next.isUsed = true;

        hasPaid = false;
        _failedThisRound = false;
        eatTime = bossEatTime;
        needCheer = UnityEngine.Random.value < cheerChance;
        orderItem = DataManager.Instance.GetItemData(orderIndex);

        CurrentRound++;
        dishTime = DishTimeFor(CurrentRound);
        OnRoundChanged?.Invoke(CurrentRound, maxRounds);
        Debug.Log($"<color=magenta>[Yuyuko] {CurrentRound}/{maxRounds} 라운드 시작 — {orderItem.itemName} 주문</color>");

        StateMachine.ChangeState(WalkState);
        return true;
    }

    /// <summary>
    /// 이벤트 보스라 주문과 다른 음식이어도 맛있게 먹는다(항상 정답 처리).
    /// 시간 초과(주문, 음식, 응원 대기)는 그대로 실패다.
    /// </summary>
    public override void ReceiveFood(bool isCorrect) => base.ReceiveFood(true);

    // 마지막 라운드이고 정해 둔 주문(Last Order Id)이 있는지
    private bool IsLastRound(int round) => round == maxRounds && lastOrderId >= 0;

    // round라운드에 음식을 기다리는 시간. 60, 55, 50 … (Min Dish Time 아래로는 안 간다)
    private float DishTimeFor(int round) => Mathf.Max(minDishTime, firstDishTime - dishTimeStep * (round - 1));

    // ───────── 기다리는 게이지 ─────────
    // 주문, 음식을 기다리는 동안 앉은 의자의 게이지(수리 게이지와 같은 것)에 남은 시간을 보여 준다.
    // 손님 상태는 FanBase.Update가 매 프레임 돌리므로 거기에 얹는다(새 Update를 만들지 않는다)
    private Chair _gaugeChair;

    protected override void Update()
    {
        base.Update();

        bool waitOrder = StateMachine.CurrentState == WaitOrderState;
        Chair chair = waitOrder || StateMachine.CurrentState == WaitDishState ? assignedChair : null;
        if (_gaugeChair != chair)
        {
            ShowGauge(_gaugeChair, false);
            _gaugeChair = chair;
            ShowGauge(chair, true);
        }

        if (chair != null)
            chair.UpdateTimerUI(Mathf.Max(0f, waitOrder ? waitOrderTime : waitDishTime), waitOrder ? orderTime : dishTime);
    }

    private static void ShowGauge(Chair chair, bool on)
    {
        if (chair != null && chair.fillUI != null) chair.fillUI.transform.parent.gameObject.SetActive(on);
    }

    /// <summary>남은 라운드를 포기하고 다음 퇴장 시점에 실제로 나가게 한다.</summary>
    public void Finish() => IsFinished = true;

    public bool ShouldStopAfterThisRound() => leaveOnFail && _failedThisRound;

    // 영업 종료 등으로 강제 퇴장시킬 때 라운드가 남아있어도 확실히 나가도록
    public override void ForceKickOut()
    {
        Finish();
        base.ForceKickOut();
    }
}

/// <summary>
/// 보스 전용 StandUpState. 일어난 뒤 라운드가 남아있으면 퇴장 대신 자리 이동으로 분기한다.
/// (base의 Exit()에서 LeaveChair()가 호출되므로 의자 반납은 자동 처리)
/// </summary>
public class BossStandUpState : StandUpState
{
    private const float GetUpAnimLength = 1f;

    private readonly Yuyuko boss;
    private float timer;

    public BossStandUpState(Yuyuko fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        boss = fan;
    }

    public override void Enter()
    {
        timer = 0f; // ★ 라운드마다 반드시 리셋
        boss.anim.SetTrigger("GetUp");
    }

    public override void Update()
    {
        timer += Time.deltaTime;
        if (timer < GetUpAnimLength) return;

        if (boss.ShouldStopAfterThisRound())
            boss.Finish();

        if (!boss.IsFinished && boss.HasNextRound)
            stateMachine.ChangeState(boss.RelocateState);
        else
            stateMachine.ChangeState(boss.IsCleared ? boss.ClearState : boss.ExitState);
    }
}

/// <summary>
/// 클리어: 일어나서 호유에게 대화 거리까지 걸어와 클리어 대화(Clear Talk Key)를 하고 나간다(코가사가 다 먹고 다가오는 것과 같다).
/// 다가올 때부터 대화가 끝날 때까지 호유는 못 움직인다.
/// </summary>
public class BossClearState : FanState
{
    private readonly Yuyuko boss;
    private Player player;
    private bool approaching;

    public BossClearState(Yuyuko fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        boss = fan;
    }

    public override void Enter()
    {
        player = UnityEngine.Object.FindAnyObjectByType<Player>();
        approaching = player != null && DayEventManager.Instance != null;
        if (!approaching)
        {
            stateMachine.ChangeState(boss.ExitState);
            return;
        }

        player.Lock();
        boss.isSeated = false;
        boss.StandIdle(player.transform.position.x);
    }

    public override void Update()
    {
        if (!approaching || !boss.StepToward(player.transform.position, DayEventManager.Instance.TalkDistance)) return;

        approaching = false;
        boss.StandIdle(player.transform.position.x);
        DayEventManager.Instance.Play(boss.clearTalkKey, () =>
        {
            player.Unlock();
            stateMachine.ChangeState(boss.ExitState);
        });
    }
}

/// <summary>
/// 식사를 마친 보스가 다음 빈 의자를 찾는 상태. 자리가 없으면 제자리에서 대기한다.
/// </summary>
public class BossRelocateState : FanState
{
    private readonly Yuyuko boss;
    private float timer;

    public BossRelocateState(Yuyuko fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        boss = fan;
    }

    public override void Enter()
    {
        timer = 0f;

        boss.anim.SetBool("isWalk", false);
        boss.anim.SetBool("isUp", false);
        boss.anim.SetBool("isDown", false);

        boss.TryStartNextRound(); // 성공하면 이 안에서 WalkState로 전환됨
    }

    public override void Update()
    {
        timer += Time.deltaTime;

        if (boss.TryStartNextRound()) return;

        if (timer >= boss.waitChairLimit)
        {
            boss.Finish();
            stateMachine.ChangeState(boss.ExitState);
        }
    }
}
