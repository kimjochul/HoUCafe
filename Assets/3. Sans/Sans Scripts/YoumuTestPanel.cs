using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 씬 3 테스트 버튼. 평소엔 숨어 있고 F6으로 보인다(DebugPanel).
///   빠른 패턴 : BattleManager.testQuickPatterns (패턴 대신 Test Pattern Time 뒤 바로 내 턴)
///   무적      : SansPlayerStatus.testNoDeath (맞아도 체력이 안 준다)
/// 버튼을 눌러도 메뉴의 키보드 선택은 그대로 둔다.
/// P: 요우무 체력을 1로 만든다(버튼이 숨어 있어도 된다). 다음 공격으로 노말 엔딩을 바로 볼 수 있다. 에디터·개발 빌드에서만.
/// </summary>
public class YoumuTestPanel : MonoBehaviour, IPointerEnterHandler
{
    private GameObject restoreSelection;   // 버튼에 마우스가 오기 직전 선택돼 있던 메뉴
    private InputAction youmuOneKey;

    private void OnEnable()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD   // 테스트 단축키(P)는 정식 빌드에서 뺀다
        youmuOneKey = new InputAction("TestYoumuOne", InputActionType.Button, "<Keyboard>/p");
        youmuOneKey.performed += _ => { if (YoumuStatus.instance != null) YoumuStatus.instance.currentHealth = 1; };
        youmuOneKey.Enable();
#endif
    }

    private void OnDisable() => youmuOneKey?.Dispose();

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();
        gameObject.AddComponent<DebugPanel>();

        AddToggle("빠른 패턴", 0,
            () => BattleManager.instance != null && BattleManager.instance.testQuickPatterns,
            on => { if (BattleManager.instance != null) BattleManager.instance.testQuickPatterns = on; });

        AddToggle("무적", 1,
            () => SansPlayerStatus.instance != null && SansPlayerStatus.instance.testNoDeath,
            on => { if (SansPlayerStatus.instance != null) SansPlayerStatus.instance.testNoDeath = on; });
    }

    // 왼쪽 위부터 아래로
    private void AddToggle(string title, int row, Func<bool> get, Action<bool> set)
    {
        var go = new GameObject(title, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -24f - row * 64f);
        rect.sizeDelta = new Vector2(260f, 52f);

        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        var labelObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(go.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = Vector2.zero;

        Text label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 26;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;

        void Refresh()
        {
            bool on = get();
            label.text = $"{title}: {(on ? "ON" : "OFF")}";
            label.color = on ? new Color(1f, 0.85f, 0.3f) : Color.white;
        }

        Button button = go.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };   // 방향키가 여기로 오지 않게
        button.onClick.AddListener(() =>
        {
            set(!get());
            Refresh();
            RestoreSelection();
        });

        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        GameObject current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (current != null && !current.transform.IsChildOf(transform)) restoreSelection = current;
    }

    private void RestoreSelection()
    {
        if (EventSystem.current == null) return;
        bool valid = restoreSelection != null && restoreSelection.activeInHierarchy;
        EventSystem.current.SetSelectedGameObject(valid ? restoreSelection : null);
    }
}
