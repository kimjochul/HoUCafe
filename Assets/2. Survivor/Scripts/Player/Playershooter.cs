using UnityEngine;

/// <summary>
/// 마우스를 누르고 있는 동안 그 방향으로 부적을 쏜다.
///
/// 발사 간격은 이 스크립트가 직접 들고 계산한다.
/// 레벨이 오를수록 빨라지고, 최종 레벨에서 0레벨 대비 maxLevelFireRate배가 된다.
/// </summary>
[RequireComponent(typeof(PlayerExp), typeof(PlayerStats))]
public class PlayerShooter : MonoBehaviour
{
    [Tooltip("Bullet 컴포넌트가 붙은 프리팹.")]
    [SerializeField] private Bullet bulletPrefab;

    [Tooltip("줄이 여러 개일 때 줄 사이 간격.")]
    [SerializeField] private float lineSpacing = 0.35f;

    [Header("발사 간격")]
    [Tooltip("0레벨일 때의 발사 간격(초).")]
    [SerializeField] private float baseFireInterval = 0.5f;

    [Tooltip("최종 레벨에서 발사 속도가 0레벨 대비 몇 배가 되는지. 2면 두 배 빨라진다.")]
    [SerializeField] private float maxLevelFireRate = 2f;

    private PlayerStats _stats;
    private PlayerExp _exp;
    private PlayerBuffs _buffs;
    private Camera _camera;

    private float _timer;
    private int _level;
    private int _maxLevel;

    /// <summary>
    /// 레벨이 0에서 최대까지 오르는 동안 발사 "속도"가 1배에서 maxLevelFireRate배까지
    /// 선형으로 오른다. 간격은 그 역수라 최종 레벨에서 정확히 절반이 된다.
    /// 간격을 직접 줄이면 중간 구간의 체감이 어긋난다.
    /// </summary>
    private float FireInterval
    {
        get
        {
            if (_maxLevel <= 0) return baseFireInterval;

            float t = Mathf.Clamp01((float)_level / _maxLevel);
            return baseFireInterval / Mathf.Lerp(1f, Mathf.Max(0.01f, maxLevelFireRate), t);
        }
    }

    private void Awake()
    {
        _camera = Camera.main;
        _exp = GetComponent<PlayerExp>();
        _stats = GetComponent<PlayerStats>();
        _buffs = GetComponent<PlayerBuffs>();

        _maxLevel = _exp.MaxLevel;

        if (bulletPrefab == null)
        {
            Debug.LogError("[PlayerShooter] bulletPrefab이 비어 있다.", this);
            enabled = false;
        }
    }

    private void OnEnable() => _exp.OnLevelUp += HandleLevelUp;
    private void OnDisable() => _exp.OnLevelUp -= HandleLevelUp;

    private void HandleLevelUp(int level) => _level = level;

    private void Update()
    {
        // 세상이 멈춰 있으면(강화창, 플레이어 사망) 쏘지 않는다.
        // deltaTime이 0이라 연사는 안 되지만, 손을 뗐다 누를 때마다 타이머가 0이라 한 발씩 나간다.
        if (Time.timeScale <= 0f) return;

        // 룰렛 벌칙으로 묶여 있으면 못 쏜다
        if (!AimInput.IsFiring || (_buffs != null && _buffs.IsFrozen))
        {
            _timer = 0f;   // 손을 떼면 다음 클릭에 바로 쏜다
            return;
        }

        _timer -= GameTime.PlayerDelta;   // 시간 느리게 중에도 연사 속도는 그대로
        if (_timer > 0f) return;

        Fire();
        SurvivorSfx.Shoot();
        _timer += Mathf.Max(0.01f, FireInterval);
    }

    private void Fire()
    {
        Vector2 origin = transform.position;
        Vector2 direction = AimInput.DirectionFrom(_camera, origin, transform.right);
        Vector2 perpendicular = new Vector2(-direction.y, direction.x);

        int lines = Mathf.Max(1, _stats.BulletLines);
        float half = (lines - 1) * 0.5f;

        for (int i = 0; i < lines; i++)
        {
            Vector2 at = origin + perpendicular * ((i - half) * lineSpacing);

            // 게임에서 가장 많이 나오는 오브젝트다. Instantiate/Destroy로 돌리면
            // 줄 수가 늘수록 매 발사가 그대로 할당과 GC가 된다.
            GameObject spawned = VamPoolManager.Instance?.Spawn(
                bulletPrefab.gameObject, at, Quaternion.identity);

            // 플레이가 끝나는 중이면 풀이 null을 돌려준다
            if (spawned == null) return;

            spawned.GetComponent<Bullet>().Launch(direction, _stats.BulletDamage);
        }
    }
}