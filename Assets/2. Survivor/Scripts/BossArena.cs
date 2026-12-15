using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 보스전 경기장. 동방처럼 한 화면 안에서 보스와 싸운다.
///
/// 보스와 대화가 끝나면(Begin) 플레이어와 보스 사이 한가운데를 경기장 가운데로 삼는다.
///   - 카메라를 경기장 가운데에 고정한다(플레이어를 따라가지 않는다)
///   - 시야를 Lens Size로 조금 넓힌다. 경기장 크기 = 그 시야가 보여 주는 화면 크기
///   - 화면 테두리에 벽(Wall 레이어)을 세워 플레이어가 못 나가게 하고, 테두리 선을 그린다
/// 보스가 사라지면(End) 카메라를 플레이어에게 돌려주고 벽을 걷는다.
///
/// 보스 패턴 중 "맵 가장자리에서 쓸고 오는 탄"처럼 자리를 정해 쏘는 것은 Origin(경기장 가운데)을 기준으로 쏜다.
/// 보스는 Area(경기장 안쪽, 테두리에서 Boss Margin만큼 안)를 벗어나지 않는다. 보스 스크립트가 여기를 본다.
///
/// 씬에 없으면 GameManager가 알아서 하나 만든다. 숫자를 바꾸고 싶을 때만 씬에 두면 된다.
/// </summary>
public class BossArena : MonoBehaviour
{
    [Tooltip("경기장 시야(카메라 Orthographic Size). 평소(5)보다 크면 넓게 보인다. " +
             "16:9에서 9.5를 넘기면 화면 가로가 맵(34칸)보다 넓어진다.")]
    [Range(5f, 9.5f)]
    [SerializeField] private float lensSize = 7.5f;

    [Tooltip("경기장 시야로 물러나는(줌아웃) 데 걸리는 시간(초). 끝나야 보스가 공격을 시작한다. 끝날 때 돌아오는 것도 같은 시간.")]
    [Min(0.01f)]
    [SerializeField] private float zoomSeconds = 2f;

    [Tooltip("보스가 경기장 테두리에서 떨어져 있을 거리.")]
    [SerializeField] private float bossMargin = 1.5f;

    [Header("테두리")]
    [SerializeField] private float wallThickness = 2f;
    [SerializeField] private float lineWidth = 0.08f;
    [SerializeField] private Color lineColor = new Color(1f, 1f, 1f, 0.6f);

    // ── 지금 경기장(보스 스크립트가 본다) ──
    public static bool Active { get; private set; }
    public static Vector2 AreaMin { get; private set; }
    public static Vector2 AreaMax { get; private set; }
    public static float LensSize { get; private set; }

    /// <summary>줌아웃(과 되돌아오기)에 걸리는 시간(초).</summary>
    public float ZoomSeconds => zoomSeconds;

    /// <summary>평소 시야(from)와 경기장 시야 사이를 Zoom Seconds 만에 오가는 속도(초당 렌즈 크기).</summary>
    public static float ZoomSpeed(float from) => Mathf.Max(0.01f, Mathf.Abs(LensSize - from)) / _zoomSeconds;

    private static float _zoomSeconds = 2f;
    public static Vector2 HalfSize { get; private set; }

    /// <summary>패턴의 기준점. 경기장이 있으면 경기장 가운데, 없으면 원점.</summary>
    public static Vector2 Origin { get; private set; }

    /// <summary>경기장이 켜져 있으면 경기장 안(테두리에서 Boss Margin 안쪽)으로, 아니면 min~max로 자른다.</summary>
    public static Vector2 Clamp(Vector2 p, Vector2 min, Vector2 max)
    {
        if (Active)
        {
            min = AreaMin;
            max = AreaMax;
        }
        return new Vector2(Mathf.Clamp(p.x, min.x, max.x), Mathf.Clamp(p.y, min.y, max.y));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active = false;
        Origin = Vector2.zero;
    }

