using System;
using UnityEngine;

/// <summary>
/// 초대장을 수락하면 가게에 찾아오는 보스 손님(코가사, 요우무). 한 끼를 먹고 나서 보스 씬으로 데려간다.
///   들어와서 호유에게 다가가 인사(Intro Talk) → 빈 의자에 앉아 주문 → 음식을 받아 Eat Time 동안 먹음(Eat Trigger)
///   → (React Trigger가 있으면) 그 모습으로 React Time 동안 있음
///   → Done Talk. Approach Player면 일어나 호유에게 걸어와서, 아니면 앉은 채로
///   → 가게에서 사라지며 Finished(BossInvitation이 그 씬을 연다)
///   코가사: 먹고(Eat) 일어나 다가와 대화 → 씬 2
///   요우무: 받고 5초 그대로 → Angry 5초 → 앉은 채로 대화 → 씬 3
///
/// 보통 손님과 다른 점
///   - 주문도 음식도 기다리는 시간이 없다. 화내고 나가지 않는다
///   - 응원(모에모에 큥)을 받지 않는다
///   - 돈을 내지 않는다(명성도 그대로)
///   - Fixed Order Id를 넣으면 그 음식만 주문한다(요우무: 999 호유 파스타)
///   - 주문과 다른 음식은 받지 않는다. 음식은 손에 남고, Wrong Dish Talk가 있으면 한마디 한다
/// 대사는 DayEventManager의 Talks에 Key로 적는다.
/// 애니메이터는 isWalk/isUp/isDown(걷기), Sit(앉기), Idle(서기) 트리거를 쓰고,
/// Eat/React Trigger에 적은 트리거로 Any State → 그 상태 트랜지션을 둔다(코가사 Eat, 요우무 Angry).
/// </summary>
public class BossVisitor : FanBase
{
    [Header("대화 (DayEventManager의 Talks Key)")]
    [Tooltip("들어와서 호유에게 다가가 하는 대화.")]
    [SerializeField] private string introTalkKey;

    [Tooltip("다 먹고 일어나서 하는 대화. 끝나면 보스 씬으로 간다.")]
    [SerializeField] private string doneTalkKey;

    [Tooltip("주문과 다른 음식을 내밀었을 때 하는 대화. 비우면 말없이 안 받는다.")]
    [SerializeField] private string wrongDishTalkKey;

    [Header("주문")]
    [Tooltip("0 이상이면 이 아이템 번호만 주문한다(요우무는 999 호유 파스타). -1이면 열린 레시피 중 무작위.")]
    [SerializeField] private int fixedOrderId = -1;

    [Header("음식을 받은 뒤")]
    [Tooltip("먹기 시작할 때 당기는 애니메이터 트리거. 비우면 앉은 모습 그대로(코가사: Eat).")]
    [SerializeField] private string eatTrigger;

    [Tooltip("켜면 다 먹은 뒤 음식을 먹고 남은 그릇으로 바꾼다. 끄면 받은 음식이 의자에 그대로 남는다(요우무: 안 먹고 간다).")]
    [SerializeField] private bool eatsDish = true;

    [Tooltip("다 먹은 뒤 당기는 애니메이터 트리거. 비우면 건너뛰고 바로 대화(요우무: Angry).")]
    [SerializeField] private string reactTrigger;

    [Tooltip("React Trigger로 바뀐 뒤 대화하기까지의 시간(초).")]
    [SerializeField] private float reactTime = 5f;

    [Tooltip("켜면 다 먹고 일어나 호유에게 대화 거리까지 걸어와서 대화한다(코가사). 끄면 앉은 채로 대화한다(요우무).")]
    [SerializeField] private bool approachPlayer;

    /// <summary>다 먹고 대화까지 끝나 가게에서 사라질 때. 부른 쪽(초대장)이 보스 씬을 연다.</summary>
    public event Action Finished;

    public GreetState IntroState { get; private set; }
    public VisitorReactState ReactState { get; private set; }
    public VisitorDoneState DoneState { get; private set; }

    public string DoneTalkKey => doneTalkKey;
    public string EatTrigger => eatTrigger;
    public bool EatsDish => eatsDish;
    public string ReactTrigger => reactTrigger;
    public float ReactTime => reactTime;
    public bool ApproachPlayer => approachPlayer;

    /// <summary>다 먹었다. React Trigger가 있으면 그 모습으로 잠깐 있다가, 없으면 바로 대화로.</summary>
    public FanState AfterEating => string.IsNullOrEmpty(reactTrigger) ? DoneState : ReactState;

    private bool _complaining;   // 다른 음식에 한마디 하는 중. 그동안 또 내밀어도 말을 겹치지 않는다

    private void OnEnable() => HideShopSigns();      // 와 있는 동안 영업을 못 열게
    private void OnDisable() => RestoreShopSigns();

    protected override void InitializeStates()
    {
        base.InitializeStates();

        // 의자는 상태의 종류(WaitOrderState, WaitDishState)를 보고 E/Q와 말풍선을 정하므로 같은 종류의 상태로 바꿔 낀다
        WaitOrderState = new VisitorWaitOrderState(this, StateMachine);
        WaitDishState = new VisitorWaitDishState(this, StateMachine);
        EatState = new VisitorEatState(this, StateMachine);

        IntroState = new GreetState(this, StateMachine, introTalkKey, () => WalkState);
        ReactState = new VisitorReactState(this, StateMachine);
        DoneState = new VisitorDoneState(this, StateMachine);
    }

