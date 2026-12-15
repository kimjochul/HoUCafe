using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 평소에 돌아다니는 맵 영역(벽으로 둘러싸인 네모). 맵 벽 묶음(Wall)에 붙인다.
///
/// 맵은 고정된 자리에 있지 않다. 보스전이 끝나면 플레이어가 서 있는 자리를 새 가운데로 삼아
/// 벽과 카메라 경계를 통째로 옮긴다(CloseAround). 그래서 보스가 맵 끝에서 다가와도 경기장이 벽에 잘리지 않는다.
///   보스전 시작(OpenForArena) : 벽을 걷고 카메라 경계를 끈다. 경기장(BossArena)이 대신 벽을 세운다
///   보스전 끝(CloseAround)    : 플레이어 자리를 가운데로 벽과 카메라 경계를 다시 세운다
/// 바닥은 InfiniteGround가 따라온다. 둘 다 이벤트가 있을 때만 움직이고 매 프레임 하는 일은 없다.
///
/// 카메라 경계(Confiner)는 이 컴포넌트가 만든 트리거 상자를 쓴다.
/// 예전처럼 바닥 타일맵의 콜라이더를 쓰면 바닥을 옮길 때 경계까지 같이 끌려간다.
/// </summary>
[DefaultExecutionOrder(-100)]
public class PlayArea : MonoBehaviour
{
    public static PlayArea Instance { get; private set; }

    [Tooltip("벽 안쪽 크기의 절반(가로, 세로). 카메라 경계도 이 크기다.")]
    [SerializeField] private Vector2 halfSize = new Vector2(18f, 18f);

    [Tooltip("상자 같은 걸 깔 때 벽에서 떨어뜨릴 거리.")]
    [SerializeField] private float spawnMargin = 1f;

    [Tooltip("처음 맵 가운데(월드 좌표).")]
    [SerializeField] private Vector2 startCenter = Vector2.zero;

    [Tooltip("플레이어 카메라의 Confiner. 비워 두면 씬에서 찾는다.")]
    [SerializeField] private CinemachineConfiner2D confiner;

    [Tooltip("따라올 바닥. 비워 두면 씬에서 찾는다.")]
    [SerializeField] private InfiniteGround ground;

    /// <summary>지금 맵 가운데.</summary>
    public Vector2 Center { get; private set; }

    /// <summary>처음 자리에서 맵이 옮겨 간 만큼. 씬에 고정 배치한 것(별똥별 등)을 따라 옮길 때 쓴다.</summary>
    public Vector2 Shift => Center - startCenter;

    /// <summary>상자 등을 깔아도 되는 범위.</summary>
    public Vector2 SpawnMin => Center - halfSize + Vector2.one * spawnMargin;
    public Vector2 SpawnMax => Center + halfSize - Vector2.one * spawnMargin;

    private Vector3 _wallOffset;     // 맵 가운데에서 이 오브젝트(벽 묶음)까지
    private BoxCollider2D _bounds;   // 카메라 경계

    private void Awake()
    {
        Instance = this;
        Center = startCenter;
        _wallOffset = transform.position - (Vector3)startCenter;

        if (confiner == null) confiner = FindAnyObjectByType<CinemachineConfiner2D>();
        if (ground == null) ground = FindAnyObjectByType<InfiniteGround>();

        // 카메라 경계. 벽 묶음 밖(형제)에 둬야 벽을 숨길 때 같이 꺼지지 않는다
        var boundsObject = new GameObject("Play Area Bounds");
        boundsObject.layer = gameObject.layer;
        _bounds = boundsObject.AddComponent<BoxCollider2D>();
        _bounds.isTrigger = true;
        _bounds.size = halfSize * 2f;
        boundsObject.transform.position = startCenter;

        if (confiner != null)
        {
            confiner.BoundingShape2D = _bounds;
            confiner.InvalidateBoundingShapeCache();
        }
        ground?.Recenter(startCenter);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>보스전 시작. 맵 벽을 걷고 카메라 경계를 끈다. 바닥은 경기장 쪽으로 따라간다.</summary>
    public void OpenForArena(Vector2 arenaCenter)
    {
        SetWalls(false);
        if (confiner != null) confiner.enabled = false;
        ground?.Recenter(arenaCenter);
    }

    /// <summary>보스전 끝. center를 새 가운데로 벽과 카메라 경계를 세운다.</summary>
    public void CloseAround(Vector2 center)
    {
        Center = center;
        transform.position = (Vector3)center + _wallOffset;
        _bounds.transform.position = center;
        SetWalls(true);

        // 옮긴 벽 콜라이더를 이번 물리 스텝부터 바로 쓰게 한다
        Physics2D.SyncTransforms();

        if (confiner != null)
        {
            confiner.enabled = true;
            confiner.InvalidateBoundingShapeCache();
        }
        ground?.Recenter(center);
    }

    // 벽 묶음 자식(위, 아래, 왼쪽, 오른쪽 벽)을 켜고 끈다. 자기 자신을 끄면 이 컴포넌트도 꺼지니 자식만
    private void SetWalls(bool on)
    {
        foreach (Transform wall in transform)
            wall.gameObject.SetActive(on);
    }
}
