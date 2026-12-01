using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 스토브. 조리도구(CookwareData: 프라이팬, 냄비)를 올리고 재료를 넣어 요리한다.
///
///   Q (들기/내려놓기)
///     스토브 X / 손 X        : 스토브 장비를 회수한다
///     스토브 X / 손 조리도구 : 올린다(Lift Form 모습으로 바뀐다)
///     스토브 O / 손 X        : 조리도구째 든다
///     스토브 O / 손 조리도구 : 서로 바꾼다
///   E (요리)
///     스토브 O / 손 X        : 내용물(Contents)을 손에 받고, 조리도구는 빈 상태(Empty Form)로 돌아간다
///     스토브 O / 손 재료     : RecipeBook의 Stove 조합 레시피대로 요리한다.
///                             레시피에 없으면 망친 상태(Ruined Form), 이미 망친 건 무엇을 넣어도 그대로
///
/// 들어간 재료는 하나 쓴다. 어느 장비든 '분리' 레시피가 있는 재료는 손에 Left In Hand가 남는다(예: 계란 → 계란 껍데기).
/// </summary>
public class Stove : BaseEquipment
{
    public Slot stoveSlot;

    [SerializeField] private ProgressGauge gauge;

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

    [Header("상태")]
    public bool isCooking;

    private CookwareData OnStove => stoveSlot.GetItem()?.itemData as CookwareData;

    // ───────────────────────── E / Q 표시 ─────────────────────────

    public override bool CanInteract
    {
        get
        {
            if (isCooking) return false;

            CookwareData onStove = OnStove;
            if (onStove == null) return false;

            Item handItem = HandItem;
            if (handItem == null) return !onStove.IsEmpty;                // 내용물 꺼내기
            if (handItem.itemData is CookwareData) return false;          // 조리도구끼리는 Q
            if (handItem.itemData is EquipmentData) return false;
            return ResultOf(onStove, handItem.itemData, warn: false) != null;   // 재료 넣기
        }
    }

    public override bool CanLift
    {
        get
        {
            if (isCooking) return false;

            Item handItem = HandItem;
            bool handCookware = handItem != null && handItem.itemData is CookwareData;

            if (stoveSlot.GetItem() == null) return handCookware || CanPickUp;   // 올리기 / 스토브 회수
            return OnStove != null && (handItem == null || handCookware);       // 들기 / 바꾸기
        }
    }

    // ───────────────────────── Q ─────────────────────────

    public override void Lift()
    {
        if (isCooking) return;

        Item handItem = HandItem;
        Item stoveItem = stoveSlot.GetItem();
        bool handCookware = handItem != null && handItem.itemData is CookwareData;

        // 스토브가 비었고 조리도구를 안 들었으면 스토브 장비 자체를 회수한다(손이 차 있으면 base가 막는다)
        if (stoveItem == null && !handCookware)
        {
            base.Lift();
            return;
        }

        if (handItem != null && !handCookware) return;
        if (stoveItem != null && !(stoveItem.itemData is CookwareData)) return;

        // 들고 내려놓을 때마다 짝 모습(Lift Form)으로 바뀐다
        if (stoveItem != null)
        {
            stoveItem.ChangeTo(((CookwareData)stoveItem.itemData).Flipped);
            stoveItem.MoveTo(Hand);
        }

        if (handItem != null)
        {
            handItem.ChangeTo(((CookwareData)handItem.itemData).Flipped);
            handItem.MoveTo(stoveSlot);
        }
    }

    // ───────────────────────── E ─────────────────────────

    public override void Interact()
    {
        if (isCooking) return;

        Item stoveItem = stoveSlot.GetItem();
        if (stoveItem == null || !(stoveItem.itemData is CookwareData cookware)) return;

        Item handItem = HandItem;

        if (handItem == null) TakeOut(stoveItem, cookware);
        else if (!(handItem.itemData is CookwareData)) Cook(stoveItem, cookware, handItem);
    }

    // 내용물을 손에 받고 조리도구는 비운다
    private void TakeOut(Item stoveItem, CookwareData cookware)
    {
        if (cookware.IsEmpty) return;

        ItemFactory.Spawn(cookware.contents, Hand);
        stoveItem.ChangeTo(cookware.Empty);
    }

    private void Cook(Item stoveItem, CookwareData cookware, Item handItem)
    {
        ItemData result = ResultOf(cookware, handItem.itemData);
        if (result == null) return;

        // 재료 하나를 쓴다. 분리 레시피가 있는 재료는 손에 남는 것(껍데기 등)으로 바뀐다
        if (Recipes.TryGetSplitLeftover(handItem.itemData, out ItemData leftInHand))
            handItem.ChangeTo(leftInHand);
        else
            handItem.ConsumeOne();

        StartCoroutine(CookRoutine(stoveItem, result));
    }

    private ItemData ResultOf(CookwareData cookware, ItemData ingredient, bool warn = true)
    {
        if (cookware.isRuined) return cookware;   // 망친 건 무엇을 넣어도 그대로

        if (Recipes.TryCombine(Station.Stove, cookware, ingredient, out ItemData result)) return result;

        CookwareData ruined = cookware.Empty.ruinedForm;
        if (ruined == null && warn)
            Debug.LogWarning($"[Stove] '{cookware.Empty.itemName}'에 Ruined Form이 비어 있어 레시피에 없는 재료를 넣을 수 없다.", cookware.Empty);
        return ruined;
    }

    private IEnumerator CookRoutine(Item stoveItem, ItemData result)
    {
        isCooking = true;

        stoveItem.ChangeTo(result);

        // 조리 중에만 보여 줄 그림이 있으면 그동안 바꿔 둔다
        Sprite cookingSprite = (result as CookwareData)?.cookingSprite;
        if (cookingSprite != null) stoveItem.image.sprite = cookingSprite;

        yield return gauge.Play();

        if (stoveItem != null) stoveItem.image.sprite = result.itemSprite;

        isCooking = false;
    }
}