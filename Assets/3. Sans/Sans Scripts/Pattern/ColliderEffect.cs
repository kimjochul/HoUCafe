using UnityEngine;

/// <summary>
/// 이 오브젝트에 붙은 Collider2D의 실제 모양을 씬 뷰에 기즈모로 그려주는 디버그용 스크립트.
/// </summary>
public class ColliderEffect : MonoBehaviour
{
    [Tooltip("기즈모 선 색.")]
    public Color gizmoColor = Color.red;

    [Tooltip("원/캡슐의 곡선을 몇 조각으로 나눠 그릴지. 클수록 매끄럽습니다.")]
    [Min(4)] public int arcSegments = 32;

    private void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return;

        Gizmos.color = gizmoColor;

        // 오브젝트의 위치/회전/스케일을 기즈모에 그대로 적용 -> 이후 좌표는 전부 로컬 기준
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);

        switch (col)
        {
            case BoxCollider2D box:
                Gizmos.DrawWireCube(box.offset, box.size);
                break;

            case CircleCollider2D circle:
                DrawArc(circle.offset, circle.radius, 0f, 360f);
                break;

            case CapsuleCollider2D capsule:
                DrawCapsule(capsule);
                break;

            case PolygonCollider2D poly:
                for (int i = 0; i < poly.pathCount; i++)
                    DrawPath(poly.GetPath(i), poly.offset, true);
                break;

            case EdgeCollider2D edge:
                DrawPath(edge.points, edge.offset, false);
                break;

            case CompositeCollider2D composite:
                DrawComposite(composite);
                break;

            default:
                // 처리하지 않은 타입은 바운딩 박스(AABB)로 대체
                Gizmos.matrix = Matrix4x4.identity;
                Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
                break;
        }

        Gizmos.matrix = Matrix4x4.identity;
    }

    // ─────────────────────────────────────────────

    private void DrawCapsule(CapsuleCollider2D capsule)
    {
        Vector2 offset = capsule.offset;
        Vector2 size = capsule.size;

        bool vertical = capsule.direction == CapsuleDirection2D.Vertical;

        // 반지름은 짧은 쪽 절반, 직선 구간은 긴 쪽에서 반지름 두 개를 뺀 길이
        float radius = vertical ? size.x * 0.5f : size.y * 0.5f;
        float half = vertical ? size.y * 0.5f : size.x * 0.5f;
        float straight = Mathf.Max(0f, half - radius);

        Vector2 axis = vertical ? Vector2.up : Vector2.right;
        Vector2 c1 = offset + axis * straight;   // 위쪽(오른쪽) 반원 중심
        Vector2 c2 = offset - axis * straight;   // 아래쪽(왼쪽) 반원 중심

        if (vertical)
        {
            DrawArc(c1, radius, 0f, 180f);
            DrawArc(c2, radius, 180f, 180f);

            Gizmos.DrawLine(c1 + Vector2.left * radius, c2 + Vector2.left * radius);
            Gizmos.DrawLine(c1 + Vector2.right * radius, c2 + Vector2.right * radius);
        }
        else
        {
            DrawArc(c1, radius, -90f, 180f);
            DrawArc(c2, radius, 90f, 180f);

            Gizmos.DrawLine(c1 + Vector2.up * radius, c2 + Vector2.up * radius);
            Gizmos.DrawLine(c1 + Vector2.down * radius, c2 + Vector2.down * radius);
        }
    }

    private void DrawComposite(CompositeCollider2D composite)
    {
        Vector2[] buffer = null;

        for (int i = 0; i < composite.pathCount; i++)
        {
            int count = composite.GetPathPointCount(i);
            if (buffer == null || buffer.Length < count)
                buffer = new Vector2[count];

            composite.GetPath(i, buffer);
            DrawPath(buffer, composite.offset, true, count);
        }
    }

    /// <summary>
    /// 점 배열을 이어서 그린다. closed가 true면 마지막 점과 첫 점도 잇는다.
    /// </summary>
    private void DrawPath(Vector2[] points, Vector2 offset, bool closed, int count = -1)
    {
        if (points == null) return;
        if (count < 0) count = points.Length;
        if (count < 2) return;

        for (int i = 0; i < count - 1; i++)
            Gizmos.DrawLine(points[i] + offset, points[i + 1] + offset);

        if (closed)
            Gizmos.DrawLine(points[count - 1] + offset, points[0] + offset);
    }

    /// <summary>
    /// center를 중심으로 startAngle부터 sweepAngle만큼(도 단위) 호를 그린다.
    /// </summary>
    private void DrawArc(Vector2 center, float radius, float startAngle, float sweepAngle)
    {
        int segments = Mathf.Max(4, Mathf.RoundToInt(arcSegments * (Mathf.Abs(sweepAngle) / 360f)));
        float step = sweepAngle / segments;

        Vector2 prev = center + AngleToVector(startAngle) * radius;

        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = center + AngleToVector(startAngle + step * i) * radius;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }

    private static Vector2 AngleToVector(float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }
}