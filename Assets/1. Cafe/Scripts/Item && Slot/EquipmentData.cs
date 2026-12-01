using UnityEngine;

/// <summary>
/// 손에 들고 다니다가 배치할 수 있는 장비 아이템 (오븐, 스토브, 냉장고 ...).
/// (기존 isEquipment / equipmentItem 대체 → `itemData is EquipmentData` 로 판별)
/// </summary>
[CreateAssetMenu(fileName = "New Equipment", menuName = "Kitchen/Item/Equipment")]
public class EquipmentData : ItemData
{
    [Header("배치")]
    [Tooltip("배치했을 때 생성될 장비 프리팹")]
    public GameObject prefab;
}