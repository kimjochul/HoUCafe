#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 예전 아이템/레시피 데이터를 새 구조로 한 번에 옮긴다. 메뉴: Tools → Cafe → 데이터 옮기기.
///
///   1. 아이템 에셋 종류 바꾸기 : 메뉴 요리 → FoodData, 프라이팬/냄비 → CookwareData, 장비 → EquipmentData
///   2. 새 칸 채우기             : 서빙 모습, 다 먹은 접시, 들기 짝, 내용물, 빈 도구, 망친 상태, 조리 중 그림, 장비 프리팹
///   3. Assets/Resources/RecipeBook 만들기 : 굽기·썰기·분리·설거지·커피 + 테이블/스토브 조합 전부
///   4. 장비 프리팹과 열린 씬 : 예전 fill/fillCount → Gauge, 테이블 실패 요리(999), 커피머신 커피팩(61)
///
/// 아래 표는 예전 ItemData / TableManager / StoveManager를 콘솔로 찍은 값 그대로다(2026-11-02).
/// 몇 번 눌러도 결과가 같다. 이미 옮긴 칸은 다시 덮어쓴다.
/// 예전 ItemData(canBake 등이 있는 버전)일 때 눌러야 조리 중 그림과 장비 프리팹까지 옮겨진다.
/// </summary>
public static class CafeDataMigration
{
    private const string RecipeBookFolder = "Assets/Resources";
    private const string RecipeBookPath = RecipeBookFolder + "/RecipeBook.asset";

    private const int FailedDish = 999;   // 호유파스타
    private const int CoffeePack = 61;

    // ───────────────────────── 표 ─────────────────────────

    // 메뉴 요리: id, 서빙 모습(의자 위), 다 먹은 뒤 남는 것. -1은 없음
    private static readonly int[,] Foods =
    {
        { 0, 90, 130 }, { 1, 91, 130 }, { 2, 92, 130 }, { 3, 93, 130 },
        { 4, 94, 132 }, { 5, 95, 131 }, { 6, 96, 132 }, { 7, 97, 132 },
        { 8, 98, 130 }, { 9, 99, 130 }, { 10, 100, 131 },
        { 999, -1, -1 },   // 호유파스타: 그대로 올라가고 그대로 남는다
    };

    // 조리도구. 32x32·36·37 = 손에 든 모습, 32x48 = 스토브 위 모습
    private struct Cook
    {
        public int id, lift, contents, empty, ruinedForm;
        public bool pot, ruined;
    }

    private static Cook C(int id, int lift, bool pot, int contents = -1, int empty = -1, int ruinedForm = -1, bool ruined = false) =>
        new Cook { id = id, lift = lift, pot = pot, contents = contents, empty = empty, ruinedForm = ruinedForm, ruined = ruined };

    private static readonly Cook[] Cookwares =
    {
        // 빈 도구
        C(36, 199, false), C(199, 36, false, ruinedForm: 996),
        C(37, 200, true),  C(200, 37, true,  ruinedForm: 998),
        C(215, 216, true), C(216, 215, true, ruinedForm: 998),            // 물 냄비. 계란·당근을 넣는 시작점
        // 프라이팬
        C(201, 202, false), C(202, 201, false, empty: 199),               // 햄
        C(203, 204, false), C(204, 203, false, empty: 199),               // 햄_당근
        C(205, 206, false), C(206, 205, false, contents: 83, empty: 199), // → 햄_당근_즉석밥 볶음밥
        C(207, 208, false), C(208, 207, false, contents: 84, empty: 199), // → 익힌 계란물
        C(209, 210, false), C(210, 209, false, contents: 85, empty: 199), // → 계란후라이
        C(211, 212, false), C(212, 211, false, contents: 87, empty: 199), // → 데운 즉석밥
        C(213, 214, false), C(214, 213, false, contents: 121, empty: 199),// → 녹은 설탕
        // 냄비 (꺼내면 물까지 쓴 빈 냄비 200으로)
        C(217, 218, true), C(218, 217, true, contents: 59, empty: 200),   // → 삶은 달걀
        C(219, 220, true), C(220, 219, true, empty: 200),                 // 물_당근
        C(221, 222, true), C(222, 221, true, contents: 86, empty: 200),   // → 그냥 카레
        // 망친 것: 무엇을 넣어도 그대로, 꺼내면 호유파스타
        C(995, 996, false, ruined: true), C(996, 995, false, contents: 999, empty: 199, ruined: true),
        C(997, 998, true,  ruined: true), C(998, 997, true,  contents: 999, empty: 200, ruined: true),
    };

