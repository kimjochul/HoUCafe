/// <summary>
/// 오븐. 구울 수 있는 재료를 넣으면 게이지가 다 찰 때까지 굽고, 다 구워지면 빈손 E로 꺼낸다.
/// 무엇이 무엇으로 구워지는지는 RecipeBook의 Oven 가공 레시피가 정한다.
/// </summary>
public class Oven : AutoProcessStation
{
    protected override Station WorkStation => Station.Oven;
}