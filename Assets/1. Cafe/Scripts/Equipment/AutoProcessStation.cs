using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

/// <summary>
/// 재료를 넣으면 자동으로 시간이 흐르며 가공되는 장비의 공통 흐름. (오븐, 커피머신)
/// 1. 손에 든 재료를 넣으면 가공 시작
/// 2. 끝나면 빈손으로 E를 눌러 꺼낸다
/// </summary>
public abstract class AutoProcessStation : BaseEquipment
{
    // 예전 이름(ovenSlot, coffeeMachineSlot)으로 연결해 둔 슬롯이 그대로 이어진다
    [FormerlySerializedAs("ovenSlot"), FormerlySerializedAs("coffeeMachineSlot")]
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

    public bool IsWorking { get; private set; }

    protected abstract Station WorkStation { get; }

    public override bool CanInteract
    {
        get
        {
            if (IsWorking) return false;

            Item inside = slot.GetItem();
            if (inside != null) return IsHandEmpty;   // 꺼내기

            Item handItem = HandItem;                 // 넣고 시작하기
            return handItem != null &&
                   Recipes.TryGetProcess(WorkStation, handItem.itemData, out _) &&
                   CanStart(handItem);
        }
    }

    public override void Interact()
    {
        if (IsWorking) return;

        Item inside = slot.GetItem();
        if (inside != null)
        {
            if (IsHandEmpty) inside.MoveTo(Hand);
            return;
        }

        Item handItem = HandItem;
        if (handItem == null) return;
        if (!Recipes.TryGetProcess(WorkStation, handItem.itemData, out ProcessRecipe recipe)) return;
        if (!CanStart(handItem)) return;

        OnStart();
        Item placed = handItem.TakeOne(slot.transform);
        StartCoroutine(Process(placed, recipe.output));
    }

    /// <summary>추가 조건이 필요한 장비는 재정의 (예: 커피머신 원두 개수)</summary>
    protected virtual bool CanStart(Item item) => true;
    protected virtual void OnStart() { }

    private IEnumerator Process(Item item, ItemData result)
    {
        IsWorking = true;

        yield return gauge.Play();

        item.ChangeTo(result);
        IsWorking = false;
    }
}