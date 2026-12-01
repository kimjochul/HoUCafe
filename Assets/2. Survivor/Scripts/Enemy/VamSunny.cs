using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 보스 서니밀크. 탄막 패턴과 페이즈를 전부 들고 있다.
///
/// 패턴은 각자 끝없이 도는 루프다. 체력이 VamBoss의 Phase Thresholds를 하나 지나는 순간
/// 돌던 패턴을 끊고 다음 패턴으로 갈아탄다. 그 전까지는 쉬지 않고 계속 나간다.
///
/// 탄은 벽에 닿으면 폭발해서 기둥을 세운다. 그래서 탄이 지나가는 길만큼
/// "어디에 착탄하는지"가 공격이 된다. 아래 패턴들은 그걸 노리고 짜였다.
/// </summary>
[RequireComponent(typeof(VamBoss))]
public class VamSunny : MonoBehaviour
{
    [Header("탄")]
    [SerializeField] private GameObject bullet;



    [Header("이동")]
    [Tooltip("보스가 돌아다닐 범위의 한쪽 끝.")]
    [SerializeField] private Vector2 areaMin = new Vector2(-17f, -17f);

    [Tooltip("보스가 돌아다닐 범위의 반대쪽 끝.")]
    [SerializeField] private Vector2 areaMax = new Vector2(17f, 17f);