    private static readonly int[] Equipments = { 301, 302, 303, 304, 305, 306, 307, 308, 309 };

    // 조리 중 그림(예전 beforeSprite)을 쓰는 스토브 위 모습
    private static readonly HashSet<int> CookingSpriteIds = new HashSet<int> { 210, 212, 214, 222 };

    // 가공: 장비, 넣는 것, 나오는 것, 손에 남는 것(-1이면 일반 가공)
    private static readonly (Station st, int input, int output, int left)[] Processes =
    {
        (Station.Oven, 56, 57, -1), (Station.Oven, 114, 115, -1), (Station.Oven, 122, 123, -1),

        (Station.CuttingBoard, 12, 51, -1), (Station.CuttingBoard, 15, 53, -1), (Station.CuttingBoard, 17, 54, -1),
        (Station.CuttingBoard, 19, 55, -1), (Station.CuttingBoard, 40, 50, -1), (Station.CuttingBoard, 43, 62, -1),
        (Station.CuttingBoard, 55, 56, -1), (Station.CuttingBoard, 57, 58, -1), (Station.CuttingBoard, 59, 60, -1),
        (Station.CuttingBoard, 63, 42, -1), (Station.CuttingBoard, 115, 116, -1), (Station.CuttingBoard, 120, 8, -1),

        // 분리. 예전 도마는 스팸·계란·휘핑크림만, 테이블은 즉석밥까지 했다
        (Station.CuttingBoard | Station.Table, 11, 40, 44),
        (Station.Table, 13, 41, 45),
        (Station.CuttingBoard | Station.Table, 14, 63, 46),
        (Station.CuttingBoard | Station.Table, 18, 43, 47),

        (Station.CoffeeMachine, 35, 70, -1),
        (Station.Sink, 37, 215, -1),
    };

    // 테이블 조합: 재료 1, 재료 2, 결과
    private static readonly int[,] TableCombines =
    {
        { 83, 84, 89 }, { 89, 26, 0 }, { 83, 85, 1 },
        { 60, 25, 81 }, { 81, 58, 82 }, { 82, 58, 2 },
        { 86, 87, 88 }, { 88, 85, 3 },
        { 33, 30, 101 }, { 101, 16, 102 }, { 102, 27, 103 }, { 103, 53, 4 },
        { 34, 31, 104 }, { 104, 16, 105 }, { 105, 28, 106 }, { 106, 24, 107 }, { 107, 22, 5 },
        { 33, 32, 108 }, { 108, 16, 109 }, { 109, 28, 110 }, { 110, 54, 6 },
        { 33, 29, 111 }, { 111, 16, 112 }, { 112, 27, 113 }, { 113, 70, 7 },
        { 56, 15, 114 }, { 116, 53, 117 }, { 117, 43, 118 }, { 118, 15, 119 }, { 119, 15, 120 },
        { 42, 121, 122 }, { 123, 22, 9 },
        { 34, 53, 124 }, { 124, 24, 125 }, { 125, 30, 126 }, { 126, 53, 127 }, { 127, 43, 128 }, { 128, 53, 129 }, { 129, 23, 10 },
    };

    // 스토브 조합: 스토브 위 조리도구, 재료, 결과
    private static readonly int[,] StoveCombines =
    {
        { 199, 50, 202 }, { 202, 51, 204 }, { 204, 41, 206 }, { 204, 13, 206 },
        { 199, 42, 208 }, { 199, 14, 210 }, { 199, 63, 210 }, { 199, 41, 212 }, { 199, 13, 212 },
        { 199, 21, 214 },
        { 216, 14, 218 }, { 216, 51, 220 }, { 220, 20, 222 },
    };

    // ───────────────────────── 실행 ─────────────────────────

