using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 요우무 쪽 연출. 그림 바꾸기는 Animator(Youmu Battle 컨트롤러)의 트리거로 한다.
///   맞을 때: 베기 이펙트 → (맞는 순간) 피해 적용 + Hit 클립 + 좌우로 흔들림 + 요우무 옆 빈 곳에 피해 숫자 → 잠깐 쉬고 끝
///            Hit 클립이 끝나면 Idle로 돌아가 원래 그림이 된다.
///   즉살 루트: 쓰러진 그림(ShowDead) → 흐릿하게 사라짐(FadeOut)
///   그냥 쓰러뜨림: 대사에 맞춰 눈을 감았다 떴다 한다(SetEyesClosed, Defeated 클립)
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
public class YoumuHitEffect : MonoBehaviour
{
    public static YoumuHitEffect instance;

    [Header("베기 이펙트")]
    [Tooltip("요우무 위에 잠깐 띄울 베기 이펙트 프리팹")]
    public GameObject slashPrefab;

    [Tooltip("요우무 위치에서 이만큼 옮겨 띄운다")]
    public Vector2 slashOffset;

    [Min(0f)] public float slashScale = 2f;

    [Tooltip("이펙트가 나오고 요우무가 맞기까지의 시간(초). 이펙트는 이때 사라진다.")]
    [Min(0f)] public float slashTime = 0.4f;

    [Tooltip("이펙트의 Order in Layer. 요우무(1)보다 커야 앞에 보인다.")]
    public int slashSortingOrder = 50;

    [Header("맞는 연출")]
    [Tooltip("좌우로 흔들리는 시간(초). 점점 잦아든다.")]
    [Min(0f)] public float shakeTime = 0.4f;

    [Tooltip("흔들리는 폭(유니티 칸)")]
    [Min(0f)] public float shakeAmount = 0.2f;

    [Tooltip("흔들림이 끝나고 대사가 뜨기까지의 시간(초)")]
    [Min(0f)] public float afterHitDelay = 0.3f;

    [Header("피해 숫자")]
    [Tooltip("맞을 때 피해를 띄울 글자(화면 UI). 꺼 둔 채로 두면 맞을 때만 켜진다.")]
    public TMP_Text damageText;

    [Tooltip("요우무 그림 가장자리에서 이만큼(유니티 칸) 떨어진 곳에 띄운다. 위·아래·왼쪽·오른쪽 중 무작위.")]
    [Min(0f)] public float damageGap = 0.4f;

    [Tooltip("숫자가 떠 있는 시간(초). 이 동안 조금 떠오르며 흐려진다.")]
    [Min(0.1f)] public float damageShowTime = 0.9f;

    [Header("막기")]
    [Tooltip("공격 버튼을 누르면 바뀌는 막을 자세(youmu_sheet2_0)")]
    public Sprite guardSprite;

    [Tooltip("공격을 막아 냈을 때 칼이 빛나는 그림(youmu_sheet2_1)")]
    public Sprite blockSprite;

    [Tooltip("베기 이펙트가 끝난 뒤 빛나는 칼을 더 보여 주는 시간(초)")]
    [Min(0f)] public float blockHoldTime = 0.3f;

    [Header("쓰러짐 (즉살 루트)")]
    [Tooltip("화면이 깜빡인 뒤 보일 쓰러진 요우무 그림(youmu_sheet2_11)")]
    public Sprite deadSprite;

    [Header("슉 사라짐 (쓰러뜨림·자비 엔딩)")]
    [Tooltip("슉 사라지는 데 걸리는 시간(초). 짧을수록 빠르다.")]
    [Min(0.05f)] public float vanishTime = 0.25f;

    [Tooltip("흐릿하게 사라지는 데 걸리는 시간(초)")]
    [Min(0.05f)] public float fadeTime = 1.5f;

    private SpriteRenderer spriteRenderer;
    private Animator animator;
    private Sprite idleSprite;   // 원래 자세. 막기가 끝나면 이걸로 되돌린다

    private static readonly int HitID = Animator.StringToHash("Hit");
    private static readonly int EyesClosedID = Animator.StringToHash("EyesClosed");

    private static readonly Vector2[] Sides = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

    private void Awake()
    {
        instance = this;
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        idleSprite = spriteRenderer.sprite;

        if (damageText != null) damageText.gameObject.SetActive(false);
    }

    // ───────── 맞는 연출 ─────────

    /// <summary>연출을 재생한다. hit는 맞는 순간 피해를 주고 그 양을 돌려주고, onDone은 연출이 끝나면 그 양을 받는다.</summary>
    public void Play(Func<int> hit, Action<int> onDone) => StartCoroutine(PlayRoutine(hit, onDone));

    private IEnumerator PlayRoutine(Func<int> hit, Action<int> onDone)
    {
        // 1. 베기
        GameObject slash = SpawnSlash();
        yield return new WaitForSeconds(slashTime);
        if (slash != null) Destroy(slash);

        // 2. 맞는 순간: 막을 자세를 풀고 피해 + 숫자 + Hit 클립 + 흔들림
        EndGuard();
        int damage = hit();
        if (damageText != null) StartCoroutine(ShowDamage(damage));
        animator.SetTrigger(HitID);

        Vector3 home = transform.localPosition;
        for (float t = 0f; t < shakeTime; t += Time.deltaTime)
        {
            float fade = 1f - t / shakeTime;
            transform.localPosition = home + Vector3.right * (Mathf.Sin(t * 60f) * shakeAmount * fade);
            yield return null;
        }

        transform.localPosition = home;

        // 3. 잠깐 쉬고 끝
        yield return new WaitForSeconds(afterHitDelay);
        onDone?.Invoke(damage);
    }