    [Tooltip("초당 이동 거리.")]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("목표에 이만큼 가까워지면 다음 목표를 새로 고른다.")]
    [SerializeField] private float arriveDistance = 0.3f;

    [Header("테스트")]
    [Tooltip("켜면 숫자 키 0~5로 패턴을 고정할 수 있다. 9는 고정 해제 + 정지.")]
    [SerializeField] private bool debugKeys = true;

    /// <summary>탄이 생기는 자리가 보스 중심에서 떨어진 거리. 몸통에 겹쳐 보이지 않게.</summary>
    private const float SpawnRadius = 0.6f;

    /// <summary>만들어 둔 패턴 수. 0번부터 이 수 직전까지.</summary>
    private const int PatternCount = 6;

    private Health _health;

    // 페이즈 문턱과 지금 페이즈는 VamBoss가 들고 있다. 체력바 칸막이와 같은 값을 쓴다.
    private VamBoss _boss;

    private Vector2 _moveTarget;

    private int _activePattern = -1;    // 지금 돌고 있는 패턴 번호
    private int _forcedPattern = -1;    // 테스트로 고정한 번호. -1이면 체력대로
    private bool _stopped;

    private void Awake()
    {
        _health = GetComponent<Health>();
        _boss = GetComponent<VamBoss>();

        _moveTarget = PickMoveTarget();
    }

    // 페이즈 감시를 코루틴이 아니라 여기서 한다.
    // 그래야 갈아탈 때 StopAllCoroutines로 패턴과 그 하위 코루틴까지 한 번에 끊을 수 있다.
    // Start는 모든 Awake 다음이라, 첫 Update 시점엔 Enemy.Awake의 SetMaxHealth가 끝나 있다.
    private void Update()
    {
        ReadDebugKeys();

        // 이동은 코루틴이 아니라 여기서 한다.
        // 코루틴으로 두면 페이즈가 바뀔 때 StopAllCoroutines에 같이 죽는다.
        Move();

        if (_health.IsDead)
        {
            if (_stopped) return;

            _stopped = true;
            StopPattern();
            return;
        }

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

    /// <summary>돌던 패턴을 끊는다.</summary>
    private void StopPattern()
    {
        StopAllCoroutines();
    }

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

    /// <summary>
    /// 지금 패턴 번호. 페이즈 번호가 곧 패턴 번호다. 문턱은 VamBoss에 있고 계산도 저쪽이 한다.
    /// 페이즈가 패턴 수보다 많아도 마지막 패턴에서 멈춘다.
    /// </summary>
    private int CurrentPhase() => Mathf.Clamp(_boss.Phase, 0, PatternCount - 1);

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
        }

        Debug.LogWarning($"[VamSunny] {index}번 패턴이 없다.", this);
        return Idle();
    }

    private IEnumerator Idle()
    {
        while (true) yield return null;
    }

    // ───────────────────────── 0. 원형 확산 ─────────────────────────

    /// <summary>count발을 사방으로 고르게, interval마다 끝없이 뿌린다.</summary>
    private IEnumerator Pattern_0()
    {
        int count = 12;         // 한 번에 나갈 탄 수. 24면 15도 간격
        float interval = 1.2f;  // 몇 초마다 쏠지
        float speed = 5f;

        while (true)
        {
            FireRing(count, speed);

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 1. 속도가 제각각인 원형 확산 ─────────────────────────

    /// <summary>
    /// 0번과 같은 모양이지만 탄마다 속도를 무작위로 준다.
    /// 같은 바퀴인데도 어떤 탄은 먼저 가고 어떤 탄은 늦게 가서
    /// 고리가 울퉁불퉁하게 퍼진다.
    /// </summary>
    private IEnumerator Pattern_1()
    {
        int count = 18;         // 36이면 10도 간격
        float interval = 1.2f;
        float speedMin = 3f;
        float speedMax = 9f;

        float turn = 360f / count;

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < count; i++)
                Shoot(origin, BossAim.FromAngle(turn * i), 1f, Random.Range(speedMin, speedMax));

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 2. 길 막고 조준 샷건 ─────────────────────────

    /// <summary>
    /// 4방향 회전으로 벽에 기둥을 세워 길을 계속 막으면서,
    /// 그 와중에 플레이어를 향해 샷건을 주기적으로 쏜다.
    ///
    /// 회전은 쉬지 않는다. 간격이 있는 건 샷건 쪽뿐이다.
    /// </summary>
    private IEnumerator Pattern_2()
    {
        // 길 막기는 따로 돌린다. 끝없이 돈다.
        StartCoroutine(RotatingCross());

        // 첫 탄이 벽에 닿아 기둥이 설 때까지 기다렸다가 샷건을 시작한다
        yield return new WaitForSeconds(0.9f);

        int pellets = 5;
        float spread = 12f;         // 탄 사이 각도. 5발이면 전체 48도
        float shotgunInterval = 1.4f;
        float shotgunSpeed = 6f;

        while (true)
        {
            Vector2 toPlayer = DirectionToPlayer();
            Vector2 origin = transform.position;

            float center = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            float half = (pellets - 1) * 0.5f;

            for (int i = 0; i < pellets; i++)
                Shoot(origin, BossAim.FromAngle(center + (i - half) * spread), 1f, shotgunSpeed);

            yield return new WaitForSeconds(shotgunInterval);
        }
    }

    /// <summary>
    /// 4발짜리 십자를 조금씩 돌려가며 끝없이 뿌린다. 길을 막는 쪽.
    ///
    /// 발사 간격을 직접 적지 않는다. 같은 방향으로 연달아 나가는 탄 사이 거리는
    /// 속도 x 간격이라, 간격을 고정해 두면 속도를 줄이는 순간 탄이 빽빽해진다.
    /// 그래서 "탄 사이 거리"와 "초당 회전 각도"를 적고 간격은 거기서 역산한다.
    /// 이러면 speed만 바꿔도 촘촘함과 회전 속도가 그대로 유지된다.
    /// </summary>
    private IEnumerator RotatingCross()
    {
        int count = 4;
        float speed = 6f;
        float spacing = 1.8f;           // 같은 방향 탄 사이 거리(유닛)
        float degreesPerSecond = 40f;   // 십자가 도는 속도

        float interval = spacing / speed;           // 속도 6이면 0.3초
        float turn = degreesPerSecond * interval;   // 0.3초면 한 번에 12도

        float step = 360f / count;  // 4발이면 90도
        float offset = 0f;

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < count; i++)
                Shoot(origin, BossAim.FromAngle(offset + step * i), 1f, speed);

            offset = Mathf.Repeat(offset + turn, step);

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 3. 틈 있는 원 ─────────────────────────

    /// <summary>
    /// 한 바퀴를 쏘면서 연속된 몇 발을 빼놓는다. 그 자리가 유일한 피난처다.
    ///
    /// 틈은 매번 아무 데나 생기지 않는다. 직전 자리에서 몇 칸만 움직인다.
    /// 왼쪽에 있던 틈이 갑자기 오른쪽으로 가버리면 달려갈 수가 없기 때문.
    /// 왼쪽 → 왼쪽 위 → 위 처럼 이어져야 쫓아갈 만한 패턴이 된다.
    /// </summary>
    private IEnumerator Pattern_3()
    {
        int count = 36;
        int gapWidth = 4;       // 빠지는 연속 발 수
        int gapDrift = 3;       // 한 번에 옮겨갈 수 있는 최대 칸 수. 3이면 최대 30도
        float interval = 1f;
        float speed = 4.5f;     // 느리게. 틈을 보고 달려갈 여유를 준다

        float turn = 360f / count;
        int gapStart = Random.Range(0, count);

        while (true)
        {
            Vector2 origin = transform.position;

            for (int i = 0; i < count; i++)
            {
                // gapStart부터 gapWidth발은 쏘지 않는다. 한 바퀴를 넘어가도 이어지게 나머지 연산
                int distanceFromGap = (i - gapStart + count) % count;
                if (distanceFromGap < gapWidth) continue;

                Shoot(origin, BossAim.FromAngle(turn * i), 1f, speed);
            }

            // 1~gapDrift칸만 좌우 중 한쪽으로 옮긴다. 0은 뽑지 않아 항상 조금씩 움직인다.
            int drift = Random.Range(1, gapDrift + 1) * (Random.value < 0.5f ? -1 : 1);
            gapStart = (gapStart + drift + count) % count;

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 4. 조준 샷건 + 주기적 원형 ─────────────────────────

    /// <summary>
    /// 플레이어를 향해 부채꼴로 쉬지 않고 쏜다.
    /// 그 와중에 일정 주기로 원형 탄막을 한 번씩 섞는다.
    /// 원형이 나가는 동안에도 샷건은 멈추지 않는다. 둘을 따로 돌리기 때문.
    /// </summary>
    private IEnumerator Pattern_4()
    {
        // 원형은 따로 돌린다. 샷건을 끊지 않는다.
        StartCoroutine(PeriodicRing());

        int fanCount = 3;       // 한 발사의 탄 수
        float fanAngle = 12f;   // 탄 사이 각도
        float interval = 0.55f;
        float speed = 4.5f;     // 느리게. 날아오는 걸 보고 피할 수 있다

        while (true)
        {
            Vector2 toPlayer = DirectionToPlayer();
            Vector2 origin = transform.position;

            float center = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
            float half = (fanCount - 1) * 0.5f;

            for (int i = 0; i < fanCount; i++)
                Shoot(origin, BossAim.FromAngle(center + (i - half) * fanAngle), 1f, speed);

            yield return new WaitForSeconds(interval);
        }
    }

    /// <summary>4번에 섞이는 원형 탄막. 혼자 돌면서 주기마다 한 바퀴씩 뿌린다.</summary>
    private IEnumerator PeriodicRing()
    {
        int count = 20;
        float interval = 3.5f;
        float speed = 6f;

        while (true)
        {
            yield return new WaitForSeconds(interval);

            FireRing(count, speed);
        }
    }

    // ───────────────────────── 5. 양방향 나선 ─────────────────────────

    /// <summary>
    /// 마주보는 두 축에서 동시에 나선을 감는다.
    /// 좌우 한 쌍이 끝나면 상하 한 쌍으로, 그 다음 다시 좌우로 번갈아 간다.
    ///
    /// 축마다 시계·반시계 두 줄기라 한 번에 네 줄기가 퍼진다.
    /// 한 방향만 쳐다보면 반대쪽에서 들어오는 걸 놓친다.
    ///
    /// 쌍이 바뀔 때 쉬지 않는다. 코루틴을 새로 띄우지 않고 같은 루프에서
    /// 기준 각도만 갈아끼우기 때문에 발사 간격이 한 박자도 비지 않는다.
    /// </summary>
    private IEnumerator Pattern_5()
    {
        int count = 24;         // 이만큼 쏘면 다음 축 쌍으로 넘어간다
        float turn = 15f;       // 탄 사이 각도
        float interval = 0.11f;
        float speed = 4.5f;

        // 좌우(0, 180) → 상하(90, 270) → 좌우 ...
        float[][] axisPairs =
        {
            new[] { 0f, 180f },
            new[] { 90f, 270f },
        };

        int pair = 0;
        int step = 0;

        while (true)
        {
            Vector2 origin = transform.position;

            foreach (float baseAngle in axisPairs[pair])
            {
                Shoot(origin, BossAim.FromAngle(baseAngle + turn * step), 1f, speed);

                // step이 0이면 두 줄기가 같은 방향이라 겹친다. 그때만 한 발로 끝낸다.
                if (step > 0)
                    Shoot(origin, BossAim.FromAngle(baseAngle - turn * step), 1f, speed);
            }

            step++;
            if (step >= count)
            {
                step = 0;
                pair = (pair + 1) % axisPairs.Length;
            }

            yield return new WaitForSeconds(interval);
        }
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>
    /// 범위 안의 아무 지점을 골라 그쪽으로 가고, 닿으면 새 지점을 고른다.
    /// 탄막과 무관하게 계속 돌아다닌다.
    /// </summary>
    private void Move()
    {
        if (_health.IsDead) return;

        Vector2 next = Vector2.MoveTowards(transform.position, _moveTarget, moveSpeed * Time.deltaTime);

        // 어떤 경우에도 범위 밖으로는 나가지 않는다.
        // 시작 위치가 범위 밖이어도 이 줄이 바로 안으로 끌어당긴다.
        next.x = Mathf.Clamp(next.x, areaMin.x, areaMax.x);
        next.y = Mathf.Clamp(next.y, areaMin.y, areaMax.y);

        transform.position = next;

        if (Vector2.Distance(next, _moveTarget) <= arriveDistance)
            _moveTarget = PickMoveTarget();
    }

    private Vector2 PickMoveTarget()
    {
        return new Vector2(
            Random.Range(areaMin.x, areaMax.x),
            Random.Range(areaMin.y, areaMax.y));
    }

    // 에디터에서 이동 범위를 눈으로 확인한다.
    private void OnDrawGizmosSelected()
    {
        Vector2 center = (areaMin + areaMax) * 0.5f;
        Vector2 size = areaMax - areaMin;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(center, size);
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>지금 자리에서 사방으로 count발을 고르게 한 바퀴 뿌린다.</summary>
    private void FireRing(int count, float speed)
    {
        Vector2 origin = transform.position;
        float turn = 360f / count;

        for (int i = 0; i < count; i++)
            Shoot(origin, BossAim.FromAngle(turn * i), 1f, speed);
    }

    /// <summary>플레이어 쪽 방향. 플레이어가 없으면 오른쪽.</summary>
    private Vector2 DirectionToPlayer() =>
        BossAim.Toward(transform.position, BossAim.PlayerPosition(transform.position));

    /// <summary>탄 한 발. speed가 0이면 프리팹에 설정된 속도를 쓴다.</summary>
    private void Shoot(Vector2 origin, Vector2 direction, float damage = 1f, float speed = 0f)
    {
        if (bullet == null)
        {
            Debug.LogError("[VamSunny] 탄 프리팹이 비어 있다.", this);
            return;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(
            bullet, origin + direction * SpawnRadius, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return;

        spawned.GetComponent<Bullet>().Launch(direction, damage, speed);
    }
}