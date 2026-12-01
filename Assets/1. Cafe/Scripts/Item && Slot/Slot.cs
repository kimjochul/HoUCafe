using UnityEngine;
using UnityEngine.EventSystems;
 
public class Slot : MonoBehaviour, IDropHandler
{
    private BaseEquipment _owner;
    private bool _ownerChecked;

    /// <summary>
    /// 이 슬롯의 아이템을 마우스로 끌어 넣고 빼거나 클릭해서 손으로 가져올 수 있는지.
    /// 손 슬롯처럼 장비 밖의 슬롯은 된다. 장비 안의 슬롯은 그 장비가 허락할 때만(상자). 스토브·테이블·의자 등은 E/Q로만.
    /// </summary>
    public bool AllowsHandling
    {
        get
        {
            if (!_ownerChecked)
            {
                _owner = GetComponentInParent<BaseEquipment>(true);
                _ownerChecked = true;
            }
            return _owner == null || _owner.AllowsDragging;
        }
    }

    // 끌어 온 아이템이 여기에 놓인다. 이미 다른 아이템이 있으면 그 아이템은 끌어 온 아이템의 원래 자리로 간다.
    // 실제로 옮기는 건 끌던 아이템의 OnEndDrag다(parentAfterDrag로 돌아간다)
    public void OnDrop(PointerEventData eventData)
    {
        if (!AllowsHandling) return;   // 장비 슬롯에는 놓지 않는다. 끌던 아이템은 원래 자리로 돌아간다

        Item draggedItem = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<Item>() : null;
        if (draggedItem == null || Item.Dragging != draggedItem) return;

        Transform from = draggedItem.parentAfterDrag;
        draggedItem.parentAfterDrag = transform;

        Item itemInSlot = this.GetItem();
        if (itemInSlot != null && itemInSlot != draggedItem && from != null) itemInSlot.MoveTo(from);
    }
}