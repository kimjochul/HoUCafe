using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 음양옥이 쏘는 유도탄. 오브젝트 풀에서 꺼내 쓴다.
/// 쫓던 적이 죽으면 주변에서 적을 다시 찾아 그쪽으로 방향을 튼다.
/// 찾을 적이 없으면 마지막 방향으로 직진하다 수명이 다해 반납된다.
/// </summary>
public class HomingBullet : MonoBehaviour
{
    [SerializeField] private float speed = 10f;
    [SerializeField] private float lifetime = 1f;

    [Tooltip("초당 몇 도까지 방향을 틀 수 있는지. 높을수록 찰싹 붙는다.")]
    [SerializeField] private float turnSpeed = 360f;

    [Tooltip("적을 다시 찾을 때 훑는 반경.")]
    [SerializeField] private float searchRadius = 12f;

    [Tooltip("적을 다시 찾는 주기(초). 매 프레임 훑지 않도록 한다.")]
    [SerializeField] private float retargetInterval = 0.15f;

    // 목표를 찾을 때 쓰는 버퍼와 조건. 탄이 몇 발이든 하나를 돌려 쓴다.
    // OverlapCircleAll은 부를 때마다 배열을 새로 만든다. 0.15초마다, 탄 수만큼 쓰레기가 쌓인다.
    private static readonly List<Collider2D> SearchBuffer = new List<Collider2D>();

    private ContactFilter2D _filter;

    private LayerMask _enemyMask;
    private Vector2 _direction = Vector2.right;
    private Transform _target;
    private float _damage = 1f;
    private float _life;
    private float _retargetTimer;
    private Action<HomingBullet> _onRelease;

    // Launch ~ Release 사이인지. 한 프레임에 적 둘에 닿으면
    // OnTriggerEnter2D가 두 번 불려 이미 반납한 탄을 또 반납하게 된다.
    private bool _live;

    // 키네마틱 바디는 기본값으로 다른 키네마틱이나 정적 콜라이더와 접촉을 만들지 않는다.
    // 적도 키네마틱이라 켜 주지 않으면 유도탄이 그대로 통과한다.
    private void Awake()
    {
        if (TryGetComponent(out Rigidbody2D body)) body.useFullKinematicContacts = true;

        // 적 콜라이더가 트리거여도 찾아야 한다
        _filter.useTriggers = true;
    }

    /// <summary>
    /// 풀에서 꺼낸 직후 호출한다.
    /// 재사용되므로 모든 상태를 여기서 되돌려야 한다.
    /// </summary>
    public void Launch(Vector2 position, Vector2 direction, float damage,
                       LayerMask enemyMask, Action<HomingBullet> onRelease)
    {
        transform.position = position;

        _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        _damage = damage;
        _enemyMask = enemyMask;
        _onRelease = onRelease;

        _filter.SetLayerMask(enemyMask);

        _life = lifetime;
        _retargetTimer = 0f;
        _target = null;

        AcquireTarget();
        FaceDirection();

        _live = true;

        // 초기화가 끝난 뒤에 켠다.
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!_live) return;

        // 플레이어 탄이라 시간 느리게에 안 느려진다
        _life -= GameTime.PlayerDelta;
        if (_life <= 0f)
        {
            Release();
            return;
        }

        // 쫓던 적이 죽었거나 꺼졌을 때만 새 목표를 찾는다.
        // 못 찾으면 retargetInterval 뒤에 다시 시도한다. 매 프레임 훑지 않는다.
        if (!IsTargetAlive())
        {
            _retargetTimer -= GameTime.PlayerDelta;
            if (_retargetTimer <= 0f)
            {
                AcquireTarget();
                _retargetTimer = retargetInterval;
            }
        }

        if (IsTargetAlive())
        {
            Vector2 desired = ((Vector2)_target.position - (Vector2)transform.position).normalized;
            float maxRadians = turnSpeed * Mathf.Deg2Rad * GameTime.PlayerDelta;
            _direction = Vector3.RotateTowards(_direction, desired, maxRadians, 0f);
            _direction.Normalize();
            FaceDirection();
        }

        transform.position += (Vector3)(_direction * (speed * GameTime.PlayerDelta));
    }

    private bool IsTargetAlive() => _target != null && _target.gameObject.activeInHierarchy;

    /// <summary>
    /// 반경 안에서 가장 가까운 적을 고른다.
    /// 적 레이어에는 보스가 쏜 탄도 같이 있다. 체력(Health)이 있는 것만 적으로 친다. 탄에는 체력이 없다.
    /// 쫓는 자리도 콜라이더가 아니라 체력을 가진 몸(보스라면 본체)이다.
    /// </summary>
    private void AcquireTarget()
    {
        _target = null;

        int found = Physics2D.OverlapCircle(transform.position, searchRadius, _filter, SearchBuffer);

        float best = float.MaxValue;
        Vector2 here = transform.position;

        for (int i = 0; i < found; i++)
        {
            Collider2D hit = SearchBuffer[i];
            if (hit == null || !hit.gameObject.activeInHierarchy) continue;

            Health body = hit.GetComponentInParent<Health>();
            if (body == null || body.IsDead) continue;

            float distance = ((Vector2)body.transform.position - here).sqrMagnitude;
            if (distance >= best) continue;

            best = distance;
            _target = body.transform;
        }
    }

    private void FaceDirection()
    {
        float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_live) return;

        // 콜라이더가 자식에 달린 적도 있으므로 부모까지 훑는다.
        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;

        // 레이어는 콜라이더가 아니라 체력을 가진 오브젝트 기준으로 본다.
        Component owner = target as Component;
        int layer = owner != null ? owner.gameObject.layer : other.gameObject.layer;

        if ((_enemyMask.value & (1 << layer)) == 0) return;

        target.TakeDamage(_damage, transform.position);

        Release();
    }

    /// <summary>풀에서 왔으면 반납하고, 씬에 직접 놓인 거면 그냥 파괴한다.</summary>
    private void Release()
    {
        // 같은 프레임에 두 번 불릴 수 있다.
        // 막지 않으면 두 번째 호출이 풀 안에 있는 탄을 파괴해 버린다.
        if (!_live) return;

        _live = false;
        _target = null;

        if (_onRelease != null)
        {
            Action<HomingBullet> release = _onRelease;
            _onRelease = null;
            release(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}