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

    [Tooltip("걷는·서 있는 그림이 보통 손님과 반대쪽을 보고 그려져 있으면 켠다(유유코, 요우무, 코가사). " +
             "켜면 걷는 방향과 대화할 때 보는 방향이 반대로 뒤집힌다. 앉은 그림은 상관없다(의자 쪽을 본다).")]
    public bool flipFacing;

    [Header("자리 보정 (그림이 큰 손님)")]
    // 단위는 유니티 칸. x는 의자 바깥쪽이 +(왼쪽 의자는 왼쪽, 오른쪽 의자는 오른쪽), y는 위가 +. 보통 손님은 전부 0.
    // ※ 플레이 중에 손님 오브젝트에서 고치면 애니메이터가 처음 상태(걷기)로 돌아간다. 맞출 땐 프리팹을 고칠 것.
    [Tooltip("앉는 자리. 앉는 순간에 적용된다.")]
    public Vector2 seatOffset;

    [Tooltip("E/Q 버튼 위치.")]
    public Vector2 eqOffset;

    [Tooltip("\"...\" 말풍선 위치.")]
    public Vector2 dotsOffset;

    [Tooltip("기다리는 시간 게이지 위치.")]
    public Vector2 gaugeOffset;

    [Tooltip("게이지를 이만큼(도) 더 돌린다. 90이면 가로 게이지가 세로로 서고 아래에서부터 찬다.")]
    public float gaugeAngle;

    [Tooltip("주문·응원 말풍선과 결제 금액을 이만큼 위로 올린다.")]
    public float uiRaise;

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

    // 걷는 동안 매 프레임 애니메이터에 값을 넣는다. 문자열 대신 미리 구한 해시로 넘긴다
    private static readonly int IsUpHash = Animator.StringToHash("isUp");
    private static readonly int IsDownHash = Animator.StringToHash("isDown");
    private static readonly int IsWalkHash = Animator.StringToHash("isWalk");
    private static readonly int IdleHash = Animator.StringToHash("Idle");

    private bool _hasIdle;   // 애니메이터에 Idle 트리거가 있는지. 없는 걸 건드리면 매번 경고가 뜬다
    private bool _openWasOn, _closeWasOn;   // 숨기기 전 OPEN/CLOSE 팻말 상태

    protected virtual void Awake()
    {
        if (anim == null) anim = GetComponentInChildren<Animator>();

        if (anim != null)
            foreach (AnimatorControllerParameter p in anim.parameters)
                if (p.nameHash == IdleHash) _hasIdle = true;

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
        KickedOut = false;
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

    /// <summary>
    /// 의자가 서빙을 받기 전에 묻는다. true면 받지 않는다(음식은 손에 남는다).
    /// 정해진 음식만 받는 손님(BossVisitor)이 다른 음식을 거절할 때 쓴다. 보통 손님은 다 받는다.
    /// </summary>
    public virtual bool RefusesFood(FoodData food) => false;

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

    /// <summary>Close로 쫓겨났는지. 먹던 중이었어도 돈을 내지 않는다(EatState가 본다).</summary>
    public bool KickedOut { get; private set; }

    // 강제로 쫓아내는 기능 (영업 중 Close)
    //   나가는 중(일어남, 퇴장)이 아니면 어떤 상태든(응원 대기, 기뻐함, 먹는 중 포함) 돈 없이 화내고 나간다(명성 -1)
    //   돈과 명성은 다 먹고 일어날 때만 오른다
    public virtual void ForceKickOut()
    {
        var current = StateMachine.CurrentState;

        // 이미 화났으면 그대로 둔다(화를 두 번 내면 명성이 두 번 깎인다)
        if (current == FailState || current == ExitState) return;

        if (current == StandUpState)
        {
            StateMachine.ChangeState(ExitState);   // 이미 돈 내고 일어난 손님은 정상 퇴장
            return;
        }

        KickedOut = true;
        StateMachine.ChangeState(FailState); // 알아서 화내고 패널티 이벤트 발생
    }

    // ───────────────────────── 대화용 ─────────────────────────

    /// <summary>
    /// target(월드 좌표)을 향해 한 프레임 걷는다. 거리가 stopDistance 이하가 되면 멈추고 true.
    /// 걷는 속도와 애니메이션은 FollowPath와 같다(fanSpawner 기준 로컬로 moveSpeed).
    /// </summary>
    public bool StepToward(Vector3 target, float stopDistance)
    {
        if (Vector2.Distance(transform.position, target) <= stopDistance)
        {
            SetWalkAnimation(Vector3.zero);
            return true;
        }

        Vector3 start = transform.localPosition;
        Vector3 local = transform.parent != null ? transform.parent.InverseTransformPoint(target) : target;
        local.z = start.z;

        transform.localPosition = Vector3.MoveTowards(start, local, moveSpeed * Time.deltaTime);
        SetWalkAnimation(transform.localPosition - start);
        return false;
    }

    /// <summary>
    /// 멈춰 서서 대화하는 모습. 걷기 값을 끄고 Idle 트리거를 당긴 뒤, worldX 쪽을 본다.
    /// 애니메이터에 Idle이 없으면 걷기 값만 끈다(마지막 모습 그대로).
    /// </summary>
    public void StandIdle(float worldX)
    {
        SetWalkAnimation(Vector3.zero);
        if (_hasIdle) anim.SetTrigger(IdleHash);

        float dx = worldX - transform.position.x;
        if (!Mathf.Approximately(dx, 0f)) Face(dx);
    }

    /// <summary>
    /// 이 손님이 있는 동안 OPEN/CLOSE 팻말을 숨긴다(보스 손님). 영업을 열면 다른 손님이 섞이기 때문이다.
    /// 짝으로 RestoreShopSigns를 부른다.
    /// </summary>
    protected void HideShopSigns()
    {
        DayManager day = DayManager.Instance;
        if (day == null || day.openButton == null || day.closeButton == null) return;

        _openWasOn = day.openButton.gameObject.activeSelf;
        _closeWasOn = day.closeButton.gameObject.activeSelf;
        day.openButton.gameObject.SetActive(false);
        day.closeButton.gameObject.SetActive(false);
    }

    /// <summary>HideShopSigns 전 상태로 되돌린다.</summary>
    protected void RestoreShopSigns()
    {
        DayManager day = DayManager.Instance;
        if (day == null || day.openButton == null || day.closeButton == null) return;

        day.openButton.gameObject.SetActive(_openWasOn);
        day.closeButton.gameObject.SetActive(_closeWasOn);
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
            anim.SetBool(IsUpHash, moving && vertical && direction.y > 0f);
            anim.SetBool(IsDownHash, moving && vertical && direction.y < 0f);
            anim.SetBool(IsWalkHash, moving && !vertical);
        }

        if (moving && !vertical) Face(direction.x);
    }

    // 보통 손님 그림은 오른쪽(x > 0)을 볼 때 뒤집는다. 반대로 그려진 그림(Flip Facing)은 왼쪽을 볼 때 뒤집는다
    private void Face(float x)
    {
        bool flip = (x > 0f) != flipFacing;

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * (flip ? -1f : 1f);
        transform.localScale = scale;
    }
}