using UnityEngine;

public class AntiTipping : MonoBehaviour
{
    private Vector3 _baseScale;
    
    private void Awake()
    {
        _baseScale = transform.localScale;
        _baseScale.x = Mathf.Abs(_baseScale.x);
    }
    
    private void LateUpdate()
    {
        float parentSign = Mathf.Sign(transform.parent.lossyScale.x);
        transform.localScale = new Vector3(_baseScale.x * parentSign, _baseScale.y, _baseScale.z);
    }
}
