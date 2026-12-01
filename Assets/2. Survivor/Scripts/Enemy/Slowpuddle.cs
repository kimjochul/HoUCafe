using System.Collections;
using UnityEngine;

/// <summary>
/// 바닥 장판. 올라서 있는 동안 플레이어만 느려진다.
///
/// 데미지는 여기서 주지 않는다. 같은 오브젝트에 DamageOnTouch를 같이 붙이면
/// 그쪽이 알아서 라이프를 깎고 무적 처리까지 맞춰 준다.
///
/// 감속은 매 프레임 플레이어에게 다시 걸어 준다. 벗어나면 아무도 안 걸어 주므로
/// 저절로 원래 속도로 돌아간다. 장판이 겹쳐 있어도, 장판이 사라져도 꼬이지 않는다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SlowPuddle : MonoBehaviour
{
    [Tooltip("장판이 남아 있는 시간. 0이면 사라지지 않는다.")]
    [SerializeField] private float duration = 5f;

    [Tooltip("장판 위에서의 이동 속도 배율. 0.5면 절반으로 느려진다.")]
    [Range(0f, 1f)]
    [SerializeField] private float slowMultiplier = 0.5f;

    // 풀로 돌아가 오브젝트가 꺼지면 코루틴도 같이 끊기고,
    // 다시 꺼낼 때 여기서 새로 건다. 따로 멈출 필요가 없다.
    private void OnEnable()
    {
        if (duration > 0f) StartCoroutine(DespawnAfter(duration));
    }

    private IEnumerator DespawnAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);

        VamPoolManager.Instance?.Despawn(gameObject);
    }

    private void OnTriggerStay2D(Collider2D other) => TrySlow(other);
    private void OnCollisionStay2D(Collision2D collision) => TrySlow(collision.collider);

    private void TrySlow(Collider2D other)
    {
        // 부모로 올라가지 않는다. 플레이어 자식에 달린 ExpMagnet 원에 닿은 걸
        // 플레이어가 장판을 밟은 걸로 치면 자석 반경이 곧 장판 반경이 돼버린다.
        if (!other.TryGetComponent(out VamPlayer player)) return;

        player.ApplySlow(slowMultiplier);
    }
}