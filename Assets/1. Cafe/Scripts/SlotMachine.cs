using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 슬롯 회전 연출의 공통 로직. 칸을 어떻게 표시할지는 자식 클래스가 정합니다.
/// 직접 붙이지 말고 SpriteSlotMachine 또는 SansSlotMachine을 쓰세요.
/// </summary>
public class SlotMachine : MonoBehaviour
{
    public enum TicketGrade { R = 0, SR = 1, SSR = 2, UR = 3 }
    protected enum SpinPhase { Idle, Fast, Stopping }

    [Header("슬롯 패널")]
    public GameObject slotPanel;

    [Header("슬롯 칸")]
    [Tooltip("현재 칸")]
    public RectTransform slotA;

    [Tooltip("스크롤용 보조 칸. slotA와 같은 구성으로 만드세요.")]
    public RectTransform slotB;

    [Tooltip("한 칸의 높이(픽셀). 0이면 slotA의 높이를 사용합니다.")]
    public float stepHeight = 0f;

    [Tooltip("등급 개수. 기본 4 (R, SR, SSR, UR)")]
    public int gradeCount = 4;

    [Header("연출")]
    public float idleStepTime = 0.4f;     // 대기 중 천천히 도는 속도
    public float fastStepTime = 0.05f;    // 본격 회전 속도
    public int stopStepCount = 8;         // 멈추기 누른 뒤 감속하며 도는 칸 수
    public float endStepTime = 0.3f;      // 마지막 한 칸 시간 (가장 느림)
    public float resultDelay = 0.8f;      // 멈춘 뒤 결과까지 대기 시간

    [Header("버튼")]
    public Button slotButton;
    public TextMeshProUGUI slotButtonText;

    [Header("보상")]
    public int rewardR = 100000;
    public int rewardSR = 500000;
    public int rewardSSR = 1000000;
    // UR은 현재 보유 돈 2배

    /// <summary>슬롯이 완전히 끝났을 때 호출됩니다.</summary>
    public System.Action onFinished;

    Coroutine spinRoutine;
    SpinPhase spinPhase;

    protected virtual void Awake()
    {
        if (slotButton != null)
            slotButton.onClick.AddListener(OnClickSlotButton);

        if (slotPanel != null)
            slotPanel.SetActive(false);
    }

    /// <summary>슬롯을 열고 느린 회전을 시작합니다.</summary>
    public void Open()
    {
        if (slotPanel != null) slotPanel.SetActive(true);

        if (slotButton != null)
        {
            slotButton.gameObject.SetActive(true);
            slotButton.interactable = true;
            slotButton.Select();
        }
        if (slotButtonText != null)
            slotButtonText.text = "슬롯 돌리기";

        StopSpin();
        spinPhase = SpinPhase.Idle;
        spinRoutine = StartCoroutine(SpinTicket());
    }

    /// <summary>연출을 강제로 중단하고 패널을 닫습니다.</summary>
    public void ForceStop()
    {
        StopSpin();
        if (slotPanel != null) slotPanel.SetActive(false);
    }

    void OnClickSlotButton()
    {
        if (spinPhase == SpinPhase.Idle)
        {
            // 1번째 클릭: 본격 회전
            if (slotButtonText != null) slotButtonText.text = "슬롯 멈추기";
            spinPhase = SpinPhase.Fast;
        }
        else if (spinPhase == SpinPhase.Fast)
        {
            // 2번째 클릭: 정지 요청 + 버튼 숨김
            spinPhase = SpinPhase.Stopping;
            slotButton.gameObject.SetActive(false);
        }
    }

    void StopSpin()
    {
        if (spinRoutine != null)
        {
            StopCoroutine(spinRoutine);
            spinRoutine = null;
        }
        spinPhase = SpinPhase.Idle;
    }

    IEnumerator SpinTicket()
    {
        RectTransform cur = slotA;
        RectTransform next = slotB;
        float h = stepHeight > 0f ? stepHeight : slotA.rect.height;

        // 최종 결과는 미리 뽑아둠
        int finalIndex = RandomGrade();

        cur.anchoredPosition = Vector2.zero;
        ShowGrade(cur, RandomGrade());

        // ── 1~2단계: Idle(느림) / Fast(빠름)로 계속 회전 ──
        while (spinPhase != SpinPhase.Stopping)
        {
            float stepTime = (spinPhase == SpinPhase.Idle) ? idleStepTime : fastStepTime;

            yield return ScrollOneStep(cur, next, h, RandomGrade(), stepTime, easeOut: false);

            (cur, next) = (next, cur);
        }

        // ── 3단계: 감속하며 착지 ──
        for (int step = 0; step < stopStepCount; step++)
        {
            bool isLast = (step == stopStepCount - 1);
            int g = isLast ? finalIndex : RandomGrade();

            float t = (float)(step + 1) / stopStepCount;
            float stepTime = Mathf.Lerp(fastStepTime, endStepTime, t * t);

            yield return ScrollOneStep(cur, next, h, g, stepTime, easeOut: isLast);

            (cur, next) = (next, cur);
        }

        cur.anchoredPosition = Vector2.zero;

        // ── 4단계: 여운을 준 뒤 결과 지급 ──
        yield return new WaitForSeconds(resultDelay);

        GiveReward((TicketGrade)finalIndex);

        spinRoutine = null;
        spinPhase = SpinPhase.Idle;

        yield return new WaitForSeconds(2f);

        if (slotButtonText != null) slotButtonText.text = "슬롯 돌리기";
        if (slotPanel != null) slotPanel.SetActive(false);

        onFinished?.Invoke();
    }

    // 한 칸 스크롤하는 공통 처리
    IEnumerator ScrollOneStep(RectTransform cur, RectTransform next, float h, int nextGrade, float stepTime, bool easeOut)
    {
        next.anchoredPosition = new Vector2(0f, h);
        ShowGrade(next, nextGrade);

        float elapsed = 0f;
        while (elapsed < stepTime)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / stepTime);
            if (easeOut) p = 1f - (1f - p) * (1f - p);   // 마지막 칸 착지감

            cur.anchoredPosition  = new Vector2(0f, -h * p);        // 현재 칸 아래로 퇴장
            next.anchoredPosition = new Vector2(0f, h * (1f - p));  // 다음 칸이 위에서 내려옴
            yield return null;
        }
    }

    /// <summary>칸에 해당 등급을 표시합니다. 자식 클래스가 구현합니다.</summary>
    protected virtual void ShowGrade(RectTransform slot, int index) { }

    protected int RandomGrade() => Random.Range(0, gradeCount);

    protected virtual void GiveReward(TicketGrade grade)
    {
        switch (grade)
        {
            case TicketGrade.R:   SaveManager.Instance.AddMoney(rewardR);   break;
            case TicketGrade.SR:  SaveManager.Instance.AddMoney(rewardSR);  break;
            case TicketGrade.SSR: SaveManager.Instance.AddMoney(rewardSSR); break;
            case TicketGrade.UR:  SaveManager.Instance.AddMoney(SaveManager.Instance.Money); break;
        }
    }
}