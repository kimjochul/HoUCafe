using System.Collections;
using UnityEngine;

/// <summary>
/// 전투 박스(Big / Small)와 플레이어 턴용 Dialog Box의 전환을 담당한다.
/// Dialog Box는 UI라서 스케일 대신 width를 바꿔 늘린다. (9-slice 테두리가 늘어나지 않음)
/// </summary>
public class BoxManager : MonoBehaviour
{
    public static BoxManager instance;

    [Header("전투 박스 (SpriteRenderer + Collider)")]
    [Tooltip("1800x400 큰 박스")]
    public GameObject bigBox;

    [Tooltip("400x400 작은 박스")]
    public GameObject smallBox;

    [Header("Dialog Box (UI)")]
    [Tooltip("플레이어 턴에 켜지는 UI 박스. 아이템 창이 들어가는 그 창입니다.\n앵커를 가운데 한 점으로 두세요. Stretch면 sizeDelta가 크기가 아니라 여백이 됩니다.")]
    public RectTransform dialogBox;

    [Tooltip("Dialog Box가 완전히 펼쳐졌을 때의 크기.")]
    public Vector2 fullSize = new Vector2(1800f, 400f);

    [Tooltip("Small Box에서 시작할 때의 크기.")]
    public Vector2 smallSize = new Vector2(400f, 400f);

    [Tooltip("늘어나고 줄어드는 데 걸리는 시간(초).")]
    [Min(0f)] public float resizeTime = 0.5f;

    // 직전에 사용한 전투 박스가 Big이었는지 (큰 박스 -> 작은 박스 전환 판정용)
    private bool lastUsedBig;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    /// <summary>애니메이션 없이 즉시 전투 박스 상태로 맞춘다. (전투 시작용)</summary>
    public void SetImmediate(bool useBig)
    {
        if (dialogBox != null) dialogBox.gameObject.SetActive(false);
        if (bigBox != null) bigBox.SetActive(useBig);
        if (smallBox != null) smallBox.SetActive(!useBig);
        
        lastUsedBig = useBig;
        SetPlayerActive(true, false);
    }

    /// <summary>
    /// 보스 턴 -> 플레이어 턴. 전투 박스를 끄고 Dialog Box를 켠다.
    /// 직전이 Small Box였다면 400에서 1800으로 늘어난다.
    /// </summary>
    public IEnumerator ToDialog(bool wasBig)
    {
        SetPlayerActive(false);
        
        if (bigBox != null) bigBox.SetActive(false);
        if (smallBox != null) smallBox.SetActive(false);

        if (dialogBox == null) yield break;

        // 크기를 먼저 잡고 켜야 한 프레임 큰 채로 깜빡이지 않는다
        SetSize(wasBig ? fullSize.x : smallSize.x);
        dialogBox.gameObject.SetActive(true);

        if (wasBig) yield break;

        yield return Resize(smallSize.x, fullSize.x);
    }

    /// <summary>
    /// 플레이어 턴 -> 보스 턴. 다음 패턴이 Small Box면 1800에서 400으로 줄인 뒤 전환한다.
    /// </summary>
    public IEnumerator ToBattle(bool useBig)
    {
        if (dialogBox != null && dialogBox.gameObject.activeSelf && !useBig)
            yield return Resize(fullSize.x, smallSize.x);

        if (dialogBox != null) dialogBox.gameObject.SetActive(false);
        if (bigBox != null) bigBox.SetActive(useBig);
        if (smallBox != null) smallBox.SetActive(!useBig);

        // 큰 박스 -> 작은 박스로 바뀔 때만 위치를 초기화한다.
        // (그대로 두면 플레이어가 작은 박스 바깥에 남는다)
        bool needReset = lastUsedBig && !useBig;

        lastUsedBig = useBig;
        SetPlayerActive(true, needReset);
    }

    private IEnumerator Resize(float from, float to)
    {
        if (resizeTime <= 0f)
        {
            SetSize(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < resizeTime)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / resizeTime);

            // 부드럽게 시작하고 부드럽게 멈춤 (smoothstep)
            p = p * p * (3f - 2f * p);

            SetSize(Mathf.Lerp(from, to, p));
            yield return null;
        }

        SetSize(to);
    }

    /// <summary>Dialog Box의 가로 폭을 바꾼다. 세로는 항상 fullSize.y로 고정.</summary>
    private void SetSize(float width)
    {
        if (dialogBox == null) return;

        dialogBox.sizeDelta = new Vector2(width, fullSize.y);
    }
    
    /// <summary>
    /// 플레이어를 켜고 끈다. 켤 때 남아 있던 속도를 지우고,
    /// resetPosition이면 원점(0, 0, 0)으로 되돌린다.
    /// </summary>
    private void SetPlayerActive(bool on, bool resetPosition = false)
    {
        if (SansPlayer.instance == null)
            return;

        GameObject p = SansPlayer.instance.gameObject;

        if (!on)
        {
            p.SetActive(false);
            return;
        }

        if (resetPosition)
            p.transform.position = Vector3.zero;

        p.SetActive(true);

        Rigidbody2D rb = p.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            // 트랜스폼만 옮기면 물리 쪽이 이전 위치를 기억하고 되돌린다
            rb.position = p.transform.position;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }
}