using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 끝없이 이어지는 바닥. 바닥 타일맵들의 부모(Grid)에 붙인다.
///
/// 시작할 때 자식 타일맵을 3×3으로 복제해 깐다. 조각 크기는 타일맵 크기(Period)다.
/// 맵이 옮겨 가면(Recenter) 그 자리를 품는 조각이 가운데 오도록 9조각을 한꺼번에 옮긴다.
/// 옮기는 거리가 늘 조각 크기의 정수배라서, 같은 그림을 같은 자리에 다시 그리는 셈이다.
/// 화면에 보이는 바닥은 한 픽셀도 안 바뀐다(눈에 띄는 '툭' 하는 이동이 없다).
///
/// 매 프레임 검사하지 않는다. 맵이 옮겨 갈 때(PlayArea)만 부른다.
/// 3×3이면 가운데 조각 어디에 서 있어도 사방으로 조각 하나씩 여유가 있어서,
/// 맵(36칸)과 카메라 시야(가로 약 27칸)를 넉넉히 덮는다.
///
/// 타일맵 그림의 위아래, 좌우 끝이 이어지는 그림이어야 이음매가 안 보인다.
/// </summary>
public class InfiniteGround : MonoBehaviour
{
    [Tooltip("조각 크기(월드 단위). 0이면 첫 타일맵 크기로 정한다.")]
    [SerializeField] private Vector2 period;

    private Vector2 _origin;   // 처음 자리. 조각은 늘 여기서 Period의 정수배만큼 떨어진 자리에 선다

    private void Awake()
    {
        _origin = transform.position;

        Tilemap source = GetComponentInChildren<Tilemap>();
        if (source == null)
        {
            Debug.LogError("[InfiniteGround] 자식에 Tilemap이 없다.", this);
            return;
        }

        if (period == Vector2.zero)
        {
            Vector3 cell = source.layoutGrid != null ? source.layoutGrid.cellSize : Vector3.one;
            period = new Vector2(source.size.x * cell.x, source.size.y * cell.y);
        }

        // 바닥은 그림일 뿐이다. 카메라 경계는 PlayArea가 따로 들고 있으니 바닥 콜라이더는 끈다
        foreach (Collider2D collider in source.GetComponents<Collider2D>())
            collider.enabled = false;

        // 가운데(원본)를 둘러싼 8조각
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            if (x == 0 && y == 0) continue;

            Tilemap copy = Instantiate(source, transform);
            copy.name = $"{source.name} ({x},{y})";
            copy.transform.localPosition = source.transform.localPosition + new Vector3(x * period.x, y * period.y, 0f);
        }
    }

    /// <summary>worldPosition을 품는 조각이 가운데 오도록 바닥 전체를 조각 크기 단위로 옮긴다.</summary>
    public void Recenter(Vector2 worldPosition)
    {
        if (period.x <= 0f || period.y <= 0f) return;

        Vector2 offset = worldPosition - _origin;
        transform.position = _origin + new Vector2(
            Mathf.Round(offset.x / period.x) * period.x,
            Mathf.Round(offset.y / period.y) * period.y);
    }
}
