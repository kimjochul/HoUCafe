using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보스 타타라 코가사. 본인은 탄막 없이 몸으로만 덤비고, 탄막은 페이즈마다 불러낸 Face가 쏜다.
///
/// 소환 (Face Prefabs 순서: 써니, 루나, 스타)
///   페이즈 0: 써니 / 페이즈 1: 루나 / 페이즈 2: 스타 / 페이즈 3: 셋 다.
///   n번째 페이즈엔 n번째 Face만 나오고, Face 수를 넘는 페이즈에선 전부 나온다.
///   페이즈가 바뀌어 쉬기 시작하면 이번 페이즈에 없는 Face를 치운다.
///   쉬는 시간(무적)이 끝나면 있어야 하는데 없는 Face를 코가사 곁에서 불러낸다. 싸움이 시작될 때도 부른다.
///   Face는 쓰러져도 사라지지 않고 잠시 뒤 일어나 다시 쏜다(KogasaFace).
///   코가사가 죽거나 치워지면 같이 사라진다.
///
///   배회(wanderTime) → 사라짐(fadeOutTime) → 숨음(hiddenTime)
///   → 플레이어에게서 떨어진 곳에서 나타남(fadeInTime). 거리는 할 행동에 따라 다르다
///     (부풀기는 inflateAppearDistance, 나머지는 appearDistance)
///   → 행동 셋 중 하나를 무작위로 → 멈춤(recoverTime) → 반복
///
/// 행동
///   1. 연속 돌진: dashDuration 동안 돌진을 되풀이한다. 플레이어가 움직이는 방향을 보고
///      닿을 자리를 예측해 그쪽으로 꽂는다. 빗나가면 지나쳐 미끄러졌다가 돌아서 다시 꽂는다.
///   2. 부풀기: 몸이 커졌다가 돌아온다. 콜라이더가 스케일을 따라가므로 닿는 범위도 커진다.
///   3. 장판: 잠깐 멈춘 뒤 플레이어 발밑에 감속 장판(SlowPuddle)을 깐다. 대미지는 없다.
///
/// 페이즈
///   체력이 VamBoss의 Phase Thresholds를 하나 지날 때마다 VamBoss가 쉬는 시간(무적)을 건다.
///   코가사는 VamBoss.InBreak를 보고, 쉬는 동안 하던 걸 끊고 배회만 한다. 끝나면 다음 페이즈를 시작한다.
///   쉬는 동안에는 Face들도 탄막을 쏘지 않는다. Face들은 FacesMayFire를 보고 판단한다.
///   문턱 3개로 네 페이즈. 페이즈마다 나오는 Face가 다르다(위 소환).
///
/// 다른 보스처럼 VamBoss(Enemy를 상속한 보스용)를 옆에 붙여 쓴다.
/// 체력(Max Health)은 VamBoss가 넣고, 죽으면 VamBoss가 치운다. VamBoss 설정은 이렇게 둔다.
///   Move Speed 0         : 이동은 여기 Move가 한다. Enemy가 같이 끌고 가면 안 된다
///   Exp Gem Prefab 비움  : 최종 보스라 경험치가 필요 없다
///   Despawn On Death 켬  : 다른 보스와 같다
///
/// 플레이어에게 닿으면 피가 까이는 건 DamageOnTouch가 한다. 프리팹에 같이 붙여 둘 것.
/// 숨어 있는 동안과 나타나는 중에는 콜라이더를 꺼 둔다. 그러면 DamageOnTouch도,
/// 플레이어의 공격도 같이 안 닿는다. 반투명한 상태에서 부딪혀 피가 까이면 억울하니까.
/// </summary>
// OnEnable에서 체력을 읽어 첫 페이즈를 정한다. 체력은 VamBoss(Enemy).Awake가 넣으니
// 같은 오브젝트에서 그쪽이 먼저 깨어나도록 순서를 뒤로 미룬다.
//
// 페이즈 문턱과 체력바를 VamBoss가 들고 있으니 VamBoss를 요구한다.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(VamBoss))]
public class VamKogasa : MonoBehaviour
{
    /// <summary>지금 몸이 어떻게 움직이는지. 체력 페이즈와는 다른 것이다.</summary>
    private enum Motion
    {
        Wander,
        Still,
        Dash,
        Glide,
        Follow,
        Hidden,
    }

