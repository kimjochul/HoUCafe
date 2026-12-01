using UnityEngine;

public class MoeFan : FanBase
{
    [Header("모에팬 전용 설정")]
    public int requiredCheerCount = 5; 

    protected override void InitializeStates()
    {
        base.InitializeStates();
        // 위에서 정의한 상태를 여기서 사용!
        WaitCheerState = new MoeWaitCheerState(this, StateMachine, requiredCheerCount);
    }

    public override void SetupGuest(Chair seat)
    {
        base.SetupGuest(seat);
        needCheer = true; 
    }
}

public class MoeWaitCheerState : WaitCheerState
{
    private int currentCheerCount;
    private int requiredCheerCount;

    public MoeWaitCheerState(FanBase fan, FanStateMachine stateMachine, int requiredCheers) 
        : base(fan, stateMachine) 
    {
        this.requiredCheerCount = requiredCheers;
    }

    public override void Enter()
    {
        base.Enter(); 
        currentCheerCount = 0; 
    }

    public override void Interact()
    {
        currentCheerCount++;
        
        // 쿨타임 확보를 위한 시간 초기화
        fan.waitCheerTime = fan.cheerTime;
        
        // ★ 부모(WaitCheerState)의 스턴 기능만 쏙 빼서 실행!
        TriggerPlayerCheerStun();
        
        // 5번 채워야만 상태 변경
        if (currentCheerCount >= requiredCheerCount)
        {
            stateMachine.ChangeState(fan.HappyState);
        }
    }
}