using UnityEngine;

public class FanStateMachine
{
    public FanState CurrentState { get; private set; }

    public void Initialize(FanState startingState)
    {
        CurrentState = startingState;
        CurrentState.Enter();
    }

    public void ChangeState(FanState newState)
    {
        CurrentState.Exit();
        CurrentState = newState;
        CurrentState.Enter();
    }
}

public abstract class FanState
{
    protected FanBase fan;
    protected FanStateMachine stateMachine;

    protected FanState(FanBase fan, FanStateMachine stateMachine)
    {
        this.fan = fan;
        this.stateMachine = stateMachine;
    }

    public virtual void Enter() { }
    public virtual void Update() { }
    public virtual void Exit() { }
    public virtual void Interact() { }
    public virtual void ProvideFood(bool isCorrect) { }
}

// 정해진 경로로 의자까지 걷는다: 입구 → 출발점 → 아래 줄 → 통로 → 그 줄 → 의자
public class WalkState : FanState
{
    public WalkState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        // 경로를 먼저 만든다. 앉아 있던 손님(유유코 자리 이동)은 원래 의자의 통로부터 나와야 해서 isSeated를 본다
        fan.StartPath(FanManager.Instance.PathToSeat(fan, fan.assignedChair));
        fan.isSeated = false;
    }

    public override void Update()
    {
        if (fan.FollowPath())
            stateMachine.ChangeState(fan.SeatDownState);
    }
}

public class SeatDownState : FanState
{
    public SeatDownState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        // 경로의 마지막 지점이 앉는 자리라 위치는 이미 맞다. 의자 쪽을 보게만 돌린다
        fan.isSeated = true;

        Vector3 currentScale = fan.transform.localScale;
        currentScale.x = fan.assignedChair.isLeft ? 1f : -1f;
        fan.transform.localScale = currentScale;

        fan.anim.SetTrigger("Sit");

        stateMachine.ChangeState(fan.WaitOrderState);
    }
}

public class WaitOrderState : FanState
{
    public WaitOrderState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        fan.waitOrderTime = fan.orderTime; // 주문 대기 시간 초기화
    }

    public override void Update()
    {
        // 주문 대기 시간 감소 (UI 표시는 하지 않음)
        fan.waitOrderTime -= Time.deltaTime;

        if (fan.waitOrderTime <= 0)
        {
            stateMachine.ChangeState(fan.FailState);
        }
    }

    public override void Interact()
    {
        fan.TriggerOrderTaken();
        stateMachine.ChangeState(fan.WaitDishState);
    }
}

public class WaitDishState : FanState
{
    public WaitDishState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        // 음식 대기 시간 초기화
        fan.waitDishTime = fan.dishTime;
    }

    public override void Update()
    {
        // 음식 대기 시간 감소 (UI 표시는 하지 않음)
        fan.waitDishTime -= Time.deltaTime;

        if (fan.waitDishTime <= 0)
        {
            stateMachine.ChangeState(fan.FailState);
        }
    }

    public override void ProvideFood(bool isCorrect)
    {
        if (!isCorrect)
        {
            stateMachine.ChangeState(fan.FailState);
        }
        else
        {
            // 분기 처리
            if (fan.needCheer)
            {
                stateMachine.ChangeState(fan.WaitCheerState);
            }
            else
            {
                stateMachine.ChangeState(fan.EatState);
            }
        }
    }
}

