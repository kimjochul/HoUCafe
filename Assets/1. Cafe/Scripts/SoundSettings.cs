using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 배경음·버튼음 볼륨(0~1). 바뀌면 Changed로 알리고 PlayerPrefs에 남긴다.
/// 카페 AudioManager는 이 값을 그대로 볼륨으로 쓰고,
/// 씬 3(IntroLoopBGM, SansSfx)은 곡끼리 크기를 맞춘 자기 볼륨에 이 값을 곱한다.
/// </summary>
public static class SoundVolume
{
    private const string BgmKey = "Volume.Bgm";
    private const string UiKey = "Volume.Ui";

    public static float Bgm { get; private set; } = 1f;
    public static float Ui { get; private set; } = 1f;

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Load()
    {
        Changed = null;
        Bgm = PlayerPrefs.GetFloat(BgmKey, 1f);
        Ui = PlayerPrefs.GetFloat(UiKey, 1f);
    }

    /// <summary>저장된 값이 없으면(처음 실행) 이 값으로 시작한다. 저장은 하지 않는다.</summary>
    public static void SetDefaults(float bgm, float ui)
    {
        bool changed = false;
        if (!PlayerPrefs.HasKey(BgmKey)) { Bgm = Mathf.Clamp01(bgm); changed = true; }
        if (!PlayerPrefs.HasKey(UiKey)) { Ui = Mathf.Clamp01(ui); changed = true; }
        if (changed) Changed?.Invoke();
    }

    public static void SetBgm(float value)
    {
        Bgm = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(BgmKey, Bgm);
        Changed?.Invoke();
    }

    public static void SetUi(float value)
    {
        Ui = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(UiKey, Ui);
        Changed?.Invoke();
    }
}

/// <summary>
/// 씬 2에서 플레이어가 쏘는 부적의 투명도(0 = 그대로 ~ 0.9). 톱니 설정에서 바꾸고 PlayerPrefs에 남긴다.
/// 부적(Bullet)은 쏠 때마다 Opacity를 알파로 쓴다. 완전히 안 보이면 곤란해서 0.9까지만.
/// </summary>
public static class TalismanSettings
{
    public const float MaxTransparency = 0.9f;
    private const string Key = "Survivor.TalismanTransparency";

    public static float Transparency { get; private set; }

    /// <summary>부적의 알파값.</summary>
    public static float Opacity => 1f - Transparency;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Load() => Transparency = Mathf.Clamp(PlayerPrefs.GetFloat(Key, 0f), 0f, MaxTransparency);

    public static void SetTransparency(float value)
    {
        Transparency = Mathf.Clamp(value, 0f, MaxTransparency);
        PlayerPrefs.SetFloat(Key, Transparency);
    }
}

/// <summary>
/// 화면 오른쪽 아래 톱니(Top Right Scenes에 있는 씬에서는 오른쪽 위, 그 위치). 누르면 배경음·버튼음 슬라이더 패널이 열리고 닫힌다.
/// Talisman Scenes에 있는 씬(씬 2)에서는 부적 투명도 줄이 하나 더 나온다.
/// 씬에 따로 둘 필요 없이 게임이 시작되면 스스로 만들어지고, 씬이 바뀌어도 남는다.
/// 마우스로 만져도 키보드 선택(씬 3 메뉴 등)을 뺏지 않게 원래 선택으로 되돌린다.
/// </summary>
public class SoundSettingsPanel : MonoBehaviour, IPointerEnterHandler
{
    private const float GearSize = 64f;
    private const float Margin = 24f;

    // 아래가 가려지는 씬은 톱니를 오른쪽 위로. 값은 화면 오른쪽 위 모서리에서 톱니 오른쪽 위 모서리까지
    private static readonly Dictionary<string, Vector2> TopRightScenes = new Dictionary<string, Vector2>
    {
        { "3. Youmu", new Vector2(0f, -50f) },   // 아래에 전투 메뉴가 깔려 있다
    };

    // 부적 투명도 줄을 보여 줄 씬
    private static readonly HashSet<string> TalismanScenes = new HashSet<string> { "2. Kogasa" };

    private const float RowHeight = 65f;
    private const float PanelHeight = 150f;

    private RectTransform gearRect;
    private GameObject[] talismanRow;
    private RectTransform panelRect;

    private static SoundSettingsPanel instance;

