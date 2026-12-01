using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 엔딩에 보여 줄 기록. 게임을 켤 때 0부터 센다(저장 없음).
/// 매 프레임 세지 않는다. 일이 생기는 곳에서 Record...를 한 번씩 부른다.
/// </summary>
public static class GameStats
{
    // ── 돈, 명성 (SaveManager) ──
    public static long MoneyEarned { get; private set; }
    public static long MoneySpent { get; private set; }
    public static int ReputationGained { get; private set; }
    public static int ReputationLost { get; private set; }

    // ── 손님 (FanManager) ──
    public static int Satisfied { get; private set; }     // 다 먹고 결제한 손님
    public static int Unsatisfied { get; private set; }   // 화나서 나간 손님
    public static readonly Dictionary<string, int> Guests = new Dictionary<string, int>();     // 손님 클래스 이름 → 수
    public static readonly Dictionary<ItemData, int> FoodSold = new Dictionary<ItemData, int>();

    // ── 하루 최고 (DayManager.EndDay) ──
    public static int BestDayIncome { get; private set; }
    public static int BestDayIncomeDay { get; private set; }
    public static int BestDayGuests { get; private set; }
    public static int BestDayGuestsDay { get; private set; }
    private static int _todayIncome, _todayGuests;

    // ── 상점 (StoreManager) ──
    public static readonly Dictionary<ItemData, int> Bought = new Dictionary<ItemData, int>();

    // ── 행동 ──
    public static int Cheers { get; private set; }          // Player.CheerRoutine
    public static int ChairsRepaired { get; private set; }  // Chair.RepairChair
    public static int TrashUsed { get; private set; }       // TrashCan.Interact
    public static int FailedDishes { get; private set; }    // Table 조합 실패

    // ── 보스 (BossInvitation) ──
    public static readonly Dictionary<string, int> BossAttempts = new Dictionary<string, int>();
    public static readonly HashSet<string> BossCleared = new HashSet<string>();

    // ── 치지직 (CafeChatOrders) ──
    public static int ChatGuests { get; private set; }
    public static readonly Dictionary<string, int> ChatOrders = new Dictionary<string, int>();   // 닉네임 → 주문 수

    private static float _startTime;

    /// <summary>게임을 켠 뒤 흐른 실제 시간(초). 멈춰 있던 시간도 포함.</summary>
    public static float PlayTime => Time.realtimeSinceStartup - _startTime;

    // 게임을 켤 때(Domain Reload를 꺼 둔 플레이 시작 때도) 처음부터
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetAll()
    {
        MoneyEarned = MoneySpent = ReputationGained = ReputationLost = 0;
        Satisfied = Unsatisfied = 0;
        BestDayIncome = BestDayIncomeDay = BestDayGuests = BestDayGuestsDay = 0;
        _todayIncome = _todayGuests = 0;
        Cheers = ChairsRepaired = TrashUsed = FailedDishes = ChatGuests = 0;

        Guests.Clear();
        FoodSold.Clear();
        Bought.Clear();
        BossAttempts.Clear();
        BossCleared.Clear();
        ChatOrders.Clear();

        _startTime = Time.realtimeSinceStartup;
    }

    // ───────────────────────── 기록 ─────────────────────────

    public static void RecordMoney(long amount)
    {
        if (amount > 0) MoneyEarned += amount;
        else MoneySpent -= amount;
    }

    public static void RecordReputation(int amount)
    {
        if (amount > 0) ReputationGained += amount;
        else ReputationLost -= amount;
    }

    /// <summary>손님이 온 것을 세고, 만족/불만족하고 나갈 때도 세도록 걸어 둔다.</summary>
    public static void RecordGuest(FanBase fan)
    {
        Add(Guests, fan.GetType().Name);
        _todayGuests++;

        fan.OnPayCompleted += amount =>
        {
            Satisfied++;
            _todayIncome += amount;
            if (fan.orderItem != null) Add(FoodSold, fan.orderItem);
        };
        fan.OnAngryExited += _ => Unsatisfied++;
    }

    /// <summary>영업이 끝날 때. 오늘 매출과 손님 수를 최고 기록과 비교하고 오늘 값을 비운다.</summary>
    public static void RecordDayEnd(int day)
    {
        if (_todayIncome > BestDayIncome) { BestDayIncome = _todayIncome; BestDayIncomeDay = day; }
        if (_todayGuests > BestDayGuests) { BestDayGuests = _todayGuests; BestDayGuestsDay = day; }
        _todayIncome = _todayGuests = 0;
    }

    public static void RecordBought(ItemData item, int count)
    {
        if (item == null || count <= 0) return;
        Bought.TryGetValue(item, out int have);
        Bought[item] = have + count;
    }

    public static void RecordCheer() => Cheers++;
    public static void RecordChairRepaired() => ChairsRepaired++;
    public static void RecordTrash() => TrashUsed++;
    public static void RecordFailedDish() => FailedDishes++;

    public static void RecordBossAttempt(string boss) => Add(BossAttempts, boss);
    public static void RecordBossClear(string boss) => BossCleared.Add(boss);

    public static void RecordChatGuest(string nickname)
    {
        ChatGuests++;
        Add(ChatOrders, string.IsNullOrEmpty(nickname) ? "익명" : nickname);
    }

    /// <summary>가장 많이 주문한 시청자. 없으면 null.</summary>
    public static KeyValuePair<string, int>? TopChatter =>
        ChatOrders.Count == 0 ? (KeyValuePair<string, int>?)null : ChatOrders.OrderByDescending(p => p.Value).First();

    private static void Add<T>(Dictionary<T, int> counts, T key)
    {
        counts.TryGetValue(key, out int count);
        counts[key] = count + 1;
    }
}