public class WaitCheerState : FanState
{
    public WaitCheerState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        fan.waitCheerTime = fan.cheerTime;
    }

    public override void Update()
    {
        fan.waitCheerTime -= Time.deltaTime;

        if (fan.waitCheerTime <= 0)
        {
            stateMachine.ChangeState(fan.FailState);
        }
    }

    // ★ 플레이어 3초 스턴 코루틴을 실행하는 공통 보호(protected) 메서드
    protected void TriggerPlayerCheerStun()
    {
        if (PlayerInteract.instance != null)
        {
            Player player = PlayerInteract.instance.GetComponent<Player>();
            if (player != null)
            {
                player.StartCoroutine(player.CheerRoutine(3f));
            }
        }
    }

    public override void Interact()
    {
        // 1. 공통 응원 액션 (플레이어 3초 스턴)
        TriggerPlayerCheerStun();

        // 2. 일반 팬은 1번만 응원받아도 바로 기뻐함 (HappyState)
        stateMachine.ChangeState(fan.HappyState);
    }
}

public class FailState : FanState
{
    private float timer = 0f;
    private float failTime = 3f;

    public FailState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        timer = 0f; // 타이머 초기화

        fan.anim.SetTrigger("Fail"); // 화내는 애니메이션 재생
        fan.TriggerAngryExited(fan.orderItem.itemPrice / 1000); // 패널티 발생
    }

    public override void Update()
    {
        // 애니메이션 길이만큼 대기
        timer += Time.deltaTime;
        if (timer >= failTime)
        {
            // 대기가 끝나면 비로소 퇴장 상태로 변경
            stateMachine.ChangeState(fan.StandUpState);
        }
    }
}

// ★ 해피 애니메이션 대기 상태
public class HappyState : FanState
{
    private float timer = 0f;
    private float happyLength = 5f;

    public HappyState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        timer = 0f;
        fan.anim.SetTrigger("Happy"); // 애니메이션 재생
    }

    public override void Update()
    {
        timer += Time.deltaTime;
        if (timer >= happyLength)
        {
            // 기뻐하는 게 끝나면 밥을 먹기 시작함
            stateMachine.ChangeState(fan.EatState);
        }
    }
}

public class EatState : FanState
{
    public EatState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        fan.anim.SetTrigger("Success");
        fan.waitEatTime = fan.eatTime;
    }

    public override void Update()
    {
        fan.waitEatTime -= Time.deltaTime;

        // 밥을 다 먹었을 때!
        if (fan.waitEatTime <= 0)
        {
            // 결제 대기 없이 바로 일어나는 상태로 전환!
            stateMachine.ChangeState(fan.StandUpState);
        }
    }

    public override void Exit()
    {
        // 1. 밥 다 먹었으니 빈 접시로 만듦. 다 먹은 뒤 남는 것은 주문한 요리(FoodData)의 Leftover
        Item item = fan.assignedChair.chairSlot.GetItem();
        if (item != null && fan.orderItem is FoodData food && food.leftover != null)
            item.ChangeTo(food.leftover);

        // 2. 다 먹었으니 나갈 때 알아서 돈을 냅니다. (돈 표시 UI는 Chair가 상태를 보고 처리)
        fan.TriggerPayCompleted(fan.orderItem.itemPrice);
    }
}

public class StandUpState : FanState
{
    private float timer = 0f;
    private float getUpAnimLength = 1f;

    public StandUpState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        timer = 0f;
        fan.anim.SetTrigger("GetUp");
    }

    public override void Update()
    {
        timer += Time.deltaTime;
        if (timer >= getUpAnimLength)
            stateMachine.ChangeState(fan.ExitState);
    }

    public override void Exit()
    {
        fan.LeaveChair();
    }
}

// 정해진 경로로 나간다: 의자 → 통로 → 아래 줄 → 출발점 → 입구. 도착하면 사라진다
public class ExitState : FanState
{
    public ExitState(FanBase fan, FanStateMachine stateMachine) : base(fan, stateMachine) { }

    public override void Enter()
    {
        // 화가 나서 나가든, 정상적으로 다 먹고 나가든 의자와의 연결을 끊음
        fan.LeaveChair();

        fan.StartPath(FanManager.Instance.PathToExit(fan));
        fan.isSeated = false;
    }

    public override void Update()
    {
        if (fan.FollowPath())
            Object.Destroy(fan.gameObject);
    }
}