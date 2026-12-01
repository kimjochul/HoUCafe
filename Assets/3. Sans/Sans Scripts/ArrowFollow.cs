using UnityEngine;
using UnityEngine.EventSystems;

public class ArrowFollow : MonoBehaviour, ISelectHandler
{
    public static RectTransform arrow;

    public void OnSelect(BaseEventData eventData)
    {
        arrow.position = transform.position;
    }
}