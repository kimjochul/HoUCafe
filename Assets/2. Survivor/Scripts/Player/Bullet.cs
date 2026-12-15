using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탄. 발사된 방향으로 직진하다 hitMask에 걸리는 걸 맞히면 사라진다.
/// 프리팹에는 isTrigger Collider2D와 Kinematic Rigidbody2D가 필요하다.
///
/// 플레이어 탄과 적 탄을 구분하지 않는다. hitMask만 다르게 주면 된다.
/// 플레이어 부적 → Enemy / 적 탄 → Player, Wall.
///
/// 파괴하지 않고 VamPoolManager로 돌려보낸다. 스폰도 VamPoolManager로 해야
/// 다시 쓸 수 있다. Instantiate로 만든 탄은 그냥 파괴된다.
///
/// 맞은 대상에 따라 다르게 굴어야 하면 이걸 상속해서 OnHit을 덮어쓴다.
/// 컴포넌트를 두 개 붙이면 둘 다 OnTriggerEnter2D를 받아 사라지는 판단이 갈린다.
/// </summary>
public class Bullet : MonoBehaviour
{
    [SerializeField] private float speed = 14f;
    [SerializeField] private float lifetime = 3f;

    [Tooltip("맞힐 대상 레이어. 플레이어 탄이면 Enemy, 적 탄이면 Player와 Wall.")]
    [SerializeField] private LayerMask hitMask;

    [Tooltip("맞히면 사라질지. 끄면 관통한다. OnHit을 덮어쓴 탄은 이 값을 쓰지 않을 수 있다.")]
    [SerializeField] private bool destroyOnHit = true;

    // 지금 날아다니는 적 탄 전부. 보스가 페이즈를 넘기거나 죽을 때 한꺼번에 지운다(ClearEnemyBullets).
    // 켜질 때 넣고 꺼질 때 빼므로, 장면을 훑어 찾을 필요가 없다
    private static readonly HashSet<Bullet> EnemyBullets = new HashSet<Bullet>();
    private static readonly List<Bullet> ClearBuffer = new List<Bullet>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEnemyBullets() => EnemyBullets.Clear();

    /// <summary>
    /// 날아다니는 적 탄을 전부 없앤다. breakEffect가 있으면 탄 자리마다 부서지는 이펙트를 튼다(풀에서 꺼낸다).
    /// 보스가 페이즈를 넘길 때와 죽을 때 VamBoss가 부른다.
    ///
    /// owner를 주면 그쪽이 쏜 탄(Owner가 같은 탄)만 없앤다. 코가사전 Face 하나가 쓰러질 때
    /// 다른 Face의 탄은 남기고 제 탄만 치우는 데 쓴다.
    /// </summary>
    public static void ClearEnemyBullets(GameObject breakEffect, Object owner = null)
    {
        // 반납하면 OnDisable에서 집합이 바뀌므로 먼저 옮겨 담고 돈다
        ClearBuffer.Clear();
        ClearBuffer.AddRange(EnemyBullets);

        VamPoolManager pool = VamPoolManager.Instance;
        foreach (Bullet bullet in ClearBuffer)
        {
            if (bullet == null || !bullet.isActiveAndEnabled) continue;
            if (owner != null && bullet.Owner != owner) continue;

            if (breakEffect != null && pool != null)
                pool.Spawn(breakEffect, bullet.transform.position, Quaternion.identity);

            if (pool != null) pool.Despawn(bullet.gameObject);
            else Destroy(bullet.gameObject);
        }
        ClearBuffer.Clear();
    }

    private Vector2 _direction = Vector2.right;
    private float _damage = 1f;
    private float _life;

    // 실제로 쓰는 속도. speed 필드를 직접 덮어쓰면 풀에서 재사용할 때
    // 이전 발사의 속도가 남아 프리팹 값으로 돌아오지 않는다.
    private float _speed;

    // 플레이어 탄인지(hitMask에 Player가 없으면 플레이어 탄). 시간 느리게에 안 느려진다.
    private bool _isPlayerBullet;

    // 플레이어 부적의 그림과 원래 색. 쏠 때마다 톱니 설정의 투명도를 알파로 입힌다
    private SpriteRenderer _renderer;
    private Color _baseColor;

    /// <summary>
    /// 이 탄이 쓰는 한 프레임 시간. 플레이어 탄은 시간 느리게에 안 느려지고, 적 탄은 같이 느려진다.
    /// 상속한 탄이 직접 움직일 때도 Time.deltaTime 대신 이걸 쓴다.
    /// </summary>
    protected float DeltaTime => _isPlayerBullet ? GameTime.PlayerDelta : Time.deltaTime;

    /// <summary>플레이어가 쏜 탄인지(hitMask에 Player가 없으면). 별 스킬은 적 탄만 젬으로 바꾼다.</summary>
    public bool IsPlayerBullet => _isPlayerBullet;

    /// <summary>지금 날아가는 방향. 상속한 탄이 반사 같은 걸 계산할 때 쓴다.</summary>
    protected Vector2 Direction => _direction;

    /// <summary>
    /// 이 탄을 쏜 쪽. 쏜 쪽이 꺼낸 직후 넣고, 풀로 돌아갈 때(OnDisable) 비운다.
    /// 그래서 풀에서 다시 꺼낸 탄이 앞 주인의 것으로 잘못 치워지지 않는다. 안 넣으면 null.
    /// </summary>
    public Object Owner { get; set; }