    [MenuItem("Tools/Cafe/데이터 옮기기")]
    private static void Run()
    {
        if (!EditorUtility.DisplayDialog("데이터 옮기기",
                "아이템 에셋 종류를 바꾸고 RecipeBook과 장비 프리팹을 고친다.\n되돌리기(Ctrl+Z)가 안 되니 먼저 커밋하거나 백업해 둘 것.",
                "옮기기", "취소"))
            return;

        StringBuilder log = new StringBuilder("[데이터 옮기기]\n");
        Dictionary<int, ItemData> items = LoadItems(log);

        // 종류를 바꾸면 예전 칸을 못 읽을 수 있어 먼저 읽어 둔다
        Dictionary<int, Sprite> cookingSprites = ReadOld<Sprite>(items, "beforeSprite");
        Dictionary<int, GameObject> equipmentPrefabs = ReadOld<GameObject>(items, "equipmentItem");

        Retype<FoodData>(items, IdsOf(Foods), log);
        Retype<CookwareData>(items, CookIds(), log);
        Retype<EquipmentData>(items, Equipments, log);
        AssetDatabase.SaveAssets();
        items = LoadItems(log);   // 바뀐 종류로 다시 읽는다

        FillFoods(items, log);
        FillCookwares(items, cookingSprites, log);
        FillEquipments(items, equipmentPrefabs, log);
        BuildRecipeBook(items, log);
        FixStations(items, log);

        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
        EditorUtility.DisplayDialog("데이터 옮기기", "끝. 콘솔에서 결과와 경고를 확인할 것.", "확인");
    }

    // ───────────────────────── 아이템 ─────────────────────────

    private static Dictionary<int, ItemData> LoadItems(StringBuilder log)
    {
        var items = new Dictionary<int, ItemData>();
        foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item == null) continue;

