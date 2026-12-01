using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 별 스킬(E)의 원. 생기면 0에서 maxScale까지 커진다. 커지는 동안
///   체력이 있는 것(적) : 체력을 enemyDamage만큼 깎는다. 원 하나당 적 하나에 한 번만
///   체력이 없는 적 탄  : 경험치 젬으로 바꾼다
/// 다 커지면 사라진다. PlayerSkill이 만든다.
///
/// 프리팹: 스프라이트 + CircleCollider2D(Is Trigger). 원 크기는 콜라이더 반지름 × 스케일로 잰다.
/// 탄은 물리 충돌이 아니라 매 프레임 직접 훑어서 찾는다. 그래서 레이어 충돌 표(Layer Collision Matrix)를
/// 손댈 필요가 없고, Rigidbody2D도 필요 없다. 훑을 레이어만 Bullet Mask와 Enemy Mask에 고른다.
///
/// 두 마스크는 어느 쪽에 넣어도 같게 처리한다(탄이 Enemy 레이어에 있어도 된다). 마스크는 훑을 범위만 정한다.
///
/// GetComponent 비용: 탄은 바꾸는 순간 사라지니 탄 하나에 한 번뿐이다. 적은 원 안에 있는 동안 매 프레임 걸리므로
/// 한 번 본 콜라이더를 기억해 두고 다음 프레임부터는 GetComponent 없이 건너뛴다.
///
/// 플레이어 탄(부적)은 바꾸지 않는다. 유도탄은 Bullet이 아니라 애초에 걸리지 않는다.
/// 플레이어 스킬이라 시간 느리게가 걸려 있어도 원래 속도로 커진다.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class StarCircle : MonoBehaviour
{
    [Tooltip("다 커졌을 때의 스케일.")]
    [Min(0.01f)]
    [SerializeField] private float maxScale = 10f;

    [Tooltip("0에서 maxScale까지 커지는 시간(초).")]
    [Min(0.01f)]
    [SerializeField] private float growSeconds = 0.6f;

    [Tooltip("다 커진 뒤 남아 있는 시간(초). 이 동안에도 닿는 탄을 바꾼다. 0이면 다 커지자마자 사라진다.")]
    [Min(0f)]
    [SerializeField] private float lingerSeconds = 0f;

    [Tooltip("적 탄이 있는 레이어. 여기 있는 Bullet만 젬으로 바꾼다.")]
    [SerializeField] private LayerMask bulletMask;

    [Tooltip("적이 있는 레이어(Enemy). 체력이 있으면 깎고, 체력 없는 적 탄이면 젬으로 바꾼다.")]
    [SerializeField] private LayerMask enemyMask;

    [Tooltip("닿은 적에게 주는 피해. 원 하나당 적 하나에 한 번.")]
    [Min(0f)]
    [SerializeField] private float enemyDamage = 50f;

    [Tooltip("탄 하나가 바뀔 경험치 젬 프리팹. 젬 하나의 경험치는 젬 프리팹의 Amount가 정한다.")]
    [SerializeField] private ExpGem gemPrefab;

    // 젬이 주워지면 풀로 돌아간다. 람다를 매번 만들지 않도록 한 번만 만든다.
    private static readonly Action<ExpGem> ReleaseGem =
        gem => { if (gem != null) VamPoolManager.Instance?.Despawn(gem.gameObject); };

    // 훑을 때 쓰는 버퍼. 원이 여러 개여도 하나를 돌려 쓴다.
    private static readonly List<Collider2D> Hits = new List<Collider2D>();

    private CircleCollider2D _circle;
    private ContactFilter2D _filter;

    // 이미 본 콜라이더와 이미 때린 적. 매 프레임 GetComponent를 다시 하지 않고, 같은 적을 두 번 때리지 않는다
    private readonly HashSet<Collider2D> _seen = new HashSet<Collider2D>();
    private readonly HashSet<IDamageable> _damaged = new HashSet<IDamageable>();

    private void Awake()
    {
        _circle = GetComponent<CircleCollider2D>();
        _circle.isTrigger = true;

        _filter.useTriggers = true;   // 탄 콜라이더는 트리거다
        _filter.SetLayerMask(bulletMask | enemyMask);

        if (bulletMask.value == 0)
            Debug.LogWarning("[StarCircle] Bullet Mask가 비어 있어 아무 탄도 못 바꾼다.", this);
        if (enemyMask.value == 0)
            Debug.LogWarning("[StarCircle] Enemy Mask가 비어 있어 적을 못 때린다.", this);

        transform.localScale = new Vector3(0f, 0f, 1f);
    }

    private void Start() => StartCoroutine(Grow());

    /// <summary>커지면서 탄을 바꾸고, 다 커지면 남아 있다가 사라진다.</summary>
    private IEnumerator Grow()
    {
        // 커지는 동안
        for (float elapsed = 0f; elapsed < growSeconds; elapsed += GameTime.PlayerDelta)
        {
            float scale = Mathf.Lerp(0f, maxScale, elapsed / growSeconds);
            transform.localScale = new Vector3(scale, scale, 1f);

            HitInside(scale);
            yield return null;
        }

        // 다 커진 채로 남아 있는 동안
        transform.localScale = new Vector3(maxScale, maxScale, 1f);

        for (float elapsed = 0f; elapsed <= lingerSeconds; elapsed += GameTime.PlayerDelta)
        {
            HitInside(maxScale);
            yield return null;
        }

        Destroy(gameObject);
    }

    /// <summary>원 안에 들어온 것 중 체력이 있으면 한 번 때리고, 없는 적 탄은 젬으로 바꾼다.</summary>
    private void HitInside(float scale)
    {
        float radius = _circle.radius * scale;
        if (radius <= 0f) return;

        int found = Physics2D.OverlapCircle(transform.position, radius, _filter, Hits);

        for (int i = 0; i < found; i++)
        {
            Collider2D hit = Hits[i];
            if (hit == null || !hit.gameObject.activeInHierarchy) continue;

            // 이미 본 콜라이더(맞은 적, 체력도 탄도 아닌 것)는 GetComponent 없이 바로 건너뛴다
            if (_seen.Contains(hit)) continue;

            // 탄: 바꾸는 순간 사라지니 탄 하나에 GetComponent 한 번뿐이다
            if (hit.TryGetComponent(out Bullet bullet))
            {
                if (bullet.IsPlayerBullet) { _seen.Add(hit); continue; }   // 플레이어 탄은 두고 다시 보지 않는다
                ConvertBullet(bullet);
                continue;
            }

            // 탄이 아니면 콜라이더 하나당 한 번만 본다
            _seen.Add(hit);

            // 콜라이더가 자식에 달린 적도 있어 부모까지 본다
            IDamageable target = hit.GetComponentInParent<IDamageable>();

            // 콜라이더가 여럿인 적도 한 번만 맞는다. 체력도 없고 탄도 아닌 것(장판 등)은 건드리지 않는다
            if (target != null && _damaged.Add(target)) target.TakeDamage(enemyDamage, transform.position);
        }
    }

    // 적 탄을 풀로 돌려보내고 그 자리에 젬을 놓는다. 세워 둔 루나·스타 탄도 이걸로 관리 목록에서 빠진다.
    private void ConvertBullet(Bullet bullet)
    {
        Vector2 at = bullet.transform.position;
        VamPoolManager.Instance?.Despawn(bullet.gameObject);
        SpawnGem(at);
    }

    private void SpawnGem(Vector2 at)
    {
        if (gemPrefab == null) return;

        GameObject spawned = VamPoolManager.Instance?.Spawn(gemPrefab.gameObject, at, Quaternion.identity);
        if (spawned == null) return;   // 플레이가 끝나는 중

        spawned.GetComponent<ExpGem>().Init(at, ReleaseGem);
    }
}