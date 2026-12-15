using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보스 루나차일드. 탄막 패턴을 전부 들고 있다.
///
/// 서니처럼 체력 페이즈로 패턴이 넘어간다. 체력이 VamBoss의 Phase Thresholds를 하나 지나는 순간
/// 돌던 패턴을 끊고, VamBoss가 거는 쉬는 시간(무적) 동안 쉰 뒤 다음 패턴으로 갈아탄다.
/// 상시 포위 사격은 패턴과 따로 늘 돈다. 쉬는 동안과 죽은 뒤에만 멈춘다.
///
/// 패턴 수치는 전부 각 패턴 함수 안의 지역 변수다. 인스펙터에 꺼내지 않는다.
/// 패턴끼리 값이 달라야 하는데 인스펙터에 올리면 한 벌밖에 못 들고,
/// 어느 숫자가 어느 패턴 것인지도 알 수 없게 된다.
/// </summary>
[RequireComponent(typeof(VamBoss))]
public class VamLuna : MonoBehaviour
{
    [Header("탄")]
    [Tooltip("패턴이 쓰는 탄. BulletLuna가 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Tooltip("상시 포위 사격이 쓰는 탄. 패턴 탄과 섞이지 않게 스프라이트만 다른 것을 넣는다.")]
    [SerializeField] private GameObject surroundBullet;



    [Header("테스트")]
    [Tooltip("켜면 숫자 키 0~5로 패턴을 고정할 수 있다. 9는 고정 해제.")]
    [SerializeField] private bool debugKeys = true;

    /// <summary>만들어 둔 패턴 수. 0번부터 이 수 직전까지.</summary>
    private const int PatternCount = 6;


    private Health _health;

    // 페이즈 문턱과 지금 페이즈는 VamBoss가 들고 있다. 체력바 칸막이와 같은 값을 쓴다.
    private VamBoss _boss;

    private int _activePattern = -1;    // 지금 돌고 있는 패턴 번호. -1이면 아직 시작 전
    private int _forcedPattern = -1;    // 테스트로 고정한 번호. -1이면 체력대로
    private bool _stopped;              // 죽어서 멈췄는지

    private void Awake()
    {
        _health = GetComponent<Health>();
        _boss = GetComponent<VamBoss>();
    }

    // 상시 포위 사격까지 남은 시간. 패턴과 따로 도는 시계다.
    private float _surroundTimer;

    // GameManager가 대사 끝날 때까지 이 스크립트를 꺼 두므로 풀려나는 순간부터 돈다.
    // 첫 패턴은 Update가 체력을 보고 고른다.
    private void OnEnable()
    {
        _surroundTimer = 0f;   // 꺼졌다 켜지면 묵은 시간이 남아 있으면 안 된다
        _activePattern = -1;
        _stopped = false;
    }

    // 스크립트만 꺼서는 코루틴이 멈추지 않는다. 세워 둔 탄도 같이 치운다.
    private void OnDisable() => StopPattern();

    private void Update()
    {
        ReadDebugKeys();

        if (_health.IsDead)
        {
            if (_stopped) return;

            _stopped = true;
            StopPattern();
            return;
        }

        Move();
        UpdatePhase();

        // 쉬는 동안은 포위 사격도 쉰다
        if (!_boss.InBreak) Surround();
    }

    // ───────────────────────── 패턴 고르기 ─────────────────────────

    /// <summary>숫자 키로 패턴을 고정해 본다. 9는 고정을 풀고 체력대로 돌아간다.</summary>
    private void ReadDebugKeys()
    {
        if (!debugKeys) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit0Key.wasPressedThisFrame) _forcedPattern = 0;
        if (kb.digit1Key.wasPressedThisFrame) _forcedPattern = 1;
        if (kb.digit2Key.wasPressedThisFrame) _forcedPattern = 2;
        if (kb.digit3Key.wasPressedThisFrame) _forcedPattern = 3;
        if (kb.digit4Key.wasPressedThisFrame) _forcedPattern = 4;
        if (kb.digit5Key.wasPressedThisFrame) _forcedPattern = 5;

        if (kb.digit9Key.wasPressedThisFrame)
        {
            _forcedPattern = -1;
            _activePattern = -1;
            StopPattern();
        }
    }

    /// <summary>번호에 맞는 패턴 코루틴을 돌려준다. 전부 끝없이 도는 루프다.</summary>
    private IEnumerator Pattern(int index)
    {
        switch (index)
        {
            case 0: return Pattern_0();
            case 1: return Pattern_1();
            case 2: return Pattern_2();
            case 3: return Pattern_3();
            case 4: return Pattern_4();
            default: return Pattern_5();
        }
    }

    /// <summary>
    /// 지금 패턴 번호. 페이즈 번호가 곧 패턴 번호다. 문턱은 VamBoss에 있고 계산도 저쪽이 한다.
    /// 페이즈가 패턴 수보다 많아도 마지막 패턴에서 멈춘다.
    /// </summary>
    private int CurrentPhase() => Mathf.Clamp(_boss.Phase, 0, PatternCount - 1);

    /// <summary>
    /// 체력이 문턱을 넘었거나 테스트로 고른 패턴이 바뀌면 갈아탄다.
    /// 문턱을 넘으면 VamBoss가 쉬는 시간을 걸고, 그게 끝나야 다음 패턴이 나간다.
    /// </summary>
    private void UpdatePhase()
    {
        // 페이즈 사이 쉬는 시간(무적)은 VamBoss가 건다. 그동안은 아무것도 안 쏜다.
        if (_boss.InBreak)
        {
            if (_activePattern < 0) return;

            _activePattern = -1;
            StopPattern();
            return;
        }

        int wanted = _forcedPattern >= 0 ? _forcedPattern : CurrentPhase();
        if (wanted == _activePattern) return;

        _activePattern = wanted;

        StopPattern();
        StartCoroutine(Pattern(wanted));
    }

    /// <summary>
    /// 돌던 패턴을 끊는다. 세워 두거나 궤도를 돌던 탄은 명령을 못 받으면 그 자리에 남으니 같이 치운다.
    /// </summary>
    private void StopPattern()
    {
        StopAllCoroutines();
        BulletLuna.ReleaseAllManaged();
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>
    /// 플레이어 쪽으로 천천히 다가간다. 탄막과 무관하게 계속 걸어온다.
    /// 코루틴이 아니라 Update에 둬야 패턴을 갈아탈 때 StopAllCoroutines에 같이 죽지 않는다.
    /// </summary>
    private void Move()
    {
        float moveSpeed = 1.2f;   // 초당 이동 거리. 플레이어가 걸어서 떼어낼 수 있을 만큼 느리게

        Transform player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) return;

        Vector2 next = Vector2.MoveTowards(transform.position, player.position, moveSpeed * Time.deltaTime);
        transform.position = BossArena.Clamp(next, new Vector2(-17f, -17f), new Vector2(17f, 17f));
    }

    // ───────────────────────── 상시 포위 사격 ─────────────────────────

    /// <summary>
    /// 패턴과 상관없이 일정 시간마다 맵 가장자리 여덟 자리에서 한꺼번에 쏜다.
    /// 지금 무슨 패턴이 돌고 있든 그 위에 겹쳐서 계속 날아온다.
    ///
    /// 플레이어가 지금 서 있는 자리를 노리지 않는다. 날아가는 동안 어차피 비켜 있을
    /// 테니 맞을 리가 없다. 대신 플레이어 기준 상하좌우와 대각선, 여덟 방향으로
    /// leadDistance만큼 떨어진 자리를 각각 노린다.
    /// 그래서 도망칠 길이 막히고 역설적으로 지금 서 있는 자리가 가장 안전해진다.
    ///
    /// 코루틴이 아니라 Update에 둔다. 패턴을 갈아탈 때 StopAllCoroutines에 같이 죽으면
    /// 안 되기 때문이다. Move와 같은 이유다.
    /// </summary>
    private void Surround()
    {
        float interval = 2.5f;      // 다음 사격까지 쉬는 시간
        int aimCount = 8;           // 플레이어 둘레를 몇 갈래로 볼지. 8이면 45도 간격.
                                    // 자리마다 그중 하나를 골라 한 발만 쏜다
        float leadDistance = 4f;    // 플레이어에게서 이만큼 떨어진 자리를 노린다.
                                    // 이 값이 곧 "서 있으면 안전한 주머니"의 크기다
        float speed = 6.75f;        // 경기장이 화면 한 장이라 너무 빠르면 못 본다(처음 9 → 4.5 → 1.5배)
        float life = 12f;           // 속도를 절반으로 줄인 만큼 두 배. 모서리에서 쏴도 반대편까지 닿는다

        _surroundTimer -= Time.deltaTime;
        if (_surroundTimer > 0f) return;

        _surroundTimer = interval;

        // 맵 가장자리 여덟 자리. 가운데는 비운다.
        // 보스가 어디 있든 상관없이 늘 이 자리에서 나간다.
        Vector2[] sources =
        {
            new Vector2(-20f,  20f), new Vector2(0f,  20f), new Vector2(20f,  20f),
            new Vector2(-20f,   0f),                        new Vector2(20f,   0f),
            new Vector2(-20f, -20f), new Vector2(0f, -20f), new Vector2(20f, -20f),
        };

        Vector2 player = PlayerPosition;
        float aimStep = 360f / aimCount;

        foreach (Vector2 source in sources)
        {
            // 자리마다 한 발. 플레이어 자리가 아니라 그 둘레 여덟 갈래 중
            // 하나를 무작위로 골라 노린다. 매번 막히는 길이 달라진다.
            Vector2 aim = player + BossAim.FromAngle(aimStep * Random.Range(0, aimCount)) * leadDistance;

            // 패턴 탄과 구분되게 다른 스프라이트의 탄으로 나간다
            Vector2 from = BossArena.Origin + source;   // 경기장 가운데 기준
            Shoot(from, BossAim.Toward(from, aim), speed, life, surroundBullet);
        }
    }

    // ───────────────────────── 0. 나선 은하 ─────────────────────────

    /// <summary>
    /// 팔 개수만큼의 방향으로 아주 짧은 간격으로 계속 쏘면서 발사 각도를 돌린다.
    /// 탄 하나하나는 직진인데 발사 각도가 돌아가므로 궤적이 나선 팔로 보인다.
    /// 1번과 달리 탄이 실제로 휘지 않아 훨씬 가볍고, 팔 사이가 넓은 안전 지대가 된다.
    /// </summary>
    ///

    private IEnumerator Pattern_0()
    {
        int arms = 3;
        float speed = 6f;
        float life = 4f;            // 초. 속도 x 이 값이 탄이 가는 거리(24칸)
        float interval = 0.07f;
        float spinPerShot = 4f;     // 한 발사마다 돌아가는 각도. 이게 팔의 기울기를 정한다

        float offset = 0f;
        float armStep = 360f / arms;

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < arms; i++)
                Shoot(origin, BossAim.FromAngle(offset + armStep * i), speed, life);

            offset += spinPerShot;

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 1. 나선 ─────────────────────────

    /// <summary>
    /// 45도 간격으로 여덟 발을 내보내 잠깐 세워 두고, 그 상태에서
    /// 보스를 중심으로 빙빙 돌리면서 고리를 천천히 벌린다.
    ///
    /// 중심이 보스를 따라다닌다. 보스가 걸어가면 돌던 고리도 통째로 딸려 간다.
    /// 그래서 보스 주위는 늘 휘도는 탄에 덮여 있고, 붙어서 때리기가 어려워진다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        int count = 8;                  // 45도 간격
        float spreadSpeed = 7f;
        float life = 2f;                // 퍼지는 동안만 쓰인다. 세우면 수명이 멈추고
                                        // 그 뒤로는 maxRadius가 끝을 정한다
        float spreadTime = 0.2f;        // 보스에서 살짝 떨어질 만큼만. 이게 고리의 시작 반지름
        float pauseTime = 0.4f;         // 세워 두고 잠깐 멈추는 시간
        float turnTime = 6f;            // 한 바퀴 도는 데 걸리는 시간
        float growthPerSecond = 2f;     // 1초에 반지름이 이만큼 커진다
        float maxRadius = 12f;           // 여기까지 커지면 사라진다.
                                        // 탄 속도가 반지름에 비례해 빨라지니 이걸로 끊는다
        float restTime = 2f;

        float degreesPerSecond = 360f / turnTime;

        while (true)
        {
            List<BulletLuna> ring = Spread(count, spreadSpeed, life);
            yield return new WaitForSeconds(spreadTime);

            HoldAll(ring);
            yield return new WaitForSeconds(pauseTime);

            // 여덟 발이 같은 각속도로 돌면서 고리째 벌어진다.
            // 각속도가 거리와 무관하므로 대형이 흐트러지지 않는다.
            // 보스를 중심으로 넘겨 주면 탄이 알아서 따라다닌다.
            foreach (BulletLuna arm in ring)
                if (BossAim.IsAlive(arm))
                    arm.Orbit(transform, transform.position, degreesPerSecond, growthPerSecond, maxRadius);

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 2. 되돌아오는 파도 ─────────────────────────

    /// <summary>
    /// 한 파도의 생애는 "나갔다 → 멈췄다 → 보스로 돌아와 → 지나쳐 퍼진다"다.
    /// 그 파도를 일정 간격마다 새로 띄워 화면에 waveCount개가 늘 겹쳐 있게 한다.
    ///
    /// 파도마다 각도를 조금씩 틀어 앞 파도와 길이 겹치지 않게 한다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        int count = 10;             // 22.5도 간격
        float outSpeed = 4f;        // 나갈 때의 속도
        float backSpeed = 7f;      // 돌아올 때의 속도. 되돌아오는 쪽이 더 빠르게
        float outLife = 2f;         // 나갈 때 수명. outTime보다 길기만 하면 된다
        float backLife = 3f;        // 돌아올 때 수명. 보스를 지나쳐 얼마나 더 가는지를 정한다
        float outTime = 0.75f;      // 나가는 시간. 속도 x 이 값이 되돌아오기 시작하는 반지름(5.25)
        float stopTime = 0.5f;      // 바깥에서 멈춰 서 있는 시간
        int waveCount = 1;          // 화면에 동시에 떠 있을 파도 수

        // 한 파도가 나갔다 보스로 돌아오기까지 걸리는 시간.
        // 돌아오는 거리는 나간 거리와 같지만 속도가 다르니 시간을 따로 구한다.
        float backTime = outSpeed * outTime / backSpeed;
        float lifeSpan = outTime + stopTime + backTime;

        // 동시에 waveCount개가 떠 있으려면 수명을 그 수로 나눈 간격마다 띄워야 한다.
        // 간격을 따로 적으면 위 시간들을 고칠 때 겹치는 수가 멋대로 바뀐다.
        float waveInterval = lifeSpan / waveCount;

        // 파도끼리 길이 겹치지 않게 한 칸을 파도 수로 쪼개 나눠 쓴다.
        // 3개면 0도 → 7.5도 → 15도 → 다시 0도.
        float angleStep = 360f / count / waveCount;

        int wave = 0;

        while (true)
        {
            StartCoroutine(Wave(count, wave % waveCount * angleStep,
                                outSpeed, backSpeed, outLife, backLife, outTime, stopTime));
            wave++;

            yield return new WaitForSeconds(waveInterval);
        }
    }

    /// <summary>파도 하나의 생애. 패턴 코루틴과 따로 돌아 여러 개가 겹칠 수 있다.</summary>
    private IEnumerator Wave(int count, float angleOffset,
                             float outSpeed, float backSpeed, float outLife, float backLife,
                             float outTime, float stopTime)
    {
        List<BulletLuna> wave = Spread(count, outSpeed, outLife, angleOffset);
        yield return new WaitForSeconds(outTime);

        HoldAll(wave);
        yield return new WaitForSeconds(stopTime);

        // 보스 쪽으로 방향을 돌리고 더 빠른 속도로 다시 쏜다.
        // 도착해도 멈추지 않고 그대로 지나쳐 퍼진다. 얼마나 더 가는지는 backLife가 정한다.
        Vector2 target = transform.position;

        foreach (BulletLuna back in wave)
            if (BossAim.IsAlive(back))
                back.Launch(BossAim.Toward(back.transform.position, target), 1f, backSpeed, backLife);
    }

    // ───────────────────────── 3. 경사 격자 ─────────────────────────

    /// <summary>
    /// 달의 궤도 경사를 흉내 낸 기울어진 벽. 맵 한쪽 끝에서 생겨 반대쪽으로 쓸고 간다.
    ///
    /// 한 번에 네 방향 중 두 방향에서 동시에 들어온다. 어느 둘인지는 매번 무작위다.
    /// 마주 보는 둘이 걸리면 가운데서 맞물리고, 직각인 둘이면 한쪽 구석으로 몰린다.
    /// 다음에 어디서 올지 알 수 없으니 미리 자리를 잡아 둘 수 없다.
    ///
    /// 빈 칸은 따로 두지 않는다. 탄 사이 간격이 이미 통로다.
    /// 대신 줄마다 반 칸씩 어긋나게 깔아, 앞 줄에서 빠져나온 자리가
    /// 다음 줄에서는 탄이 있는 자리가 되게 한다. 벽돌을 쌓은 모양이다.
    /// 제자리에 서 있으면 반드시 둘째 줄에 맞는다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        // 8 x 5.2 = 41.6칸. 맵 너비 34보다 길어야 벽 끝에 서서 그냥 흘려보낼 수 없다.
        // 간격을 두 배로 넓힌 만큼 탄 수를 절반으로 줄여 줄 길이를 거의 그대로 둔다
        int columns = 8;            // 한 줄을 이루는 탄 수
        int rows = 3;               // 줄 수
        float spacing = 5.2f;       // 같은 줄에서 탄 사이 간격. 이 틈이 곧 통로다
        float tilt = 5f;            // 궤도 경사. 살짝 기울여 격자처럼 보이게
        float speed = 4.5f;         // 처음 6 → 3 → 1.5배
        float life = 16f;           // 맵 밖에서 출발해 반대편까지 쓸고 가야 한다. 속도를 절반으로 줄인 만큼 두 배.
                                    // 짧으면 벽이 맵 한가운데서 증발한다
        float interval = 6f;      // 한 번에 두 벽이 나가므로 더 줄이면 앞 묶음과 겹친다
        float edge = 20f;           // 경기장이 없을 때: 맵 밖 이만큼에서 생겨 들어온다
        float arenaGap = 1f;        // 경기장이 있을 때: 경기장 테두리 바로 바깥 이만큼에서 생긴다.
                                    // 플레이어는 경기장을 못 벗어나니 멀리서 출발할 필요가 없다

        // 줄과 줄 사이 거리. 이게 곧 "옆으로 걸어갈 시간"이다.
        // 6이고 탄속이 6이면 줄 사이가 1초. 플레이어 속도가 5니까 그동안 5칸 움직인다.
        float rowGap = 6f;

        while (true)
        {
            // 네 방향 중 둘을 뽑는다.
            // 두 번째는 첫 번째에 1~3을 더해서 고른다. 0을 안 더하니 절대 겹치지 않는다.
            int firstSide = Random.Range(0, 4);
            int secondSide = (firstSide + Random.Range(1, 4)) % 4;

            for (int pick = 0; pick < 2; pick++)
            {
                float facing = 90f * (pick == 0 ? firstSide : secondSide);

                Vector2 inward = BossAim.FromAngle(facing + 180f);
                Vector2 along = BossAim.FromAngle(facing + 90f + tilt);
                // 좌우(0, 180도)에서 오면 경기장 가로 절반, 위아래에서 오면 세로 절반만큼 떨어진 테두리 밖
                bool horizontal = (pick == 0 ? firstSide : secondSide) % 2 == 0;
                float reach = BossArena.Active
                    ? (horizontal ? BossArena.HalfSize.x : BossArena.HalfSize.y) + arenaGap
                    : edge;
                Vector2 start = BossArena.Origin + BossAim.FromAngle(facing) * reach;   // 경기장 가운데 기준

                for (int row = 0; row < rows; row++)
                {
                    // 홀수 줄만 반 칸 밀어 벽돌처럼 엇갈리게 한다.
                    // 반 칸이어야 앞 줄 통로 한가운데가 다음 줄 탄에 정확히 막힌다.
                    float stagger = row % 2 * spacing * 0.5f;

                    for (int column = 0; column < columns; column++)
                    {
                        Vector2 position = start
                                           + along * ((column - (columns - 1) * 0.5f) * spacing + stagger)
                                           - inward * (row * rowGap);

                        Shoot(position, inward, speed, life);
                    }
                }
            }

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 4. 숨쉬는 고리 ─────────────────────────

    /// <summary>
    /// 한 칸만 빈 고리가 보스를 따라다니며 벌어졌다 오므라들기를 반복한다.
    ///
    /// 고리가 그냥 돌기만 하면 바깥에 서 있는 것만으로 끝난다. 반지름이 오르내리면
    /// 안전한 거리가 계속 바뀌어서, 벌어질 땐 밀려나고 오므라들 땐 따라붙어야 한다.
    ///
    /// 틈이 한 칸뿐이라 오므라들었을 때는 사람이 지날 수 없을 만큼 좁고,
    /// 벌어져야 비로소 빠져나갈 만해진다. 안팎을 바꾸려면 타이밍을 맞춰야 한다.
    ///
    /// 벌어지는 속도를 플레이어 이동 속도(5)보다 느리게 잡는 게 중요하다.
    /// 더 빠르면 바깥으로 물러날 수가 없어 좁은 틈 하나에만 매달리게 된다.
    /// </summary>

    private IEnumerator Pattern_4()
    {
        int count = 12;
        int gapWidth = 1;               // 비워 둘 칸 수. 12발이면 한 칸이 30도짜리 구멍이다
        float minRadius = 1.7f;           // 가장 오므렸을 때
        float maxRadius = 8f;          // 가장 벌어졌을 때
        float pulseTime = 1.333f;     // 한쪽으로 움직이는 시간. 한 번 숨쉬는 데 이것의 두 배. 길수록 천천히 숨쉰다(2초의 1.5배 빠르기)
        int pulses = 2;                 // 몇 번 숨쉬고 터뜨릴지
        float degreesPerSecond = 30f;   // 숨쉬는 동안 고리도 천천히 돈다. 틈이 같이 돌아간다
        float releaseSpeed = 6.75f;
        float releaseLife = 8f;         // 고리가 풀려 바깥으로 날아간 뒤의 수명. 속도를 절반으로 줄인 만큼 두 배
        float restTime = 1.2f;

        // 정해진 시간 안에 최소에서 최대까지 가려면 초당 이만큼 움직여야 한다.
        // 거리와 시간을 적고 속도를 역산해야 둘 중 뭘 바꿔도 끝까지 벌어진다.
        float radialSpeed = (maxRadius - minRadius) / pulseTime;

        while (true)
        {
            int gapStart = Random.Range(0, count);
            List<BulletLuna> ring = RingAt(transform.position, count, minRadius, 0f, gapStart, gapWidth);

            for (int step = 0; step < pulses * 2; step++)
            {
                // 짝수 걸음은 벌어지고 홀수 걸음은 오므라든다
                float radial = step % 2 == 0 ? radialSpeed : -radialSpeed;

                // Orbit은 부를 때마다 탄의 지금 자리를 다시 읽는다.
                // 그래서 방향만 뒤집어 다시 걸어도 반지름이 튀지 않고 이어진다.
                foreach (BulletLuna shot in ring)
                    if (BossAim.IsAlive(shot))
                        shot.Orbit(transform, transform.position, degreesPerSecond, radial);

                yield return new WaitForSeconds(pulseTime);
            }

            // 다 숨쉬고 나면 바깥으로 터뜨린다
            Vector2 center = transform.position;

            foreach (BulletLuna shot in ring)
                if (BossAim.IsAlive(shot))
                    shot.Launch(BossAim.Toward(center, shot.transform.position),
                                1f, releaseSpeed, releaseLife);

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 5. 달무리 섬광 ─────────────────────────

    /// <summary>
    /// 느린 탄으로 고리를 먼저 깔아 "이쪽이 위험하다"를 보여주고,
    /// 그 틈 사이로 빠른 탄을 한꺼번에 터뜨린다.
    /// 예고 고리가 안전 지대를 알려주므로 빠른 탄이 와도 피할 길이 있다.
    /// </summary>
    private IEnumerator Pattern_5()
    {
        int telegraphCount = 16;
        float telegraphSpeed = 1.5f;
        float telegraphLife = 15f;       // 느린 예고 탄. 길게 살아야 고리가 화면에 남는다
        float telegraphTime = 1.1f;     // 예고 고리가 퍼지는 걸 보여주는 시간
        int burstCount = 16;            // 예고 고리와 같은 수라 예고 탄 사이사이에 정확히 하나씩 나간다
        float burstSpeed = 7.5f;
        float burstLife = 2.5f;         // 빠른 탄. 짧게 끊어 화면을 금방 비운다
        float restTime = 1.6f;

        float offset = 0f;

        while (true)
        {
            Spread(telegraphCount, telegraphSpeed, telegraphLife, offset);

            yield return new WaitForSeconds(telegraphTime);

            // 예고 고리의 탄 사이로 지나가게 반 칸 틀어서 터뜨린다
            Spread(burstCount, burstSpeed, burstLife, offset + 360f / telegraphCount * 0.5f);

            offset += 11f;

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>
    /// 탄 한 발. 바로 직진으로 나간다.
    /// speed나 life에 0을 주면 그 값만 탄 프리팹에 설정된 것을 쓴다.
    /// prefab을 비워 두면 패턴 탄으로 나간다.
    /// </summary>
    private BulletLuna Shoot(Vector2 position, Vector2 direction, float speed, float life,
                             GameObject prefab = null)
    {
        if (prefab == null) prefab = bullet;

        if (prefab == null)
        {
            Debug.LogError("[VamLuna] 탄 프리팹이 비어 있다.", this);
            return null;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(prefab, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return null;

        BulletLuna instance = spawned.GetComponent<BulletLuna>();

        // 프리팹에 BulletLuna가 없으면 세우지도 돌리지도 못한다.
        // 그냥 두면 명령을 못 받은 탄이 제자리에 영원히 남는다.
        if (instance == null)
        {
            Debug.LogError($"[VamLuna] {prefab.name}에 BulletLuna가 없다.", prefab);
            VamPoolManager.Instance?.Despawn(spawned);
            return null;
        }

        instance.Launch(direction, 1f, speed, life);

        return instance;
    }

    /// <summary>지금 자리에서 사방으로 count발을 고르게 뿌리고 그 목록을 돌려준다.</summary>
    private List<BulletLuna> Spread(int count, float speed, float life, float angleOffset = 0f)
    {
        float spawnRadius = 0.6f;   // 보스 중심에서 이만큼 떨어진 자리에 생긴다. 몸통에 겹쳐 보이지 않게

        List<BulletLuna> spawnedBullets = new List<BulletLuna>(count);

        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            BulletLuna spawned = Shoot(origin + direction * spawnRadius, direction, speed, life);
            if (spawned == null) return spawnedBullets;

            spawnedBullets.Add(spawned);
        }

        return spawnedBullets;
    }

    /// <summary>
    /// center 주위 반지름 radius에 탄을 고리로 늘어놓고 그 자리에 세운다.
    /// gapWidth가 0보다 크면 gapStart부터 그만큼을 비워 안전 지대를 만든다.
    /// </summary>
    private List<BulletLuna> RingAt(Vector2 center, int count, float radius, float angleOffset,
                                    int gapStart = 0, int gapWidth = 0)
    {
        List<BulletLuna> spawnedBullets = new List<BulletLuna>(count);
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            // 한 바퀴를 넘어가도 이어지게 나머지 연산으로 거리를 센다
            if (gapWidth > 0 && (i - gapStart + count) % count < gapWidth) continue;

            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            // 바로 세울 거라 수명이 흐르지 않는다. 풀어 줄 때 Launch에서 정해진다.
            BulletLuna spawned = Shoot(center + direction * radius, direction, 0f, 0f);
            if (spawned == null) return spawnedBullets;

            spawned.Hold();
            spawnedBullets.Add(spawned);
        }

        return spawnedBullets;
    }

    /// <summary>퍼지던 탄을 그 자리에 세운다. 세운 동안은 수명이 흐르지 않는다.</summary>
    private static void HoldAll(List<BulletLuna> bullets)
    {
        foreach (BulletLuna held in bullets)
            if (BossAim.IsAlive(held)) held.Hold();
    }

    /// <summary>플레이어 자리. 없으면 보스 자리.</summary>
    private Vector2 PlayerPosition => BossAim.PlayerPosition(transform.position);

}