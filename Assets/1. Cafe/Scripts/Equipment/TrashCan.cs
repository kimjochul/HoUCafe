using UnityEngine;

/// <summary>쓰레기통. 손에 든 것을 버린다. 장비도 버릴 수 있다.</summary>
public class TrashCan : BaseEquipment
{
    public override void Interact()
    {
        if (IsHandEmpty) return;

        Destroy(HandItem.gameObject);
        GameStats.RecordTrash();   // 엔딩 기록
        BatchBox.ShowAllBoxes(false);
    }

    // 장비를 들고 있어도 버릴 수 있으니, 손에 뭐든 있으면 E. Q는 장비 회수(기본)
    public override bool CanInteract => !IsHandEmpty;
}