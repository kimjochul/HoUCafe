using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 엔딩 기록 패널. Show()를 부르면 패널을 켜고, 글자 하나에 기록을 한 묶음씩 Interval초마다 바꿔 보여 준다.
/// 마지막 묶음에서 멈춘다. 기록은 GameStats가 들고 있다.
/// </summary>
public class EndingPanel : MonoBehaviour
{
    [Tooltip("엔딩 패널 전체. 꺼 둔다.")]
    [SerializeField] private GameObject panel;

    [Tooltip("기록이 나올 글자 하나.")]
    [SerializeField] private TMP_Text text;

    [Tooltip("다음 묶음으로 넘어가는 간격(초). 실제 시간으로 잰다.")]
    [SerializeField] private float interval = 2f;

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

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (testButton != null) testButton.onClick.AddListener(Show);
    }

    public void Show()
    {
        if (panel != null) panel.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(Play(Pages()));
    }

    private IEnumerator Play(List<string> pages)
    {
        foreach (string page in pages)
        {
            if (text != null) text.text = page;
            yield return new WaitForSecondsRealtime(interval);
        }
    }

    // 한 묶음이 한 화면이다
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