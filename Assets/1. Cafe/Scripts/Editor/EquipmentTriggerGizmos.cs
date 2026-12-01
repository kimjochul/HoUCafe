#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// [임시] 씬 뷰에 장비(BaseEquipment)의 상호작용 범위를 그린다.
/// 상호작용 범위 = 플레이어가 들어오면 interactableObjects에 들어가는 Is Trigger Collider2D.
///   장비와 같은 오브젝트에 붙은 트리거 콜라이더
///   + 장비에 Rigidbody2D가 있으면 그 Rigidbody에 묶인 자식 트리거 콜라이더(트리거 이벤트가 장비로 오는 것)
///
/// 컴포넌트를 붙일 필요가 없다. 이 파일이 있으면 그려지고, 지우면 사라진다(다른 코드는 이걸 모른다).
/// 게임 뷰에서도 보려면 게임 뷰 오른쪽 위 Gizmos를 켠다.
/// </summary>
public static class EquipmentTriggerGizmos
{
    private static readonly Color Fill = new Color(0.2f, 0.9f, 0.4f, 0.12f);
    private static readonly Color Line = new Color(0.2f, 0.9f, 0.4f, 0.9f);
    private static readonly Color SelectedLine = new Color(1f, 0.85f, 0.1f, 1f);

    [DrawGizmo(GizmoType.NotInSelectionHierarchy | GizmoType.InSelectionHierarchy | GizmoType.Active)]
    private static void Draw(BaseEquipment equipment, GizmoType type)
    {
        bool selected = (type & (GizmoType.InSelectionHierarchy | GizmoType.Active)) != 0;
        Rigidbody2D body = equipment.GetComponent<Rigidbody2D>();

        foreach (Collider2D collider in equipment.GetComponentsInChildren<Collider2D>(true))
        {
            if (!collider.isTrigger || !collider.enabled) continue;

            // 트리거 이벤트가 장비 스크립트까지 오는 콜라이더만
            bool reachesEquipment = collider.gameObject == equipment.gameObject ||
                                    (body != null && collider.attachedRigidbody == body);
            if (!reachesEquipment) continue;

            DrawCollider(collider, selected ? SelectedLine : Line);
        }

        Handles.Label(equipment.transform.position, equipment.GetType().Name);
    }

    private static void DrawCollider(Collider2D collider, Color line)
    {
        Transform t = collider.transform;
        Matrix4x4 old = Gizmos.matrix;

        switch (collider)
        {
            case BoxCollider2D box:
                Gizmos.matrix = t.localToWorldMatrix;
                Gizmos.color = Fill;
                Gizmos.DrawCube(box.offset, box.size);
                Gizmos.color = line;
                Gizmos.DrawWireCube(box.offset, box.size);
                break;

            case CircleCollider2D circle:
                // 유니티처럼 x, y 스케일 중 큰 쪽으로 반지름을 키운다
                float scale = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y));
                Vector3 center = t.TransformPoint(circle.offset);
                Handles.color = Fill;
                Handles.DrawSolidDisc(center, Vector3.forward, circle.radius * scale);
                Handles.color = line;
                Handles.DrawWireDisc(center, Vector3.forward, circle.radius * scale);
                break;

            case CapsuleCollider2D capsule:
                // 캡슐은 감싸는 사각형으로 대신 그린다
                Gizmos.matrix = t.localToWorldMatrix;
                Gizmos.color = line;
                Gizmos.DrawWireCube(capsule.offset, capsule.size);
                break;

            case PolygonCollider2D polygon:
                Gizmos.matrix = t.localToWorldMatrix;
                Gizmos.color = line;
                for (int p = 0; p < polygon.pathCount; p++)
                {
                    Vector2[] points = polygon.GetPath(p);
                    for (int i = 0; i < points.Length; i++)
                        Gizmos.DrawLine(points[i] + polygon.offset, points[(i + 1) % points.Length] + polygon.offset);
                }
                break;

            default:
                // 그 밖의 콜라이더는 경계 상자로
                Gizmos.color = line;
                Gizmos.DrawWireCube(collider.bounds.center, collider.bounds.size);
                break;
        }

        Gizmos.matrix = old;
    }
}
#endif