/// <summary>
/// 도마. RecipeBook의 CuttingBoard 가공 레시피를 따른다.
///   일반 레시피(썰기) : 손에 든 재료를 올리고, 빈손으로 E를 꾹 누르면 썰려서 손으로 온다
///   팩(스택) 재료     : 하나를 올리는 순간 바로 바뀐다 (예: 밀가루팩 → 밀가루). 꾹 누를 필요 없다
///   분리 레시피        : 올리는 순간 도마 위에는 output, 손에는 Left In Hand가 남는다 (예: 스팸 → 스팸 원물 + 빈 캔)
/// </summary>
public class CuttingBoard : HoldProcessStation
{
    protected override Station WorkStation => Station.CuttingBoard;

    // 도마는 분리 레시피도 올릴 수 있다
    protected override bool CanPlace(Item handItem) =>
        Recipes.TryGetProcess(WorkStation, handItem.itemData, out _);

    protected override void TryPlace(Item handItem)
    {
        if (!Recipes.TryGetProcess(WorkStation, handItem.itemData, out ProcessRecipe recipe)) return;

        if (recipe.IsSplit) Split(handItem, recipe, slot.transform);
        else if (handItem.itemData.stackable) handItem.TakeOne(slot.transform).ChangeTo(recipe.output);
        else handItem.TakeOne(slot.transform);
    }
}