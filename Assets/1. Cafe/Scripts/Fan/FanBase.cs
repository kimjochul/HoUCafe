using System;
using System.Collections.Generic;
using UnityEngine;

public abstract class FanBase : MonoBehaviour
{
    public FanStateMachine StateMachine { get; protected set; }

    // --- FSM 상태들 ---
    public WalkState WalkState { get; protected set; }
    public SeatDownState SeatDownState { get; protected set; }
    public WaitOrderState WaitOrderState { get; protected set; }
    public WaitDishState WaitDishState { get; protected set; }
    public FailState FailState { get; protected set; }
    public WaitCheerState WaitCheerState { get; protected set; } // ★ 응원 대기 상태
    public HappyState HappyState { get; protected set; }
    public EatState EatState { get; protected set; }
    public StandUpState StandUpState { get; protected set; }
    public ExitState ExitState { get; protected set; }

    public event Action OnOrderTaken;
    public event Action<int> OnPayCompleted;
    public event Action<int> OnAngryExited;

    [Header("Components")]
    [HideInInspector] public Animator anim;

    [Header("이동")]
    [Tooltip("걷는 속도. fanSpawner 기준 로컬 좌표로 1초에 이만큼 간다.")]
    [Min(0.01f)]
    public float moveSpeed = 1f;

    [Header("Settings")]
    public float orderTime = 15f;
    [HideInInspector] public float waitOrderTime;
    public float dishTime = 60f;
    [HideInInspector] public float waitDishTime;
    public float cheerTime = 10f;
    [HideInInspector] public float waitCheerTime;
    public float eatTime = 10f;
    [HideInInspector] public float waitEatTime;


    [HideInInspector] public Chair assignedChair;
    [HideInInspector] public GameObject chairObject;

    [Header("주문한 음식")]
    public ItemData orderItem;

    [Header("모에모에 큥")]
    public bool needCheer;

    [Header("줄 명성치")]
    public int giveFame;

    /// <summary>0 이상이면 이 레시피(번호)를 주문한다. 채팅 손님용. SetupGuest 전에 정한다.</summary>
    [HideInInspector] public int forcedOrderIndex = -1;

    // ★ 결제 완료 여부 (Chair가 돈 표시 UI를 띄울지 판단하는 데 사용)
    [HideInInspector] public bool hasPaid;

    // --- 경로 이동 ---
    // 의자에 앉아 있는지. 앉아 있으면 다음 이동은 먼저 그 의자의 통로 지점으로 나온다
    [HideInInspector] public bool isSeated;
    // 지금(또는 마지막으로) 배정된 의자의 통로 지점
    [HideInInspector] public Vector3 seatAisle;

    private readonly List<Vector3> _path = new List<Vector3>();
    private int _pathIndex;

    protected virtual void Awake()
    {
        if (anim == null) anim = GetComponentInChildren<Animator>();

        StateMachine = new FanStateMachine();
        InitializeStates();

        // 타임스톱 중에 들어온 손님도 멈춘 채로 시작한다
        SetFrozen(TimeStop.IsStopped);
    }

    /// <summary>타임스톱. 애니메이션을 멈추거나 다시 움직인다. 타이머와 이동은 Update에서 막는다.</summary>
    public void SetFrozen(bool frozen)
    {
        if (anim != null) anim.speed = frozen ? 0f : 1f;
    }

    public void TriggerPayCompleted(int amount)
    {
        hasPaid = true;
        OnPayCompleted?.Invoke(amount);
    }

    public void TriggerOrderTaken() => OnOrderTaken?.Invoke();
    public void TriggerAngryExited(int penaltyAmount) => OnAngryExited?.Invoke(penaltyAmount);

    protected virtual void InitializeStates()
    {
        WalkState = new WalkState(this, StateMachine);
        SeatDownState = new SeatDownState(this, StateMachine);
        WaitOrderState = new WaitOrderState(this, StateMachine);
        WaitDishState = new WaitDishState(this, StateMachine);
        FailState = new FailState(this, StateMachine);
        WaitCheerState = new WaitCheerState(this, StateMachine);
        HappyState = new HappyState(this, StateMachine);
        EatState = new EatState(this, StateMachine);
        StandUpState = new StandUpState(this, StateMachine);
        ExitState = new ExitState(this, StateMachine);
    }

    protected virtual void Update()
    {
        // 타임스톱: 기다리는 시간, 먹는 시간, 걷기가 전부 그대로 멈춘다. E/Q로 하는 일(주문 받기, 서빙)은 된다
        if (TimeStop.IsStopped) return;

        StateMachine.CurrentState?.Update();
    }

