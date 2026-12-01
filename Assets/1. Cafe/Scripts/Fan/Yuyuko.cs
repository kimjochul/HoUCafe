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

    [Header("등장 대화")]
    [Tooltip("출발점(OPEN 팻말 위)에 도착하면 할 대화. DayEventManager의 Talks에 적은 Key와 같아야 한다.")]
    public string introTalkKey = "Yuyuko";

    public int CurrentRound { get; private set; }     // 1 ~ maxRounds
    public bool IsFinished { get; private set; }      // 더 이상 라운드를 진행하지 않음
    public bool HasNextRound => CurrentRound < maxRounds;

    // 보스 전용 상태
    public BossRelocateState RelocateState { get; private set; }
    public BossIntroState IntroState { get; private set; }

    // UI용 (예: "3 / 11")
    public event Action<int, int> OnRoundChanged;

    /// <summary>보스가 퇴장해 사라질 때. true면 모든 라운드를 마친 것(클리어), false면 중간에 끝남(실패 퇴장, 강제 퇴장).</summary>
    public static event Action<bool> BossEnded;

    // Domain Reload를 꺼 두면 이전 플레이의 구독이 남는다. 시작할 때 비운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => BossEnded = null;

    private bool _failedThisRound;
    private bool _openWasOn, _closeWasOn;   // 숨기기 전 팻말 상태

    private void OnEnable()
    {
        Current = this;
        OnAngryExited += HandleRoundFailed;
        HideSigns();
    }

    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;   // 씬을 닫거나 게임을 끌 때는 보스전 결과가 아니다
        BossEnded?.Invoke(!IsFinished && !HasNextRound);
    }

    private void OnDisable()
    {
        OnAngryExited -= HandleRoundFailed;
        if (Current == this) Current = null;
        RestoreSigns();
    }

    // 보스가 있는 동안 OPEN/CLOSE 팻말을 숨긴다
    private void HideSigns()
    {
        DayManager day = DayManager.Instance;
        if (day == null || day.openButton == null || day.closeButton == null) return;

        _openWasOn = day.openButton.gameObject.activeSelf;
        _closeWasOn = day.closeButton.gameObject.activeSelf;
        day.openButton.gameObject.SetActive(false);
        day.closeButton.gameObject.SetActive(false);
    }

    // 보스가 나가면 원래대로
    private void RestoreSigns()
    {
        DayManager day = DayManager.Instance;
        if (day == null || day.openButton == null || day.closeButton == null) return;

        day.openButton.gameObject.SetActive(_openWasOn);
        day.closeButton.gameObject.SetActive(_closeWasOn);
    }

    /// <summary>등장 대화를 한다(대사는 DayEventManager의 Talks). 끝나면 done.</summary>
    public void PlayIntro(Action done)
    {
        if (DayEventManager.Instance != null) DayEventManager.Instance.Play(introTalkKey, done);
        else done();
    }

    private void HandleRoundFailed(int penalty) => _failedThisRound = true;

    protected override void InitializeStates()
    {
        base.InitializeStates();

        RelocateState = new BossRelocateState(this, StateMachine);
        IntroState = new BossIntroState(this, StateMachine);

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

        base.SetupGuest(seat); // 의자 배정 + 주문 결정 + WalkState 시작

        // 첫 라운드는 바로 자리로 가지 않고, 출발점까지만 걸어가서 대화부터 한다
        if (StateMachine.CurrentState == WalkState) StateMachine.ChangeState(IntroState);

        eatTime = bossEatTime; // ★ 인스펙터의 eatTime 값보다 우선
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

        int orderIndex = RecipeManager.Instance.GetRandomOpenedRecipeIndex();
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
            stateMachine.ChangeState(boss.ExitState);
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
/// <summary>
/// 보스 첫 등장. 입구 → 출발점(OPEN 팻말 위)까지 걷고, 도착하면 대화.
/// 대화가 끝나면 WalkState로 넘어가 출발점부터 의자까지 평소처럼 걷는다.
/// </summary>
public class BossIntroState : FanState
{
    private readonly Yuyuko boss;
    private bool talking;

    public BossIntroState(Yuyuko fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        boss = fan;
    }

    public override void Enter()
    {
        talking = false;
        Vector2 start = FanManager.Instance.startPoint;
        boss.StartPath(new List<Vector3> { new Vector3(start.x, start.y, 0f) });
    }

    public override void Update()
    {
        if (talking || !boss.FollowPath()) return;

        talking = true;
        boss.PlayIntro(() => stateMachine.ChangeState(boss.WalkState));
    }
}