    /// <summary>나타난 뒤에 하는 공격. System.Action과 이름이 겹치지 않게 Attack이라 부른다.</summary>
    private enum Attack
    {
        Dash,
        Inflate,
        Zone,
    }

    [Header("이동 범위")]
    [Tooltip("보스가 다닐 수 있는 범위의 한쪽 끝. 배회, 순간이동, 돌진 모두 이 안에서만.")]
    [SerializeField] private Vector2 areaMin = new Vector2(-17f, -17f);

    [Tooltip("보스가 다닐 수 있는 범위의 반대쪽 끝.")]
    [SerializeField] private Vector2 areaMax = new Vector2(17f, 17f);

    [Header("배회")]
    [Tooltip("돌아다니는 속도(초당 거리).")]
    [SerializeField] private float wanderSpeed = 3f;

    [Tooltip("플레이어를 중심으로 이 반경 안에서 목적지를 고른다.")]
    [SerializeField] private float wanderRadius = 8f;

    [Tooltip("사라지기 전까지 배회하는 시간. 이 범위 안에서 무작위로 정한다.")]
    [SerializeField] private float wanderTimeMin = 3f;
    [SerializeField] private float wanderTimeMax = 6f;

    [Header("사라졌다 나타나기")]
    [SerializeField] private float fadeOutTime = 0.4f;
    [SerializeField] private float hiddenTime = 1f;

    [Tooltip("나타나는 데 걸리는 시간. 이게 플레이어에게 주는 예고가 된다.")]
    [SerializeField] private float fadeInTime = 0.5f;

    [Tooltip("돌진과 장판일 때 플레이어에게서 이만큼 떨어진 곳에 나타난다. 부풀기는 아래에서 따로 정한다.")]
    [SerializeField] private float appearDistance = 6f;

    [Header("행동 1: 연속 돌진")]
    [Tooltip("첫 돌진 직전에 멈춰 서 있는 시간. 나타나자마자 꽂히면 피할 수가 없다.")]
    [SerializeField] private float dashWindup = 0.4f;

    [Tooltip("돌진을 되풀이하는 시간. 이게 지나면 하던 돌진까지만 마치고 끝낸다.")]
    [SerializeField] private float dashDuration = 10f;

    [SerializeField] private float dashSpeed = 18f;

    [Tooltip("예측한 자리를 지나 더 나아가는 거리. 0이면 예측한 자리에서 딱 선다.")]
    [SerializeField] private float dashOvershoot = 4f;

    [Tooltip("돌진이 끝나고 미끄러지며 멈추는 시간. 이게 다음 돌진의 예고가 된다.")]
    [SerializeField] private float turnTime = 0.4f;

    [Tooltip("예측을 얼마나 믿을지. 1이면 플레이어가 지금 방향 그대로 갈 거라 보고 그 자리를 노린다. " +
             "0이면 예측 없이 지금 자리를 노린다.")]
    [Range(0f, 1f)]
    [SerializeField] private float leadStrength = 1f;

    [Tooltip("최대 몇 초 뒤까지 내다볼지. 멀리서 돌진할 때 맵 반대편을 노리지 않게 막는다.")]
    [SerializeField] private float maxLeadTime = 1f;

    [Header("행동 2: 부풀기")]
    [Tooltip("부풀 때는 이 거리에 나타난다. 부푼 몸이 닿을 만큼 가까워야 위협이 된다. " +
             "너무 가까우면 나타나자마자 겹쳐서 피할 틈이 없다.")]
    [SerializeField] private float inflateAppearDistance = 3f;

    [Tooltip("플레이어가 가던 방향에서 좌우로 이 각도(도)까지 흩어져 나타난다. " +
             "0이면 정확히 정면. 가만히 서 있었으면 아무 방향에서나 나타난다.")]
    [SerializeField] private float inflateAppearSpread = 20f;

    [Tooltip("프리팹 기본 스케일에 곱하는 배율.")]
    [SerializeField] private float inflateMultiplier = 4f;

    [SerializeField] private float growTime = 1f;
    [SerializeField] private float holdTime = 2f;
    [SerializeField] private float shrinkTime = 1f;

    [Tooltip("켜면 부푼 동안 플레이어를 쫓는다. 끄면 제자리에서 부푼다.")]
    [SerializeField] private bool followWhileInflated = true;

    [Tooltip("부푼 동안 쫓아오는 속도. 플레이어(5)보다 느려야 걸어서 떼어낼 수 있다.")]
    [SerializeField] private float followSpeed = 2f;

