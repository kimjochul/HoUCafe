using UnityEngine;

/// <summary>
/// 모든 아이템이 공통으로 갖는 정보만 담는다.
/// 장비별 가공 규칙(굽기, 썰기, 조합...)은 여기 두지 않고 RecipeBook 한 곳에 모은다.
/// 특별한 성질이 있는 아이템은 하위 클래스로 만든다: FoodData / CookwareData / EquipmentData.
/// </summary>
/// <remarks>
/// 필드 이름은 기존과 동일하게 유지했다 → 기존 에셋의 id/이름/가격/스프라이트 값이 그대로 보존된다.
/// </remarks>
[CreateAssetMenu(fileName = "New Item", menuName = "Kitchen/Item/Basic")]
public class ItemData : ScriptableObject
{
    [Header("기본 정보")]
    public int id;
    public string itemName;
    public Sprite itemSprite;
    public int itemPrice;

    [Header("스택")]
    public bool stackable;
    [Min(1)] public int stackAmount = 1;
}