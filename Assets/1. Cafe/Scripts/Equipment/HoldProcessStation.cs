using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

/// <summary>
/// 재료를 올려두고 E를 '꾹' 눌러 가공하는 장비의 공통 흐름. (도마, 싱크대)
/// 1. 손에 든 재료를 올린다 (해당 장비 레시피가 있을 때만)
/// 2. 빈손으로 E를 누르고 있으면 게이지가 차고, 다 차면 결과물이 손으로 온다
/// </summary>
public abstract class HoldProcessStation : BaseEquipment
{
    // 예전 이름(cuttingBoardSlot, sinkSlot)으로 연결해 둔 슬롯이 그대로 이어진다
    [FormerlySerializedAs("cuttingBoardSlot"), FormerlySerializedAs("sinkSlot")]
    [SerializeField] protected Slot slot;
    [SerializeField] protected ProgressGauge gauge;

    // ── 예전 칸. 장비 프리팹에 저장돼 있던 fill / fillCount 값을 읽어 Gauge로 옮기는 데만 쓴다 ──
    [SerializeField, HideInInspector] private Image fill;
    [SerializeField, HideInInspector] private float fillCount;

    /// <summary>예전 fill / fillCount 값을 Gauge로 옮긴다. 옮겼으면 true. (Tools/Cafe 데이터 옮기기에서 부른다)</summary>
    public bool MigrateLegacyGauge()
    {
        if (gauge == null) gauge = new ProgressGauge();
        if (fill == null || gauge.Fill != null) return false;
        gauge.Assign(fill, fillCount);
        fill = null;
        return true;
    }

    protected abstract Station WorkStation { get; }

    public override bool CanInteract
    {
        get
        {
            Item handItem = HandItem;
            if (handItem != null) return slot.IsEmpty() && CanPlace(handItem);   // 올리기

            // 빈손: 올라간 것을 꾹 눌러 가공할 수 있을 때
            Item target = slot.GetItem();
            return target != null &&
                   Recipes.TryGetProcess(WorkStation, target.itemData, out ProcessRecipe recipe) && !recipe.IsSplit;
        }
    }

    /// <summary>손에 든 것을 올릴 수 있는지. 기본은 일반 가공 레시피가 있을 때만.</summary>
    protected virtual bool CanPlace(Item handItem) =>
        Recipes.TryGetProcess(WorkStation, handItem.itemData, out ProcessRecipe recipe) && !recipe.IsSplit;

    public override void Interact()
    {
        Item handItem = HandItem;
        if (handItem == null || !slot.IsEmpty()) return;

        TryPlace(handItem);
    }

    protected virtual void TryPlace(Item handItem)
    {
        if (Recipes.TryGetProcess(WorkStation, handItem.itemData, out ProcessRecipe recipe) && !recipe.IsSplit)
            handItem.TakeOne(slot.transform);
    }

    public override void Interacting()
    {
        if (!IsHandEmpty) return;

        Item target = slot.GetItem();
        if (target == null) return;
        if (!Recipes.TryGetProcess(WorkStation, target.itemData, out ProcessRecipe recipe) || recipe.IsSplit) return;

        AudioManager.instance.StartLoop();
        if (!gauge.Tick(Time.deltaTime)) return;

        AudioManager.instance.StopLoop();
        target.ChangeTo(recipe.output);
        target.MoveTo(Hand);
    }

    public override void CancelInteracting()
    {
        AudioManager.instance.StopLoop();
        gauge.Hide();
    }

    public override void StopInteract()
    {
        base.StopInteract();
        CancelInteracting();
    }
}