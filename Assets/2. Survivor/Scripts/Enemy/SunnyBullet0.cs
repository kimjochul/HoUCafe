using UnityEngine;

/// <summary>
/// 서니의 일반탄.
///
/// 플레이어는 때리기만 하고 그대로 지나간다.
/// 벽에 닿으면 폭발을 남기고 계속 튕겨 다닌다. 수명이 다하면 저절로 사라진다.
/// Bullet을 상속했으니 이것만 붙인다. Bullet을 따로 붙이지 않는다.
///
/// 프리팹의 hitMask에 Player와 Wall을 둘 다 켜 둬야 한다.
/// destroyOnHit은 여기서 쓰지 않는다. 사라질지는 아래에서 직접 정한다.
/// </summary>
public class SunnyBullet0 : Bullet
{
    [Tooltip("벽에 닿을 때 남길 폭발 프리팹.")]
    [SerializeField] private GameObject explosion;

    [Tooltip("튕긴 뒤 벽에서 떼어놓을 거리. 0이면 벽 안에 남아 바로 또 걸릴 수 있다.")]
    [SerializeField] private float bounceOffset = 0.15f;

    private int _wallLayer;

    // base를 반드시 부른다. 거기서 키네마틱 접촉을 켜 주지 않으면 벽에 닿지도 않는다.
    protected override void Awake()
    {
        base.Awake();

        _wallLayer = LayerMask.NameToLayer("Wall");

        // 벽에 반응을 안 하면 대개 아래 둘 중 하나다. 한 번만 짚어준다.
        if (_wallLayer < 0)
            Debug.LogError("[SunnyBullet0] Wall 레이어가 없다. Project Settings > Tags and Layers에서 만들어라.", this);
        else if ((HitMask.value & (1 << _wallLayer)) == 0)
            Debug.LogError("[SunnyBullet0] 이 프리팹의 hitMask에 Wall이 안 켜져 있다. 벽을 그냥 통과한다.", this);
    }

    protected override bool OnHit(Collider2D other)
    {
        // 플레이어는 때리기만 하고 통과한다
        if (other.gameObject.layer != _wallLayer) return false;

        Vector2 inward = InwardNormal(other);

        if (explosion != null)
            VamPoolManager.Instance?.Spawn(explosion, transform.position, ToRotation(inward));

        // 벽을 거울 삼아 방향을 뒤집는다
        SetDirection(Vector2.Reflect(Direction, inward));

        // 벽 안쪽에 걸친 채로 두면 다음 프레임에 또 OnTriggerEnter2D가 날 수 있다
        transform.position += (Vector3)(inward * bounceOffset);

        // 사라지지 않는다. 수명이 다하면 Bullet이 알아서 풀로 돌려보낸다.
        return false;
    }

    /// <summary>
    /// 맞은 벽에서 경기장 안쪽을 향하는 방향.
    ///
    /// 탄이 날아온 방향으로 추측하지 않는다. 맵이 정사각형이 아니면
    /// 45도로 날아간 탄이 위 벽에 맞아도 방향만 봐서는 옆 벽으로 보인다.
    ///
    /// 대신 맞은 벽 콜라이더의 생김새를 본다.
    /// 가로로 긴 벽이면 위아래 면, 세로로 긴 벽이면 좌우 면이다.
    /// 어느 쪽 면인지는 탄이 벽 중심의 어느 편에 있는지로 정한다.
    /// 벽 모서리에 맞아도 축이 벽 모양으로 정해지니 비스듬해지지 않는다.
    /// </summary>
    private Vector2 InwardNormal(Collider2D wall)
    {
        Bounds bounds = wall.bounds;
        Vector2 toBullet = (Vector2)transform.position - (Vector2)bounds.center;

        return bounds.size.x >= bounds.size.y
            ? new Vector2(0f, Mathf.Sign(toBullet.y))
            : new Vector2(Mathf.Sign(toBullet.x), 0f);
    }

    /// <summary>폭발 프리팹이 +Y를 보고 있다고 보고, 그 위쪽이 방향을 향하게 돌린다.</summary>
    private static Quaternion ToRotation(Vector2 direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        return Quaternion.Euler(0f, 0f, angle);
    }
}