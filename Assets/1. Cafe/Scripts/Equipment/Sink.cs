/// <summary>
/// 싱크대. 올린 것을 빈손으로 E를 꾹 눌러 씻는다(예: 냄비 → 물 냄비).
/// 무엇이 무엇으로 바뀌는지는 RecipeBook의 Sink 가공 레시피가 정한다.
/// </summary>
public class Sink : HoldProcessStation
{
    protected override Station WorkStation => Station.Sink;
}