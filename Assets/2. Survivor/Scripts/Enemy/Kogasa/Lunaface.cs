using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 루나차일드. VamLuna의 약화판이다.
/// 기절, 사격 제어, 페이즈 따라가기는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 셋(SunnyFace, LunaFace, StarFace)이 한꺼번에 나오므로 하나하나는 쉬워야 한다.
/// 그래서 원본 패턴 중 맵 전체를 쓰는 것은 빼고, 남긴 것도 탄 수를 절반 정도로 줄였다.
///
///   0 나선 은하         VamLuna 0번. 발사 간격을 두 배로
///   1 벌어지는 고리      VamLuna 1번. 8발 → 4발
///   2 되돌아오는 파도    VamLuna 2번. 10발 → 5발
///   3 숨쉬는 고리        VamLuna 4번. 24발 → 12발, 틈 1칸 → 2칸
///   4 달무리 섬광        VamLuna 5번. 예고 16 → 8, 본탄 32 → 16
///
///   뺀 것: 상시 포위 사격(맵 가장자리 여덟 곳에서 저격), 3번(경사 격자, 맵 끝에서 끝까지 쓸고 간다)
///
/// 이동은 VamLuna와 같다. 플레이어 쪽으로 천천히 걸어온다.
/// </summary>
public class LunaFace : KogasaFace
{
    [Header("탄")]
    [Tooltip("VamLuna와 같은 탄을 넣는다. BulletLuna가 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Header("이동")]
    [Tooltip("초당 이동 거리. 플레이어가 걸어서 떼어낼 수 있을 만큼 느리게.")]
    [SerializeField] private float moveSpeed = 1.2f;

    /// <summary>탄이 생기는 자리가 중심에서 떨어진 거리. 몸통에 겹쳐 보이지 않게.</summary>
    private const float SpawnRadius = 0.6f;

    /// <summary>
    /// 한 바퀴 동안 명령할 탄을 담아 두는 목록. 패턴은 한 번에 하나만 돌고,
    /// 바퀴가 끝나면 앞 바퀴 탄에는 더 명령하지 않으니 하나를 계속 비워 가며 쓴다.
    /// </summary>
    private readonly List<BulletLuna> _batch = new List<BulletLuna>(16);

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
    /// 이 싸움에서 BulletLuna를 쓰는 건 LunaFace뿐이라 전부 치워도 된다.
    /// </summary>
    protected override void ReleaseHeldBullets()
    {
        BulletLuna.ReleaseAllManaged();
        _batch.Clear();
    }

    // ───────────────────────── 0. 나선 은하 ─────────────────────────

    /// <summary>
    /// VamLuna 0번. 세 갈래로 계속 쏘면서 발사 각도를 돌린다.
    /// 발사 간격을 두 배로 늘려 탄 수를 절반으로 줄였다.
    /// 대신 한 번에 도는 각도도 두 배로 해서 팔이 도는 빠르기는 원본과 같다.
    /// </summary>
    private IEnumerator Pattern_0()
    {
        int arms = 3;
        float speed = 5f;           // 원본 6
        float life = 4f;
        float interval = 0.5f;     // 원본 0.07
        float spinPerShot = 8f;     // 원본 4. 간격이 두 배라 같이 두 배

        float offset = Random.Range(0f, 360f);
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            Spread(arms, speed, life, offset);
            offset += spinPerShot;

            yield return wait;
        }
    }

    // ───────────────────────── 1. 벌어지는 고리 ─────────────────────────

    /// <summary>
    /// VamLuna 1번. 네 발을 내보내 잠깐 세워 두고, 루나를 중심으로 돌리면서 천천히 벌린다.
    ///
    /// 중심이 루나를 따라다닌다. 루나는 플레이어 쪽으로 걸어오니
    /// 도는 고리가 통째로 다가와 쓸고 지나간다.
    /// 원본은 여덟 발이라 루나 주변이 늘 덮여 있었다. 네 발이면 90도씩 비어 붙어서 때릴 수 있다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        int count = 4;                  // 원본 8
        float spreadSpeed = 7f;
        float life = 2f;                // 퍼지는 동안만 쓰인다. 세우면 수명이 멈추고 maxRadius가 끝을 정한다
        float spreadTime = 0.2f;        // 이게 고리의 시작 반지름
        float pauseTime = 0.5f;         // 원본 0.4
        float turnTime = 7f;            // 원본 6. 한 바퀴 도는 시간
        float growthPerSecond = 1.8f;   // 원본 2
        float maxRadius = 10f;          // 원본 12
        float ringRest = 1.6f;          // 고리와 고리 사이. 원본 2에서 줄인 대신 탄이 절반

        float degreesPerSecond = 360f / turnTime;
        WaitForSeconds waitSpread = new WaitForSeconds(spreadTime);
        WaitForSeconds waitPause = new WaitForSeconds(pauseTime);
        WaitForSeconds waitRest = new WaitForSeconds(ringRest);

        while (true)
        {
            Spread(count, spreadSpeed, life, Random.Range(0f, 360f), _batch);
            yield return waitSpread;

            HoldAll(_batch);
            yield return waitPause;

            // 돌고 벌어지다 maxRadius에서 저절로 사라진다. 따로 풀어 줄 필요가 없다.
            foreach (BulletLuna arm in _batch)
                if (BossAim.IsAlive(arm))
                    arm.Orbit(transform, transform.position, degreesPerSecond, growthPerSecond, maxRadius);

            yield return waitRest;
        }
    }

