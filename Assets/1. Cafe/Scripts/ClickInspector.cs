#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 테스트 전용: 마우스 왼쪽을 누를 때마다 그 자리에 무엇이 겹쳐 있는지 콘솔에 적는다.
///   UI : 맨 위(실제로 클릭을 받는 것)부터 순서대로. 캔버스 이름·그리는 순서, 버튼이면 눌리는지까지
///   2D 물리 : 그 자리의 콜라이더
/// 씬에 둘 필요 없이 에디터(와 Development Build)에서 저절로 만들어진다. 빌드에는 들어가지 않는다.
/// 클릭이 먹지 않으면 1번에 적힌 오브젝트가 클릭을 가로채고 있는 것이다.
/// </summary>
public class ClickInspector : MonoBehaviour
{
    private static readonly List<RaycastResult> Hits = new List<RaycastResult>();
    private InputAction _click;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("[Test] Click Inspector");
        DontDestroyOnLoad(go);
        go.AddComponent<ClickInspector>();
    }

    private void OnEnable()
    {
        _click = new InputAction("ClickInspector", InputActionType.Button, "<Mouse>/leftButton");
        _click.performed += _ => Inspect();
        _click.Enable();
    }

    private void OnDisable() => _click?.Dispose();

    private void Inspect()
    {
        if (Mouse.current == null) return;
        Vector2 screen = Mouse.current.position.ReadValue();

        var log = new StringBuilder($"<color=cyan>[Click]</color> 화면 ({screen.x:0}, {screen.y:0})\n");

        Hits.Clear();
        if (EventSystem.current != null)
        {
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, Hits);
            GameObject receiver = Hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(Hits[0].gameObject) : null;
            log.Append($"  클릭을 받는 것: {(receiver != null ? PathOf(receiver.transform) : "없음")}\n");
        }
        else log.Append("  EventSystem 없음\n");

        for (int i = 0; i < Hits.Count; i++)
        {
            RaycastResult hit = Hits[i];
            Canvas canvas = hit.gameObject.GetComponentInParent<Canvas>();
            string where = canvas != null ? $"캔버스 '{canvas.rootCanvas.name}' 순서 {canvas.sortingOrder}" : "캔버스 없음";

            Selectable selectable = hit.gameObject.GetComponentInParent<Selectable>();
            string button = selectable != null ? $" · {selectable.GetType().Name}{(selectable.IsInteractable() ? "" : "(못 누름)")}" : "";

            log.Append($"  UI {i + 1}. {PathOf(hit.gameObject.transform)}  [{where}{button}]\n");
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector2 world = cam.ScreenToWorldPoint(screen);
            foreach (Collider2D col in Physics2D.OverlapPointAll(world))
                log.Append($"  2D {PathOf(col.transform)}{(col.isTrigger ? " (트리거)" : "")}\n");
        }

        Debug.Log(log.ToString());
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }
}
#endif
