using UnityEngine;

/// <summary>
/// 모든 장비에서 반복되던 "슬롯에서 꺼내기 / 옮기기 / 하나 소모하기" 코드를 한 곳에 모은다.
/// </summary>
public static class ItemExtensions
{
    public static Item GetItem(this Transform slot)
    {
        return slot.childCount > 0 ? slot.GetChild(0).GetComponent<Item>() : null;
    }

    public static Item GetItem(this Slot slot) => slot.transform.GetItem();

    public static bool IsEmpty(this Slot slot) => slot.transform.childCount == 0;

    public static void MoveTo(this Item item, Transform slot)
    {
        item.transform.SetParent(slot);
        item.parentAfterDrag = slot;
        item.transform.localPosition = Vector3.zero;
    }

    public static void MoveTo(this Item item, Slot slot) => item.MoveTo(slot.transform);

    /// <summary>
    /// id 대신 에셋 참조로 아이템을 바꾼다. (코드에서 숫자 id를 쓰지 않기 위함)
    /// 에셋을 그대로 넘긴다. 예전에는 data.id로 바꿔 DataManager 목록에서 다시 찾았다.
    /// </summary>
    public static void ChangeTo(this Item item, ItemData data) => item.InitializeItem(data);

    /// <summary>하나를 소모한다. 스택이 0이 되거나 스택 아이템이 아니면 파괴한다.</summary>
    public static void ConsumeOne(this Item item)
    {
        if (item.itemData.stackable)
        {
            item.stack--;
            item.RefreshCount();
            if (item.stack > 0) return;
        }
        Object.Destroy(item.gameObject);
    }

    /// <summary>
    /// target으로 '하나만' 옮긴다. 스택이 여러 개면 하나를 떼어 새로 만들고, 아니면 그대로 옮긴다.
    /// </summary>
    public static Item TakeOne(this Item item, Transform target)
    {
        if (item.itemData.stackable && item.stack > 1)
        {
            item.stack--;
            item.RefreshCount();

            Item single = ItemFactory.Spawn(item.itemData, target);
            single.stack = 1;
            single.RefreshCount();
            return single;
        }

        item.MoveTo(target);
        return item;
    }
}