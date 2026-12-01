#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [한 번만 쓰는 도구] 모든 버튼에 ButtonClickSound를 붙인다. 메뉴: Tools → Sound → 모든 버튼에 클릭 소리 넣기.
///   1. Assets 안의 모든 프리팹 (코드로 만드는 버튼: 장바구니 +/- 등)
///   2. Build Settings에 켜 둔 모든 씬 (꺼 둔 오브젝트 안의 버튼까지)
/// 이미 붙어 있으면 건너뛴다. 몇 번 눌러도 결과가 같다. 끝나면 원래 열려 있던 씬으로 돌아온다.
/// </summary>
public static class ButtonSoundTool
{
    [MenuItem("Tools/Sound/모든 버튼에 클릭 소리 넣기")]
    private static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        int prefabButtons = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<Button>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int added = AddTo(root);
            if (added > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            prefabButtons += added;
        }

        string startScene = SceneManager.GetActiveScene().path;
        int sceneButtons = 0;

        foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
        {
            if (!entry.enabled) continue;

            Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            int added = 0;
            foreach (GameObject root in scene.GetRootGameObjects()) added += AddTo(root);

            if (added > 0) EditorSceneManager.SaveScene(scene);
            sceneButtons += added;
        }

        if (!string.IsNullOrEmpty(startScene)) EditorSceneManager.OpenScene(startScene, OpenSceneMode.Single);

        Debug.Log($"[ButtonSoundTool] 클릭 소리를 붙였다: 프리팹 버튼 {prefabButtons}개, 씬 버튼 {sceneButtons}개.");
    }

    // root 아래(꺼진 것 포함)의 버튼 중 아직 없는 곳에 붙인다
    private static int AddTo(GameObject root)
    {
        int added = 0;
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.GetComponent<ButtonClickSound>() != null) continue;
            button.gameObject.AddComponent<ButtonClickSound>();
            EditorUtility.SetDirty(button.gameObject);
            added++;
        }
        return added;
    }
}
#endif