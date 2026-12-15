using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 테스트용 UI를 평소엔 숨기고 F6으로 켜고 끈다. 테스트 버튼 묶음의 맨 위에 붙인다.
/// 오브젝트를 끄지 않고 CanvasGroup으로 안 보이게만 해서, 버튼을 연결하는 테스트 스크립트는 그대로 돈다.
/// 켜고 끈 상태는 씬을 넘어가도 이어진다.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
[DisallowMultipleComponent]
public class DebugPanel : MonoBehaviour
{
    private static readonly List<DebugPanel> panels = new List<DebugPanel>();
    private static bool shown;
    private static InputAction toggle;

    private CanvasGroup group;

    // Domain Reload를 꺼 두면 이전 플레이 값이 남는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        panels.Clear();
        shown = false;
        toggle?.Dispose();
        toggle = null;
    }

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        panels.Add(this);
        Apply();

        if (toggle != null) return;
        toggle = new InputAction("DebugPanel", InputActionType.Button, "<Keyboard>/f6");
        toggle.performed += _ => Toggle();
        toggle.Enable();
    }

    private void OnDestroy() => panels.Remove(this);

    private static void Toggle()
    {
        shown = !shown;
        foreach (DebugPanel panel in panels) panel.Apply();
    }

    private void Apply()
    {
        group.alpha = shown ? 1f : 0f;
        group.interactable = shown;
        group.blocksRaycasts = shown;
    }
}
