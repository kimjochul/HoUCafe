using System.Collections;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 서니밀크. VamSunny의 약화판이다.
/// 기절, 사격 제어, 페이즈 따라가기는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 셋(SunnyFace, LunaFace, StarFace)이 한꺼번에 나오므로 하나하나는 쉬워야 한다.
/// 그래서 원본 패턴 중 쉬지 않고 길을 막는 것은 빼고, 남긴 것도 탄 수를 절반 정도로 줄였다.
///
///   0 원형 확산          VamSunny 0번. 24발 → 12발
///   1 속도가 제각각인 원   VamSunny 1번. 36발 → 18발, 속도 범위 3~9 → 3~6
///   2 틈 있는 원         VamSunny 3번. 36발 → 18발, 틈 각도는 그대로 40도
///   3 조준 부채          VamSunny 4번. 쉬지 않던 샷건을 띄엄띄엄, 섞이는 원형도 절반
///   4 양방향 나선        VamSunny 5번. 네 줄기 → 두 줄기, 발사 간격 두 배
///
///   뺀 것: 2번(회전 십자가 쉬지 않고 돌며 벽에 기둥을 계속 세운다)
///
/// 이동은 VamSunny와 같다. 범위 안을 아무 데나 골라 돌아다닌다.
/// 서니 탄은 세워 두지 않으므로 사격을 멈출 때 치울 탄이 없다.
/// </summary>
public class SunnyFace : KogasaFace
{
    [Header("탄")]
    [Tooltip("VamSunny와 같은 탄을 넣는다. Bullet이 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Header("이동")]
    [Tooltip("돌아다닐 범위의 한쪽 끝.")]
    [SerializeField] private Vector2 areaMin = new Vector2(-17f, -17f);

    [Tooltip("돌아다닐 범위의 반대쪽 끝.")]
    [SerializeField] private Vector2 areaMax = new Vector2(17f, 17f);

    [Tooltip("초당 이동 거리.")]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("목표에 이만큼 가까워지면 다음 목표를 새로 고른다.")]
    [SerializeField] private float arriveDistance = 0.3f;

    /// <summary>탄이 생기는 자리가 중심에서 떨어진 거리. 몸통에 겹쳐 보이지 않게.</summary>
    private const float SpawnRadius = 0.6f;

    private Vector2 _moveTarget;

    protected override void OnEnable()
    {
        base.OnEnable();
        _moveTarget = PickMoveTarget();
    }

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

    // ───────────────────────── 0. 원형 확산 ─────────────────────────

    /// <summary>VamSunny 0번. 사방으로 고르게 한 바퀴. 탄 사이가 30도라 넉넉히 빠져나간다.</summary>
    private IEnumerator Pattern_0()
    {
        int count = 12;         // 원본 24. 30도 간격
        float interval = 1.6f;  // 원본 1.2
        float speed = 4.5f;     // 원본 5

        // 매 바퀴 새로 만들 이유가 없다. 같은 기다림을 계속 쓴다.
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            FireRing(count, speed, Random.Range(0f, 360f));

            yield return wait;
        }
    }

    // ───────────────────────── 1. 속도가 제각각인 원 ─────────────────────────

    /// <summary>
    /// VamSunny 1번. 원형 확산과 같은 모양인데 탄마다 속도를 무작위로 준다.
    /// 같은 바퀴인데도 먼저 가는 탄과 늦게 가는 탄이 갈려 고리가 울퉁불퉁하게 퍼진다.
    /// 속도 차이를 원본보다 좁혀 고리가 너무 흩어지지 않게 했다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        int count = 18;         // 원본 36. 20도 간격
        float interval = 1.6f;  // 원본 1.2
        float speedMin = 3f;
        float speedMax = 6f;    // 원본 9

        float turn = 360f / count;
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            Vector2 origin = transform.position;
            float offset = Random.Range(0f, 360f);

            for (int i = 0; i < count; i++)
                Shoot(origin, BossAim.FromAngle(offset + turn * i), Random.Range(speedMin, speedMax));

