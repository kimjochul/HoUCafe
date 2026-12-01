using UnityEngine;

/// <summary>
/// 테이블. 재료를 내려놓고, 들고, 합친다. 합치는 규칙은 RecipeBook의 Table 조합 레시피가 정한다.
///   테이블 X / 손 O : 손에 든 것을 내려놓는다. Table 분리 레시피가 있으면 분리한다(테이블에 output, 손에 Left In Hand)
///   테이블 O / 손 X : 테이블 위의 것을 든다
///   테이블 O / 손 O : 합친다. 한쪽이 스택이면 그쪽에서 하나만 쓰고, 스택이 아닌 쪽이 결과물이 된다
///                   (둘 다 스택인 조합은 기획상 없다)
/// 장비 아이템과 프라이팬·냄비 계열(CookwareData)은 테이블에 올리지 않는다.
/// </summary>
public class Table : BaseEquipment
{
    public Slot tableSlot;

    [Tooltip("조합 레시피에 없는 두 재료를 합쳤을 때 나올 실패 요리(예: 999 호유파스타). 비워 두면 아무 일도 없다.")]
    [SerializeField] private ItemData failedDish;

    public override bool CanInteract
    {
        get
        {
            Item handItem = HandItem;
            Item tableItem = tableSlot.GetItem();

            if (handItem != null && !CanGoOnTable(handItem)) return false;   // 장비·조리도구는 못 올린다
            if (handItem == null) return tableItem != null;   // 들기(예전에 올려 둔 조리도구도 다시 들 수 있게)
            if (tableItem == null) return true;               // 내려놓기(분리 포함)
            if (!CanGoOnTable(tableItem)) return false;       // 테이블 위 조리도구와는 합치지 않는다

            // 합치기: 둘 다 스택이면 안 되고, 레시피가 있거나 실패 요리가 정해져 있어야 무슨 일이 일어난다
            if (handItem.itemData.stackable && tableItem.itemData.stackable) return false;
            return failedDish != null ||
                   Recipes.TryCombine(Station.Table, handItem.itemData, tableItem.itemData, out _);
        }
    }

    public override void Interact()
    {
        if (!CanInteract) return;

        Item handItem = HandItem;
        Item tableItem = tableSlot.GetItem();

        if (handItem == null && tableItem == null) return;

        if (tableItem == null) PutDown(handItem);
        else if (handItem == null) tableItem.MoveTo(Hand);
        else Combine(handItem, tableItem);
    }

    // 장비와 프라이팬·냄비 계열(CookwareData)은 테이블에 올리지도, 테이블 위 것과 합치지도 않는다
    private static bool CanGoOnTable(Item item) => !(item.itemData is EquipmentData) && !(item.itemData is CookwareData);

    private void PutDown(Item handItem)
    {
        if (Recipes.TryGetProcess(Station.Table, handItem.itemData, out ProcessRecipe recipe) && recipe.IsSplit)
        {
            Split(handItem, recipe, tableSlot.transform);
            return;
        }

        handItem.MoveTo(tableSlot);
    }

    private void Combine(Item handItem, Item tableItem)
    {
        bool handStack = handItem.itemData.stackable;
        bool tableStack = tableItem.itemData.stackable;
        if (handStack && tableStack) return;

        if (!Recipes.TryCombine(Station.Table, handItem.itemData, tableItem.itemData, out ItemData result))
        {
            if (failedDish == null) return;
            result = failedDish;
            GameStats.RecordFailedDish();   // 엔딩 기록
        }

        if (handStack)
        {
            handItem.ConsumeOne();
            tableItem.ChangeTo(result);
        }
        else if (tableStack)
        {
            tableItem.ConsumeOne();
            handItem.ChangeTo(result);
        }
        else
        {
            tableItem.ChangeTo(result);
            Destroy(handItem.gameObject);
        }
    }
}