using UnityEngine;

public class UIFollowObject : MonoBehaviour
{
    [Header("추적할 대상 (떨어진 가방)")]
    public Transform target;

    [Header("위치 보정값 (가방보다 살짝 띄우기)")]
    public Vector3 offset = new Vector3(2f, -1f, 0);

    private RectTransform uiRectTransform;

    void Start()
    {
        uiRectTransform = GetComponent<RectTransform>();
    }

    void LateUpdate()
    {
        if (target != null)
        {
            Vector3 worldPosition = target.position + offset;
            Vector2 screenPosition = Camera.main.WorldToScreenPoint(worldPosition);

            uiRectTransform.position = screenPosition;
        }
    }
}