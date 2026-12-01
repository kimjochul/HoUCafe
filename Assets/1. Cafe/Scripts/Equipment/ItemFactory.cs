using UnityEngine;

/// <summary>아이템 생성 방법을 한 가지로 통일한다.</summary>
public static class ItemFactory
{
    public static Item Spawn(ItemData data, Transform parent)
    {
        GameObject go = Object.Instantiate(StoreManager.Instance.itemPrefab, parent);
        go.transform.localPosition = Vector3.zero;

        Item item = go.GetComponentInChildren<Item>();
        item.ChangeTo(data);
        item.parentAfterDrag = parent;
        return item;
    }
}