using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 한 방향으로 이동하는 발판. 편도 / 왕복 / 되돌아가기를 인스펙터에서 고릅니다.
/// YoumuPattern의 SetActive로 켜고 끄면 켜질 때마다 시작 위치로 되돌아갑니다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    public enum MoveDir { Left, Right, Up, Down }

    public enum MoveMode
    {
        [InspectorName("편도 (끝에 도달하면 정지/소멸)")] OneWay,
        [InspectorName("왕복 (끝에서 되돌아옴)")] PingPong,
        [InspectorName("순환 (끝에 도달하면 시작점으로 순간이동)")] Loop
    }

    [Header("이동")]
    [Tooltip("발판이 나아갈 방향. 오른쪽에서 왼쪽으로 가는 발판이면 오른쪽에 배치하고 Left를 고르세요.")]
    public MoveDir direction = MoveDir.Left;

    [Tooltip("편도 / 왕복 / 순환 중 선택.\n좌우로 왔다갔다하는 발판은 PingPong입니다.")]
    public MoveMode mode = MoveMode.OneWay;

    [Tooltip("이동 속도 (유닛/초). 5면 1초에 타일 5칸.")]
    public float speed = 3f;

    [Tooltip("시작 위치에서 얼마나 갈지 (유닛 = 타일 개수).\n씬 뷰에서 노란 선으로 경로가 보입니다.")]
    public float distance = 12f;

    [Tooltip("체크하면 편도 이동이 끝났을 때 오브젝트를 스스로 끕니다.\nYoumuPattern이 시간으로 끄고 있다면 꺼두세요.")]
    public bool deactivateOnEnd = false;

    [Header("플레이어 태우기")]
    [Tooltip("체크하면 발판 위(또는 발판에 붙어 있는) 플레이어를 함께 옮깁니다.\nSansPlayer가 속도를 매 프레임 덮어쓰기 때문에 이 처리가 없으면 발판만 빠져나갑니다.")]
    public bool carryPlayer = true;

    [Tooltip("태울 대상 레이어. 보통 Player만 체크합니다.")]
    public LayerMask riderLayers = ~0;

    private Rigidbody2D rb;
    private Vector2 startPos;
    private int sign = 1;

    // 지금 발판에 닿아 있는 대상들
    private readonly List<Rigidbody2D> riders = new List<Rigidbody2D>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;   // 키네마틱끼리/플레이어와 충돌 이벤트를 받기 위해

        startPos = rb.position;
    }

    private void OnEnable()
    {
        // 패턴이 다시 켤 때마다 처음 위치에서 시작
        if (rb != null) rb.position = startPos;
        else transform.position = startPos;

        sign = 1;
        riders.Clear();
    }

    private void FixedUpdate()
    {
        Vector2 dirVec = DirectionVector();
        Vector2 current = rb.position;
        Vector2 target = current + dirVec * (sign * speed * Time.fixedDeltaTime);

        // 시작점 기준으로 얼마나 진행했는지
        float traveled = Vector2.Dot(target - startPos, dirVec);

        switch (mode)
        {
            case MoveMode.OneWay:
                if (traveled >= distance)
                {
                    target = startPos + dirVec * distance;
                    MoveTo(target);

                    if (deactivateOnEnd) gameObject.SetActive(false);
                    else enabled = false;
                    return;
                }
                break;

            case MoveMode.PingPong:
                if (traveled >= distance)
                {
                    target = startPos + dirVec * distance;
                    sign = -1;
                }
                else if (traveled <= 0f)
                {
                    target = startPos;
                    sign = 1;
                }
                break;

            case MoveMode.Loop:
                if (traveled >= distance)
                {
                    // 순간이동은 플레이어를 끌고 가면 안 되므로 태우기 없이 위치만 리셋
                    rb.position = startPos;
                    return;
                }
                break;
        }

        MoveTo(target);
    }

    /// <summary>
    /// 발판을 옮기고, 같은 이동량만큼 탑승자도 옮깁니다.
    /// </summary>
    private void MoveTo(Vector2 target)
    {
        Vector2 delta = target - rb.position;
        rb.MovePosition(target);

        if (!carryPlayer || delta == Vector2.zero) return;

        for (int i = riders.Count - 1; i >= 0; i--)
        {
            if (riders[i] == null) { riders.RemoveAt(i); continue; }
            riders[i].position += delta;
        }
    }

    private Vector2 DirectionVector()
    {
        switch (direction)
        {
            case MoveDir.Left:  return Vector2.left;
            case MoveDir.Right: return Vector2.right;
            case MoveDir.Up:    return Vector2.up;
            case MoveDir.Down:  return Vector2.down;
        }
        return Vector2.zero;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if ((riderLayers.value & (1 << collision.gameObject.layer)) == 0) return;

        Rigidbody2D other = collision.rigidbody;
        if (other != null && !riders.Contains(other))
            riders.Add(other);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        Rigidbody2D other = collision.rigidbody;
        if (other != null)
            riders.Remove(other);
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 from = Application.isPlaying ? startPos : (Vector2)transform.position;
        Vector2 to = from + DirectionVector() * distance;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(from, to);
        Gizmos.DrawWireSphere(to, 0.2f);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(from, 0.2f);
    }
}