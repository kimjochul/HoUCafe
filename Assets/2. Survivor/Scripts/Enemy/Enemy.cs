using UnityEngine;

/// <summary>
/// 적의 뿌리. 잡몹(Mob)과 보스(VamBoss)가 같이 쓰는 것만 들고 있다.
///   체력 채우기, 플레이어 쫓기, 바라보는 방향, 넉백 중 멈추기, 되살리기.
///
/// 죽은 뒤에 무엇을 하는지는 서로 완전히 달라서 여기 두지 않는다.
///   Mob     : 젬을 떨어뜨리고, 죽는 이펙트를 보여 준 뒤 풀로 돌아간다.
///   VamBoss : 잡히는 이펙트를 켜고 대사가 끝날 때까지 남아 있다.
/// 자식은 OnDeath만 채우면 된다.
///
/// 이 컴포넌트를 프리팹에 직접 붙이지는 않는다. 잡몹은 Mob, 보스는 VamBoss를 붙인다.
/// 플레이어에게 데미지를 주는 건 이쪽이 아니라 DamageOnTouch다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(HitFeedback))]
public abstract class Enemy : MonoBehaviour
{
    [Header("스탯")]
    [SerializeField] private float maxHealth = 20f;
    [SerializeField] private float moveSpeed = 2f;

    private Rigidbody2D _rigidbody2D;
    private SpriteRenderer _spriteRenderer;
    private Health _health;
    private HitFeedback _hitFeedback;

    /// <summary>쫓아갈 대상. StepMove 안에서는 null이 아닌 게 보장된다.</summary>
    protected Transform Target { get; set; }

    /// <summary>최대 체력. 체력바처럼 남은 비율을 보여 주는 쪽이 읽는다.</summary>
    protected float MaxHealth => maxHealth;

    /// <summary>이 적 고유의 기본 속도. 분열체처럼 개체마다 달라질 때 바꾼다.</summary>
    protected float MoveSpeed
    {
        get => moveSpeed;
        set => moveSpeed = value;
    }

    // ───────────────────────── 수명 ─────────────────────────

    protected virtual void Awake()
    {
        _rigidbody2D = GetComponent<Rigidbody2D>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        _health = GetComponent<Health>();
        _hitFeedback = GetComponent<HitFeedback>();
        _health.OnDied += OnDeath;

        // Start가 아니라 Awake에서 채운다.
        // Awake는 Instantiate 안에서 끝나므로, 소환한 쪽이 그 뒤에
        // SetMaxHealth로 다른 값을 넣으면 그게 남는다.
        _health.SetMaxHealth(maxHealth);
    }

    // 씬에 직접 배치된 적과 보스를 위한 초기화.
    // 스포너를 거친 잡몹은 Init이 먼저 Target을 채워 두므로 아무 일도 안 한다.
    // Start는 Awake 다음이라 GameManager.Instance가 준비돼 있다.
    protected virtual void Start()
    {
        if (Target != null) return;

        Target = GameManager.Instance.Player;
    }

    /// <summary>
    /// 체력을 처음 값(maxHealth)으로 다시 채운다. 죽은 상태도 같이 풀린다.
    /// 풀에서 다시 꺼낼 때, 기절한 Face가 일어날 때 부른다.
    /// </summary>
    public void Revive() => _health.SetMaxHealth(maxHealth);

    // ───────────────────────── 이동 ─────────────────────────

    private void FixedUpdate()
    {
        // Start 전에 FixedUpdate가 돌 수 있고,
        // 플레이어가 파괴된 뒤에도 계속 돌므로 확인한다.
        if (Target == null) return;

        // 바라보는 쪽. LateUpdate를 따로 두면 적 수만큼 호출이 더 생긴다.
        // 물리 스텝마다 뒤집어도 눈으로는 차이가 없다.
        float dx = Target.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.01f) _spriteRenderer.flipX = dx < 0f;

        if (_health.IsDead) return;

        // 넉백 중에는 이동을 멈춘다. 안 그러면 밀려나는 힘과 상쇄돼 제자리걸음이 된다.
        if (_hitFeedback.IsKnockedBack) return;

        Vector2 step = StepMove();
        if (step == Vector2.zero) return;

        _rigidbody2D.MovePosition(_rigidbody2D.position + step);
    }

    /// <summary>
    /// 이번 물리 스텝에 움직일 양. 기본은 플레이어 쪽으로 moveSpeed만큼.
    /// 돌진처럼 추적을 벗어나는 이동은 이걸 덮어쓴다. 평소 이동은 base를 그대로 돌려주면 된다.
    /// 이동을 직접 하는 보스는 Move Speed를 0으로 둔다.
    ///
    /// Target이 비었거나 죽었거나 넉백 중이면 애초에 불리지 않는다.
    /// 거리 조건 같은 것도 Update를 새로 만들지 말고 여기서 보면 된다.
    /// 적이 수백 마리면 Update 하나가 그대로 수백 번이다.
    /// </summary>
    protected virtual Vector2 StepMove()
    {
        Vector2 direction = ((Vector2)Target.position - _rigidbody2D.position).normalized;
        return direction * (moveSpeed * Time.fixedDeltaTime);
    }

    // ───────────────────────── 죽음 ─────────────────────────

    /// <summary>체력이 0이 되는 순간. 잡몹과 보스가 각자 채운다.</summary>
    protected abstract void OnDeath();
}