    [Header("행동 3: 장판")]
    [Tooltip("깔 장판. 남아 있는 시간과 감속 배율은 장판 프리팹에서 정한다.")]
    [SerializeField] private SlowPuddle puddlePrefab;

    [Tooltip("장판을 깔기 전에 멈춰 서 있는 시간. 끝나는 순간의 플레이어 위치에 깔린다.")]
    [SerializeField] private float zoneWindup = 0.5f;

    [Header("공통")]
    [Tooltip("행동이 끝나고 다시 배회하기 전 멈춰 있는 시간.")]
    [SerializeField] private float recoverTime = 0.8f;

    [Header("소환")]
    [Tooltip("페이즈마다 불러낼 Face들. 순서가 곧 페이즈다: 써니(0), 루나(1), 스타(2). 그다음 페이즈는 셋 다. " +
             "코가사가 죽거나 사라지면 같이 사라진다.")]
    [SerializeField] private KogasaFace[] facePrefabs;

    [Tooltip("Face들이 나오는 자리. 코가사에서 이만큼 떨어진 둘레에 고르게 나온다.")]
    [SerializeField] private float summonRadius = 1.5f;

    [Header("테스트")]
    [Tooltip("켜면 숫자 키로 행동을 바로 시켜 볼 수 있다. 0 돌진, 1 부풀기, 2 장판.")]
    [SerializeField] private bool debugKeys = true;

    /// <summary>
    /// Face들이 지금 탄막을 쏴도 되는지.
    ///
    /// 코가사가 싸우는 중일 때만 true다. 페이즈 사이에 쉬는 동안, 죽은 뒤,
    /// 그리고 스크립트가 꺼진 동안(대사가 나오는 동안 GameManager가 꺼 둔다)은 false다.
    /// 기본값이 false라서 코가사가 풀려나기 전에는 Face들도 쏘지 않는다.
    /// </summary>
    public static bool FacesMayFire { get; private set; }

