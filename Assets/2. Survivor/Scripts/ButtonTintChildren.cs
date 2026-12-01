using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Button의 Color Tint는 Target Graphic 하나에만 적용된다.
/// 이 컴포넌트를 버튼에 붙이면 같은 색을 인스펙터에 넣은 Graphic들에 전파한다.
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonTintChildren : MonoBehaviour,
    ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    // [변경] 자동 탐색을 없앴다. 인스펙터에 넣은 것만 틴트가 적용된다.
    //        텍스트나 Grade Up 버튼처럼 색을 따로 관리하는 대상이
    //        자동으로 딸려 들어와 색이 덮어써지는 일을 막는다.
    [Tooltip("틴트를 적용할 Graphic. 버튼 자신의 Target Graphic은 넣지 말 것 (색이 두 번 곱해진다).")]
    [SerializeField] private Graphic[] targets;

    private Button button;
    private Color[] baseColors;

    private void Awake()
    {
        button = GetComponent<Button>();
        
        baseColors = new Color[targets.Length];
        for (int i = 0; i < targets.Length; i++)
            if (targets[i] != null) baseColors[i] = targets[i].color;
    }

    private void OnEnable()
    {
        Apply(button.interactable ? button.colors.normalColor : button.colors.disabledColor);
    }

    public void OnSelect(BaseEventData e) => Apply(button.colors.selectedColor);
    public void OnDeselect(BaseEventData e) => Apply(button.colors.normalColor);
    public void OnPointerDown(PointerEventData e) => Apply(button.colors.pressedColor);
    public void OnPointerUp(PointerEventData e) => Apply(button.colors.selectedColor);

    private void Apply(Color state)
    {
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null) continue;

            targets[i].color = baseColors[i] * state;
        }
    }
}