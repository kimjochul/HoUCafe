using UnityEngine;

/// <summary>
/// 손님에게 서빙할 수 있는 완성 요리. (기존 isFinished / finishItem / isAfterEat / afterEatItem 대체)
/// "이 타입이다" 자체가 서빙 가능하다는 뜻이므로 bool 플래그가 필요 없다.
/// </summary>
[CreateAssetMenu(fileName = "New Food", menuName = "Kitchen/Item/Food")]
public class FoodData : ItemData
{
    [Header("서빙")]
    [Tooltip("의자에 올렸을 때 바뀌는 모습. 비워두면 그대로 올라간다.")]
    public ItemData servedForm;

    [Tooltip("손님이 다 먹은 뒤 남는 것 (예: 더러운 접시)")]
    public ItemData leftover;

    public ItemData ServedForm => servedForm != null ? servedForm : this;
}