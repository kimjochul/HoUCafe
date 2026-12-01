using UnityEngine;

/// <summary>
/// 채팅 룰렛(!버프, !너프)이 걸어 주는 효과를 플레이어에게 실제로 일으킨다. 플레이어 오브젝트에 붙인다.
///
/// 좋은 효과
///   GainExp         : 지금 경험치 바의 최대치만큼 경험치. 600/1100이면 1100을 더한다
///   Heal            : 체력을 가득 채운다
/// 나쁜 효과
///   Freeze          : freezeSeconds 동안 이동·사격 금지
///   HalveHealth     : 체력 절반(올림. 9칸(하트 4개 반)이면 5칸(하트 2개 반), 1칸이면 그대로 1칸)
///   CameraZoomIn    : cameraZoomSeconds 동안 카메라를 cameraZoomSize로 당긴다
///   SpeedBoost      : speedBoostSeconds 동안 이동 속도 speedBoostMultiplier배
///
/// 시간이 걸리는 벌칙은 다시 걸리면 남은 시간을 처음부터 다시 잰다(겹쳐 늘어나지 않는다).
/// 벌칙 시간은 실제 시간으로 잰다. 강화창 등으로 게임이 멈춰 있는 동안은 흐르지 않는다.
///
/// VamPlayer, PlayerShooter, Orb가 여기 값(IsFrozen, SpeedMultiplier, ForcedLensSize)을 읽는다.
/// </summary>
[RequireComponent(typeof(PlayerLife), typeof(PlayerExp))]
public class PlayerBuffs : MonoBehaviour
{
    [Tooltip("채팅 룰렛. 비워 두면 씬에서 찾는다. 없으면 룰렛 효과는 안 받고 Apply로만 시험할 수 있다.")]
    [SerializeField] private ChzzkChatCommandRouter router;

    [Header("나쁜 효과")]
    [Tooltip("이동·사격 금지 시간(초).")]
    [SerializeField] private float freezeSeconds = 3f;

    [Tooltip("카메라 확대가 걸려 있는 시간(초).")]
    [SerializeField] private float cameraZoomSeconds = 10f;

    [Tooltip("카메라 확대 중의 렌즈 크기(Orthographic Size). 작을수록 많이 당긴다.")]
    [Min(1f)]
    [SerializeField] private float cameraZoomSize = 3.5f;

    [Tooltip("이동 속도 증가가 걸려 있는 시간(초).")]
    [SerializeField] private float speedBoostSeconds = 10f;

    [Tooltip("이동 속도 배율.")]
    [Min(1f)]
    [SerializeField] private float speedBoostMultiplier = 3f;

    private PlayerLife _life;
    private PlayerExp _exp;

    private float _freezeLeft;
    private float _cameraZoomLeft;
    private float _speedBoostLeft;

    /// <summary>이동도 사격도 못 한다.</summary>
    public bool IsFrozen => _freezeLeft > 0f;

    /// <summary>이동 속도에 곱한다. 평소 1.</summary>
    public float SpeedMultiplier => _speedBoostLeft > 0f ? speedBoostMultiplier : 1f;

    /// <summary>카메라 렌즈를 이 크기로 묶는다. 0이면 묶지 않는다.</summary>
    public float ForcedLensSize => _cameraZoomLeft > 0f ? cameraZoomSize : 0f;

    // ───────────────────────── 수명 ─────────────────────────

    private void Awake()
    {
        _life = GetComponent<PlayerLife>();
        _exp = GetComponent<PlayerExp>();

        if (router == null) router = FindAnyObjectByType<ChzzkChatCommandRouter>();
    }

    private void OnEnable()
    {
        if (router != null) router.EffectRolled += Apply;
    }

    private void OnDisable()
    {
        if (router != null) router.EffectRolled -= Apply;
    }

    private void Update()
    {
        // 강화창이나 게임 오버로 멈춰 있으면 벌칙 시간도 흐르지 않는다
        if (Time.timeScale <= 0f) return;

        float dt = Time.unscaledDeltaTime;

        _freezeLeft = Mathf.Max(0f, _freezeLeft - dt);
        _cameraZoomLeft = Mathf.Max(0f, _cameraZoomLeft - dt);
        _speedBoostLeft = Mathf.Max(0f, _speedBoostLeft - dt);
    }

    // ───────────────────────── 효과 받기 ─────────────────────────

    /// <summary>룰렛에 걸린 효과 하나. 테스트용으로 버튼에서 불러도 된다.</summary>
    public void Apply(RouletteEffect effect)
    {
        switch (effect)
        {
            case RouletteEffect.GainExp:         _exp.AddExp(_exp.NextLevelExp); break;
            case RouletteEffect.Heal:            _life.Heal(_life.MaxHits); break;

            case RouletteEffect.Freeze:          _freezeLeft = freezeSeconds; break;
            case RouletteEffect.HalveHealth:     _life.Halve(); break;
            case RouletteEffect.CameraZoomIn:    _cameraZoomLeft = cameraZoomSeconds; break;
            case RouletteEffect.SpeedBoost:      _speedBoostLeft = speedBoostSeconds; break;

            // None은 할 일이 없다.
        }
    }
}