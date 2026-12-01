using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 스타사파이어. VamStar의 약화판이다.
/// 기절, 사격 제어, 페이즈 따라가기는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 셋(SunnyFace, LunaFace, StarFace)이 한꺼번에 나오므로 하나하나는 쉬워야 한다.
/// 그래서 원본 패턴 중 맵 전체를 덮거나, 화면에 탄이 쌓이거나, 플레이어를 둘러싸는 것은 빼고,
/// 남긴 것도 탄 수를 절반 정도로 줄였다.
///
///   0 은하 나선       VamStar 0번. 한 묶음 6발 → 3발
///   1 혜성 꼬리       VamStar 1번. 핵 3 → 2, 꼬리 간격 두 배
///   2 궤도 위성       VamStar 2번. 위성 4 → 2, 조각 8 → 4
///   3 분열 소용돌이    VamStar 4번. 씨앗 20 → 10, 조각 3~5 → 2~3
///   4 맞물린 고리      VamStar 10번. 고리 6줄 x 10발 → 3줄 x 6발
///
///   뺀 것: 3번(사인파 행진)·5번(유성우) 맵 전체를 쓴다,
///          6번(황금각) 0번 은하 나선과 성격이 겹친다,
///          7번(세운 원 붕괴)·9번(망각의 연) 플레이어 둘레를 막는다,
///          8번(안개 구름) 화면에 탄이 계속 쌓인다
///
/// 이동은 VamStar와 같다. 플레이어와 거리를 벌린 채 그 둘레를 돈다.
/// </summary>
public class StarFace : KogasaFace
{
    [Header("탄")]
    [Tooltip("VamStar와 같은 탄을 넣는다. BulletStar가 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Tooltip("패턴 2의 위성. 스프라이트만 다른 프리팹을 넣는다. 비우면 기본 탄으로 나간다.")]
    [SerializeField] private GameObject satelliteBullet;

    [Tooltip("패턴 3의 씨앗. 터지면 기본 탄으로 갈라진다. 비우면 기본 탄으로 나간다.")]
    [SerializeField] private GameObject seedBullet;

    [Header("이동")]
    [Tooltip("초당 이동 거리. 플레이어 5보다 느려 따라잡을 수는 있다.")]
    [SerializeField] private float moveSpeed = 3.5f;

    [Tooltip("플레이어와 이만큼 떨어져 있으려 한다.")]
    [SerializeField] private float keepDistance = 11f;

    [Tooltip("돌아다닐 수 있는 한계. 맵 벽이 여기다.")]
    [SerializeField] private float bound = 17f;

    /// <summary>탄이 생기는 자리가 중심에서 떨어진 거리. 몸통에 겹쳐 보이지 않게.</summary>
    private const float SpawnRadius = 0.6f;

    /// <summary>1이면 반시계, -1이면 시계. 벽에 눌릴 때마다 뒤집힌다.</summary>
    private float _spin = 1f;

    // 한 바퀴 동안 명령할 탄을 담아 두는 목록들. 패턴은 한 번에 하나만 돌고,
    // 바퀴가 끝나면 앞 바퀴 탄에는 더 명령하지 않으니 비워 가며 다시 쓴다.
    private readonly List<BulletStar> _batch = new List<BulletStar>(8);
    private readonly List<Tracked> _tracked = new List<Tracked>(16);
    private readonly List<Vector2> _points = new List<Vector2>(16);
    private readonly List<float> _speeds = new List<float>(16);

    protected override IEnumerator Pattern(int index)
    {
        switch (index)
        {
            case 0: return Pattern_0();
            case 1: return Pattern_1();
            case 2: return Pattern_2();
            case 3: return Pattern_3();
            default: return Pattern_4();
        }
    }

    /// <summary>
    /// 세워 두거나 궤도를 돌던 탄은 수명이 멈춰 있어 스스로 사라지지 않는다.
    /// 이 싸움에서 BulletStar를 쓰는 건 StarFace뿐이라 전부 치워도 된다.
    /// </summary>
    protected override void ReleaseHeldBullets()
    {
        BulletStar.ReleaseAllManaged();

        _batch.Clear();
        _tracked.Clear();
        _points.Clear();
        _speeds.Clear();
    }

    // ───────────────────────── 0. 은하 나선 ─────────────────────────

    /// <summary>
    /// VamStar 0번. 한 묶음씩 내보내며 기준 각도를 돌리고, 몇 묶음마다 회전 방향을 뒤집는다.
    /// 묶음을 세 발로 줄여 팔 사이가 120도로 넓다.
    /// </summary>
    private IEnumerator Pattern_0()
    {
        int arms = 3;                   // 원본 6
        float speed = 4.5f;             // 원본 5
        float life = 5f;                // 원본 6
        int volleys = 5;
        float stepAngle = 25f;
        float volleyInterval = 0.15f;   // 원본 0.12
        float volleyRest = 1.2f;        // 원본 0.8

        float baseAngle = Random.Range(0f, 360f);
        float spin = 1f;
        WaitForSeconds waitVolley = new WaitForSeconds(volleyInterval);
        WaitForSeconds waitRest = new WaitForSeconds(volleyRest);

        while (true)
        {
            for (int v = 0; v < volleys; v++)
            {
                Spread(arms, speed, life, baseAngle);
                baseAngle += stepAngle * spin;

                yield return waitVolley;
            }

            spin = -spin;

            yield return waitRest;
        }
    }

    // ───────────────────────── 1. 혜성 꼬리 ─────────────────────────

    /// <summary>
    /// VamStar 1번. 플레이어를 향해 핵을 쏘고, 핵이 지나간 자리 양옆으로 잔해를 뿜는다.
    /// 핵 수를 줄이고 잔해 간격을 두 배로 벌려 꼬리 벽에 빈틈이 생긴다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        float headSpeed = 6f;           // 원본 11
        float headLife = 3f;
        int heads = 2;                  // 원본 3
        float headInterval = 0.9f;      // 원본 0.7
        float headRest = 2f;            // 원본 1.6

        WaitForSeconds waitHead = new WaitForSeconds(headInterval);
        WaitForSeconds waitRest = new WaitForSeconds(headRest);

        while (true)
        {
            for (int i = 0; i < heads; i++)
            {
                Vector2 origin = transform.position;

                BulletStar head = Shoot(origin, BossAim.Toward(origin, PlayerPosition),
                                        headSpeed, headLife);

                // 꼬리는 핵과 따로 돈다. 핵이 사라지면 저절로 끝나고,
                // 사격을 멈출 때는 StopAllCoroutines에 같이 끊긴다.
                if (head != null) StartCoroutine(CometTail(new Tracked(head)));

                yield return waitHead;
            }

            yield return waitRest;
        }
    }

    private IEnumerator CometTail(Tracked head)
    {
        float interval = 0.24f;         // 원본 0.12. 잔해 수가 절반
        float life = 3f;                // 원본 4. 꼬리 벽이 덜 자란다

        WaitForSeconds wait = new WaitForSeconds(interval);

        // 핵이 풀로 돌아가 다른 탄으로 다시 나오면 남의 탄을 따라다니게 된다. Tracked가 그걸 거른다.
        while (head.Alive)
        {
            Vector2 forward = head.Bullet.transform.right;
            Vector2 side = new Vector2(-forward.y, forward.x);
            Vector2 at = head.Bullet.transform.position;

            Shoot(at, side, 1.5f, life);
            Shoot(at, -side, 1.5f, life);

            yield return wait;
        }
    }

    // ───────────────────────── 2. 궤도 위성 ─────────────────────────

    /// <summary>
    /// VamStar 2번. 위성이 스타를 돌다가 터져 조각을 사방으로 뿌리고,
    /// 조각은 퍼져 있다가 제가 나온 자리로 되돌아온다.
    /// 나갈 때와 들어올 때 안전한 쪽이 반대라 한 자리에 눌러앉을 수 없다.
    ///
    /// 스타는 플레이어와 11칸 떨어져 있으려 하므로 반지름 5짜리 궤도는 플레이어에게 닿지 않는다.
    /// 위협이 되는 건 터져 나온 조각이다. 위성과 조각을 모두 절반으로 줄였다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        int satellites = 4;             // 원본 4
        float radius = 5f;              // 원본 6
        float degreesPerSecond = 50f;   // 원본 60
        float orbitTime = 1.6f;
        int shardCount = 4;             // 원본 8
        float shardSpeed = 3.5f;        // 원본 4
        float scatterTime = 2f;
        float gatherTime = 1.4f;        // 원본 1.2. 돌아오는 속도가 조금 느려진다
        float cycleRest = 1f;           // 원본 0.5

        float returnSpeed = shardSpeed * scatterTime / gatherTime;
        float angle = Random.Range(0f, 360f);

        WaitForSeconds waitOrbit = new WaitForSeconds(orbitTime);
        WaitForSeconds waitScatter = new WaitForSeconds(scatterTime);
        WaitForSeconds waitGather = new WaitForSeconds(gatherTime + cycleRest);

        while (true)
        {
            Vector2 center = transform.position;

            RingAt(center, satellites, radius, angle, _batch, satelliteBullet);

            foreach (BulletStar satellite in _batch)
                if (BossAim.IsAlive(satellite)) satellite.Orbit(transform, center, degreesPerSecond);

            yield return waitOrbit;

            angle += degreesPerSecond * orbitTime;

            // 위성이 터진다. 조각마다 돌아올 자리(터진 지점)를 나란히 기억해 둔다.
            _tracked.Clear();
            _points.Clear();

            foreach (BulletStar satellite in _batch)
            {
                if (!BossAim.IsAlive(satellite)) continue;

                Vector2 at = satellite.transform.position;

                // 위성마다 조각 방향을 틀어 두 위성의 조각이 같은 길로 나가지 않게 한다
                float offset = Random.Range(0f, 360f);

                for (int i = 0; i < shardCount; i++)
                {
                    BulletStar shard = Shoot(at, BossAim.FromAngle(offset + 360f / shardCount * i),
                                             shardSpeed, scatterTime + gatherTime);
                    if (shard == null) continue;

                    _tracked.Add(new Tracked(shard));
                    _points.Add(at);
                }

                VamPoolManager.Instance?.Despawn(satellite.gameObject);
            }

            yield return waitScatter;

            // 제가 나온 자리로 돌아간다. 수명을 딱 맞춰 두면 닿는 순간 사라진다.
            for (int i = 0; i < _tracked.Count; i++)
            {
                if (!_tracked[i].Alive) continue;

                BulletStar shard = _tracked[i].Bullet;
                shard.Launch(BossAim.Toward(shard.transform.position, _points[i]), 1f, returnSpeed, gatherTime);
            }

            yield return waitGather;
        }
    }