    // ───────── 막기 ─────────

    /// <summary>
    /// 막을 자세를 잡는다(공격 버튼을 누를 때). 애니메이터가 켜져 있으면 매 프레임 원래 그림을 다시 쓰므로 끈다.
    /// </summary>
    public void Guard()
    {
        if (guardSprite == null) return;

        animator.enabled = false;
        spriteRenderer.sprite = guardSprite;
    }

    /// <summary>막기 연출: 베기 이펙트가 도는 동안 칼이 빛나고, 끝나면 원래 자세로 돌아온 뒤 onDone.</summary>
    public void PlayBlocked(Action onDone) => StartCoroutine(BlockedRoutine(onDone));

    private IEnumerator BlockedRoutine(Action onDone)
    {
        GameObject slash = SpawnSlash();
        if (blockSprite != null)
        {
            animator.enabled = false;
            spriteRenderer.sprite = blockSprite;
        }

        yield return new WaitForSeconds(slashTime);
        if (slash != null) Destroy(slash);

        yield return new WaitForSeconds(blockHoldTime);
        EndGuard();

        yield return new WaitForSeconds(afterHitDelay);
        onDone?.Invoke();
    }

    /// <summary>
    /// 원래 자세로 돌아가고 애니메이터를 다시 켠다. 그림을 먼저 되돌려야
    /// 애니메이터가 막기 그림을 기본값으로 잡지 않는다.
    /// </summary>
    private void EndGuard()
    {
        if (animator.enabled) return;

        spriteRenderer.sprite = idleSprite;
        animator.enabled = true;
    }

    private GameObject SpawnSlash()
    {
        if (slashPrefab == null) return null;

        GameObject slash = Instantiate(slashPrefab, transform.position + (Vector3)slashOffset, Quaternion.identity);
        slash.transform.localScale = Vector3.one * slashScale;

        foreach (SpriteRenderer r in slash.GetComponentsInChildren<SpriteRenderer>())
            r.sortingOrder = slashSortingOrder;

        return slash;
    }

    /// <summary>요우무와 겹치지 않게 위·아래·왼쪽·오른쪽 중 한 곳에 피해 숫자를 띄우고, 떠오르며 흐려지게 한다.</summary>
    private IEnumerator ShowDamage(int damage)
    {
        RectTransform rect = damageText.rectTransform;
        RectTransform parent = (RectTransform)rect.parent;
        Canvas canvas = damageText.canvas;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        // 그림 가장자리 + 간격만큼 떨어진 곳 (위·아래면 세로 크기, 좌우면 가로 크기 기준)
        Vector2 side = Sides[UnityEngine.Random.Range(0, Sides.Length)];
        Vector3 extents = spriteRenderer.bounds.extents;
        Vector3 world = spriteRenderer.bounds.center
            + (Vector3)(side * (Mathf.Abs(side.x) * extents.x + Mathf.Abs(side.y) * extents.y + damageGap));

        Vector2 screen = Camera.main.WorldToScreenPoint(world);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 start);

        damageText.text = damage.ToString();
        damageText.gameObject.SetActive(true);

        Color baseColor = damageText.color;
        for (float t = 0f; t < damageShowTime; t += Time.deltaTime)
        {
            float p = t / damageShowTime;
            rect.localPosition = start + Vector2.up * (40f * p);
            damageText.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - p * p);
            yield return null;
        }

        damageText.gameObject.SetActive(false);
        damageText.color = baseColor;
    }

    // ───────── 즉살 루트 ─────────

    /// <summary>피해 숫자가 사라질 때까지 기다린다.</summary>
    public IEnumerator WaitDamageHidden()
    {
        while (damageText != null && damageText.gameObject.activeSelf) yield return null;
    }

    /// <summary>
    /// 즉살 루트: 쓰러진 그림으로 바로 바꾼다(화면이 하얗게 덮인 동안 부른다).
    /// 애니메이터가 매 프레임 원래 그림을 다시 쓰지 않게 끈다.
    /// </summary>
    public void ShowDead()
    {
        animator.enabled = false;
        if (deadSprite != null) spriteRenderer.sprite = deadSprite;
    }

    /// <summary>눈을 감거나 뜬다(EyesClosed가 켜져 있는 동안 Defeated 클립). 쓰러뜨림 엔딩 대사에서 쓴다.</summary>
    public void SetEyesClosed(bool closed) => animator.SetBool(EyesClosedID, closed);

    /// <summary>슉 사라진다: 가로로 확 좁아지고 세로로 늘어나며 위로 살짝 빠진다.</summary>
    public IEnumerator Vanish()
    {
        Vector3 scale = transform.localScale;
        Vector3 pos = transform.localPosition;

        for (float t = 0f; t < vanishTime; t += Time.deltaTime)
        {
            float p = t / vanishTime;
            p = p * p;   // 처음엔 천천히, 끝에 확

            transform.localScale = new Vector3(scale.x * (1f - p), scale.y * (1f + 0.6f * p), scale.z);
            transform.localPosition = pos + Vector3.up * (0.5f * p);
            yield return null;
        }

        // 오브젝트를 끄면 YoumuStatus 같은 다른 컴포넌트까지 꺼지니까 그림만 숨긴다
        spriteRenderer.enabled = false;
        transform.localScale = scale;
        transform.localPosition = pos;
    }

    /// <summary>흐릿하게 사라진다.</summary>
    public IEnumerator FadeOut()
    {
        Color c = spriteRenderer.color;

        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            spriteRenderer.color = new Color(c.r, c.g, c.b, c.a * (1f - t / fadeTime));
            yield return null;
        }

        spriteRenderer.color = new Color(c.r, c.g, c.b, 0f);
    }
}
