using UnityEngine;

/// <summary>
/// 플레이어의 자석 범위. 범위에 들어온 젬에게 따라오라고 알린다.
/// 젬 쪽에서 매 프레임 거리를 재는 것보다 검사 횟수가 훨씬 적다.
/// Player의 자식 오브젝트에 붙일 것.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class ExpMagnet : MonoBehaviour
{
    [Tooltip("젬을 끌어당기는 반경. 스케일이 아니라 콜라이더 반경을 직접 바꾼다.")]
    [SerializeField] private float radius = 2f;

    private Transform _target;

    private void Awake()
    {
        CircleCollider2D circle = GetComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = radius;

        _target = transform.parent;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryAttract(other);

    // 젬이 자석 범위 안에서 생성되면 Enter가 불리지 않을 수 있다.
    // Stay로도 받아서 놓치지 않게 한다.
    private void OnTriggerStay2D(Collider2D other) => TryAttract(other);

    private void TryAttract(Collider2D other)
    {
        if (other.TryGetComponent(out ExpGem gem))
            gem.Attract(_target);
    }
}