    // ───────────────────────── 2. 되돌아오는 파도 ─────────────────────────

    /// <summary>
    /// VamLuna 2번. 나갔다 → 멈췄다 → 루나 쪽으로 돌아와 → 지나쳐 퍼진다.
    ///
    /// 원본은 파도를 따로 도는 코루틴으로 띄웠다. 여기선 한 파도를 끝까지 보내고 나서
    /// 다음 파도를 낸다. 코루틴 하나로 끝나야 사격을 멈출 때 딸린 것까지 신경 쓸 일이 없다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        int count = 5;              // 원본 10. 72도 간격
        float outSpeed = 4f;
        float backSpeed = 6f;       // 원본 7
        float outLife = 2f;
        float backLife = 3f;
        float outTime = 0.75f;
        float stopTime = 0.6f;      // 원본 0.5. 돌아오기 전에 볼 틈을 조금 더
        float waveRest = 0.8f;      // 파도와 파도 사이

        float offset = Random.Range(0f, 360f);
        WaitForSeconds waitOut = new WaitForSeconds(outTime);
        WaitForSeconds waitStop = new WaitForSeconds(stopTime);
        WaitForSeconds waitRest = new WaitForSeconds(waveRest);

        while (true)
        {
            Spread(count, outSpeed, outLife, offset, _batch);
            yield return waitOut;

            HoldAll(_batch);
            yield return waitStop;

            Vector2 target = transform.position;

            foreach (BulletLuna back in _batch)
                if (BossAim.IsAlive(back))
                    back.Launch(BossAim.Toward(back.transform.position, target), 1f, backSpeed, backLife);

            // 다음 파도는 반 칸 틀어 앞 파도와 길이 겹치지 않게
            offset += 360f / count * 0.5f;

            yield return waitRest;
        }
    }

    // ───────────────────────── 3. 숨쉬는 고리 ─────────────────────────

    /// <summary>
    /// VamLuna 4번. 틈 하나가 빈 고리가 루나를 따라다니며 벌어졌다 오므라들고, 다 숨쉬면 바깥으로 터진다.
    ///
    /// 원본은 24발에 틈 한 칸(15도)이라 그 바늘구멍으로만 빠져나가야 했다.
    /// 여기선 12발이라 벌어졌을 때는 탄 사이로도 지나갈 수 있고, 틈은 두 칸(60도)이다.
    /// 벌어지는 속도는 원본처럼 플레이어(5)보다 느리게 둔다. 물러나서 피할 수 있어야 한다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        int count = 12;                 // 원본 24. 30도 간격
        int gapWidth = 2;               // 원본 1. 두 칸이면 60도
        float minRadius = 1.7f;
        float maxRadius = 7f;           // 원본 8
        float pulseTime = 1.4f;         // 원본 1. 초당 약 3.8칸으로 벌어진다
        int pulses = 2;
        float degreesPerSecond = 30f;   // 원본 40
        float releaseSpeed = 6.5f;      // 원본 9
        float releaseLife = 3f;         // 원본 4
        float ringRest = 1.8f;          // 원본 1.2

        float radialSpeed = (maxRadius - minRadius) / pulseTime;
        WaitForSeconds waitPulse = new WaitForSeconds(pulseTime);
        WaitForSeconds waitRest = new WaitForSeconds(ringRest);

        while (true)
        {
            RingAt(transform.position, count, minRadius, Random.Range(0f, 360f), _batch,
                   Random.Range(0, count), gapWidth);

            for (int step = 0; step < pulses * 2; step++)
            {
                // 짝수 걸음은 벌어지고 홀수 걸음은 오므라든다
                float radial = step % 2 == 0 ? radialSpeed : -radialSpeed;

                foreach (BulletLuna shot in _batch)
                    if (BossAim.IsAlive(shot))
                        shot.Orbit(transform, transform.position, degreesPerSecond, radial);

                yield return waitPulse;
            }

            // 다 숨쉬고 나면 바깥으로 터뜨린다
            Vector2 center = transform.position;

            foreach (BulletLuna shot in _batch)
                if (BossAim.IsAlive(shot))
                    shot.Launch(BossAim.Toward(center, shot.transform.position),
                                1f, releaseSpeed, releaseLife);

            yield return waitRest;
        }
    }

    // ───────────────────────── 4. 달무리 섬광 ─────────────────────────

    /// <summary>
    /// VamLuna 5번. 느린 예고 고리를 먼저 깔고, 그 틈 사이로 빠른 탄을 터뜨린다.
    /// 예고 고리가 안전 지대를 알려준다.
    /// </summary>
    private IEnumerator Pattern_4()
    {
        int telegraphCount = 8;         // 원본 16
        float telegraphSpeed = 1.5f;
        float telegraphLife = 8f;       // 원본 15. 셋이 겹치니 화면에 오래 남지 않게
        float telegraphTime = 1.1f;
        int burstCount = 16;            // 원본 32
        float burstSpeed = 6.5f;        // 원본 7.5
        float burstLife = 2.5f;
        float burstRest = 2f;           // 원본 1.6

        float offset = Random.Range(0f, 360f);
        WaitForSeconds waitTelegraph = new WaitForSeconds(telegraphTime);
        WaitForSeconds waitRest = new WaitForSeconds(burstRest);

        while (true)
        {
            Spread(telegraphCount, telegraphSpeed, telegraphLife, offset);
            yield return waitTelegraph;

            // 예고 고리의 탄 사이로 지나가게 반 칸 틀어서 터뜨린다
            Spread(burstCount, burstSpeed, burstLife, offset + 360f / telegraphCount * 0.5f);

            offset += 11f;

            yield return waitRest;
        }
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>VamLuna와 같다. 플레이어 쪽으로 천천히 다가간다.</summary>
    protected override void Move()
    {
        transform.position = Vector2.MoveTowards(
            transform.position, PlayerPosition, moveSpeed * Time.deltaTime);
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>탄 한 발. 바로 직진으로 나간다. speed나 life에 0을 주면 프리팹 값을 쓴다.</summary>
    private BulletLuna Shoot(Vector2 position, Vector2 direction, float speed, float life)
    {
        if (bullet == null)
        {
            Debug.LogError("[LunaFace] 탄 프리팹이 비어 있다.", this);
            return null;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(bullet, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return null;

        // 프리팹에 BulletLuna가 없으면 세우지도 돌리지도 못한다
        if (!spawned.TryGetComponent(out BulletLuna instance))
        {
            Debug.LogError($"[LunaFace] {bullet.name}에 BulletLuna가 없다.", bullet);
            VamPoolManager.Instance?.Despawn(spawned);
            return null;
        }

        instance.Launch(direction, 1f, speed, life);

        return instance;
    }

    /// <summary>
    /// 지금 자리에서 사방으로 count발을 고르게 뿌린다.
    /// 나중에 명령할 탄이면 into를 넘긴다. 비우고 나서 이번에 쏜 탄으로 채운다.
    /// 쏘고 잊을 탄이면 비워 둔다. 목록을 만들 필요가 없다.
    /// </summary>
    private void Spread(int count, float speed, float life, float angleOffset, List<BulletLuna> into = null)
    {
        into?.Clear();

        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            BulletLuna spawned = Shoot(origin + direction * SpawnRadius, direction, speed, life);
            if (spawned == null) return;

            into?.Add(spawned);
        }
    }

    /// <summary>
    /// center 주위 반지름 radius에 탄을 고리로 늘어놓고 그 자리에 세운다. 세운 탄을 into에 담는다.
    /// gapWidth가 0보다 크면 gapStart부터 그만큼을 비워 안전 지대를 만든다.
    /// </summary>
    private void RingAt(Vector2 center, int count, float radius, float angleOffset, List<BulletLuna> into,
                        int gapStart = 0, int gapWidth = 0)
    {
        into.Clear();

        float turn = 360f / count;

        for (int i = 0; i < count; i++)
        {
            // 한 바퀴를 넘어가도 이어지게 나머지 연산으로 거리를 센다
            if (gapWidth > 0 && (i - gapStart + count) % count < gapWidth) continue;

            Vector2 direction = BossAim.FromAngle(angleOffset + turn * i);

            // 바로 세울 거라 수명이 흐르지 않는다. 풀어 줄 때 Launch에서 정해진다.
            BulletLuna spawned = Shoot(center + direction * radius, direction, 0f, 0f);
            if (spawned == null) return;

            spawned.Hold();
            into.Add(spawned);
        }
    }

    private static void HoldAll(List<BulletLuna> bullets)
    {
        foreach (BulletLuna held in bullets)
            if (BossAim.IsAlive(held)) held.Hold();
    }
}