using TMPro;
using UnityEngine;

/// <summary>
/// 커피머신. 커피팩을 넣으면 남은 횟수가 오르고, 횟수가 남아 있을 때 컵을 넣으면 커피를 내린다.
/// 무엇이 무엇으로 바뀌는지는 RecipeBook의 CoffeeMachine 가공 레시피가 정한다(예: 머그컵 → 커피 머그컵).
/// </summary>
public class CoffeeMachine : AutoProcessStation
{
    [Header("커피팩")]
    [Tooltip("넣으면 남은 횟수가 1 오르는 아이템(커피팩, id 61).")]
    [SerializeField] private ItemData coffeePack;

    [Header("사용 가능 횟수")]
    public int remainCount;
    public TextMeshProUGUI remainCountText;

    protected override Station WorkStation => Station.CoffeeMachine;

    private void Start() => RefreshRemain();

    // 커피팩을 들고 있으면 넣을 수 있다
    public override bool CanInteract =>
        base.CanInteract || (!IsWorking && coffeePack != null && HandItem != null && HandItem.itemData == coffeePack);

    public override void Interact()
    {
        // 커피팩을 들고 있으면 넣기만 한다
        Item handItem = HandItem;
        if (!IsWorking && handItem != null && coffeePack != null && handItem.itemData == coffeePack)
        {
            remainCount++;
            handItem.ConsumeOne();
            RefreshRemain();
            return;
        }

        base.Interact();
    }

    protected override bool CanStart(Item item) => remainCount > 0;

    protected override void OnStart()
    {
        remainCount--;
        RefreshRemain();
    }

    private void RefreshRemain()
    {
        if (remainCountText == null) return;
        remainCountText.text = remainCount.ToString();
        remainCountText.gameObject.SetActive(remainCount > 0);
    }
}