            if (items.TryGetValue(item.id, out ItemData other))
                log.AppendLine($"  경고: id {item.id}가 두 에셋에 있다({other.name}, {item.name}). 앞의 것만 쓴다.");
            else
                items.Add(item.id, item);
        }
        return items;
    }

    private static Dictionary<int, T> ReadOld<T>(Dictionary<int, ItemData> items, string field) where T : Object
    {
        var values = new Dictionary<int, T>();
        foreach (KeyValuePair<int, ItemData> pair in items)
        {
            SerializedProperty property = new SerializedObject(pair.Value).FindProperty(field);
            if (property != null && property.objectReferenceValue is T value) values[pair.Key] = value;
        }
        return values;
    }

    // 에셋 파일은 그대로 두고 스크립트만 바꾼다. 다른 곳에서 이 에셋을 가리키던 연결과 id·이름·그림·가격은 남는다
    private static void Retype<T>(Dictionary<int, ItemData> items, IEnumerable<int> ids, StringBuilder log) where T : ItemData
    {
        T temp = ScriptableObject.CreateInstance<T>();
        MonoScript script = MonoScript.FromScriptableObject(temp);
        Object.DestroyImmediate(temp);

        int changed = 0;
        foreach (int id in new List<int>(ids))
        {
            if (!items.TryGetValue(id, out ItemData item)) { log.AppendLine($"  경고: id {id} 에셋이 없다."); continue; }
            if (item is T) continue;

            // 스크립트를 바꾸는 순간 유니티가 예전 오브젝트를 버리고 새 종류로 다시 만든다.
            // 그래서 경로를 먼저 잡아 두고, 바꾼 뒤에는 그 경로에서 새 오브젝트를 다시 읽어서 쓴다
            string path = AssetDatabase.GetAssetPath(item);

            SerializedObject so = new SerializedObject(item);
            so.FindProperty("m_Script").objectReferenceValue = script;
            so.ApplyModifiedPropertiesWithoutUndo();

            ItemData fresh = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (fresh == null) { log.AppendLine($"  경고: {path}를 다시 읽지 못했다."); continue; }

            EditorUtility.SetDirty(fresh);
            AssetDatabase.SaveAssetIfDirty(fresh);
            items[id] = fresh;
            changed++;
        }
        log.AppendLine($"  {typeof(T).Name}로 바꿈: {changed}개");
    }

    private static void FillFoods(Dictionary<int, ItemData> items, StringBuilder log)
    {
        for (int i = 0; i < Foods.GetLength(0); i++)
        {
            if (!(As<FoodData>(items, Foods[i, 0], log) is FoodData food)) continue;
            food.servedForm = Get(items, Foods[i, 1], log);
            food.leftover = Get(items, Foods[i, 2], log);
            EditorUtility.SetDirty(food);
        }
    }

    private static void FillCookwares(Dictionary<int, ItemData> items, Dictionary<int, Sprite> cookingSprites, StringBuilder log)
    {
        foreach (Cook c in Cookwares)
        {
            if (!(As<CookwareData>(items, c.id, log) is CookwareData cookware)) continue;

            cookware.liftForm = Get(items, c.lift, log) as CookwareData;
            cookware.contents = Get(items, c.contents, log);
            cookware.emptyForm = Get(items, c.empty, log) as CookwareData;
            cookware.ruinedForm = Get(items, c.ruinedForm, log) as CookwareData;
            cookware.isRuined = c.ruined;
            cookware.kind = c.pot ? CookwareKind.Pot : CookwareKind.Pan;

            // 조리 중 그림은 스토브 위 모습(32x48)에만 의미가 있다
            if (CookingSpriteIds.Contains(c.id) && cookingSprites.TryGetValue(c.id, out Sprite sprite))
                cookware.cookingSprite = sprite;

            EditorUtility.SetDirty(cookware);
        }

        if (cookingSprites.Count == 0)
            log.AppendLine("  참고: 예전 beforeSprite를 못 읽었다(이미 새 ItemData). 210, 212, 214, 222의 Cooking Sprite는 직접 넣을 것.");
    }

    private static void FillEquipments(Dictionary<int, ItemData> items, Dictionary<int, GameObject> oldPrefabs, StringBuilder log)
    {
        foreach (int id in Equipments)
        {
            if (!(As<EquipmentData>(items, id, log) is EquipmentData equipment)) continue;

            GameObject prefab = oldPrefabs.TryGetValue(id, out GameObject old) ? old : FindEquipmentPrefab(equipment);
            if (prefab == null) { log.AppendLine($"  경고: {equipment.itemName}의 장비 프리팹을 못 찾았다. Prefab 칸을 직접 넣을 것."); continue; }

            equipment.prefab = prefab;
            EditorUtility.SetDirty(equipment);
        }
    }

    // 예전 칸을 못 읽었을 때: 회수(Q)하면 이 아이템이 되는 장비 프리팹을 찾는다
    private static GameObject FindEquipmentPrefab(EquipmentData equipment)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            BaseEquipment station = prefab != null ? prefab.GetComponent<BaseEquipment>() : null;
            if (station != null && station.equipmentItem == equipment) return prefab;
        }
        return null;
    }

    // ───────────────────────── RecipeBook ─────────────────────────

    private static void BuildRecipeBook(Dictionary<int, ItemData> items, StringBuilder log)
    {
        RecipeBook book = AssetDatabase.LoadAssetAtPath<RecipeBook>(RecipeBookPath);
        if (book == null)
        {
            if (!AssetDatabase.IsValidFolder(RecipeBookFolder)) AssetDatabase.CreateFolder("Assets", "Resources");
            book = ScriptableObject.CreateInstance<RecipeBook>();
            AssetDatabase.CreateAsset(book, RecipeBookPath);
        }

        SerializedObject so = new SerializedObject(book);

        SerializedProperty processes = so.FindProperty("processes");
        processes.ClearArray();
        foreach (var p in Processes)
        {
            SerializedProperty row = Append(processes);
            row.FindPropertyRelative("stations").intValue = (int)p.st;
            row.FindPropertyRelative("input").objectReferenceValue = Get(items, p.input, log);
            row.FindPropertyRelative("output").objectReferenceValue = Get(items, p.output, log);
            row.FindPropertyRelative("leftInHand").objectReferenceValue = Get(items, p.left, log);
        }

        SerializedProperty combines = so.FindProperty("combines");
        combines.ClearArray();
        AppendCombines(combines, Station.Table, TableCombines, items, log);
        AppendCombines(combines, Station.Stove, StoveCombines, items, log);

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(book);
        log.AppendLine($"  RecipeBook: 가공 {Processes.Length}줄, 조합 {TableCombines.GetLength(0) + StoveCombines.GetLength(0)}줄 → {RecipeBookPath}");
    }

    private static void AppendCombines(SerializedProperty list, Station station, int[,] rows, Dictionary<int, ItemData> items, StringBuilder log)
    {
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            SerializedProperty row = Append(list);
            row.FindPropertyRelative("station").intValue = (int)station;
            row.FindPropertyRelative("a").objectReferenceValue = Get(items, rows[i, 0], log);
            row.FindPropertyRelative("b").objectReferenceValue = Get(items, rows[i, 1], log);
            row.FindPropertyRelative("result").objectReferenceValue = Get(items, rows[i, 2], log);
        }
    }

    private static SerializedProperty Append(SerializedProperty list)
    {
        list.arraySize++;
        return list.GetArrayElementAtIndex(list.arraySize - 1);
    }

    // ───────────────────────── 장비 프리팹 / 씬 ─────────────────────────

    private static void FixStations(Dictionary<int, ItemData> items, StringBuilder log)
    {
        ItemData failedDish = Get(items, FailedDish, log);
        ItemData coffeePack = Get(items, CoffeePack, log);

        int prefabs = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<BaseEquipment>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (FixIn(root, failedDish, coffeePack))
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                prefabs++;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        int sceneObjects = 0;
        foreach (BaseEquipment station in Object.FindObjectsByType<BaseEquipment>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!FixIn(station.gameObject, failedDish, coffeePack, childrenToo: false)) continue;
            EditorSceneManager.MarkSceneDirty(station.gameObject.scene);
            sceneObjects++;
        }

        log.AppendLine($"  장비 고침: 프리팹 {prefabs}개, 열린 씬 오브젝트 {sceneObjects}개 (씬은 저장할 것)");
    }

    // 예전 게이지 값을 Gauge로, 비어 있는 실패 요리·커피팩을 채운다. 바뀐 게 있으면 true
    private static bool FixIn(GameObject root, ItemData failedDish, ItemData coffeePack, bool childrenToo = true)
    {
        bool changed = false;
        BaseEquipment[] stations = childrenToo ? root.GetComponentsInChildren<BaseEquipment>(true) : root.GetComponents<BaseEquipment>();

        foreach (BaseEquipment station in stations)
        {
            bool gauge = station switch
            {
                AutoProcessStation auto => auto.MigrateLegacyGauge(),
                HoldProcessStation hold => hold.MigrateLegacyGauge(),
                Stove stove => stove.MigrateLegacyGauge(),
                _ => false,
            };

            bool field = station switch
            {
                Table _ => FillEmpty(station, "failedDish", failedDish),
                CoffeeMachine _ => FillEmpty(station, "coffeePack", coffeePack),
                _ => false,
            };

            if (gauge || field)
            {
                EditorUtility.SetDirty(station);
                changed = true;
            }
        }
        return changed;
    }

    private static bool FillEmpty(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null || property.objectReferenceValue != null || value == null) return false;

        property.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // ───────────────────────── 도움 ─────────────────────────

    private static ItemData Get(Dictionary<int, ItemData> items, int id, StringBuilder log)
    {
        if (id < 0) return null;
        if (items.TryGetValue(id, out ItemData item)) return item;

        log.AppendLine($"  경고: id {id} 에셋이 없다.");
        return null;
    }

    // 종류가 바뀌어 있어야 할 에셋. 안 바뀌었으면 알린다
    private static T As<T>(Dictionary<int, ItemData> items, int id, StringBuilder log) where T : ItemData
    {
        ItemData item = Get(items, id, log);
        if (item == null || item is T typed) return item as T;

        log.AppendLine($"  경고: {item.name}이(가) 아직 {typeof(T).Name}가 아니다. 유니티를 다시 켜고 한 번 더 실행할 것.");
        return null;
    }

    private static IEnumerable<int> IdsOf(int[,] rows)
    {
        for (int i = 0; i < rows.GetLength(0); i++) yield return rows[i, 0];
    }

    private static IEnumerable<int> CookIds()
    {
        foreach (Cook c in Cookwares) yield return c.id;
    }
}
#endif