using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 초대장이 오고, 거절한 초대장이 돌아가는 우체통(카페 왼쪽 아래).
/// 새 편지가 오면 위에 "!" 말풍선이 떠서 통통 튄다. 우체통을 열면 사라진다.
/// 편지가 없으면 눌러도 아무 반응이 없다. 있으면 열려서 봉투들이 펼쳐진다.
///   마우스를 올리면 봉투 뚜껑이 반쯤 열리고(닫힘 시트를 거꾸로 Hover Frame까지), 떼면 다시 닫힌다.
///   누르면 나머지는 사라지고, 고른 봉투가 가운데로 커지며 지금 프레임부터 끝까지 마저 열린다 → Picked(초대장 번호).
/// 무엇이 들어 있는지, 언제 열 수 있는지는 BossInvitation이 정한다(SetLetters, CanOpen).
/// </summary>
[RequireComponent(typeof(Image), typeof(Button))]
public class Mailbox : MonoBehaviour
{
    [Header("우체통 그림")]
    public Sprite emptySprite;
    public Sprite fullSprite;
    public Sprite openSprite;

    [Header("새 편지 알림")]
    [Tooltip("우체통 위에 뜨는 \"!\" 말풍선")]
    public Sprite alertSprite;

    [Tooltip("우체통 윗변 가운데에서 말풍선까지(아래쪽 끝 기준)")]
    public Vector2 alertOffset = new Vector2(2f, 2f);

    [Tooltip("통통 튀는 높이와 한 번 튀는 시간(초)")]
    public float bobHeight = 2f;
    public float bobSeconds = 0.5f;

    [Header("봉투 고르기")]
    [Tooltip("봉투를 펼칠 캔버스. 초대 버튼이 있는 Overlay 캔버스를 넣는다(의자 등 월드 UI보다 위에 그려지고 마우스도 먼저 받는다). " +
             "비우면 우체통이 있는 캔버스")]
    public Canvas panelCanvas;

    [Tooltip("봉투 한 장 크기(초대 버튼과 같게)")]
    public Vector2 envelopeSize = new Vector2(96f, 120f);

    [Tooltip("펼쳐 놓을 때 봉투 크기 배율")]
    public float envelopeScale = 0.6f;

    [Tooltip("봉투 사이 간격")]
    public float spacing = 80f;

    [Tooltip("고른 봉투가 가운데로 가는 시간(초)")]
    public float moveSeconds = 0.3f;

    [Tooltip("뒤 배경을 어둡게")]
    [Range(0f, 1f)] public float dim = 0.6f;

    [Header("봉투 열림 (닫힘 시트 프레임 번호)")]
    [Tooltip("1초에 몇 프레임(애니메이션과 같게 12)")]
    public float frameRate = 12f;

    [Tooltip("마우스를 올리면 여기까지 열린다. 0이 다 열림, 마지막이 닫힘")]
    public int hoverFrame = 7;

    /// <summary>지금 열어도 되는지. 비어 있으면 언제든.</summary>
    public Func<bool> CanOpen;

    /// <summary>봉투를 골랐고, 가운데에서 다 열렸다.</summary>
    public event Action<int> Picked;

    /// <summary>우체통을 열었다(새 편지 알림을 끌 때).</summary>
    public event Action Opened;

    private readonly List<(int index, Sprite[] frames)> letters = new List<(int index, Sprite[] frames)>();
    private Image image;
    private GameObject panel;
    private Image backdrop;     // 뒤의 반투명 검은 바탕
    private RectTransform alert;
    private Coroutine bob;

    public bool HasMail => letters.Count > 0;

    /// <summary>편지가 들어가는 입구(투입구)의 화면 좌표. 우체통이 월드 캔버스에 있어도 맞게 카메라로 옮긴다.</summary>
    public Vector2 SlotScreenPoint
    {
        get
        {
            var rect = (RectTransform)transform;
            Vector3 world = rect.TransformPoint(rect.rect.center + new Vector2(0f, rect.rect.height * 0.15f));
            return RectTransformUtility.WorldToScreenPoint(CameraOf(GetComponentInParent<Canvas>()), world);
        }
    }