    // ───────────────────────── 3. 분열 소용돌이 ─────────────────────────

    /// <summary>
    /// VamStar 4번. 흩뿌린 씨앗이 잠깐 날아가다 제자리에서 몇 갈래로 터진다.
    /// 씨앗도 조각도 줄여서 터진 뒤에도 빠져나갈 길이 남는다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        int seeds = 10;                 // 원본 20
        float minSpeed = 2.5f;
        float maxSpeed = 4.5f;          // 원본 5
        float splitDelay = 2f;
        int minSplit = 2;               // 원본 3
        int maxSplit = 3;               // 원본 5
        float splitSpeedScale = 1.1f;   // 원본 1.2
        float splitLife = 2.5f;         // 원본 3
        float splitRest = 2.2f;         // 원본 1.8

        WaitForSeconds waitSplit = new WaitForSeconds(splitDelay);
        WaitForSeconds waitRest = new WaitForSeconds(splitRest);

        while (true)
        {
            Vector2 origin = transform.position;

            // 씨앗은 날아가는 동안 맞아서 풀로 돌아갈 수 있다. 일련번호로 제 씨앗인지 확인한다.
            _tracked.Clear();
            _speeds.Clear();

            for (int i = 0; i < seeds; i++)
            {
                float speed = Random.Range(minSpeed, maxSpeed);
                Vector2 direction = BossAim.FromAngle(Random.Range(0f, 360f));

                BulletStar seed = Shoot(origin, direction, speed, splitDelay * 2f, seedBullet);
                if (seed == null) break;

                _tracked.Add(new Tracked(seed));
                _speeds.Add(speed);
            }

            yield return waitSplit;

            for (int i = 0; i < _tracked.Count; i++)
            {
                if (!_tracked[i].Alive) continue;

                Vector2 at = _tracked[i].Bullet.transform.position;
                int pieces = Random.Range(minSplit, maxSplit + 1);
                float offset = Random.Range(0f, 360f);

                for (int p = 0; p < pieces; p++)
                    Shoot(at, BossAim.FromAngle(offset + 360f / pieces * p),
                          _speeds[i] * splitSpeedScale, splitLife);

                VamPoolManager.Instance?.Despawn(_tracked[i].Bullet.gameObject);
            }

            yield return waitRest;
        }
    }

    // ───────────────────────── 4. 맞물린 고리 ─────────────────────────

    /// <summary>
    /// VamStar 10번. 스타를 중심으로 고리 몇 줄을 세우고, 이웃한 줄을 서로 반대로 돌린다.
    /// 다 돌고 나면 전부 바깥으로 풀어 준다.
    ///
    /// 고리가 스타를 따라다니니 스타 근처로 파고들 때만 위험하다.
    /// 원본은 6줄 x 10발이라 사실상 벽이었다. 3줄 x 6발이면 줄 사이가 60도씩 비어 있다.
    /// </summary>
    private IEnumerator Pattern_4()
    {
        int ringCount = 3;              // 원본 6
        int perRing = 6;                // 원본 10
        float spacing = 2f;             // 가장 바깥 줄 반지름이 spacing x ringCount
        float degreesPerSecond = 22f;
        float holdTime = 0.6f;          // 원본 0.5
        float spinTime = 4f;            // 원본 5
        float releaseSpeed = 5.5f;      // 원본 7
        float releaseLife = 5f;         // 원본 6
        float ringRest = 2f;            // 원본 1.5

        // 줄마다 반 칸씩 틀어 놓는다. 같은 방향으로 겹쳐 있으면 통로가 한 줄로 뻥 뚫린다.
        float halfStep = 360f / perRing * 0.5f;

        // 줄마다 목록 하나. 패턴을 시작할 때 한 번만 만들고 바퀴마다 비워 쓴다.
        List<BulletStar>[] rings = new List<BulletStar>[ringCount];
        for (int ring = 0; ring < ringCount; ring++) rings[ring] = new List<BulletStar>(perRing);

        WaitForSeconds waitHold = new WaitForSeconds(holdTime);
        WaitForSeconds waitSpin = new WaitForSeconds(spinTime);
        WaitForSeconds waitRest = new WaitForSeconds(ringRest);

        while (true)
        {
            Vector2 center = transform.position;

            for (int ring = 0; ring < ringCount; ring++)
                RingAt(center, perRing, spacing * (ring + 1), ring * halfStep, rings[ring]);

            yield return waitHold;

            for (int ring = 0; ring < ringCount; ring++)
            {
                float spin = ring % 2 == 0 ? -degreesPerSecond : degreesPerSecond;

                // 중심을 스타로 넘겨 주면 스타가 움직여도 고리가 통째로 따라간다
                foreach (BulletStar shot in rings[ring])
                    if (BossAim.IsAlive(shot)) shot.Orbit(transform, center, spin);
            }

            yield return waitSpin;

            Vector2 from = transform.position;

            foreach (List<BulletStar> ring in rings)
                foreach (BulletStar shot in ring)
                    if (BossAim.IsAlive(shot))
                        shot.Launch(BossAim.Toward(from, shot.transform.position), 1f, releaseSpeed, releaseLife);

            yield return waitRest;
        }
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>
    /// VamStar와 같다. 플레이어에게서 keepDistance만큼 떨어진 자리를 지키면서 그 둘레를 돈다.
    /// 멀어지는 힘과 도는 힘을 같이 줘서, 거리가 맞아도 멈추지 않는다.
    /// 벽에 눌려 못 움직이면 도는 방향을 뒤집는다.
    /// </summary>
    protected override void Move()
    {
        float turnBias = 1.2f;      // 도는 힘. 멀어지는 힘보다 크게 둬야 거리가 맞아도 계속 움직인다

        Vector2 here = transform.position;
        Vector2 away = here - PlayerPosition;

        float distance = away.magnitude;
        Vector2 outward = distance > 0.01f ? away / distance : Vector2.right;
        Vector2 side = new Vector2(-outward.y, outward.x) * _spin;

        float radial = Mathf.Clamp((keepDistance - distance) / keepDistance, -1f, 1f);

        float step = moveSpeed * Time.deltaTime;
        Vector2 next = here + (outward * radial + side * turnBias).normalized * step;

        next.x = Mathf.Clamp(next.x, -bound, bound);
        next.y = Mathf.Clamp(next.y, -bound, bound);

        // 실제로 간 거리가 가려던 거리의 30%도 안 되면 벽에 눌린 것이다
        if ((next - here).sqrMagnitude < step * step * 0.09f) _spin = -_spin;

        transform.position = next;
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>
    /// 탄 한 발. 바로 직진으로 나간다. speed나 life에 0을 주면 프리팹 값을 쓴다.
    /// prefab을 비워 두면 기본 탄으로 나간다.
    /// </summary>
    private BulletStar Shoot(Vector2 position, Vector2 direction, float speed, float life,
                             GameObject prefab = null)
    {
        if (prefab == null) prefab = bullet;

        if (prefab == null)
        {
            Debug.LogError("[StarFace] 탄 프리팹이 비어 있다.", this);
            return null;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(prefab, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return null;

        if (!spawned.TryGetComponent(out BulletStar instance))
        {
            Debug.LogError($"[StarFace] {prefab.name}에 BulletStar가 없다.", prefab);
            VamPoolManager.Instance?.Despawn(spawned);
            return null;
        }

        instance.Launch(direction, 1f, speed, life);

        return instance;
    }

    /// <summary>지금 자리에서 사방으로 count발을 고르게 뿌린다. 쏘고 잊는 탄이라 목록을 만들지 않는다.</summary>
    private void Spread(int count, float speed, float life, float angleOffset)
    {
        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            if (Shoot(origin + direction * SpawnRadius, direction, speed, life) == null) return;
        }
    }

    /// <summary>
    /// center 주위 반지름 radius에 탄을 고리로 늘어놓고 그 자리에 세운다. 세운 탄을 into에 담는다.
    /// prefab을 비워 두면 기본 탄으로 깐다.
    /// </summary>
    private void RingAt(Vector2 center, int count, float radius, float angleOffset, List<BulletStar> into,
                        GameObject prefab = null)
    {
        into.Clear();

        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            // 바로 세울 거라 수명이 흐르지 않는다. 풀어 줄 때 Launch에서 정해진다.
            BulletStar spawned = Shoot(center + direction * radius, direction, 0f, 0f, prefab);
            if (spawned == null) return;

            spawned.Hold();
            into.Add(spawned);
        }
    }

    /// <summary>
    /// 탄 하나와 꺼낼 때의 일련번호.
    /// 풀은 꺼진 탄을 곧바로 다시 내준다. 들고 있다가 나중에 명령할 때 남의 탄에 명령하지 않게.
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
}