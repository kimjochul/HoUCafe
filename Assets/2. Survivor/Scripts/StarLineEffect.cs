using System.Collections.Generic;
using UnityEngine;

/// 별이 왼쪽 위에서 오른쪽 아래로 내려가며 지나온 자리에 선을 남기는 이펙트.
/// 선은 별 뒤로 trailPixels만큼만 남고 그보다 오래된 부분은 지워진다.
/// 그래서 선이 화면에 영원히 깔리지 않고 긴 꼬리가 따라 내려가는 모양이 된다.
///
/// 선은 대각선 타일을 모서리끼리 이어 붙여 만든다. 회전도 스케일도 쓰지 않으므로
/// 아무리 길어져도 도트가 뭉개지지 않고 계단이 고르게 이어진다.
/// 양 끝만 타일을 잘라 쓰므로 별은 1픽셀 단위로 움직인다.
///
/// 오브젝트 구성:
///   StarLineEffect (이 스크립트. 이 자리가 선이 시작되는 왼쪽 위 지점)
///    ├─ Line  (SpriteRenderer, LineDiagonal. 이게 타일의 본보기가 된다)
///    └─ Star  (SpriteRenderer, 별 스프라이트)
public class StarLineEffect : MonoBehaviour
{
    [Header("참조")]
    public SpriteRenderer lineRenderer;   // 타일 본보기. 머티리얼과 소팅을 그대로 복제한다
    public Transform star;                // 별 Transform

    [Header("움직임")]
    public int travelTiles = 50;          // 별이 가는 거리(타일). 타일 하나가 스프라이트 한 장
    public int trailTiles = 18;           // 별 뒤로 남는 길이(타일). 이보다 오래된 자리는 지워진다
    public float duration = 0.8f;         // 끝까지 가는 데 걸리는 시간(초)
    public AnimationCurve ease = AnimationCurve.Linear(0, 0, 1, 1);
    public bool loop = false;
    public bool destroyOnEnd = false;

    [Header("색 (흰색 스프라이트에 곱해짐)")]
    public Color color = Color.white;

    /// <summary>
    /// 켜고 나서 완전히 끝날 때까지 걸리는 시간.
    /// 별이 끝까지 가는 데 duration이 걸리고, 거기서 꼬리를 마저 거두는 시간이 더 붙는다.
    /// duration만 기다리면 꼬리가 남은 채로 잘린다.
    /// </summary>
    public float TotalTime => duration * (1f + (float)trailTiles / Mathf.Max(1, travelTiles));

    private Sprite[] _slices;                   // 타일을 왼쪽 위부터 n픽셀만 잘라 둔 것
    private readonly List<SpriteRenderer> _tiles = new List<SpriteRenderer>();

    private float _ppu;
    private int _size;          // 타일 한 변의 픽셀 수
    private int _travelPixels;
    private int _trailPixels;

    private float _head;        // 별이 출발점에서 간 거리(픽셀)
    private float _tail;        // 선이 남아 있는 가장 오래된 자리(픽셀)
    private int _lastHead = -1;
    private int _lastTail = -1;

    private void Awake()
    {
        Sprite source = lineRenderer != null ? lineRenderer.sprite : null;

        if (source == null)
        {
            Debug.LogError("[StarLineEffect] Line에 대각선 스프라이트가 비어 있다.", this);
            enabled = false;
            return;
        }

        _ppu = source.pixelsPerUnit;
        _size = Mathf.RoundToInt(Mathf.Min(source.rect.width, source.rect.height));

        BuildSlices(source);
        BuildTiles();
    }

    private void OnEnable()
    {
        _head = 0f;
        _tail = 0f;
        _lastHead = -1;
        _lastTail = -1;

        ApplyColor();

        if (star != null) star.gameObject.SetActive(true);

        Layout();
    }

    /// <summary>
    /// 타일을 왼쪽 위부터 n x n만 잘라 둔 스프라이트를 미리 만든다.
    /// 대각선은 어느 모서리에서 잘라도 같은 그림이라, 머리 쪽과 꼬리 쪽이 이걸 같이 쓴다.
    /// 꼬리는 잘라낸 길이만큼 자리를 밀어서 놓으면 된다.
    /// </summary>
    private void BuildSlices(Sprite source)
    {
        Rect rect = source.rect;

        _slices = new Sprite[_size + 1];

        for (int n = 1; n <= _size; n++)
        {
            // 텍스처 좌표는 아래가 0이라 위쪽에서 잘라낸다
            Rect cut = new Rect(rect.x, rect.y + rect.height - n, n, n);

            _slices[n] = Sprite.Create(source.texture, cut,
                                       new Vector2(0f, 1f),     // 피벗: 왼쪽 위
                                       _ppu, 0, SpriteMeshType.FullRect);
            _slices[n].name = source.name + "_" + n;
        }
    }