    private Vector2 center;

    private CinemachineCamera _camera;
    private Transform _oldFollow;
    private Transform _focus;
    private GameObject _walls;

    /// <summary>보스전 시작. arenaCenter를 가운데로 카메라를 고정하고 벽을 세운다.</summary>
    public void Begin(Vector2 arenaCenter, Transform player)
    {
        if (Active) End();
        center = arenaCenter;

        float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        HalfSize = new Vector2(lensSize * aspect, lensSize);
        LensSize = lensSize;
        _zoomSeconds = zoomSeconds;

        Vector2 margin = new Vector2(bossMargin, bossMargin);
        AreaMin = center - HalfSize + margin;
        AreaMax = center + HalfSize - margin;

        // 카메라: 플레이어 대신 경기장 가운데를 본다(Cinemachine이 부드럽게 옮겨 간다)
        if (player != null) _camera = player.GetComponentInChildren<CinemachineCamera>();

        if (_focus == null)
        {
            _focus = new GameObject("Boss Arena Focus").transform;
            _focus.SetParent(transform, false);
        }
        _focus.position = center;

        if (_camera != null)
        {
            _oldFollow = _camera.Follow;
            _camera.Follow = _focus;
        }

        BuildWalls();
        Origin = center;
        Active = true;
    }

    /// <summary>보스전 끝. 카메라와 시야를 돌려놓고 벽을 걷는다.</summary>
    public void End()
    {
        Active = false;
        Origin = Vector2.zero;

        if (_camera != null) _camera.Follow = _oldFollow;
        _camera = null;
        _oldFollow = null;

        if (_walls != null) Destroy(_walls);
        _walls = null;
    }

    private void OnDestroy()
    {
        if (Active) End();
    }

    // 화면 네 변 바깥에 두께 있는 벽, 안쪽 경계에 테두리 선
    private void BuildWalls()
    {
        _walls = new GameObject("Boss Arena Walls");
        _walls.transform.SetParent(transform, false);
        _walls.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // 벽 위치는 월드 좌표로 계산한다
        // 맵 벽과 같은 Wall 레이어. 플레이어가 막히고, 벽에 닿으면 터지는 탄(써니)도 여기서 터진다
        int wallLayer = LayerMask.NameToLayer("Wall");
        _walls.layer = wallLayer >= 0 ? wallLayer : gameObject.layer;

        Vector2 h = HalfSize;
        float t = wallThickness;
        AddWall(new Vector2(0f, h.y + t / 2f), new Vector2(h.x * 2f + t * 2f, t));    // 위
        AddWall(new Vector2(0f, -h.y - t / 2f), new Vector2(h.x * 2f + t * 2f, t));   // 아래
        AddWall(new Vector2(-h.x - t / 2f, 0f), new Vector2(t, h.y * 2f));            // 왼쪽
        AddWall(new Vector2(h.x + t / 2f, 0f), new Vector2(t, h.y * 2f));             // 오른쪽

        LineRenderer line = _walls.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 4;
        line.startWidth = line.endWidth = lineWidth;
        line.startColor = line.endColor = lineColor;
        line.sortingOrder = 100;
        line.material = new Material(Shader.Find("Sprites/Default"));

        Vector2 inset = new Vector2(lineWidth, lineWidth) * 0.5f;
        Vector2 min = center - h + inset, max = center + h - inset;
        line.SetPosition(0, new Vector3(min.x, min.y, 0f));
        line.SetPosition(1, new Vector3(min.x, max.y, 0f));
        line.SetPosition(2, new Vector3(max.x, max.y, 0f));
        line.SetPosition(3, new Vector3(max.x, min.y, 0f));
    }

    private void AddWall(Vector2 offset, Vector2 size)
    {
        BoxCollider2D box = _walls.AddComponent<BoxCollider2D>();
        box.offset = center + offset;
        box.size = size;
    }
}
