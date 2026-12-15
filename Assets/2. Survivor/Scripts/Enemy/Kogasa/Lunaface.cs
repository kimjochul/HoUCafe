using System.Collections;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 루나차일드. 패턴은 경사 격자 하나다.
/// 쓰러짐, 사격 제어는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 경사 격자는 VamLuna 3번과 같다. 경기장 테두리 바로 밖에서 기울어진 벽이 생겨 반대쪽으로 쓸고 간다.
/// 한 번에 네 방향 중 두 방향에서 들어온다.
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

    // ───────────────────────── 경사 격자 ─────────────────────────

    /// <summary>
    /// 달의 궤도 경사를 흉내 낸 기울어진 벽. 경기장 한쪽 테두리 밖에서 생겨 반대쪽으로 쓸고 간다.
    ///
    /// 한 번에 네 방향 중 두 방향에서 동시에 들어온다. 어느 둘인지는 매번 무작위다.
    /// 마주 보는 둘이 걸리면 가운데서 맞물리고, 직각인 둘이면 한쪽 구석으로 몰린다.
    ///
    /// 빈 칸은 따로 두지 않는다. 탄 사이 간격이 이미 통로다.
    /// 대신 줄마다 반 칸씩 어긋나게 깔아, 앞 줄에서 빠져나온 자리가
    /// 다음 줄에서는 탄이 있는 자리가 되게 한다. 벽돌을 쌓은 모양이다.
    /// 제자리에 서 있으면 반드시 둘째 줄에 맞는다.
    ///
    /// 숫자는 VamLuna 3번과 같다. 플레이어가 보스전에서 이미 익힌 박자다.
    /// </summary>
    protected override IEnumerator Pattern()
    {
        int columns = 8;            // 한 줄을 이루는 탄 수. 8 x 5.2 = 41.6칸이라 경기장 너비보다 길다
        int rows = 3;               // 줄 수
        float spacing = 5.2f;       // 같은 줄에서 탄 사이 간격. 이 틈이 곧 통로다
        float tilt = 5f;            // 궤도 경사. 살짝 기울여 격자처럼 보이게
        float speed = 4.5f;
        float interval = 6f;        // 한 번에 두 벽이 나가므로 더 줄이면 앞 묶음과 겹친다
        float arenaGap = 1f;        // 경기장 테두리 바로 바깥 이만큼에서 생긴다
        float edge = 20f;           // 경기장이 없을 때(테스트로 혼자 띄웠을 때): 가운데에서 이만큼 밖

        // 줄과 줄 사이 거리. 이게 곧 "옆으로 걸어갈 시간"이다
        float rowGap = 6f;

        WaitForSeconds wait = new WaitForSeconds(interval);

        while (true)
        {
            // 네 방향 중 둘을 뽑는다.
            // 두 번째는 첫 번째에 1~3을 더해서 고른다. 0을 안 더하니 절대 겹치지 않는다.
            int firstSide = Random.Range(0, 4);
            int secondSide = (firstSide + Random.Range(1, 4)) % 4;

            for (int pick = 0; pick < 2; pick++)
            {
                int side = pick == 0 ? firstSide : secondSide;
                float facing = 90f * side;

                Vector2 inward = BossAim.FromAngle(facing + 180f);
                Vector2 along = BossAim.FromAngle(facing + 90f + tilt);

                // 좌우(0, 180도)에서 오면 경기장 가로 절반, 위아래에서 오면 세로 절반만큼 떨어진 테두리 밖
                bool horizontal = side % 2 == 0;
                float reach = BossArena.Active
                    ? (horizontal ? BossArena.HalfSize.x : BossArena.HalfSize.y) + arenaGap
                    : edge;
                Vector2 start = BossArena.Origin + BossAim.FromAngle(facing) * reach;

                // 맨 뒷줄까지 반대편 테두리 밖으로 나갈 만큼만 산다
                float life = (reach * 2f + rowGap * (rows - 1)) / speed;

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

            yield return wait;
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

    /// <summary>탄 한 발. 바로 직진으로 나간다.</summary>
    private void Shoot(Vector2 position, Vector2 direction, float speed, float life)
    {
        if (bullet == null)
        {
            Debug.LogError("[LunaFace] 탄 프리팹이 비어 있다.", this);
            return;
        }

        GameObject spawned = VamPoolManager.Instance?.Spawn(bullet, position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return;

        if (!spawned.TryGetComponent(out Bullet shot))
        {
            Debug.LogError($"[LunaFace] {bullet.name}에 Bullet이 없다.", bullet);
            VamPoolManager.Instance?.Despawn(spawned);
            return;
        }

        shot.Launch(direction, 1f, speed, life);
        Own(shot);
    }
}