    private Canvas canvas;
    private GameObject panel;
    private GameObject restoreSelection;   // 톱니·패널에 마우스가 오기 직전에 선택돼 있던 것

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("[UI] Sound Settings");
        DontDestroyOnLoad(go);
        go.AddComponent<SoundSettingsPanel>();
    }

    /// <summary>연출(즉살 번쩍임 등) 동안 톱니와 패널을 통째로 숨긴다. 씬이 바뀌면 저절로 다시 보인다.</summary>
    public static void SetHidden(bool hidden)
    {
        if (instance != null) instance.canvas.enabled = !hidden;
    }

    private void Awake()
    {
        instance = this;
        Build();
        Layout(SceneManager.GetActiveScene());
        SceneManager.activeSceneChanged += OnActiveSceneChanged;   // 보스 씬은 겹쳐 열린 뒤 기준 씬이 된다
    }

    private void OnDestroy() => SceneManager.activeSceneChanged -= OnActiveSceneChanged;

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        canvas.enabled = true;
        Layout(next);
    }

    // 기본은 오른쪽 아래, 패널은 톱니 위. 오른쪽 위 씬이면 패널은 톱니 아래
    private void Layout(Scene scene)
    {
        bool talisman = TalismanScenes.Contains(scene.name);
        foreach (GameObject part in talismanRow) part.SetActive(talisman);
        panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, PanelHeight + (talisman ? RowHeight : 0f));

        if (TopRightScenes.TryGetValue(scene.name, out Vector2 at))
        {
            Place(gearRect, 1f, at);
            Place(panelRect, 1f, at + new Vector2(0f, -GearSize - 8f));
            return;
        }

        Place(gearRect, 0f, new Vector2(-Margin, Margin));
        Place(panelRect, 0f, new Vector2(-Margin, Margin + GearSize + 8f));
    }

    // ───────── 열기 · 닫기 ─────────

    private void Toggle()
    {
        ButtonClickSound.Play();

        bool open = !panel.activeSelf;
        panel.SetActive(open);
        if (!open) PlayerPrefs.Save();

        RestoreSelection();
    }

    // 자식에 마우스가 들어와도 여기로 올라온다. 그때 선택돼 있던 게임 쪽 UI를 기억해 둔다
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

    // ───────── UI 만들기 ─────────

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        // 톱니
        Image gear = NewImage("Gear", transform, Color.white);
        gearRect = gear.rectTransform;
        gearRect.sizeDelta = new Vector2(GearSize, GearSize);
        gear.sprite = Resources.Load<Sprite>("UI/sound_gear");
        gear.preserveAspect = true;

        Button gearButton = gear.gameObject.AddComponent<Button>();
        gearButton.navigation = new Navigation { mode = Navigation.Mode.None };
        gearButton.onClick.AddListener(Toggle);

        // 패널
        Image background = NewImage("Panel", transform, new Color(0f, 0f, 0f, 0.85f));
        panelRect = background.rectTransform;
        panelRect.sizeDelta = new Vector2(440f, 150f);
        panel = background.gameObject;

        AddRow("배경음", () => SoundVolume.Bgm, SoundVolume.SetBgm, -40f);
        AddRow("버튼음", () => SoundVolume.Ui, SoundVolume.SetUi, -40f - RowHeight);
        talismanRow = AddRow("부적 투명도", () => TalismanSettings.Transparency, TalismanSettings.SetTransparency,
                             -40f - RowHeight * 2f, TalismanSettings.MaxTransparency);

        panel.SetActive(false);
    }

    // 한 줄(이름, 슬라이더, 숫자)을 만들고 그 세 오브젝트를 돌려준다. 숫자는 0~100으로 보인다
    private GameObject[] AddRow(string label, Func<float> value, Action<float> onChange, float y, float max = 1f)
    {
        Text name = NewText(label, TextAnchor.MiddleLeft);
        Anchor(name.rectTransform, new Vector2(24f, y), new Vector2(150f, 40f));
        name.resizeTextForBestFit = true;   // 긴 이름(부적 투명도)은 칸에 맞게 줄인다
        name.resizeTextMaxSize = name.fontSize;

        Text percent = NewText("", TextAnchor.MiddleRight);
        Anchor(percent.rectTransform, new Vector2(350f, y), new Vector2(70f, 40f));

        GameObject sliderObject = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sliderObject.transform.SetParent(panel.transform, false);
        Anchor((RectTransform)sliderObject.transform, new Vector2(180f, y), new Vector2(160f, 24f));
        Tint(sliderObject);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.maxValue = max;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };   // 방향키가 슬라이더를 움직이지 않게
        slider.SetValueWithoutNotify(value());
        percent.text = Mathf.RoundToInt(value() * 100f).ToString();

        // 다른 데서 값이 바뀌면(처음 실행 기본값 등) 슬라이더도 따라간다
        SoundVolume.Changed += () =>
        {
            slider.SetValueWithoutNotify(value());
            percent.text = Mathf.RoundToInt(value() * 100f).ToString();
        };
        slider.onValueChanged.AddListener(v =>
        {
            onChange(v);
            percent.text = Mathf.RoundToInt(v * 100f).ToString();
        });

        // 끌기를 마치면 키보드 선택을 원래대로
        sliderObject.AddComponent<PointerUpCallback>().onUp = RestoreSelection;

        return new[] { name.gameObject, percent.gameObject, sliderObject };
    }

    private static void Tint(GameObject slider)
    {
        foreach (Image image in slider.GetComponentsInChildren<Image>())
        {
            switch (image.name)
            {
                case "Background": image.color = new Color(0.35f, 0.35f, 0.4f); break;
                case "Fill": image.color = new Color(0.95f, 0.85f, 0.3f); break;
                case "Handle": image.color = Color.white; break;
            }
        }
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private Text NewText(string text, TextAnchor alignment)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(panel.transform, false);

        Text label = go.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 28;
        label.color = Color.white;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    // 화면 오른쪽 기준. side 0이면 아래, 1이면 위
    private static void Place(RectTransform rect, float side, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, side);
        rect.anchoredPosition = position;
    }

    // 패널 왼쪽 위 기준, 세로 가운데 정렬
    private static void Anchor(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary>눌렀다 뗄 때 알려 준다(슬라이더 끌기 끝).</summary>
    private class PointerUpCallback : MonoBehaviour, IPointerUpHandler
    {
        public Action onUp;
        public void OnPointerUp(PointerEventData eventData) => onUp?.Invoke();
    }
}
