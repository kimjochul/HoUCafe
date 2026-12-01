using UnityEngine;

public class Pos : BaseEquipment
{
    public override void Interact()
    {
        StoreManager.Instance.store.SetActive(true);
    }
    
    public override void StopInteract()
    {
        base.StopInteract(); 
        
        if (StoreManager.Instance.store != null)
        {
            StoreManager.Instance.notice.transform.parent.gameObject.SetActive(false);
            StoreManager.Instance.store.SetActive(false);
        }
    }
    
    // 포스기는 언제나 E(상점 열기). Q는 장비 회수(기본)
    public override bool CanInteract => true;
}