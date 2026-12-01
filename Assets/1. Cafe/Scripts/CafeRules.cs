using System;
using UnityEngine;

/// <summary>
/// 카페 경제 숫자. DayManager 인스펙터의 "규칙" 칸에서 만진다.
///   정산      = 오늘 매출 × 일차 배율 × 별 보너스  (영업이 끝날 때 한 번에 지갑으로)
///   별        = 명성이 Star Reputation의 몇 번째 값까지 넘었는지 (0~5개)
///   최대 손님 = Max Guests[별 개수] (가게 안에 동시에 있을 수 있는 손님. 의자 수가 상한)
/// </summary>
[Serializable]
public class CafeRules
{
    [Tooltip("손님이 다 먹고 결제할 때 오르는 명성.")]
    public int reputationPerSale = 3;

    [Tooltip("손님이 화나서 나갈 때 깎이는 명성.")]
    public int reputationLossPerAngry = 1;

    [Tooltip("별 1~5개가 되는 명성. 작은 값부터.")]
    public int[] starReputation = { 100, 200, 400, 700, 1000 };

    [Tooltip("별 0~5개일 때 정산 보너스 배율.")]
    public float[] starBonus = { 1f, 1.2f, 1.5f, 2f, 2.5f, 3f };

    [Tooltip("별 0~5개일 때 가게 안에 동시에 있을 수 있는 손님 수.")]
    public int[] maxGuests = { 2, 3, 4, 5, 6, 6 };

    [Tooltip("1일차부터의 정산 배율. 표보다 긴 날은 마지막 값을 쓴다. 기본값은 하루마다 약 1.75배.")]
    public float[] dayMultipliers =
    {
        1f, 1.75f, 3f, 5.4f, 9.4f, 16f, 29f, 50f, 88f, 154f,
        270f, 470f, 825f, 1440f, 2530f, 4420f, 7740f, 13500f, 23700f, 41500f,
    };

    /// <summary>명성으로 본 별 개수(0~5).</summary>
    public int StarsOf(int reputation)
    {
        int stars = 0;
        if (starReputation != null)
            foreach (int need in starReputation)
                if (reputation >= need) stars++;
        return stars;
    }

    public float StarBonus(int stars) => Pick(starBonus, stars, 1f);
    public int MaxGuests(int stars) => Pick(maxGuests, stars, 2);
    public float DayMultiplier(int day) => Pick(dayMultipliers, day - 1, 1f);

    /// <summary>정산액 = 매출 × 일차 배율 × 별 보너스.</summary>
    public long Settle(long sales, int day, int reputation) =>
        (long)Math.Round(sales * (double)DayMultiplier(day) * StarBonus(StarsOf(reputation)));

    // 표에서 하나 꺼낸다. 범위를 넘으면 가까운 끝 값, 표가 비었으면 fallback
    private static T Pick<T>(T[] table, int index, T fallback)
    {
        if (table == null || table.Length == 0) return fallback;
        return table[Mathf.Clamp(index, 0, table.Length - 1)];
    }
}