    public virtual void SetupGuest(Chair seat)
    {
        assignedChair = seat;
        chairObject = seat.gameObject;

        assignedChair.currentFan = this;
        assignedChair.isUsed = true;

        hasPaid = false; // ★ 재사용 대비 초기화
        isSeated = false;

        // 모메모에 큥 필요한가
        needCheer = UnityEngine.Random.value < 2f;

        // 음식 주문 (레시피 열린 것 중에서 랜덤으로 가져옴.)
        int orderIndex = forcedOrderIndex >= 0 ? forcedOrderIndex : RecipeManager.Instance.GetRandomOpenedRecipeIndex();
        if (orderIndex == -1)
        {
            // 주문을 못 정하면 WalkState로 못 가서 그 자리에 서 있는다. 조용히 넘어가지 말고 알린다
            Debug.LogWarning($"[FanBase] {name}: 열린 레시피가 없어 주문을 못 정했다. 걷지 않는다.", this);
            return;
        }

        orderItem = DataManager.Instance.GetItemData(orderIndex);

        StateMachine.Initialize(WalkState);
    }

    public void Interact() => StateMachine.CurrentState?.Interact();

    public virtual void ReceiveFood(bool isCorrect)
    {
        StateMachine.CurrentState?.ProvideFood(isCorrect);
    }

    public virtual void LeaveChair()
    {
        if (assignedChair != null)
        {
            assignedChair.currentFan = null;
            assignedChair.expectedOrder = null;

            // ★ 의자에 치울 아이템이 없다면 즉시 빈자리로 만듦
            if (assignedChair.chairSlot.transform.childCount == 0)
            {
                assignedChair.isUsed = false;
            }
        }
    }

    // 강제로 쫓아내는 기능
    public virtual void ForceKickOut()
    {
        var current = StateMachine.CurrentState;

        // EatState이거나 그 이전 상태인 경우 (불만족 처리)
        if (current != StandUpState && current != ExitState)
        {
            StateMachine.ChangeState(FailState); // 알아서 화내고 패널티 이벤트 발생
        }
        else
        {
            // 이미 다 먹고 일어났거나 나가는 중인 경우 (정상 퇴장)
            if (current != ExitState)
            {
                StateMachine.ChangeState(ExitState);
            }
        }
    }

    // ───────────────────────── 경로 이동 ─────────────────────────

    /// <summary>이 지점들(fanSpawner 기준 로컬 좌표)을 차례로 직선으로 걷기 시작한다.</summary>
    public void StartPath(List<Vector3> points)
    {
        _path.Clear();
        if (points != null) _path.AddRange(points);
        _pathIndex = 0;
    }

    /// <summary>
    /// 경로를 한 프레임만큼 걷는다. 매 프레임 상태의 Update에서 부른다.
    /// 마지막 지점에 닿으면 true(걷기 애니메이션도 끈다).
    /// </summary>
    public bool FollowPath()
    {
        float budget = moveSpeed * Time.deltaTime;   // 이번 프레임에 걸을 수 있는 거리
        Vector3 start = transform.localPosition;
        Vector3 position = start;

        // 한 프레임에 모퉁이를 지나치면 남은 거리로 다음 구간까지 이어 걷는다(모퉁이에서 멈칫하지 않게)
        while (_pathIndex < _path.Count && budget > 0f)
        {
            Vector3 target = _path[_pathIndex];
            float distance = Vector3.Distance(position, target);

            if (distance <= budget)
            {
                position = target;
                budget -= distance;
                _pathIndex++;
            }
            else
            {
                position = Vector3.MoveTowards(position, target, budget);
                budget = 0f;
            }
        }

        transform.localPosition = position;

        bool arrived = _pathIndex >= _path.Count;
        SetWalkAnimation(arrived ? Vector3.zero : CurrentDirection(position, start));
        return arrived;
    }

    // 지금 걷는 구간의 방향. 이번 프레임에 모퉁이를 돌았으면 새 구간 방향을 따른다
    private Vector3 CurrentDirection(Vector3 position, Vector3 start)
    {
        Vector3 toTarget = _path[_pathIndex] - position;
        return toTarget.sqrMagnitude > 0f ? toTarget : position - start;
    }

    // 세로로 걸으면 위/아래, 가로로 걸으면 옆걸음. 가로 방향에 맞춰 좌우를 뒤집는다
    private void SetWalkAnimation(Vector3 direction)
    {
        bool moving = direction.sqrMagnitude > 0f;
        bool vertical = Mathf.Abs(direction.y) > Mathf.Abs(direction.x);

        if (anim != null)
        {
            anim.SetBool("isUp", moving && vertical && direction.y > 0f);
            anim.SetBool("isDown", moving && vertical && direction.y < 0f);
            anim.SetBool("isWalk", moving && !vertical);
        }

        if (moving && !vertical)
        {
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (direction.x > 0f ? -1f : 1f);
            transform.localScale = scale;
        }
    }
}