            yield return wait;
        }
    }

    // ───────────────────────── 2. 틈 있는 원 ─────────────────────────

    /// <summary>
    /// VamSunny 3번. 한 바퀴를 쏘면서 연속된 몇 발을 빼놓는다.
    /// 탄 수를 절반으로 줄여 탄 사이도 이미 넓다. 틈은 덤으로 주는 확실한 피난처다.
    /// 틈은 직전 자리에서 조금씩만 옮겨 간다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        int count = 18;         // 원본 36. 20도 간격
        int gapWidth = 2;       // 원본 4칸 x 10도. 2칸 x 20도라 틈 각도는 같은 40도
        int gapDrift = 2;       // 한 번에 옮겨 가는 최대 칸 수. 2면 최대 40도
        float interval = 1.4f;  // 원본 1
        float speed = 4f;       // 원본 4.5

        float turn = 360f / count;
        int gapStart = Random.Range(0, count);
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < count; i++)
            {
                // 한 바퀴를 넘어가도 이어지게 나머지 연산으로 거리를 센다
                if ((i - gapStart + count) % count < gapWidth) continue;

                Shoot(origin, BossAim.FromAngle(turn * i), speed);
            }

            int drift = Random.Range(1, gapDrift + 1) * (Random.value < 0.5f ? -1 : 1);
            gapStart = (gapStart + drift + count) % count;

            yield return wait;
        }
    }

    // ───────────────────────── 3. 조준 부채 + 가끔 원형 ─────────────────────────

    /// <summary>
    /// VamSunny 4번. 플레이어를 향해 세 발짜리 부채를 쏘고, 가끔 원형을 한 번 섞는다.
    ///
    /// 원본은 원형을 따로 도는 코루틴으로 돌렸다. 여기선 한 루프 안에서 시각으로 섞는다.
    /// 코루틴 하나로 끝나야 사격을 멈출 때 딸린 것까지 신경 쓸 일이 없다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        int fanCount = 3;
        float fanAngle = 14f;       // 원본 12. 조금 벌려 가운데로 빠질 틈을 준다
        float interval = 1.1f;      // 원본 0.55. 쉬지 않고 쏘던 걸 절반으로
        float speed = 4.5f;

        int ringCount = 10;         // 원본 20
        float ringInterval = 4f;    // 원본 3.5
        float ringSpeed = 5f;       // 원본 6

        float half = (fanCount - 1) * 0.5f;
        float nextRing = Time.time + ringInterval;
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            Vector2 origin = transform.position;
            Vector2 toPlayer = BossAim.Toward(origin, PlayerPosition);
            float center = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;

            for (int i = 0; i < fanCount; i++)
                Shoot(origin, BossAim.FromAngle(center + (i - half) * fanAngle), speed);

            if (Time.time >= nextRing)
            {
                FireRing(ringCount, ringSpeed, Random.Range(0f, 360f));
                nextRing = Time.time + ringInterval;
            }

            yield return wait;
        }
    }

    // ───────────────────────── 4. 양방향 나선 ─────────────────────────

    /// <summary>
    /// VamSunny 5번. 마주 보는 두 축에서 나선을 감고, 몇 발마다 좌우 축과 상하 축을 바꾼다.
    ///
    /// 원본은 축마다 시계·반시계 두 줄기라 한 번에 네 줄기였다. 여기선 한 방향만 감아
    /// 두 줄기로 줄이고, 발사 간격도 두 배로 벌렸다.
    /// 대신 한 번에 도는 각도를 두 배로 해서 나선이 도는 빠르기는 원본과 같다.
    /// 축을 바꿀 때마다 감는 방향도 뒤집어 같은 쪽으로만 감기지 않게 한다.
    /// </summary>
    private IEnumerator Pattern_4()
    {
        int count = 12;         // 원본 24. 간격이 두 배라 한 축에 머무는 시간은 같다
        float turn = 30f;       // 원본 15. 간격이 두 배라 같이 두 배
        float interval = 0.22f; // 원본 0.11
        float speed = 4f;       // 원본 4.5

        // 좌우(0도와 맞은편) → 상하(90도와 맞은편) → 좌우 ...
        float axis = 0f;
        int step = 0;
        float spin = Random.value < 0.5f ? 1f : -1f;
        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            Vector2 origin = transform.position;
            float angle = axis + turn * step * spin;

            Shoot(origin, BossAim.FromAngle(angle), speed);
            Shoot(origin, BossAim.FromAngle(angle + 180f), speed);

            if (++step >= count)
            {
                step = 0;
                axis = 90f - axis;  // 0 ↔ 90
                spin = -spin;
            }

            yield return wait;
        }
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>VamSunny와 같다. 범위 안의 아무 지점을 골라 그쪽으로 가고, 닿으면 새 지점을 고른다.</summary>
    protected override void Move()
    {
        Vector2 next = Vector2.MoveTowards(transform.position, _moveTarget, moveSpeed * Time.deltaTime);

        next.x = Mathf.Clamp(next.x, areaMin.x, areaMax.x);
        next.y = Mathf.Clamp(next.y, areaMin.y, areaMax.y);

        transform.position = next;

        if ((next - _moveTarget).sqrMagnitude <= arriveDistance * arriveDistance)
            _moveTarget = PickMoveTarget();
    }

    private Vector2 PickMoveTarget()
    {
        return new Vector2(
            Random.Range(areaMin.x, areaMax.x),
            Random.Range(areaMin.y, areaMax.y));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube((areaMin + areaMax) * 0.5f, areaMax - areaMin);
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>
    /// 지금 자리에서 사방으로 count발을 고르게 뿌린다.
    /// 매번 시작 각도를 틀어 준다. 탄 수가 적어 같은 자리로만 나가면 안전 지대가 고정된다.
    /// </summary>
    private void FireRing(int count, float speed, float angleOffset)
    {
        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
            Shoot(origin, BossAim.FromAngle(angleOffset + turn * i), speed);
    }

    /// <summary>탄 한 발. 대미지는 원본과 같은 1이다.</summary>
    private void Shoot(Vector2 origin, Vector2 direction, float speed)
    {
        if (bullet == null)
        {
            Debug.LogError("[SunnyFace] 탄 프리팹이 비어 있다.", this);
            return;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(
            bullet, origin + direction * SpawnRadius, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return;

        // 프리팹에 Bullet이 없으면 명령을 못 받고 제자리에 남는다. 확인 없이 부르면 바로 터진다.
        if (!spawned.TryGetComponent(out Bullet shot))
        {
            Debug.LogError($"[SunnyFace] {bullet.name}에 Bullet이 없다.", bullet);
            VamPoolManager.Instance?.Despawn(spawned);
            return;
        }

        shot.Launch(direction, 1f, speed);
    }
}