    /// <summary>맞힐 대상 레이어. 상속한 탄이 설정을 검사할 때 쓴다.</summary>
    protected LayerMask HitMask => hitMask;

    /// <summary>
    /// 키네마틱 바디는 기본값으로 다른 키네마틱이나 정적 콜라이더와 접촉을 만들지 않는다.
    /// 적도 키네마틱(MovePosition으로 움직인다)이라, 이걸 켜 주지 않으면
    /// 플레이어 부적이 적을 그대로 통과하며 OnTriggerEnter2D 자체가 안 불린다.
    /// 벽도 정적 콜라이더라 같은 이유로 튕기지 않는다.
    ///
    /// 다이내믹 바디면 아무 효과가 없다. 그냥 켜 두는 게 안전하다.
    /// </summary>
    protected virtual void Awake()
    {
        if (TryGetComponent(out Rigidbody2D body)) body.useFullKinematicContacts = true;

        int playerLayer = LayerMask.NameToLayer("Player");
        _isPlayerBullet = playerLayer < 0 || (hitMask.value & (1 << playerLayer)) == 0;

        _renderer = GetComponentInChildren<SpriteRenderer>();
        if (_renderer != null) _baseColor = _renderer.color;

        if (hitMask.value == 0)
            Debug.LogError($"[Bullet] {name}의 hitMask가 비어 있다. 아무것도 못 맞힌다.", this);
    }

    // 상속한 탄도 OnEnable/OnDisable을 쓰면 override하고 base를 불러야 한다(유니티는 가장 아래 것 하나만 부른다)
    protected virtual void OnEnable()
    {
        if (!_isPlayerBullet) EnemyBullets.Add(this);
    }

    protected virtual void OnDisable()
    {
        EnemyBullets.Remove(this);
        Owner = null;
    }

    /// <summary>
    /// 스폰 직후 호출. 스프라이트는 오른쪽(+X)을 보고 있다고 가정한다.
    ///
    /// speedOverride가 0보다 크면 프리팹의 speed 대신 그 값으로 날아간다.
    /// lifeOverride도 마찬가지로 0보다 크면 프리팹의 lifetime을 대신한다.
    /// 둘 다 0이면 프리팹 값 그대로다.
    ///
    /// 같은 프리팹으로 패턴마다 다른 속도와 사거리를 내려고 둘 다 열어 뒀다.
    /// 느린 탄은 오래 살아야 화면을 가로지르고, 빠른 탄은 짧아야 금방 치워진다.
    /// </summary>
    public virtual void Launch(Vector2 direction, float damage,
                               float speedOverride = 0f, float lifeOverride = 0f)
    {
        _damage = damage;
        _life = lifeOverride > 0f ? lifeOverride : lifetime;
        _speed = speedOverride > 0f ? speedOverride : speed;

        if (_isPlayerBullet && _renderer != null)
            _renderer.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, _baseColor.a * TalismanSettings.Opacity);

        SetDirection(direction);
    }

    /// <summary>날아가는 방향을 바꾼다. 스프라이트도 같이 돌린다.</summary>
    protected void SetDirection(Vector2 direction)
    {
        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

        float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    /// <summary>
    /// 직진하고 수명을 깎는다.
    /// 상속한 탄이 이걸 덮어쓰고 base를 건너뛰면 그 프레임엔 움직이지도 늙지도 않는다.
    /// </summary>
    protected virtual void Update()
    {
        float dt = DeltaTime;

        transform.position += (Vector3)(_direction * (_speed * dt));

        _life -= dt;
        if (_life <= 0f) VamPoolManager.Instance?.Despawn(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 감지용 트리거는 몸이 아니다. 플레이어 자식에 달린 ExpMagnet 원 같은 것.
        if (other.isTrigger) return;

        // 콜라이더가 자식에 달린 적도 있으므로 부모까지 훑는다.
        IDamageable target = other.GetComponentInParent<IDamageable>();

        // 레이어는 맞을 대상을 들고 있는 오브젝트에서 읽는다.
        // 콜라이더만 자식에 있고 레이어가 다를 때 통과해버리는 걸 막는다.
        // 때릴 게 없는 벽 같은 건 콜라이더 자신의 레이어로 본다.
        Component owner = target as Component;
        int layer = owner != null ? owner.gameObject.layer : other.gameObject.layer;

        if ((hitMask.value & (1 << layer)) == 0) return;

        target?.TakeDamage(_damage, transform.position);

        // 피해가 들어갔는지는 묻지 않는다. 닿았으면 닿은 거다.
        // 무적인 플레이어에게 막힌 탄도 사라져야 막혔다는 게 눈에 보인다.
        if (OnHit(other)) VamPoolManager.Instance?.Despawn(gameObject);
    }

    /// <summary>
    /// hitMask에 걸리는 걸 맞힌 직후. 데미지를 준 뒤에 불린다.
    /// 돌려준 값이 true면 탄이 사라진다. 기본은 destroyOnHit 그대로.
    /// 맞은 대상에 따라 사라질지 말지를 가르려면 이걸 덮어쓴다.
    /// 수명이 다해 사라질 때는 불리지 않는다.
    /// </summary>
    protected virtual bool OnHit(Collider2D other) => destroyOnHit;
}