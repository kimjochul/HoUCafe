using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>레시피가 동작하는 장비. 여러 장비를 동시에 고를 수 있다.</summary>
[Flags]
public enum Station
{
    None          = 0,
    Table         = 1 << 0,
    CuttingBoard  = 1 << 1,
    Oven          = 1 << 2,
    CoffeeMachine = 1 << 3,
    Sink          = 1 << 4,
    Stove         = 1 << 5,
}

/// <summary>재료 하나가 장비에서 다른 것으로 바뀌는 규칙 (굽기, 썰기, 내리기, 설거지, 분리)</summary>
[Serializable]
public class ProcessRecipe
{
    public Station stations;
    public ItemData input;
    public ItemData output;

    [Tooltip("비워두면 일반 가공.\n채우면 '분리': output은 장비 위에 놓이고 이것은 플레이어 손에 남는다.\n(예: 스팸 → 스팸 원물 + 빈 캔)")]
    public ItemData leftInHand;

    public bool IsSplit => leftInHand != null;
}

/// <summary>두 재료를 합치는 규칙. a, b 순서는 상관없다.</summary>
[Serializable]
public class CombineRecipe
{
    public Station station;
    public ItemData a;
    public ItemData b;
    public ItemData result;
}

/// <summary>
/// 게임의 모든 레시피를 한 곳에 모은 에셋.
/// 기존 ItemData에 흩어져 있던 canBake/bakeItem, canTrim/trimItem ... 과
/// TableManager, StoveManager의 조합표를 대체한다.
/// </summary>
/// <remarks>Resources 폴더에 "RecipeBook" 이름으로 하나만 만들어 둔다.</remarks>
[CreateAssetMenu(fileName = "RecipeBook", menuName = "Kitchen/Recipe Book")]
public class RecipeBook : ScriptableObject
{
    [SerializeField] private List<ProcessRecipe> processes = new List<ProcessRecipe>();
    [SerializeField] private List<CombineRecipe> combines = new List<CombineRecipe>();

    private static RecipeBook _instance;
    public static RecipeBook Instance
    {
        get
        {
            if (_instance == null)
                _instance = Resources.Load<RecipeBook>("RecipeBook");
            return _instance;
        }
    }

    private Dictionary<(Station, ItemData), ProcessRecipe> _processMap;
    private Dictionary<(Station, ItemData, ItemData), ItemData> _combineMap;

    public bool TryGetProcess(Station station, ItemData input, out ProcessRecipe recipe)
    {
        BuildCacheIfNeeded();
        return _processMap.TryGetValue((station, input), out recipe);
    }

    /// <summary>어느 장비든 '분리' 레시피가 있으면, 손에 남을 아이템을 돌려준다. (스토브에 넣을 때 사용)</summary>
    public bool TryGetSplitLeftover(ItemData input, out ItemData leftInHand)
    {
        foreach (ProcessRecipe recipe in processes)
        {
            if (recipe.input == input && recipe.IsSplit)
            {
                leftInHand = recipe.leftInHand;
                return true;
            }
        }
        leftInHand = null;
        return false;
    }

    public bool TryCombine(Station station, ItemData x, ItemData y, out ItemData result)
    {
        BuildCacheIfNeeded();
        return _combineMap.TryGetValue((station, x, y), out result);
    }

    private void BuildCacheIfNeeded()
    {
        if (_processMap != null) return;

        _processMap = new Dictionary<(Station, ItemData), ProcessRecipe>();
        _combineMap = new Dictionary<(Station, ItemData, ItemData), ItemData>();

        foreach (ProcessRecipe recipe in processes)
        {
            foreach (Station station in EachFlag(recipe.stations))
            {
                if (!_processMap.TryAdd((station, recipe.input), recipe))
                    Debug.LogWarning($"[RecipeBook] {station}에 '{recipe.input?.itemName}' 가공 레시피가 중복됩니다.", this);
            }
        }

        foreach (CombineRecipe recipe in combines)
        {
            if (!_combineMap.TryAdd((recipe.station, recipe.a, recipe.b), recipe.result))
                Debug.LogWarning($"[RecipeBook] {recipe.station}에 '{recipe.a?.itemName} + {recipe.b?.itemName}' 조합이 중복됩니다.", this);
            _combineMap.TryAdd((recipe.station, recipe.b, recipe.a), recipe.result); // 순서 무관
        }
    }

    private static IEnumerable<Station> EachFlag(Station flags)
    {
        foreach (Station station in Enum.GetValues(typeof(Station)))
        {
            if (station != Station.None && flags.HasFlag(station))
                yield return station;
        }
    }

    // 인스펙터에서 수정하면 캐시를 다시 만든다.
    private void OnValidate()
    {
        _processMap = null;
        _combineMap = null;
    }
}
