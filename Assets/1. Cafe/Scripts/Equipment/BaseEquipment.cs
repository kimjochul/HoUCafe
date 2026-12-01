using System;
using UnityEngine;

public class BaseEquipment : MonoBehaviour
{
    public bool interactiong;
    public GameObject e;
    public GameObject q;
    
    [Tooltip("Q로 회수할 때 손에 들어올 장비 아이템(EquipmentData).")]
    public ItemData equipmentItem;

    /// <summary>
    /// 이 장비 안 슬롯의 아이템을 마우스로 끌거나 클릭해서 옮길 수 있는지. 기본은 안 된다(E/Q로만).
    /// 장비마다 넣고 뺄 때 아이템을 바꾸는 규칙(스토브 위 모습, 서빙 모습 등)이 있어서, 끌어서 넣으면 그게 빠진다.
    /// 상자처럼 그냥 담아 두는 장비만 켠다.
    /// </summary>
    public virtual bool AllowsDragging => false;

    // ── 장비들이 같이 쓰는 것 ──
    /// <summary>모든 레시피(Resources/RecipeBook).</summary>
    protected static RecipeBook Recipes => RecipeBook.Instance;

    /// <summary>플레이어 손 슬롯.</summary>
    protected static Transform Hand => PlayerInteract.instance.playerSlot.transform;

    /// <summary>손에 든 아이템. 빈손이면 null.</summary>
    protected static Item HandItem => Hand.GetItem();

    protected static bool IsHandEmpty => Hand.childCount == 0;

    /// <summary>
    /// '분리' 레시피 처리. 장비 위에는 output이 새로 생기고, 손에 든 것은 leftInHand로 바뀐다.
    /// (예: 스팸 → 도마 위 스팸 원물 + 손에 빈 캔)
    /// </summary>
    protected static void Split(Item handItem, ProcessRecipe recipe, Transform onStation)
    {
        ItemFactory.Spawn(recipe.output, onStation);
        handItem.ChangeTo(recipe.leftInHand);
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            other.GetComponent<PlayerInteract>().interactableObjects.Add(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            other.GetComponent<PlayerInteract>().interactableObjects.Remove(this);
        }
    }

    public virtual void Interact()
    {
    }
    
    public virtual void Interacting()
    {
    }
    
    public virtual void CancelInteracting()
    {
    }
    
    // ── E / Q 표시 ──
    // 장비마다 "지금 누르면 실제로 뭔가 일어나는지"를 답한다. 아무 일도 안 일어나면 E/Q를 띄우지 않는다.

    /// <summary>지금 E를 누르거나(꾹 누르거나) 해서 무언가 일어나는지. 장비마다 재정의한다.</summary>
    public virtual bool CanInteract => false;

    /// <summary>지금 Q를 누르면 무언가 일어나는지. 기본은 장비 회수.</summary>
    public virtual bool CanLift => CanPickUp;

    /// <summary>영업 중인지. 영업 중에는 장비를 회수할 수 없다.</summary>
    public static bool IsCafeOpen => DayManager.Instance != null && DayManager.Instance.IsOpen;

    /// <summary>
    /// 이 장비를 Q로 들 수 있는지: 회수 아이템이 있고, 빈손이고, 영업 중이 아니고, 장비 위에 아무것도 없을 때.
    /// (위에 올라간 물건까지 같이 사라지지 않게)
    /// </summary>
    protected bool CanPickUp =>
        equipmentItem != null && IsHandEmpty && !IsCafeOpen && GetComponentInChildren<Item>(true) == null;

    public virtual void RefreshUI(PlayerInteract player) => SetPrompts(CanInteract, CanLift);

    protected void SetPrompts(bool showE, bool showQ)
    {
        if (e != null && e.activeSelf != showE) e.SetActive(showE);
        if (q != null && q.activeSelf != showQ) q.SetActive(showQ);
    }

    /// <summary>장비 회수(Q). 들 수 없는 상황이면 아무 일도 없다.</summary>
    public virtual void Lift()
    {
        if (!CanPickUp) return;

        // 자신이 놓여있던 BatchBox를 비어있는 상태로 되돌림
        BatchBox box = GetComponentInParent<BatchBox>();
        if (box != null) box.isbatch = false;

        ItemFactory.Spawn(equipmentItem, Hand);

        PlayerInteract.instance.interactableObjects.Remove(this);
        Destroy(gameObject);
        
        BatchBox.ShowAllBoxes(true);
    }
    
    public virtual void StopInteract()
    {
        if (e != null)
            e.SetActive(false);
        
        if (q != null)
            q.SetActive(false);
    }
}