    /// <summary>애니메이터 트리거를 당긴다. 비어 있으면 아무것도 안 한다.</summary>
    public void FireTrigger(string trigger)
    {
        if (!string.IsNullOrEmpty(trigger) && anim != null) anim.SetTrigger(trigger);
    }

    public override void SetupGuest(Chair seat)
    {
        forcedOrderIndex = fixedOrderId;
        base.SetupGuest(seat);   // 의자 배정 + 주문 + WalkState

        needCheer = false;
        if (StateMachine.CurrentState == WalkState) StateMachine.ChangeState(IntroState);
    }

    public override bool RefusesFood(FoodData food)
    {
        if (food == orderItem) return false;

        if (!_complaining && !string.IsNullOrEmpty(wrongDishTalkKey) && DayEventManager.Instance != null)
        {
            _complaining = true;
            DayEventManager.Instance.Play(wrongDishTalkKey, () => _complaining = false);
        }
        return true;
    }

    // 쫓아낼 일이 없다(영업 중이 아닐 때 오고, 팻말도 숨긴다). 혹시 불려도 무시한다
    public override void ForceKickOut() { }

    /// <summary>대화까지 끝났다. 의자를 비우고(남은 그릇은 그대로) 사라진 뒤 Finished.</summary>
    public void Finish()
    {
        LeaveChair();
        Destroy(gameObject);
        Finished?.Invoke();
    }
}

/// <summary>주문을 기다린다. 기다리는 시간이 없다(화내지 않는다). E로 주문을 받는 건 의자가 한다.</summary>
public class VisitorWaitOrderState : WaitOrderState
{
    public VisitorWaitOrderState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter() { }
    public override void Update() { }
}

/// <summary>음식을 기다린다. 기다리는 시간이 없고, 맞는 음식이 오면 바로 먹는다(다른 음식은 의자에 오지 않는다).</summary>
public class VisitorWaitDishState : WaitDishState
{
    public VisitorWaitDishState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter() { }
    public override void Update() { }

    public override void ProvideFood(bool isCorrect) => stateMachine.ChangeState(fan.EatState);
}

/// <summary>앉은 채로 Eat Time 동안 먹는다(Eat Trigger). 돈은 내지 않는다. 다 먹으면 그릇만 남긴다(Eats Dish를 끄면 음식 그대로).</summary>
public class VisitorEatState : EatState
{
    private readonly BossVisitor visitor;

    public VisitorEatState(BossVisitor fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        visitor = fan;
    }

    public override void Enter()
    {
        fan.waitEatTime = fan.eatTime;
        visitor.FireTrigger(visitor.EatTrigger);
    }

    public override void Update()
    {
        fan.waitEatTime -= Time.deltaTime;
        if (fan.waitEatTime <= 0f) stateMachine.ChangeState(visitor.AfterEating);
    }

    public override void Exit()
    {
        if (!visitor.EatsDish) return;   // 안 먹고 간다. 받은 음식이 의자에 그대로 남는다

        Item item = fan.assignedChair.chairSlot.GetItem();
        if (item != null && fan.orderItem is FoodData food && food.leftover != null)
            item.ChangeTo(food.leftover);
    }
}

/// <summary>다 먹은 뒤 React Trigger(요우무 Angry)로 React Time 동안 앉아 있다가 대화로.</summary>
public class VisitorReactState : FanState
{
    private readonly BossVisitor visitor;
    private float timer;

    public VisitorReactState(BossVisitor fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        visitor = fan;
    }

    public override void Enter()
    {
        timer = visitor.ReactTime;
        visitor.FireTrigger(visitor.ReactTrigger);
    }

    public override void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f) stateMachine.ChangeState(visitor.DoneState);
    }
}

/// <summary>
/// 마지막 대화(Done Talk). 대화하는 동안 호유는 못 움직인다. 끝나면 사라진다(→ 보스 씬).
/// Approach Player면 의자에서 일어나 호유에게 대화 거리까지 걸어와 멈춰 선 뒤 대화하고, 아니면 앉은 채로 대화한다.
/// </summary>
public class VisitorDoneState : FanState
{
    private readonly BossVisitor visitor;
    private Player player;
    private bool approaching;

    public VisitorDoneState(BossVisitor fan, FanStateMachine stateMachine) : base(fan, stateMachine)
    {
        visitor = fan;
    }

    public override void Enter()
    {
        player = UnityEngine.Object.FindAnyObjectByType<Player>();
        if (player != null) player.Lock();

        approaching = visitor.ApproachPlayer && player != null && DayEventManager.Instance != null;
        if (!approaching)
        {
            Talk();
            return;
        }

        // 일어난다. 의자는 비우고(그릇은 남는다) Idle에서 걷기로 넘어간다
        visitor.isSeated = false;
        visitor.LeaveChair();
        visitor.StandIdle(player.transform.position.x);
    }

    public override void Update()
    {
        if (!approaching) return;
        if (!visitor.StepToward(player.transform.position, DayEventManager.Instance.TalkDistance)) return;

        approaching = false;
        visitor.StandIdle(player.transform.position.x);
        Talk();
    }

    private void Talk()
    {
        if (DayEventManager.Instance == null)
        {
            Done();
            return;
        }

        DayEventManager.Instance.Play(visitor.DoneTalkKey, Done);
    }

    private void Done()
    {
        if (player != null) player.Unlock();
        visitor.Finish();
    }
}
