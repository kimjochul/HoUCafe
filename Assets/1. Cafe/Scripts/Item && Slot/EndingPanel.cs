using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 엔딩 크레딧. Show()를 부르면 패널을 켜고, 기록과 제작진 글을 영화 크레딧처럼 아래에서 위로 올린다.
/// 글은 Credit 이미지가 차지한 자리(오른쪽, 가로 800)에만 보인다. 아래 가장자리에서 나타나 위 가장자리로 사라진다.
///
/// Credit 이미지에는 머티리얼(셰이더)을 쓰니 그 자식으로 넣지 않는다.
/// 대신 Credit과 같은 부모에 같은 자리·크기의 투명한 틀(Credit Scroll)을 만들어 Credit 바로 위에 겹치고,
/// 글(Text)을 그 틀 안으로 옮겨서 올린다. 틀은 RectMask2D로 자기 밖을 잘라낸다.
/// 기록은 GameStats가 들고 있다. 실제 시간으로 움직인다(Time.timeScale 0이어도 올라간다).
/// </summary>
public class EndingPanel : MonoBehaviour
{
    [Tooltip("엔딩 패널 전체. 꺼 둔다.")]
    [SerializeField] private GameObject panel;

    [Tooltip("글이 올라갈 자리. 오른쪽의 Credit 이미지(가로 800). 이 이미지 안에 자식을 만들지는 않는다.")]
    [SerializeField] private RectTransform creditArea;

    [Tooltip("올라갈 글. 글꼴, 크기, 색은 여기서 정한다. 시작하면 Credit 자리의 틀 안으로 옮겨진다.")]
    [SerializeField] private TMP_Text text;

    [Tooltip("초당 올라가는 거리(UI 픽셀).")]
    [SerializeField] private float scrollSpeed = 80f;

    [Tooltip("아무 키(또는 마우스 버튼)나 누르고 있는 동안 속도 배율.")]
    [SerializeField] private float holdSpeedMultiplier = 2f;

    [Tooltip("글 양옆 여백(UI 픽셀).")]
    [SerializeField] private float sidePadding = 40f;

    [Tooltip("기록이 다 나온 뒤 올릴 제작진 글. 영화 크레딧처럼 줄마다 적는다. <size=150%>제목</size> 같은 서식도 된다.")]
    [TextArea(5, 20)]
    [SerializeField] private string staffCredits = "<size=150%>제작</size>\n\nHoUCafe 팀";

    [Tooltip("글이 다 올라가서 사라지면 부를 함수(타이틀로 가기 등). 비워 둬도 된다.")]
    [SerializeField] private UnityEvent onFinished;

    [Tooltip("임시: 누르면 엔딩을 바로 보여 준다. 다 쓰면 비워 두거나 지운다. 패널 밖에 둘 것.")]
    [SerializeField] private Button testButton;

    // 손님 클래스 이름 → 보여 줄 이름. 0명이어도 이 순서대로 다 보여 준다
    private static readonly (string type, string label)[] GuestLabels =
    {
        ("NormalFan", "일반 팬"),
        ("MoeFan", "모에 팬"),
        ("RichFan", "부자 팬"),
        ("TrollFan", "트롤 팬"),
    };

