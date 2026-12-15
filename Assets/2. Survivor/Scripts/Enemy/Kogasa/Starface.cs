using System.Collections;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 스타사파이어. 패턴은 유성우 하나다.
/// 쓰러짐, 사격 제어는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 유성우는 VamStar 5번과 같다. 경기장 위쪽 벽 바로 밖에서 별이 비스듬히 쏟아진다.
/// 스타 자리와 상관없이 늘 하늘에서 떨어진다. 이걸 피하면서 코가사의 돌진과 부풀기도 피해야 한다.
/// 코가사와 같이 나오니 VamStar보다 훨씬 성기게 내린다(VamStar의 3분의 1 남짓).
///
/// 이동은 VamStar와 같다. 플레이어와 거리를 벌린 채 그 둘레를 돈다.
/// </summary>
public class StarFace : KogasaFace
{
    [Header("탄")]
    [Tooltip("VamStar와 같은 탄을 넣는다. Bullet이 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Header("이동")]
    [Tooltip("초당 이동 거리. 플레이어 5보다 느려 따라잡을 수는 있다.")]
    [SerializeField] private float moveSpeed = 3.5f;

    [Tooltip("플레이어와 이만큼 떨어져 있으려 한다.")]
    [SerializeField] private float keepDistance = 11f;

    [Tooltip("돌아다닐 수 있는 한계. 맵 벽이 여기다.")]
    [SerializeField] private float bound = 17f;

    /// <summary>1이면 반시계, -1이면 시계. 벽에 눌릴 때마다 뒤집힌다.</summary>
    private float _spin = 1f;

    // ───────────────────────── 유성우 ─────────────────────────

    /// <summary>
    /// 경기장 위쪽 벽 바로 밖에서 interval마다 한 묶음씩 비스듬히 떨어진다.
    /// 한 묶음의 수는 경기장 너비에서 나온다. 가로 1칸에 density개라 경기장 크기를 바꿔도 촘촘함은 같다.
    /// </summary>
    protected override IEnumerator Pattern()
    {
        Vector2 half = BossArena.Active ? BossArena.HalfSize : new Vector2(bound, bound);

        float density = 0.1f;           // 가로 1칸에 한 묶음마다 떨어지는 수. VamStar는 0.28
        float interval = 0.5f;
        float speed = 5.5f;             // VamStar는 6
        float slant = 25f;              // 수직에서 이만큼 기울어 떨어진다
        float spawnHeight = half.y + 1f;    // 경기장 가운데에서 이만큼 위, 벽 바로 밖에서 생긴다
        float spawnWidth = half.x + 3f;     // 비스듬히 들어오므로 양옆으로 조금 더 넓게 뿌린다

        int perVolley = Mathf.Max(1, Mathf.RoundToInt(density * spawnWidth * 2f));

        // 가장 기울어진 탄도 아래 벽 밖까지 갈 만큼 산다
        float life = (spawnHeight * 2f + 1f) / (speed * Mathf.Cos(slant * Mathf.Deg2Rad));

        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            for (int i = 0; i < perVolley; i++)
            {
                Vector2 at = BossArena.Origin + new Vector2(Random.Range(-spawnWidth, spawnWidth), spawnHeight);

                // 아래(-90도)에서 slant만큼 틀어 비스듬히 내려보낸다
                Vector2 direction = BossAim.FromAngle(-90f + Random.Range(-slant, slant));

                Shoot(at, direction, speed, life);
            }

            yield return wait;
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

        // 경기장이 좁으면 거기에 맞춰 거리를 줄인다
        float keep = BossArena.Active ? Mathf.Min(keepDistance, BossArena.HalfSize.y * 0.9f) : keepDistance;
        float radial = Mathf.Clamp((keep - distance) / keep, -1f, 1f);

        float step = moveSpeed * Time.deltaTime;
        Vector2 next = here + (outward * radial + side * turnBias).normalized * step;

        next = BossArena.Clamp(next, new Vector2(-bound, -bound), new Vector2(bound, bound));

        // 실제로 간 거리가 가려던 거리의 30%도 안 되면 벽에 눌린 것이다
        if ((next - here).sqrMagnitude < step * step * 0.09f) _spin = -_spin;

        transform.position = next;
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>탄 한 발. 바로 직진으로 나간다.</summary>
    private void Shoot(Vector2 position, Vector2 direction, float speed, float life)
    {
        if (bullet == null)
        {
            Debug.LogError("[StarFace] 탄 프리팹이 비어 있다.", this);
            return;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(bullet, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return;

        if (!spawned.TryGetComponent(out Bullet shot))
        {
            Debug.LogError($"[StarFace] {bullet.name}에 Bullet이 없다.", bullet);
            VamPoolManager.Instance?.Despawn(spawned);
            return;
        }

        shot.Launch(direction, 1f, speed, life);
        Own(shot);
    }
}
