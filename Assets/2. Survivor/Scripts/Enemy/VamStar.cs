using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보스 스타사파이어. 밤하늘·은하·성운·혜성을 모티프로 한 탄막 열한 가지.
///
/// 패턴 수치는 전부 각 패턴 함수 안의 지역 변수다. 인스펙터에 꺼내지 않는다.
/// 패턴끼리 값이 달라야 하는데 인스펙터에 올리면 한 벌밖에 못 들고,
/// 어느 숫자가 어느 패턴 것인지도 알 수 없게 된다.
///
///   0 은하 나선       1 혜성 꼬리     2 궤도 위성    3 사인파 행진
///   4 분열 소용돌이    5 유성우        6 피보나치 황금각
///   7 세운 원 붕괴     8 안개 구름     9 망각의 연    10 맞물린 고리
///
/// 서니처럼 체력 페이즈로 패턴이 넘어간다. 체력이 VamBoss의 Phase Thresholds를 하나 지나는 순간
/// 돌던 패턴을 끊고, VamBoss가 거는 쉬는 시간(무적) 동안 쉰 뒤 다음 패턴으로 갈아탄다.
/// </summary>
[RequireComponent(typeof(VamBoss))]
public class VamStar : MonoBehaviour
{
    [Header("탄")]
    [Tooltip("패턴이 쓰는 탄. BulletStar가 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Tooltip("패턴 2의 위성. 스프라이트만 다른 프리팹을 넣는다. 비우면 기본 탄으로 나간다.")]
    [SerializeField] private GameObject satelliteBullet;

    [Tooltip("패턴 4의 씨앗. 터지면 기본 탄으로 갈라진다. 비우면 기본 탄으로 나간다.")]
    [SerializeField] private GameObject seedBullet;



    [Header("테스트")]
    [Tooltip("켜면 0~9, P, O, I, U 키로 패턴을 고정할 수 있다. ` (물결표 키)는 고정 해제.")]
    [SerializeField] private bool debugKeys = true;

    /// <summary>만들어 둔 패턴 수. 0번부터 이 수 직전까지.</summary>
    private const int PatternCount = 11;

    /// <summary>
    /// 패턴 번호에 대응하는 테스트 키. 0~9를 다 쓰면 P, O, I, U로 이어진다.
    /// 배열 순서가 곧 패턴 번호라 패턴을 늘릴 때 여기 한 줄만 이어 붙이면 된다.
    /// </summary>
    private static readonly Key[] PatternKeys =
    {
        Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
        Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9,
        Key.P, Key.O, Key.I, Key.U,
    };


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

    // GameManager가 대사 끝날 때까지 이 스크립트를 꺼 두므로 풀려나는 순간부터 돈다.
    // 첫 패턴은 Update가 체력을 보고 고른다.
    private void OnEnable()
    {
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
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>1이면 반시계, -1이면 시계. 벽에 눌릴 때마다 뒤집힌다.</summary>
    private float _spin = 1f;

    /// <summary>
    /// 플레이어에게서 keepDistance만큼 떨어진 자리를 지키면서, 그 거리를 유지한 채 돈다.
    ///
    /// 그냥 "멀어지기"로 짜면 구석에 닿는 순간 멈춘다. 멈춘 보스는 그냥 과녁이라
    /// 플레이어도 가만히 서서 쏘기만 하면 끝난다. 그래서 멀어지는 힘과 도는 힘을
    /// 같이 준다. 거리가 맞으면 멀어지는 힘이 0이 되고 도는 힘만 남아, 제자리에
    /// 설 일이 없다. 멀어지려는 의지와 움직여야 하는 이유가 한 식에서 나온다.
    ///
    /// 벽과 구석은 클램프가 알아서 막고, 거기 눌려 못 움직이면 도는 방향을 뒤집는다.
    /// 구석을 빠져나오는 길을 따로 계산하지 않아도 다음 프레임에 반대로 긁어 나간다.
    ///
    /// 코루틴이 아니라 Update에 둔다. 패턴을 갈아탈 때 StopAllCoroutines에
    /// 같이 죽으면 안 되기 때문이다.
    /// </summary>
    private void Move()
    {
        float moveSpeed = 3.5f;     // 초당 이동 거리. 플레이어 5보다 느려 따라잡을 수는 있다
        float keepDistance = 11f;   // 이만큼 떨어져 있으려 한다
        float bound = 17f;          // 돌아다닐 수 있는 한계. 맵 벽이 여기다
        float turnBias = 1.2f;      // 도는 힘. 멀어지는 힘보다 크게 둬야 거리가 맞아도 계속 움직인다

        Vector2 here = transform.position;
        Vector2 away = here - PlayerPosition;

        // 겹쳐 있으면 방향이 없다. 아무 쪽이나 잡아 줘야 0으로 나누지 않는다.
        float distance = away.magnitude;
        Vector2 outward = distance > 0.01f ? away / distance : Vector2.right;
        Vector2 side = new Vector2(-outward.y, outward.x) * _spin;

        // 가까우면 바깥으로, 멀면 안쪽으로. 거리가 맞으면 0이라 도는 힘만 남는다.
        float radial = Mathf.Clamp((keepDistance - distance) / keepDistance, -1f, 1f);

        float step = moveSpeed * Time.deltaTime;
        Vector2 next = here + (outward * radial + side * turnBias).normalized * step;

        next.x = Mathf.Clamp(next.x, -bound, bound);
        next.y = Mathf.Clamp(next.y, -bound, bound);

        // 실제로 간 거리가 가려던 거리의 30%도 안 되면 벽에 눌린 것이다
        if ((next - here).sqrMagnitude < step * step * 0.09f) _spin = -_spin;

        transform.position = next;
    }

    // ───────────────────────── 패턴 고르기 ─────────────────────────

    /// <summary>키로 패턴을 고정해 본다. ` 키는 고정을 풀고 체력대로 돌아간다.</summary>
    private void ReadDebugKeys()
    {
        if (!debugKeys) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        int keys = Mathf.Min(PatternCount, PatternKeys.Length);

        for (int i = 0; i < keys; i++)
            if (kb[PatternKeys[i]].wasPressedThisFrame) _forcedPattern = i;

        // 9는 9번 패턴이 쓰므로 해제는 다른 키로 한다
        if (kb.backquoteKey.wasPressedThisFrame)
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
            case 5: return Pattern_5();
            case 6: return Pattern_6();
            case 7: return Pattern_7();
            case 8: return Pattern_8();
            case 9: return Pattern_9();
            default: return Pattern_10();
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
        BulletStar.ReleaseAllManaged();
    }

    // ───────────────────────── 0. 은하 나선 ─────────────────────────

    /// <summary>
    /// 원형으로 한 묶음씩 내보내며 기준 각도를 누적해 나선 팔을 만든다.
    /// 한 방향으로 몇 묶음 쏘고 나면 회전 방향을 뒤집는다.
    ///
    /// 방향이 바뀌는 순간 지금까지 외우던 회피 방향이 무너진다.
    /// 뒤집히는 타이밍을 보고 반대로 돌아야 한다.
    /// </summary>
    private IEnumerator Pattern_0()
    {
        int arms = 6;                   // 한 묶음의 탄 수
        float speed = 5f;
        float life = 6f;
        int volleys = 5;                // 방향을 뒤집기까지 쏘는 묶음 수
        float stepAngle = 25f;          // 묶음마다 기준 각도가 도는 양
        float volleyInterval = 0.12f;
        float restTime = 0.8f;          // 방향을 뒤집기 전에 쉬는 시간

        float baseAngle = 0f;
        float spin = 1f;                // 1이면 반시계, -1이면 시계

        while (true)
        {
            for (int v = 0; v < volleys; v++)
            {
                Spread(arms, speed, life, baseAngle);

                baseAngle += stepAngle * spin;

                yield return new WaitForSeconds(volleyInterval);
            }

            spin = -spin;

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 1. 혜성 꼬리 ─────────────────────────

    /// <summary>
    /// 플레이어를 향해 빠른 핵을 쏘고, 그 핵이 지나간 자리에 잔해를 흘린다.
    /// 잔해는 핵의 속도를 조금 물려받아 뒤로 번지며 길이 막힌다.
    ///
    /// 핵은 빠르지만 한 발이라 피하기 쉽다. 진짜 위험한 건 뒤에 남는 길이다.
    /// 핵이 지나간 쪽으로 따라 들어가면 안 된다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        float headSpeed = 11f;
        float headLife = 3f;            // 속도 x 이 값이 33칸. 맵을 가로지른다
        int heads = 3;                  // 한 묶음에 쏘는 핵 수
        float headInterval = 0.7f;
        float restTime = 1.6f;

        while (true)
        {
            for (int i = 0; i < heads; i++)
            {
                Vector2 origin = transform.position;

                BulletStar head = Shoot(origin, BossAim.Toward(origin, PlayerPosition),
                                        headSpeed, headLife);

                // 꼬리는 핵과 따로 돈다. 핵이 사라질 때까지 알아서 흘린다.
                if (head != null) StartCoroutine(CometTail(head));

                yield return new WaitForSeconds(headInterval);
            }

            yield return new WaitForSeconds(restTime);
        }
    }

    /// <summary>
    /// 핵을 따라다니며 그 자리에서 진행 방향의 양옆으로 잔해를 뿜는다.
    /// 핵이 지나간 길이 그대로 양쪽으로 자라는 벽이 된다.
    ///
    /// 아무 방향으로나 흘리면 옆으로 한 걸음 비키는 것만으로 끝난다.
    /// 수직으로 뿜어야 핵의 경로를 가로지르는 선이 생겨 옆걸음을 막는다.
    /// </summary>
    private IEnumerator CometTail(BulletStar head)
    {
        float interval = 0.12f;
        float minSpeed = 2.2f;
        float maxSpeed = 3.4f;          // 벽이 자라는 속도. 플레이어 속도 5보다 느리게
        float life = 4f;                // 속도 x 이 값이 한쪽으로 자라는 길이(약 11칸)

        // 핵이 수명을 다하면 풀로 돌아가고, 그 오브젝트는 곧바로 다른 탄으로 다시 나온다.
        // 살아 있는지만 보면 남의 탄을 제 핵인 줄 알고 영원히 따라다닌다.
        int serial = head.Serial;

        while (BossAim.IsAlive(head) && head.Serial == serial)
        {
            // 탄은 스프라이트의 +X가 진행 방향이다. 그래서 right가 곧 지금 가는 쪽이다.
            Vector2 forward = head.transform.right;
            Vector2 side = new Vector2(-forward.y, forward.x);

            Vector2 at = head.transform.position;

            Shoot(at, side, Random.Range(minSpeed, maxSpeed), life);
            Shoot(at, -side, Random.Range(minSpeed, maxSpeed), life);

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 2. 궤도 위성 ─────────────────────────

    /// <summary>
    /// 위성이 보스를 돌다가 터져 조각을 사방으로 뿌리고,
    /// 조각들은 퍼져 있다가 제가 나온 자리로 되돌아와 다시 위성이 된다.
    ///
    /// 나갈 때와 들어올 때 안전한 방향이 정반대라, 한 자리에 눌러앉을 수가 없다.
    /// 조각이 돌아가는 자리는 터진 자리 그대로이므로 미리 보고 비켜 둘 수 있다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        int satellites = 4;
        float radius = 6f;
        float degreesPerSecond = 60f;   // 반지름 6에서 초당 6.3칸. 플레이어보다 조금 빠르다
        float orbitTime = 1.6f;         // 돌다가 터지기까지
        int shardCount = 8;             // 위성 하나가 터져 나오는 조각 수
        float shardSpeed = 4f;
        float scatterTime = 2f;         // 퍼져 있는 시간. 이만큼 지나면 되돌아온다
        float gatherTime = 1.2f;        // 제자리로 모이는 데 걸리는 시간
        float restTime = 0.5f;

        // 나간 거리를 돌아올 시간으로 나눈다. 둘 중 뭘 바꿔도 제시간에 도착한다.
        float returnSpeed = shardSpeed * scatterTime / gatherTime;

        float angle = 0f;               // 위성이 멈춘 각도. 다음 주기는 여기서 이어 간다

        while (true)
        {
            Vector2 center = transform.position;

            List<BulletStar> ring = RingAt(center, satellites, radius, angle, satelliteBullet);

            foreach (BulletStar satellite in ring)
                if (BossAim.IsAlive(satellite)) satellite.Orbit(transform, center, degreesPerSecond);

            yield return new WaitForSeconds(orbitTime);

            angle += degreesPerSecond * orbitTime;

            // 위성이 터진다. 조각이 돌아올 자리라 터진 지점을 기억해 둔다.
            List<Vector2> cores = new List<Vector2>(satellites);
            List<List<Tracked>> shards = new List<List<Tracked>>(satellites);

            foreach (BulletStar satellite in ring)
            {
                if (!BossAim.IsAlive(satellite)) continue;

                Vector2 at = satellite.transform.position;
                List<Tracked> group = new List<Tracked>(shardCount);

                for (int i = 0; i < shardCount; i++)
                {
                    BulletStar shard = Shoot(at, BossAim.FromAngle(360f / shardCount * i),
                                             shardSpeed, scatterTime + gatherTime);
                    if (shard != null) group.Add(new Tracked(shard));
                }

                cores.Add(at);
                shards.Add(group);

                // 위성은 조각이 되어 사라진다
                VamPoolManager.Instance?.Despawn(satellite.gameObject);
            }

            yield return new WaitForSeconds(scatterTime);

            // 제가 나온 자리로 돌아간다. 수명을 딱 맞춰 두면 닿는 순간 사라진다.
            for (int i = 0; i < shards.Count; i++)
                foreach (Tracked shard in shards[i])
                    if (shard.Alive)
                        shard.Bullet.Launch(BossAim.Toward(shard.Bullet.transform.position, cores[i]),
                                            1f, returnSpeed, gatherTime);

            yield return new WaitForSeconds(gatherTime);

            // 다음 주기가 그 자리에서 다시 위성을 세운다
            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 3. 사인파 행진 ─────────────────────────

    /// <summary>
    /// 맵 왼쪽 밖에서 줄 맞춰 들어와 사인 곡선을 그리며 오른쪽으로 지나간다.
    /// 한 칸 간격마다 한 발씩 끊임없이 내보내므로 줄이 중간에 끊기지 않는다.
    ///
    /// 위아래 전체 높이를 줄들이 무작위로 나눠 갖는다. 그 몫이 곧 그 줄의 띠다.
    /// 줄은 제 띠 안에서만 출렁이고 띠 한가운데에 선다.
    /// 그래서 넓게 가져간 줄은 크게 휘젓고 좁게 가져간 줄은 거의 가만히 있는데,
    /// 띠가 빈틈없이 맞물려 있어 어느 쪽도 통째로 널널해지지 않는다.
    ///
    /// 몫은 주기마다 새로 나눈다. 어디가 험해질지가 계속 바뀐다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        int lines = 10;                 // 줄 수
        float reach = 20f;              // 위아래로 이만큼까지 덮는다
        float corridor = 1.6f;          // 줄 사이에 반드시 남겨 둘 틈
        float spacing = 3f;             // 같은 줄에서 앞뒤 간격
        float speed = 4.5f;
        float waveLength = 12f;         // 사인 한 바퀴가 가로로 차지하는 길이
        float minShare = 0.1f;          // 한 줄이 가져갈 몫의 범위. 평균 대비 배율
        float maxShare = 2f;
        float rerollTime = 2f;          // 이만큼마다 몫을 새로 나눈다
        float edge = 20f;               // 맵 밖 이만큼에서 들어온다

        // 줄마다 통로 몫을 먼저 떼어 둔다. 남은 높이만 무작위로 나눈다.
        // 이래야 아무리 좁게 뽑힌 줄이라도 이웃과의 틈이 corridor 아래로 안 내려간다.
        float free = reach * 2f - lines * corridor;

        // 한 칸 앞 탄을 내보낸 뒤 다음 탄까지. 이 간격이 곧 줄의 촘촘함이다.
        float tick = spacing / speed;

        // 맵을 가로질러 반대편 밖으로 나갈 만큼만 산다
        float life = edge * 2f / speed;

        // 가로로 waveLength를 가는 동안 위상이 한 바퀴 돌아야 한다.
        // 속도를 바꿔도 파장이 유지된다.
        float waveSpeed = 360f * speed / waveLength;

        int ticksPerRoll = Mathf.Max(1, Mathf.RoundToInt(rerollTime / tick));

        float[] center = new float[lines];
        float[] amplitude = new float[lines];
        int step = 0;

        while (true)
        {
            if (step % ticksPerRoll == 0)
            {
                // 줄마다 아무 몫이나 뽑은 뒤, 합이 free가 되게 다시 나눈다.
                // 그래서 어느 줄이 크게 가져가면 다른 줄이 그만큼 좁아진다.
                float[] extra = new float[lines];
                float sum = 0f;

                for (int i = 0; i < lines; i++)
                {
                    extra[i] = Random.Range(minShare, maxShare);
                    sum += extra[i];
                }

                // 아래부터 띠를 차곡차곡 쌓는다. 줄은 제 띠 한가운데에 선다.
                // 띠 = 통로 + 제 몫. 흔들리는 건 제 몫 안에서만이다.
                float bottom = -reach;

                for (int i = 0; i < lines; i++)
                {
                    extra[i] *= free / sum;

                    center[i] = bottom + (corridor + extra[i]) * 0.5f;
                    bottom += corridor + extra[i];

                    amplitude[i] = extra[i] * 0.5f;
                }
            }

            for (int line = 0; line < lines; line++)
            {
                BulletStar shot = Shoot(new Vector2(-edge, center[line]), Vector2.right, speed, life);

                // 줄마다 위상을 90도씩 틀어 이웃한 줄이 같이 움직이지 않게 한다
                if (shot != null) shot.Wave(amplitude[line], waveSpeed, line * 90f);
            }

            step++;

            yield return new WaitForSeconds(tick);
        }
    }

    // ───────────────────────── 4. 분열 소용돌이 ─────────────────────────

    /// <summary>
    /// 아무 방향으로나 흩뿌린 씨앗이 잠깐 날아가다 제자리에서 여러 갈래로 터진다.
    /// 터지는 자리가 매번 달라 외워서 피할 수가 없다.
    ///
    /// 씨앗은 seedBullet, 터져 나오는 조각은 기본 탄이다.
    /// 생김새가 달라야 어느 게 아직 터질 놈인지 한눈에 보인다.
    ///
    /// 씨앗 단계는 성기니까 그때 자리를 잡아야 한다. 터진 뒤엔 늦다.
    /// </summary>
    private IEnumerator Pattern_4()
    {
        int seeds = 20;
        float minSpeed = 2.5f;
        float maxSpeed = 5f;
        float splitDelay = 2f;        // 씨앗이 날아가다 터지기까지
        int minSplit = 3;
        int maxSplit = 5;
        float splitSpeedScale = 1.2f;   // 조각은 씨앗보다 이만큼 빠르다
        float splitLife = 3f;
        float restTime = 1.8f;

        while (true)
        {
            Vector2 origin = transform.position;

            // 씨앗은 날아가는 동안 플레이어나 벽에 맞아 풀로 돌아갈 수 있다.
            // 풀은 그걸 곧바로 다시 내주므로, 살아 있는지만 보면 남의 탄을 터뜨리게 된다.
            List<Tracked> grown = new List<Tracked>(seeds);
            List<float> speeds = new List<float>(seeds);

            for (int i = 0; i < seeds; i++)
            {
                float speed = Random.Range(minSpeed, maxSpeed);
                Vector2 direction = BossAim.FromAngle(Random.Range(0f, 360f));

                BulletStar seed = Shoot(origin, direction, speed, splitDelay * 2f, seedBullet);
                if (seed == null) break;

                grown.Add(new Tracked(seed));
                speeds.Add(speed);
            }

            yield return new WaitForSeconds(splitDelay);

            for (int i = 0; i < grown.Count; i++)
            {
                if (!grown[i].Alive) continue;

                Vector2 at = grown[i].Bullet.transform.position;
                int pieces = Random.Range(minSplit, maxSplit + 1);
                float offset = Random.Range(0f, 360f);

                for (int p = 0; p < pieces; p++)
                    Shoot(at, BossAim.FromAngle(offset + 360f / pieces * p),
                          speeds[i] * splitSpeedScale, splitLife);

                // 씨앗은 조각이 되어 사라진다
                VamPoolManager.Instance?.Despawn(grown[i].Bullet.gameObject);
            }

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 5. 유성우 ─────────────────────────

    /// <summary>
    /// 맵 위쪽 바깥에서 비스듬히 쏟아진다. 보스 자리와 상관없이 늘 하늘에서 떨어진다.
    ///
    /// 한 발 한 발은 직선이라 읽기 쉽다. 대신 기울기가 제각각이라
    /// 서로 엇갈리며 생기는 틈이 계속 옮겨 다닌다.
    /// </summary>
    private IEnumerator Pattern_5()
    {
        int perVolley = 10;
        float interval = 0.5f;
        float speed = 6f;
        float life = 7f;
        float spawnHeight = 20f;        // 맵 위 이만큼에서 생긴다
        float spawnWidth = 18f;         // 가로로 이 범위 안 아무 데나
        float slant = 25f;              // 수직에서 이만큼 기울어 떨어진다

        while (true)
        {
            for (int i = 0; i < perVolley; i++)
            {
                Vector2 at = new Vector2(Random.Range(-spawnWidth, spawnWidth), spawnHeight);

                // 아래(-90도)에서 slant만큼 틀어 비스듬히 내려보낸다
                Vector2 direction = BossAim.FromAngle(-90f + Random.Range(-slant, slant));

                Shoot(at, direction, speed, life);
            }

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 6. 피보나치 황금각 ─────────────────────────

    /// <summary>
    /// 한 발씩 쏘면서 발사 각도를 황금각 137.5077도씩 돌린다.
    /// 어떤 두 발도 같은 방향으로 겹치지 않아 해바라기 씨앗처럼 고르게 깔린다.
    ///
    /// 빈 곳이 생기지 않는 대신 어디든 비슷하게 성기다.
    /// 틈이 좁고 고르니 큰 움직임보다 잔걸음으로 버티는 패턴이다.
    /// </summary>
    private IEnumerator Pattern_6()
    {
        float goldenAngle = 137.5077f;  // 360 x (2 - 황금비). 이 각도만 겹치지 않는다
        float speed = 5f;
        float life = 6f;
        float interval = 0.05f;         // 초당 20발. 수명과 곱하면 화면에 120발

        float angle = 0f;

        while (true)
        {
            Vector2 origin = transform.position;

            Shoot(origin, BossAim.FromAngle(angle), speed, life);

            angle += goldenAngle;

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 7. 세운 원 붕괴 ─────────────────────────

    /// <summary>
    /// 원을 만들어 그 자리에 세워 두고, 네 자리에서 동시에 한 발씩 무너뜨린다.
    ///
    /// 플레이어가 선 자리가 아니라 그 둘레를 노린다. 도망칠 길을 먼저 막는 것이라
    /// 가만히 있으면 안 맞고, 급하게 움직이면 미리 막아 둔 자리로 들어가게 된다.
    /// </summary>
    private IEnumerator Pattern_7()
    {
        int count = 36;
        int arms = 4;                   // 동시에 무너지는 자리 수
        float spreadSpeed = 6f;
        float spreadLife = 2f;
        float spreadTime = 1f;          // 원이 벌어지는 시간. 이게 곧 원의 반지름
        float launchInterval = 0.5f;
        float launchSpeed = 12f;
        float launchLife = 4f;
        float leadDistance = 3f;        // 플레이어에게서 이만큼 떨어진 자리를 노린다
        float restTime = 1f;

        int armStep = count / arms;

        while (true)
        {
            List<BulletStar> ring = Spread(count, spreadSpeed, spreadLife);
            yield return new WaitForSeconds(spreadTime);

            HoldAll(ring);

            for (int i = 0; i < armStep; i++)
            {
                yield return new WaitForSeconds(launchInterval);

                for (int arm = 0; arm < arms; arm++)
                {
                    int index = i + armStep * arm;
                    if (index >= ring.Count) continue;

                    BulletStar shot = ring[index];
                    if (!BossAim.IsAlive(shot)) continue;

                    // 보스에서 이 탄을 본 방향이 곧 이 탄이 맡은 쪽이다.
                    // 그쪽으로 치우친 자리를 노리니 네 발이 서로 다른 길을 막는다.
                    Vector2 side = BossAim.Toward(transform.position, shot.transform.position);
                    Vector2 aim = PlayerPosition + side * leadDistance;

                    shot.Launch(BossAim.Toward(shot.transform.position, aim),
                                1f, launchSpeed, launchLife);
                }
            }

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 8. 안개 구름 ─────────────────────────

    /// <summary>
    /// 아주 느린 탄을 아무 방향으로나 흩뿌려 화면이 서서히 차오르게 한다.
    ///
    /// 한 발 한 발은 느려서 피하기 쉽다. 대신 사라지질 않아 설 자리가 점점 줄어든다.
    /// 빨리 끝내지 못하면 스스로 구석에 몰린다.
    /// </summary>
    private IEnumerator Pattern_8()
    {
        int perVolley = 40;
        float interval = 1f;
        float minSpeed = 1.2f;
        float maxSpeed = 2.4f;
        float life = 12f;               // 느린 만큼 오래 산다. 이게 쌓이는 양을 정한다
        float spawnRadius = 1.6f;       // 보스 둘레 이 범위에서 흩어져 나온다

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < perVolley; i++)
            {
                Vector2 offset = Random.insideUnitCircle * spawnRadius;
                Vector2 direction = BossAim.FromAngle(Random.Range(0f, 360f));

                Shoot(origin + offset, direction, Random.Range(minSpeed, maxSpeed), life);
            }

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 9. 망각의 연 ─────────────────────────

    /// <summary>
    /// 보스와 플레이어를 잇는 축을 기준으로 라그랑주 점 세 자리에 덩어리를 세우고,
    /// 자리마다 시계·반시계를 번갈아 풀어 준다. 돌면서 점점 벌어지다 사라진다.
    ///
    /// 세 덩어리가 플레이어를 둘러싸는 자리에 생긴다. 어느 쪽으로 도망쳐도
    /// 덩어리 하나를 통과해야 하고, 그 덩어리가 어느 쪽으로 도는지는 자리마다 다르다.
    /// </summary>
    private IEnumerator Pattern_9()
    {
        int perPoint = 10;
        float clusterRadius = 1.4f;     // 덩어리 하나의 크기
        float holdTime = 1.3f;          // 세워 두고 보여주는 시간
        float degreesPerSecond = 60f;
        float growthPerSecond = 2f;     // 1초에 반지름이 이만큼 커진다
        float maxRadius = 10f;          // 여기까지 벌어지면 사라진다
        float restTime = 2f;

        while (true)
        {
            Vector2 origin = transform.position;
            Vector2 toPlayer = PlayerPosition - origin;
            float axis = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;

            // 너무 붙어 있으면 세 자리가 한 점에 겹친다. 최소 거리를 둔다.
            float distance = Mathf.Max(3f, toPlayer.magnitude);

            Vector2[] points =
            {
                origin + BossAim.FromAngle(axis) * (distance * 0.5f),
                origin + BossAim.FromAngle(axis + 60f) * distance,
                origin + BossAim.FromAngle(axis - 60f) * distance,
            };

            List<BulletStar> all = new List<BulletStar>(perPoint * points.Length);

            foreach (Vector2 point in points)
                all.AddRange(RingAt(point, perPoint, clusterRadius, 0f));

            yield return new WaitForSeconds(holdTime);

            for (int i = 0; i < all.Count; i++)
            {
                if (!BossAim.IsAlive(all[i])) continue;

                // 목록에 자리 순서대로 담겼으니 몇 번째 덩어리인지 나눗셈으로 안다.
                // RingAt이 중간에 끊겼을 수 있어 마지막 자리로 묶어 둔다.
                int point = Mathf.Min(i / perPoint, points.Length - 1);
                float spin = point % 2 == 0 ? degreesPerSecond : -degreesPerSecond;

                all[i].Orbit(null, points[point], spin, growthPerSecond, maxRadius);
            }

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 10. 맞물린 고리 ─────────────────────────

    /// <summary>
    /// 보스를 중심으로 고리 여섯 줄을 세우고, 홀수 줄과 짝수 줄을 반대로 돌린다.
    /// 다 돌고 나면 전부 바깥으로 풀어 준다.
    ///
    /// 이웃한 두 줄이 반대로 도니 통로가 한자리에 머물지 않고 계속 어긋난다.
    /// 안쪽으로 파고들려면 두 줄의 틈이 겹치는 순간을 노려야 한다.
    /// </summary>
    private IEnumerator Pattern_10()
    {
        int ringCount = 6;
        int perRing = 10;
        float spacing = 2f;             // 줄 사이 거리. 가장 바깥 줄이 spacing x ringCount
        float degreesPerSecond = 22f;
        float holdTime = 0.5f;
        float spinTime = 5f;
        float releaseSpeed = 7f;
        float releaseLife = 6f;
        float restTime = 1.5f;

        while (true)
        {
            Vector2 center = transform.position;

            List<List<BulletStar>> rings = new List<List<BulletStar>>(ringCount);

            for (int ring = 0; ring < ringCount; ring++)
                rings.Add(RingAt(center, perRing, spacing * (ring + 1), 0f));

            yield return new WaitForSeconds(holdTime);

            for (int ring = 0; ring < rings.Count; ring++)
            {
                float spin = ring % 2 == 0 ? -degreesPerSecond : degreesPerSecond;

                // 중심을 보스로 넘겨 주면 보스가 걸어가도 고리가 통째로 따라간다
                foreach (BulletStar shot in rings[ring])
                    if (BossAim.IsAlive(shot)) shot.Orbit(transform, center, spin);
            }

            yield return new WaitForSeconds(spinTime);

            foreach (List<BulletStar> ring in rings)
                foreach (BulletStar shot in ring)
                    if (BossAim.IsAlive(shot))
                        shot.Launch(BossAim.Toward(transform.position, shot.transform.position),
                                    1f, releaseSpeed, releaseLife);

            yield return new WaitForSeconds(restTime);
        }
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>
    /// 탄 한 발. 바로 직진으로 나간다.
    /// speed나 life에 0을 주면 그 값만 탄 프리팹에 설정된 것을 쓴다.
    /// prefab을 비워 두면 기본 탄으로 나간다.
    /// </summary>
    private BulletStar Shoot(Vector2 position, Vector2 direction, float speed, float life,
                             GameObject prefab = null)
    {
        if (prefab == null) prefab = bullet;

        if (prefab == null)
        {
            Debug.LogError("[VamStar] 탄 프리팹이 비어 있다.", this);
            return null;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(prefab, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return null;

        BulletStar instance = spawned.GetComponent<BulletStar>();

        // 프리팹에 BulletStar가 없으면 세우지도 돌리지도 못한다.
        // 그냥 두면 명령을 못 받은 탄이 제자리에 영원히 남는다.
        if (instance == null)
        {
            Debug.LogError($"[VamStar] {prefab.name}에 BulletStar가 없다.", prefab);
            VamPoolManager.Instance?.Despawn(spawned);
            return null;
        }

        instance.Launch(direction, 1f, speed, life);

        return instance;
    }

    /// <summary>지금 자리에서 사방으로 count발을 고르게 뿌리고 그 목록을 돌려준다.</summary>
    private List<BulletStar> Spread(int count, float speed, float life, float angleOffset = 0f)
    {
        float spawnRadius = 0.6f;   // 보스 중심에서 이만큼 떨어진 자리에 생긴다. 몸통에 겹쳐 보이지 않게

        List<BulletStar> spawnedBullets = new List<BulletStar>(count);

        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            BulletStar spawned = Shoot(origin + direction * spawnRadius, direction, speed, life);
            if (spawned == null) return spawnedBullets;

            spawnedBullets.Add(spawned);
        }

        return spawnedBullets;
    }

    /// <summary>
    /// center 주위 반지름 radius에 탄을 고리로 늘어놓고 그 자리에 세운다.
    /// prefab을 비워 두면 기본 탄으로 깐다.
    /// </summary>
    private List<BulletStar> RingAt(Vector2 center, int count, float radius, float angleOffset,
                                    GameObject prefab = null)
    {
        List<BulletStar> spawnedBullets = new List<BulletStar>(count);
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            // 바로 세울 거라 수명이 흐르지 않는다. 풀어 줄 때 Launch에서 정해진다.
            BulletStar spawned = Shoot(center + direction * radius, direction, 0f, 0f, prefab);
            if (spawned == null) return spawnedBullets;

            spawned.Hold();
            spawnedBullets.Add(spawned);
        }

        return spawnedBullets;
    }

    /// <summary>퍼지던 탄을 그 자리에 세운다. 세운 동안은 수명이 흐르지 않는다.</summary>
    private static void HoldAll(List<BulletStar> bullets)
    {
        foreach (BulletStar held in bullets)
            if (BossAim.IsAlive(held)) held.Hold();
    }

    /// <summary>
    /// 탄 하나와 꺼낼 때의 일련번호.
    ///
    /// 풀은 꺼진 탄을 곧바로 다시 내준다. 그래서 탄을 들고 있다가 나중에 명령하는 쪽은
    /// "살아 있나"만 봐서는 안 된다. 그 사이 남의 탄이 되어 있을 수 있다.
    /// </summary>
    private readonly struct Tracked
    {
        public readonly BulletStar Bullet;
        private readonly int _serial;

        public Tracked(BulletStar bullet)
        {
            Bullet = bullet;
            _serial = bullet.Serial;
        }

        public bool Alive => BossAim.IsAlive(Bullet) && Bullet.Serial == _serial;
    }

    /// <summary>플레이어 자리. 없으면 보스 자리.</summary>
    private Vector2 PlayerPosition => BossAim.PlayerPosition(transform.position);

}