    private RectTransform _scroll;   // Credit과 같은 자리에 겹친 틀(글을 잘라 보여 준다)

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (testButton != null) testButton.onClick.AddListener(Show);
    }

    public void Show()
    {
        if (text == null || creditArea == null)
        {
            Debug.LogError("[EndingPanel] Text나 Credit Area가 비어 있어 크레딧을 올릴 수 없다.", this);
            return;
        }

        if (panel != null) panel.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(Roll());
    }

    private IEnumerator Roll()
    {
        BuildScroll();

        // 글 내용: 기록 묶음마다 빈 줄 두 개, 마지막에 제작진
        text.text = string.Join("\n\n\n", Pages()) + "\n\n\n\n" + staffCredits;

        // 패널을 켠 그 프레임엔 크기가 아직 안 잡혀 있을 수 있어 한 프레임 쉰다.
        // 그동안 글이 엉뚱한 자리에 번쩍 보이지 않게 숨겨 둔다
        text.enabled = false;
        yield return null;

        float width = _scroll.rect.width - sidePadding * 2f;
        float areaHeight = _scroll.rect.height;
        float textHeight = text.GetPreferredValues(text.text, width, 0f).y;

        RectTransform rt = text.rectTransform;
        rt.sizeDelta = new Vector2(-sidePadding * 2f, textHeight);
        rt.anchoredPosition = new Vector2(0f, -areaHeight);
        text.enabled = true;

        // 글 윗변이 틀 아랫변에 있을 때(-areaHeight)부터, 글 아랫변이 틀 윗변을 지날 때(textHeight)까지
        // 아무 키나 누르고 있으면 빨리 감기
        for (float y = -areaHeight; y < textHeight; y += scrollSpeed * (AnyHeld() ? holdSpeedMultiplier : 1f) * Time.unscaledDeltaTime)
        {
            rt.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }
        rt.anchoredPosition = new Vector2(0f, textHeight);

        onFinished?.Invoke();
    }

    // 키보드 아무 키나 마우스 버튼을 누르고 있는지
    private static bool AnyHeld()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed) return true;

        Mouse mouse = Mouse.current;
        return mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
    }

    // Credit 자리와 똑같은 투명 틀을 Credit 바로 위(같은 부모, 다음 순서)에 만들고 글을 그 안으로 옮긴다
    private void BuildScroll()
    {
        if (_scroll == null)
        {
            var go = new GameObject("Credit Scroll", typeof(RectTransform), typeof(RectMask2D));
            _scroll = (RectTransform)go.transform;
            _scroll.SetParent(creditArea.parent, false);
        }

        // Credit을 옮기거나 크기를 바꿔도 맞도록 매번 따라 맞춘다
        _scroll.SetSiblingIndex(creditArea.GetSiblingIndex() + 1);
        _scroll.anchorMin = creditArea.anchorMin;
        _scroll.anchorMax = creditArea.anchorMax;
        _scroll.pivot = creditArea.pivot;
        _scroll.anchoredPosition = creditArea.anchoredPosition;
        _scroll.sizeDelta = creditArea.sizeDelta;
        _scroll.localScale = creditArea.localScale;
        _scroll.localRotation = creditArea.localRotation;

        // 글: 틀 위쪽에 붙여 가로로 꽉 채운다(양옆 여백만 빼고). 가운데 정렬
        RectTransform rt = text.rectTransform;
        rt.SetParent(_scroll, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        text.alignment = TextAlignmentOptions.Top;
        text.gameObject.SetActive(true);
    }

    // 기록 묶음들. 크레딧에서는 빈 줄로 나뉜다
    private static List<string> Pages()
    {
        TimeSpan time = TimeSpan.FromSeconds(GameStats.PlayTime);
        int day = DayManager.Instance != null ? DayManager.Instance.day : 0;
        var top = GameStats.TopChatter;

        return new List<string>
        {
            $"플레이 타임 : {(int)time.TotalHours:00}시간 {time.Minutes:00}분",

            $"게임 속 보낸 일자 : {day}일",

            $"번 돈 : {GameStats.MoneyEarned:N0}\n" +
            $"쓴 돈 : {GameStats.MoneySpent:N0}",

            $"얻은 명성 : {GameStats.ReputationGained:N0}\n" +
            $"잃은 명성 : {GameStats.ReputationLost:N0}",

            "찾아온 손님\n" +
            string.Join("\n", GuestLabels.Select(g => $"{g.label} : {Count(GameStats.Guests, g.type)}명")),

            $"만족한 손님 : {GameStats.Satisfied}명\n" +
            $"불만족한 손님 : {GameStats.Unsatisfied}명",

            "판매한 음식\n" + ItemLines(GameStats.FoodSold),

            $"하루 최고 매출 : {GameStats.BestDayIncome:N0} ({GameStats.BestDayIncomeDay}일)\n" +
            $"하루 최다 손님 : {GameStats.BestDayGuests}명 ({GameStats.BestDayGuestsDay}일)",

            "구매한 재료\n" + ItemLines(GameStats.Bought),

            $"응원 : {GameStats.Cheers}번\n" +
            $"수리한 의자 : {GameStats.ChairsRepaired}개\n" +
            $"쓰레기통 사용 : {GameStats.TrashUsed}번\n" +
            $"실패한 요리 : {GameStats.FailedDishes}개",

            "보스\n" + BossLines(),

            $"치지직 채팅 손님 : {GameStats.ChatGuests}명\n" +
            $"가장 많이 주문한 시청자 : {(top.HasValue ? $"{top.Value.Key} ({top.Value.Value}번)" : "-")}",
        };
    }

    // 많은 순으로 "이름 : n개"
    private static string ItemLines(Dictionary<ItemData, int> counts)
    {
        if (counts.Count == 0) return "-";

        return string.Join("\n", counts
            .OrderByDescending(pair => pair.Value)
            .Select(pair => $"{pair.Key.itemName} : {pair.Value}개"));
    }

    // 도전한 순서대로 "유유코 : 클리어 (도전 2번)"
    private static string BossLines()
    {
        if (GameStats.BossAttempts.Count == 0) return "-";

        return string.Join("\n", GameStats.BossAttempts.Select(pair =>
            $"{pair.Key} : {(GameStats.BossCleared.Contains(pair.Key) ? "클리어" : "미클리어")} (도전 {pair.Value}번)"));
    }

    private static int Count(Dictionary<string, int> counts, string key) =>
        counts.TryGetValue(key, out int count) ? count : 0;
}