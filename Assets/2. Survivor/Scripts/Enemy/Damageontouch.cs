using UnityEngine;

/// <summary>
/// 플레이어가 닿으면 라이프를 한 칸 깎는 몸.
/// 적 본체든 적 탄이든 적 장판이든, 이것만 붙이면 끝이다. 설정할 게 없다.
///
/// 플레이어 전용이다. 플레이어 탄에는 붙이지 않는다.
/// 닿기만 하면 되니까 콜라이더가 트리거든 아니든,
/// 들어오는 순간이든 닿아 있는 동안이든 다 받는다.
///
/// 연타 방지는 하지 않는다. PlayerLife가 한 대 맞으면 스스로 무적이 되어
/// 그 동안의 TakeDamage를 전부 무시하므로, 여기서 또 막으면 중복이다.
/// </summary>
public class DamageOnTouch : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other) => TryHit(other);
    private void OnCollisionEnter2D(Collision2D collision) => TryHit(collision.collider);

    // 멈춰 있는 장판 같은 데 계속 서 있을 때, 무적이 풀리는 순간 다시 맞아야 한다.
    // Enter는 처음 한 번만 오므로 Stay가 없으면 그 뒤로는 안 맞는다.
    private void OnTriggerStay2D(Collider2D other) => TryHit(other);
    private void OnCollisionStay2D(Collision2D collision) => TryHit(collision.collider);

    private void TryHit(Collider2D other)
    {
        // 부모로 올라가지 않는다. PlayerLife와 같은 오브젝트에 붙은 콜라이더,
        // 즉 플레이어의 몸통에 닿았을 때만 인정한다.
        // 부모를 훑으면 자식에 달린 ExpMagnet 같은 감지용 콜라이더에 닿아도
        // 거기서 부모의 PlayerLife를 찾아내, 자석 반경이 피격 반경이 돼버린다.
        if (!other.TryGetComponent(out PlayerLife life)) return;

        // 어떤 공격이든 1칸. PlayerLife가 amount와 위치를 쓰지 않지만
        // IDamageable 규격이라 인자는 채워 보낸다.
        life.TakeDamage(1f, transform.position);

        // 피해가 들어갔는지는 묻지 않는다. 닿았으면 닿은 거다.
        // 탄은 AfterHit에서 스스로 사라지고, 적 본체는 아무것도 안 해 그대로 남는다.
        AfterHit();
    }

    /// <summary>때린 직후. 탄처럼 사라져야 하는 놈이 덮어쓴다. 기본은 아무것도 안 한다.</summary>
    protected virtual void AfterHit() { }
}