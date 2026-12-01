using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// RawImage에 붙여서 사용. 왼쪽 클릭 + 드래그로 선을 그림.
// RawImage에 텍스처가 이미 들어 있으면 그 이미지를 바탕으로 그 위에 그린다.
[RequireComponent(typeof(RawImage))]
public class DrawingBoard : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("캔버스 해상도 (RawImage에 텍스처가 없을 때만 사용)")]
    [SerializeField] int textureWidth = 1024;
    [SerializeField] int textureHeight = 1024;

    [Header("색 / 브러시")]
    [SerializeField] Color backgroundColor = Color.white;   // 텍스처가 없을 때의 바탕색
    [SerializeField] Color brushColor = Color.black;
    [SerializeField, Range(1, 50)] int brushSize = 2;       // 반지름(픽셀)

    [Header("표시")]
    [SerializeField] FilterMode filterMode = FilterMode.Point; // 도트 이미지는 Point

    RectTransform rectTransform;
    Texture2D texture;
    Color32[] pixels;
    Color32[] basePixels;    // 원본 이미지 (Clear할 때 되돌릴 상태)
    Vector2Int? lastPoint;   // 직전에 칠한 지점 (선을 끊김 없이 잇기 위함)
    bool dirty;              // 이번 프레임에 텍스처를 갱신해야 하는지

    void Awake()
    {
        rectTransform = (RectTransform)transform;
        RawImage rawImage = GetComponent<RawImage>();
        Texture source = rawImage.texture;

        // 기존 텍스처가 있으면 그 크기를 그대로 사용
        if (source != null)
        {
            textureWidth = source.width;
            textureHeight = source.height;
        }

        texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false);
        texture.filterMode = filterMode;
        texture.wrapMode = TextureWrapMode.Clamp;
        pixels = new Color32[textureWidth * textureHeight];

        basePixels = source != null
            ? CopyPixels(source, textureWidth, textureHeight)
            : FillPixels(backgroundColor, pixels.Length);

        rawImage.texture = texture;
        Clear();
    }

    // 버튼 등에 연결해서 판을 지울 때 사용 (원본 이미지로 되돌림)
    public void Clear()
    {
        System.Array.Copy(basePixels, pixels, pixels.Length);
        dirty = true;
    }

    public void SetBrushColor(Color c) => brushColor = c;
    public void SetBrushSize(float size) => brushSize = Mathf.Max(1, Mathf.RoundToInt(size));

    // ---------- 원본 텍스처 복사 ----------
    // GPU에서 복사하므로 임포트 설정의 Read/Write를 켜지 않아도 되고, 압축된 텍스처도 읽을 수 있다.
    static Color32[] CopyPixels(Texture source, int w, int h)
    {
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prev = RenderTexture.active;

        Graphics.Blit(source, rt);
        RenderTexture.active = rt;

        Texture2D tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tmp.Apply(false);
        Color32[] result = tmp.GetPixels32();

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        Destroy(tmp);
        return result;
    }

    static Color32[] FillPixels(Color color, int length)
    {
        Color32 c = color;
        Color32[] result = new Color32[length];
        for (int i = 0; i < length; i++) result[i] = c;
        return result;
    }

    // ---------- 마우스 입력 ----------
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;

        if (TryGetPixel(e, out Vector2Int p))
        {
            DrawCircle(p);
            lastPoint = p;
            dirty = true;
        }
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;

        if (TryGetPixel(e, out Vector2Int p))
        {
            if (lastPoint.HasValue) DrawLine(lastPoint.Value, p);
            else DrawCircle(p);
            lastPoint = p;
            dirty = true;
        }
        else
        {
            lastPoint = null; // 판 밖으로 나가면 선을 끊음
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) lastPoint = null;
    }

    // 한 프레임에 한 번만 GPU로 업로드 (매 점마다 Apply하면 느림)
    void LateUpdate()
    {
        if (!dirty) return;
        texture.SetPixels32(pixels);
        texture.Apply(false);
        dirty = false;
    }

    // ---------- 좌표 변환 ----------
    // 화면 좌표 → RawImage 로컬 좌표 → 텍스처 픽셀 좌표
    bool TryGetPixel(PointerEventData e, out Vector2Int pixel)
    {
        pixel = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform, e.position, e.pressEventCamera, out Vector2 local))
            return false;

        Rect r = rectTransform.rect;
        float u = (local.x - r.x) / r.width;
        float v = (local.y - r.y) / r.height;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return false;

        pixel = new Vector2Int(
            Mathf.RoundToInt(u * (textureWidth - 1)),
            Mathf.RoundToInt(v * (textureHeight - 1)));
        return true;
    }

    // ---------- 그리기 ----------
    // 마우스를 빠르게 움직이면 점 사이가 벌어지므로, 두 점 사이를 원으로 촘촘히 채움
    void DrawLine(Vector2Int a, Vector2Int b)
    {
        float dist = Vector2Int.Distance(a, b);
        float spacing = Mathf.Max(1f, brushSize * 0.5f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dist / spacing));

        for (int i = 1; i <= steps; i++)
        {
            Vector2 pos = Vector2.Lerp(a, b, (float)i / steps);
            DrawCircle(new Vector2Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y)));
        }
    }

    void DrawCircle(Vector2Int c)
    {
        int r = brushSize;
        int r2 = r * r;
        Color32 col = brushColor;

        for (int y = -r; y <= r; y++)
        {
            int py = c.y + y;
            if (py < 0 || py >= textureHeight) continue;

            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y > r2) continue;
                int px = c.x + x;
                if (px < 0 || px >= textureWidth) continue;

                pixels[py * textureWidth + px] = col;
            }
        }
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
    }
}