    /// <summary>
    /// 꼬리가 걸칠 수 있는 타일 수만큼 미리 만들어 둔다.
    /// 꼬리 길이가 타일 경계에 걸치면 한 장이 더 필요하므로 두 장을 더 둔다.
    /// </summary>
    private void BuildTiles()
    {
        _travelPixels = Mathf.Max(1, travelTiles) * _size;
        _trailPixels = Mathf.Max(1, trailTiles) * _size;

        int need = _trailPixels / _size + 2;

        _tiles.Add(lineRenderer);

        for (int i = 1; i < need; i++)
        {
            SpriteRenderer copy = Instantiate(lineRenderer, lineRenderer.transform.parent);
            copy.name = lineRenderer.name + "_" + i;
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = Vector3.one;

            _tiles.Add(copy);
        }
    }

    private void Update()
    {
        float speed = _travelPixels / Mathf.Max(0.0001f, duration);

        // 머리는 끝까지 가면 멈춘다. 꼬리는 계속 따라와 선을 뒤에서부터 지운다.
        // 그래서 마지막에 선이 툭 사라지지 않고 빨려 들어가듯 줄어든다.
        _head = Mathf.Min(_head + speed * Time.deltaTime, _travelPixels);
        _tail = Mathf.Max(_tail, _head - _trailPixels);

        if (_head >= _travelPixels)
        {
            _tail += speed * Time.deltaTime;

            // 별은 이미 맵 밖이다. 꼬리만 남기고 숨긴다
            if (star != null && star.gameObject.activeSelf) star.gameObject.SetActive(false);
        }

        Layout();

        if (_tail < _travelPixels) return;

        if (loop)
        {
            OnEnable();
            return;
        }

        // enabled를 끄면 Update가 멈춘다. 다시 켜면 OnEnable이 불려 처음부터 간다.
        // 이때 타일과 별은 이미 다 숨겨진 뒤라 화면에 아무것도 안 남는다.
        if (destroyOnEnd) Destroy(gameObject);
        else enabled = false;
    }

    /// <summary>머리와 꼬리 사이를 타일로 채운다. 양 끝 타일만 잘라 쓴다.</summary>
    private void Layout()
    {
        // 픽셀 단위로 끊어야 도트가 어긋나지 않는다
        int head = Mathf.RoundToInt(ease.Evaluate(Mathf.Clamp01(_head / _travelPixels)) * _travelPixels);
        int tail = Mathf.Min(Mathf.RoundToInt(_tail), head);

        // 같은 픽셀이면 그릴 게 그대로다
        if (head == _lastHead && tail == _lastTail) return;

        _lastHead = head;
        _lastTail = tail;

        // 별은 픽셀 한가운데에 놓는다
        if (star != null) star.localPosition = Diagonal(head + 0.5f);

        int used = 0;

        // 꼬리가 걸친 타일부터 머리가 걸친 타일까지 차례로 채운다
        for (int pixel = tail; pixel < head && used < _tiles.Count; used++)
        {
            int tileEnd = (pixel / _size + 1) * _size;      // 이 타일이 끝나는 픽셀
            int visible = Mathf.Min(head, tileEnd) - pixel; // 이 타일에서 보여 줄 길이

            SpriteRenderer tile = _tiles[used];
            tile.enabled = true;
            tile.sprite = _slices[Mathf.Clamp(visible, 1, _size)];
            tile.transform.localPosition = Diagonal(pixel);

            pixel += visible;
        }

        // 남는 타일은 꺼 둔다
        for (int i = used; i < _tiles.Count; i++)
            _tiles[i].enabled = false;
    }

    /// <summary>출발점에서 pixel만큼 간 자리. 오른쪽 아래로 45도.</summary>
    private Vector3 Diagonal(float pixel) => new Vector3(pixel / _ppu, -pixel / _ppu, 0f);

    private void ApplyColor()
    {
        foreach (SpriteRenderer tile in _tiles)
            if (tile != null) tile.color = color;

        SpriteRenderer starRenderer = star != null ? star.GetComponent<SpriteRenderer>() : null;
        if (starRenderer != null) starRenderer.color = color;
    }

    private void OnValidate()
    {
        if (Application.isPlaying) ApplyColor();
    }

    private void OnDestroy()
    {
        if (_slices == null) return;

        foreach (Sprite slice in _slices)
            if (slice != null) Destroy(slice);
    }
}