    /// <summary>캔버스를 그리는 카메라. Overlay면 null.</summary>
    public static Camera CameraOf(Canvas canvas)
    {
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;
        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
        return canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
    }

    private void Awake()
    {
        image = GetComponent<Image>();
        GetComponent<Button>().onClick.AddListener(Open);
        BuildAlert();
        UpdateSprite();
    }

    /// <summary>들어 있는 편지. frames는 닫힘 시트 순서(0 = 다 열림 … 마지막 = 닫힘).</summary>
    public void SetLetters(IEnumerable<(int index, Sprite[] frames)> mail)
    {
        letters.Clear();
        letters.AddRange(mail);
        UpdateSprite();
    }

    public void Close()
    {
        if (panel != null) Destroy(panel);
        panel = null;
        UpdateSprite();
    }

    private void UpdateSprite()
    {
        if (image == null) return;
        image.sprite = panel != null ? openSprite : HasMail ? fullSprite : emptySprite;
    }

    private void Open()
    {
        if (panel != null || !HasMail) return;   // 편지가 없으면 아무 반응 없음
        if (CanOpen != null && !CanOpen()) return;

        if (AudioManager.instance != null) AudioManager.instance.Play();
        BuildPanel();
        UpdateSprite();
        Opened?.Invoke();
    }

    // ───────── 새 편지 알림 ─────────

    private void BuildAlert()
    {
        if (alertSprite == null) return;

        var go = new GameObject("Alert", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);

        Image img = go.GetComponent<Image>();
        img.sprite = alertSprite;
        img.raycastTarget = false;

        alert = (RectTransform)go.transform;
        alert.anchorMin = alert.anchorMax = new Vector2(0.5f, 1f);
        alert.pivot = new Vector2(0.5f, 0f);
        alert.sizeDelta = alertSprite.rect.size;
        alert.anchoredPosition = alertOffset;
        go.SetActive(false);
    }

    public void SetAlert(bool on)
    {
        if (alert == null || alert.gameObject.activeSelf == on) return;

        alert.gameObject.SetActive(on);
        if (bob != null) StopCoroutine(bob);
        bob = on ? StartCoroutine(Bob()) : null;
        if (!on) alert.anchoredPosition = alertOffset;
    }

    // 픽셀 그림이라 부드럽게 말고 한 칸씩 위아래로
    private IEnumerator Bob()
    {
        var wait = new WaitForSecondsRealtime(bobSeconds * 0.5f);
        while (true)
        {
            alert.anchoredPosition = alertOffset + Vector2.up * bobHeight;
            yield return wait;
            alert.anchoredPosition = alertOffset;
            yield return wait;
        }
    }

    // ───────── 봉투 펼치기 ─────────

    private void BuildPanel()
    {
        Canvas host = panelCanvas != null ? panelCanvas : GetComponentInParent<Canvas>().rootCanvas;
        Transform canvas = host.transform;

        panel = new GameObject("[UI] Mailbox Letters", typeof(RectTransform));
        panel.transform.SetParent(canvas, false);
        panel.transform.SetAsLastSibling();
        Stretch((RectTransform)panel.transform);

        // 바탕을 누르면 그냥 닫힌다
        Image back = NewImage("Dim");
        Stretch(back.rectTransform);
        back.color = new Color(0f, 0f, 0f, dim);
        backdrop = back;
        Button backButton = back.gameObject.AddComponent<Button>();
        backButton.transition = Selectable.Transition.None;
        backButton.navigation = new Navigation { mode = Navigation.Mode.None };
        backButton.onClick.AddListener(Close);

        var envelopes = new List<MailboxEnvelope>();
        float left = -(letters.Count - 1) * spacing * 0.5f;

        for (int k = 0; k < letters.Count; k++)
        {
            Image img = NewImage("Envelope");
            RectTransform rect = img.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = envelopeSize;
            rect.anchoredPosition = new Vector2(left + k * spacing, 0f);
            rect.localScale = Vector3.one * envelopeScale;
            img.preserveAspect = true;

            int index = letters[k].index;
            MailboxEnvelope envelope = img.gameObject.AddComponent<MailboxEnvelope>();
            envelope.Init(letters[k].frames, frameRate, hoverFrame, () => StartCoroutine(PickRoutine(index, envelope, envelopes)));
            envelopes.Add(envelope);
        }
    }