    // 씬을 다시 시작하면 지난 판의 값이 남으므로 초기화한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FacesMayFire = false;
    }

    private Health _health;

    // 페이즈 문턱과 지금 페이즈는 VamBoss가 들고 있다. 체력바 칸막이와 같은 값을 쓴다.
    private VamBoss _boss;

    // 지난 프레임에 VamBoss가 쉬는 중이었는지. 쉬기 시작하는 순간과 끝나는 순간을 잡는다.
    private bool _wasInBreak;

    private Vector3 _baseScale;
    private SpriteRenderer _mainRenderer;
    private SpriteFader _fader;
    private ColliderSwitch _colliders;

    private Motion _motion = Motion.Wander;
    private bool _stopped;

    private Vector2 _wanderPoint;

    // 불러낸 Face들. facePrefabs와 같은 순서로, 안 나와 있으면 null. 코가사가 사라질 때 같이 치운다
    private KogasaFace[] _faces;

    private Vector2 _dashDirection;
    private float _dashRemaining;
    private float _glideSpeed;

    // 플레이어가 움직이는 속도. 위치 변화로 잰다.
    private Vector2 _playerVelocity;
    private Vector2 _lastPlayerPosition;
    private bool _hasLastPlayerPosition;

    // ───────────────────────── 수명 ─────────────────────────

    private void Awake()
    {
        // 체력은 Enemy가 넣는다. 여기서는 읽기만 한다.
        _health = GetComponent<Health>();
        _boss = GetComponent<VamBoss>();

        _baseScale = transform.localScale;

        // 바라보는 방향은 몸통 하나만 뒤집는다
        _mainRenderer = GetComponentInChildren<SpriteRenderer>();

        // 사라질 때는 그림자, 우산 같은 자식 스프라이트까지 같이 사라져야 한다.
        // 둘 다 처음 상태를 기억해 두고 거기로 되돌린다. 원래 반투명한 그림자, 원래 꺼 둔 콜라이더가 있을 수 있다.
        _fader = new SpriteFader(gameObject);
        _colliders = new ColliderSwitch(gameObject);
    }

    // GameManager가 대사 끝날 때까지 이 스크립트를 꺼 두므로 풀려나는 순간부터 돈다.
    private void OnEnable()
    {
        if (_health.IsDead) return;

        _stopped = false;
        _wasInBreak = false;
        RestoreBody();

        // 처음 켜질 때는 쉬지 않고 바로 싸운다
        FacesMayFire = true;

        // 꺼져 있던 동안의 이동이 한 프레임 속도로 잡히면 예측이 맵 밖으로 튄다
        _hasLastPlayerPosition = false;
        _playerVelocity = Vector2.zero;

        _motion = Motion.Wander;
        PickWanderPoint();

        StartCoroutine(MainLoop());
    }

    // GameManager는 소환 직후(Awake, OnEnable 다음) 이 스크립트를 꺼 두고 대사가 끝나야 켠다.
    // Start는 처음 켜질 때 한 번만 불리므로, 여기가 곧 "싸움이 시작되는 순간"이다.
    private void Start() => SyncFaces();

    // 씬을 닫을 때도 불린다. 풀이 먼저 사라졌을 수 있으니 이펙트 없이 치운다
    private void OnDestroy() => DismissFaces(false);

    // 스크립트만 꺼서는 코루틴이 멈추지 않는다. 오브젝트가 꺼질 때만 저절로 멈춘다.
    // 숨은 채로, 부푼 채로 꺼지면 그 모습 그대로 남으니 여기서 되돌린다.
    private void OnDisable()
    {
        StopAllCoroutines();

        _wasInBreak = false;
        FacesMayFire = false;

        RestoreBody();
    }

    // 이동은 코루틴이 아니라 여기서 한다. 코루틴은 "언제 무엇을 할지"만 정하고,
    // 실제로 얼마나 움직일지는 _motion을 보고 매 프레임 여기서 계산한다.
    private void Update()
    {
        if (_health.IsDead)
        {
            if (_stopped) return;

            _stopped = true;
            StopAllCoroutines();
            _motion = Motion.Still;
            RestoreBody();

            // 보스를 잡았는데 Face들이 계속 쏘면 안 된다. 같이 사라진다
            FacesMayFire = false;
            DismissFaces();
            return;
        }

        // 쉬는 시간은 VamBoss가 정한다. 들어가는 순간과 끝나는 순간만 잡아서 처리한다.
        if (_boss.InBreak != _wasInBreak)
        {
            _wasInBreak = _boss.InBreak;

            if (_wasInBreak) StartBreak();
            else EndBreak();
        }

        ReadDebugKeys();
        TrackPlayer();
        FacePlayer();
        Move();
    }

    // ───────────────────────── 소환 ─────────────────────────

    /// <summary>이번 페이즈에 i번째 Face가 나와야 하는지. n번째 페이즈엔 n번째만, Face 수를 넘으면 전부.</summary>
    private bool FaceWanted(int i)
    {
        int phase = _boss.Phase;
        return phase >= facePrefabs.Length || phase == i;
    }

    /// <summary>
    /// 이번 페이즈에 맞춰 Face를 치우고, summon이면 모자란 Face를 불러낸다.
    /// 이미 나와 있고 이번에도 필요한 Face는 그대로 둔다(쓰러져 있으면 쓰러진 채로).
    /// 새로 부르는 Face는 코가사 둘레 summonRadius에 나온다. 경기장 밖으로 나가는 자리는 안으로 당긴다.
    /// </summary>
    private void SyncFaces(bool summon = true)
    {
        if (facePrefabs == null || _health.IsDead) return;

        _faces ??= new KogasaFace[facePrefabs.Length];

        Vector2 center = transform.position;
        float turn = 360f / Mathf.Max(1, facePrefabs.Length);

        for (int i = 0; i < facePrefabs.Length; i++)
        {
            bool wanted = FaceWanted(i);

            if (!wanted && _faces[i] != null)
            {
                // 퇴장 이펙트를 틀고 사라진다. 제 탄도 같이 치운다(KogasaFace.OnDisable)
                _faces[i].Vanish();
                _faces[i] = null;
            }
            else if (summon && wanted && _faces[i] == null && facePrefabs[i] != null)
            {
                // 여럿이 한꺼번에 나와도 겹치지 않게 위쪽부터 고르게 벌린다
                Vector2 at = ClampToArea(center + BossAim.FromAngle(90f + turn * i) * summonRadius);
                _faces[i] = Instantiate(facePrefabs[i], at, Quaternion.identity);
            }
        }
    }

    /// <summary>
    /// 불러낸 Face를 전부 치운다. withEffect면 저마다 퇴장 이펙트를 틀고 사라진다.
    /// 쏘던 탄은 각 Face가 꺼지면서 치운다.
    /// </summary>
    private void DismissFaces(bool withEffect = true)
    {
        if (_faces == null) return;

        for (int i = 0; i < _faces.Length; i++)
        {
            if (_faces[i] == null) continue;

            if (withEffect) _faces[i].Vanish();
            else Destroy(_faces[i].gameObject);

            _faces[i] = null;
        }
    }

    // ───────────────────────── 테스트 ─────────────────────────

    /// <summary>숫자 키로 행동을 골라 바로 시켜 본다. 하던 걸 끊고 사라졌다 나타나는 데서부터 다시 한다.</summary>
    private void ReadDebugKeys()
    {
        // 쉬는 중에 끼어들면 무적과 Face 사격 금지가 풀리지 않은 채 남는다
        if (!debugKeys || _boss.InBreak) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit0Key.wasPressedThisFrame) ForceAction(Attack.Dash);
        if (kb.digit1Key.wasPressedThisFrame) ForceAction(Attack.Inflate);
        if (kb.digit2Key.wasPressedThisFrame) ForceAction(Attack.Zone);
    }

    private void ForceAction(Attack action)
    {
        // 부푼 채로, 숨은 채로 끊기면 그 모습이 남으니 먼저 되돌린다
        StopAllCoroutines();
        RestoreBody();

        // 코루틴이 다시 움직임을 잡기 전 이 프레임의 Move에서 하던 돌진이 이어지지 않게
        _motion = Motion.Still;

        StartCoroutine(MainLoop(action));
    }

    /// <summary>
    /// 플레이어가 지금 어느 쪽으로 얼마나 빨리 가는지 잰다.
    ///
    /// 키 입력을 직접 읽지 않고 위치 변화로 잰다. 입력만 보면 장판에 밟혀 느려졌는지,
    /// 벽에 막혀 제자리걸음인지를 모른다. 실제로 움직인 양이 곧 예측에 필요한 값이다.
    ///
    /// 프레임마다 그대로 쓰면 키를 떼는 순간 같은 데서 값이 툭툭 튄다.
    /// 그래서 짧게 평균을 낸다.
    /// </summary>
    private void TrackPlayer()
    {
        float smoothing = 0.1f;     // 초. 이만큼 지난 움직임까지 섞어 본다. 길면 방향 전환을 늦게 알아챈다

        Vector2 position = PlayerPosition;
        float dt = Time.deltaTime;

        if (_hasLastPlayerPosition && dt > 0f)
        {
            Vector2 measured = (position - _lastPlayerPosition) / dt;
            _playerVelocity = Vector2.Lerp(_playerVelocity, measured, 1f - Mathf.Exp(-dt / smoothing));
        }

        _lastPlayerPosition = position;
        _hasLastPlayerPosition = true;
    }

    /// <summary>
    /// 크기, 투명도, 콜라이더를 원래대로. 죽었거나 쉬는 중이면 콜라이더는 끈 채로 둔다.
    /// 시체에 닿아 피가 까이면 안 되고, 쉬는 동안은 무적이어야 하니까.
    /// </summary>
    private void RestoreBody()
    {
        transform.localScale = _baseScale;
        _fader.Set(1f);
        _colliders.Set(!_health.IsDead && !_boss.InBreak);
    }

    // ───────────────────────── 페이즈 ─────────────────────────

    /// <summary>
    /// VamBoss가 쉬는 시간을 걸었다. 하던 행동을 끊고 배회만 한다.
    /// 부푼 채로, 숨은 채로 끊길 수 있으니 몸부터 되돌린다. 무적은 VamBoss가 이미 걸었다.
    /// </summary>
    private void StartBreak()
    {
        StopAllCoroutines();

        FacesMayFire = false;
        RestoreBody();

        // 이번 페이즈에 없는 Face만 먼저 치운다. 새 Face는 쉬는 시간(무적)이 끝나야 부른다
        SyncFaces(summon: false);

        // 쉬는 동안은 배회만 한다. 멈춰 서 있으면 쉬는 게 아니라 고장 난 것처럼 보인다.
        _motion = Motion.Wander;
        PickWanderPoint();
    }

    /// <summary>쉬는 시간이 끝났다. 다음 페이즈. 코가사 본인은 페이즈마다 하는 일이 같고, 달라지는 건 Face다.</summary>
    private void EndBreak()
    {
        SyncFaces();
        FacesMayFire = true;
        StartCoroutine(MainLoop());
    }

    // ───────────────────────── 흐름 ─────────────────────────

    /// <summary>
    /// 배회 → 사라졌다 나타남 → 행동 → 멈춤을 끝없이 돈다.
    /// forced를 주면 첫 바퀴만 배회를 건너뛰고 그 행동을 한다. 그다음부터는 평소대로.
    /// </summary>
    private IEnumerator MainLoop(Attack? forced = null)
    {
        while (true)
        {
            if (forced == null)
            {
                _motion = Motion.Wander;
                PickWanderPoint();
                yield return new WaitForSeconds(Random.Range(wanderTimeMin, wanderTimeMax));
            }

            // 무엇을 할지 먼저 정한다. 행동마다 나타날 거리가 달라서다.
            Attack action = forced ?? (Attack)Random.Range(0, 3);
            forced = null;

            // 부풀기는 플레이어가 가던 쪽 앞을 막고 나타난다. 나머지는 아무 쪽에서나.
            bool inflate = action == Attack.Inflate;
            float distance = inflate ? inflateAppearDistance : appearDistance;

            yield return Vanish(distance, inflate);
            yield return Appear();

            switch (action)
            {
                case Attack.Dash:
                    yield return DoDash();
                    break;

                case Attack.Inflate:
                    yield return DoInflate();
                    break;

                case Attack.Zone:
                    yield return DoZone();
                    break;
            }

            _motion = Motion.Still;
            yield return new WaitForSeconds(recoverTime);
        }
    }

    // ───────────────────────── 이동 ─────────────────────────

    private void Move()
    {
        Vector2 here = transform.position;
        Vector2 next;

        switch (_motion)
        {
            case Motion.Wander:
                // 목적지가 경기장 밖이면 안쪽으로 당긴다(벽에 붙어 멈추지 않게)
                _wanderPoint = ClampToArea(_wanderPoint);
                next = Vector2.MoveTowards(here, _wanderPoint, wanderSpeed * Time.deltaTime);

                // 목적지는 늘 범위 안에서 고르므로 막혀서 못 가는 일은 없다
                if ((next - _wanderPoint).sqrMagnitude < 0.0001f) PickWanderPoint();
                break;

            // 조준해 둔 방향으로만 간다. 플레이어를 다시 보지 않으니 넘어가도 그대로 간다.
            case Motion.Dash:
            {
                // 벽에 막혀 덜 갔어도 남은 거리는 깎는다. 그래야 벽에 대고 돌진해도 끝이 난다.
                float step = Mathf.Min(dashSpeed * Time.deltaTime, _dashRemaining);
                _dashRemaining -= step;

                next = here + _dashDirection * step;
                break;
            }

            // 돌진이 끝난 뒤 같은 방향으로 미끄러지며 선다. 딱 멈추면 기계처럼 보인다.
            case Motion.Glide:
            {
                _glideSpeed = Mathf.MoveTowards(_glideSpeed, 0f,
                                                dashSpeed / Mathf.Max(0.01f, turnTime) * Time.deltaTime);

                next = here + _dashDirection * (_glideSpeed * Time.deltaTime);
                break;
            }

            case Motion.Follow:
                next = Vector2.MoveTowards(here, PlayerPosition, followSpeed * Time.deltaTime);
                break;

            default:
                return;
        }

        SetPosition(ClampToArea(next));
    }

    private void PickWanderPoint()
    {
        // 플레이어는 계속 움직이므로 고르는 순간의 위치를 중심으로 삼는다
        _wanderPoint = ClampToArea(PlayerPosition + Random.insideUnitCircle * wanderRadius);
    }

    private void FacePlayer()
    {
        if (_mainRenderer == null) return;

        float dx = PlayerPosition.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.01f) _mainRenderer.flipX = dx < 0f;
    }

    // ───────────────────────── 사라졌다 나타나기 ─────────────────────────

    /// <summary>
    /// 사라졌다가, 다 숨으면 플레이어에게서 distance 떨어진 자리로 옮겨 둔다.
    /// ahead를 켜면 플레이어가 가던 방향 앞에 나타난다.
    /// </summary>
    private IEnumerator Vanish(float distance, bool ahead = false)
    {
        _motion = Motion.Still;
        _colliders.Set(false);

        yield return Fade(1f, 0f, fadeOutTime);

        _motion = Motion.Hidden;
        yield return new WaitForSeconds(hiddenTime);

        // 숨어 있는 동안 플레이어가 움직였으니 위치는 다 숨은 뒤에 정한다
        TeleportNearPlayer(distance, ahead);
    }

    private IEnumerator Appear()
    {
        _motion = Motion.Still;

        yield return Fade(0f, 1f, fadeInTime);

        _colliders.Set(true);
    }

    /// <summary>
    /// 플레이어에게서 distance 떨어진 자리로 옮긴다.
    ///
    /// ahead를 켜면 플레이어가 가던 방향 정면에서 inflateAppearSpread만큼 흩어진 자리를 고른다.
    /// d를 누르고 오른쪽으로 달리던 중이면 오른쪽 앞에 나타나 길을 막는다.
    /// 가는 방향은 키 입력이 아니라 실제로 움직인 속도(_playerVelocity)로 본다. 돌진 예측과 같은 값이다.
    /// 거의 서 있었으면 가는 방향이 없으니 아무 쪽에서나 나타난다.
    ///
    /// 플레이어가 구석에 있으면 상당수 방향이 범위 밖이다. 그래서 몇 번 다시 뽑는다.
    /// 앞쪽이 벽이라 반을 뽑아도 못 찾으면 아무 방향으로 넓힌다.
    /// 끝내 못 찾으면 범위 안으로 당겨 넣는다. 그땐 조금 가깝게 나타난다.
    /// </summary>
    private void TeleportNearPlayer(float distance, bool ahead = false)
    {
        int tries = 8;
        float minMoveSpeed = 0.5f;  // 초당 이보다 느리면 서 있는 걸로 본다

        Vector2 player = PlayerPosition;
        Vector2 point = player;

        bool useAhead = ahead && _playerVelocity.sqrMagnitude > minMoveSpeed * minMoveSpeed;
        float heading = Mathf.Atan2(_playerVelocity.y, _playerVelocity.x) * Mathf.Rad2Deg;

        for (int i = 0; i < tries; i++)
        {
            float angle = useAhead && i < tries / 2
                ? heading + Random.Range(-inflateAppearSpread, inflateAppearSpread)
                : Random.Range(0f, 360f);

            point = player + BossAim.FromAngle(angle) * distance;
            if (InArea(point)) break;
        }

        SetPosition(ClampToArea(point));
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration > 0f)
        {
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                _fader.Set(Mathf.Lerp(from, to, elapsed / duration));
                yield return null;
            }
        }

        _fader.Set(to);
    }


    // ───────────────────────── 행동 1: 돌진 ─────────────────────────

    /// <summary>
    /// dashDuration 동안 돌진 → 미끄러짐 → 다시 조준을 되풀이한다.
    ///
    /// 조준은 돌진을 시작하는 순간 한 번만 한다. 돌진 중에는 방향을 안 바꾼다.
    /// 그래서 예측이 빗나가면 지나쳐 가고, 미끄러지며 서는 동안이 플레이어가 숨 돌릴 틈이다.
    /// 예측은 지금 가던 방향 그대로 간다고 가정하니, 꽂히기 직전에 방향을 꺾으면 피해진다.
    /// </summary>
    private IEnumerator DoDash()
    {
        _motion = Motion.Still;
        yield return new WaitForSeconds(dashWindup);

        float endTime = Time.time + dashDuration;

        while (Time.time < endTime)
        {
            Vector2 here = transform.position;
            Vector2 aim = PredictPlayer(here);

            _dashDirection = BossAim.Toward(here, aim);
            _dashRemaining = Vector2.Distance(here, aim) + dashOvershoot;
            _motion = Motion.Dash;

            // 남은 거리는 Move가 매 프레임 깎는다. 벽에 막혀도 깎이니 반드시 끝난다.
            while (_dashRemaining > 0f) yield return null;

            _glideSpeed = dashSpeed;
            _motion = Motion.Glide;
            yield return new WaitForSeconds(turnTime);
        }
    }

    /// <summary>
    /// 지금 속도로 곧장 달려갔을 때 플레이어와 만나는 자리.
    ///
    /// 플레이어가 지금 속도 그대로 간다고 보고, 보스가 dashSpeed로 날아가 같은 순간
    /// 같은 자리에 닿는 시간 t를 구한다. |r + v·t| = s·t 를 정리한 이차방정식이다.
    ///   (v·v - s²) t² + 2(r·v) t + r·r = 0
    /// 보스가 플레이어보다 빠르면 근이 하나는 양수라 늘 답이 있다.
    /// </summary>
    private Vector2 PredictPlayer(Vector2 from)
    {
        Vector2 player = PlayerPosition;
        Vector2 velocity = _playerVelocity * leadStrength;

        Vector2 r = player - from;
        float a = Vector2.Dot(velocity, velocity) - dashSpeed * dashSpeed;
        float b = 2f * Vector2.Dot(r, velocity);
        float c = Vector2.Dot(r, r);

        float t;

        if (a < -0.0001f)
        {
            // a가 음수, c가 양수라 두 근의 곱이 음수다. 양수인 쪽이 이것이다.
            t = (-b - Mathf.Sqrt(b * b - 4f * a * c)) / (2f * a);
        }
        else
        {
            // 플레이어가 보스만큼 빠르면 못 따라잡는다. 그냥 지금 거리로 어림한다.
            t = r.magnitude / Mathf.Max(0.01f, dashSpeed);
        }

        t = Mathf.Clamp(t, 0f, maxLeadTime);

        // 맵 밖을 노리면 벽에 붙어 미끄러지기만 한다
        return ClampToArea(player + velocity * t);
    }

    // ───────────────────────── 행동 2: 부풀기 ─────────────────────────

    private IEnumerator DoInflate()
    {
        _motion = followWhileInflated ? Motion.Follow : Motion.Still;

        // z는 건드리지 않는다. 0이 되면 스프라이트가 납작해진다.
        Vector3 big = new Vector3(_baseScale.x * inflateMultiplier, _baseScale.y * inflateMultiplier, _baseScale.z);

        yield return ScaleTo(_baseScale, big, growTime);
        yield return new WaitForSeconds(holdTime);
        yield return ScaleTo(big, _baseScale, shrinkTime);
    }

    private IEnumerator ScaleTo(Vector3 from, Vector3 to, float duration)
    {
        if (duration > 0f)
        {
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                transform.localScale = Vector3.Lerp(from, to, elapsed / duration);
                yield return null;
            }
        }

        // 마지막 프레임이 딱 떨어지지 않으므로 끝값을 한 번 더 박아 넣는다
        transform.localScale = to;
    }

    // ───────────────────────── 행동 3: 장판 ─────────────────────────

    private IEnumerator DoZone()
    {
        _motion = Motion.Still;
        yield return new WaitForSeconds(zoneWindup);

        if (puddlePrefab == null)
        {
            Debug.LogError("[VamKogasa] 장판 프리팹이 비어 있다.", this);
            yield break;
        }

        // 꺼내기만 하면 끝이다. 수명과 감속은 장판이 알아서 한다.
        // 플레이가 끝나는 중이면 풀이 null을 돌려주는데, 쓸 데가 없으니 확인할 것도 없다.
        VamPoolManager.Instance?.Spawn(puddlePrefab.gameObject, PlayerPosition, Quaternion.identity);
    }

    // ───────────────────────── 공용 ─────────────────────────

    private void SetPosition(Vector2 point)
    {
        // z는 그대로 둔다
        transform.position = new Vector3(point.x, point.y, transform.position.z);
    }

    private Vector2 ClampToArea(Vector2 point)
    {
        if (BossArena.Active) return BossArena.Clamp(point, areaMin, areaMax);

        return new Vector2(
            Mathf.Clamp(point.x, areaMin.x, areaMax.x),
            Mathf.Clamp(point.y, areaMin.y, areaMax.y));
    }

    private bool InArea(Vector2 point)
    {
        if (BossArena.Active)
            return point.x >= BossArena.AreaMin.x && point.x <= BossArena.AreaMax.x
                && point.y >= BossArena.AreaMin.y && point.y <= BossArena.AreaMax.y;

        return point.x >= areaMin.x && point.x <= areaMax.x
            && point.y >= areaMin.y && point.y <= areaMax.y;
    }

    /// <summary>플레이어 자리. 없으면 보스 자리.</summary>
    private Vector2 PlayerPosition => BossAim.PlayerPosition(transform.position);

    // 에디터에서 이동 범위를 눈으로 확인한다.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube((areaMin + areaMax) * 0.5f, areaMax - areaMin);
    }
}