    // 나머지는 사라지고, 고른 봉투는 가운데로 커지면서 지금 프레임부터 끝까지 마저 열린다
    private IEnumerator PickRoutine(int index, MailboxEnvelope chosen, List<MailboxEnvelope> all)
    {
        if (AudioManager.instance != null) AudioManager.instance.Play();
        foreach (MailboxEnvelope e in all) e.Lock();
        chosen.OpenFully();

        // 고른 뒤엔 바탕을 눌러도 닫히지 않게(열리던 초대장까지 꺼지지 않게). 바탕은 같이 걷힌다
        backdrop.raycastTarget = false;

        RectTransform rect = (RectTransform)chosen.transform;
        Vector2 from = rect.anchoredPosition;
        Vector3 fromScale = rect.localScale;

        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / moveSeconds)
        {
            foreach (MailboxEnvelope e in all)
                if (e != chosen) e.SetAlpha(1f - k * 3f);   // 금방 사라진다
            backdrop.color = new Color(0f, 0f, 0f, dim * (1f - k));

            rect.anchoredPosition = Vector2.Lerp(from, Vector2.zero, k);
            rect.localScale = Vector3.Lerp(fromScale, Vector3.one, k);
            yield return null;
        }

        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;
        backdrop.gameObject.SetActive(false);
        foreach (MailboxEnvelope e in all)
            if (e != chosen) e.gameObject.SetActive(false);

        yield return new WaitUntil(() => chosen.FullyOpen);

        Close();
        Picked?.Invoke(index);
    }

    private Image NewImage(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(panel.transform, false);
        return go.GetComponent<Image>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}

/// <summary>
/// 우체통에서 펼친 봉투 한 장. 닫힘 시트 프레임을 직접 넘긴다(0 = 다 열림 … 마지막 = 닫힘).
/// 목표 프레임만 바꾸면 지금 프레임에서 한 칸씩 그쪽으로 간다 → 열리던 중에 눌러도 이어서 열린다.
/// </summary>
public class MailboxEnvelope : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private Sprite[] frames;
    private float frameRate;
    private int hoverFrame;
    private Action onClick;

    private Image image;
    private int frame;
    private int target;
    private bool locked;     // 하나를 골랐다. 더는 마우스에 반응하지 않는다
    private Coroutine stepping;

    private int Closed => frames.Length - 1;

    public bool FullyOpen => frame == 0;

    public void Init(Sprite[] sprites, float fps, int hover, Action click)
    {
        image = GetComponent<Image>();
        frames = sprites != null && sprites.Length > 0 ? sprites : new Sprite[] { null };
        frameRate = Mathf.Max(1f, fps);
        hoverFrame = Mathf.Clamp(hover, 0, Closed);
        onClick = click;

        frame = target = Closed;
        image.sprite = frames[frame];
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!locked) MoveTo(hoverFrame);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!locked) MoveTo(Closed);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!locked) onClick?.Invoke();
    }

    public void Lock()
    {
        locked = true;
        image.raycastTarget = false;
    }

    /// <summary>지금 프레임에서 이어서 끝까지 연다.</summary>
    public void OpenFully() => MoveTo(0);

    public void SetAlpha(float alpha) => image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));

    private void MoveTo(int frameIndex)
    {
        target = frameIndex;
        if (stepping == null) stepping = StartCoroutine(Step());
    }

    private IEnumerator Step()
    {
        var wait = new WaitForSecondsRealtime(1f / frameRate);
        while (frame != target)
        {
            yield return wait;
            frame += frame < target ? 1 : -1;
            image.sprite = frames[frame];
        }
        stepping = null;
    }
}
