using UnityEngine;

/// <summary>
/// 무적 존. 이 원 안에 있는 동안 플레이어가 아무 피해도 받지 않는다.
///
/// CircleCollider2D의 반지름이 곧 존의 크기다. 오브젝트를 옮기면 존도 따라 움직인다.
/// 움직이는 존으로 쓸 거면 Kinematic Rigidbody2D를 같이 붙여라. 리지드바디 없는
/// 콜라이더를 Transform으로 옮기면 Unity가 정적 충돌 트리를 매번 다시 세운다.
/// 동작은 하지만 느리고, 빠르게 움직이면 판정이 한 박자 늦는다.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class SafeZone : MonoBehaviour
{
    // 지금 품고 있는 플레이어. 나갈 때 무적을 돌려주려면 들고 있어야 한다.
    private PlayerLife _playerLife;

    // 트리거가 아니면 플레이어를 밀어내기만 하고 판정은 영영 안 걸린다
    private void Awake() => GetComponent<CircleCollider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 감지용 트리거는 몸이 아니다. 플레이어 자식에 달린 ExpMagnet 원 같은 것.
        // 걸러내지 않으면 한 플레이어가 들어오는데 두 번 센다.
        if (other.isTrigger || _playerLife != null) return;

        // 콜라이더가 자식에 달린 적도 있으므로 부모까지 훑는다
        _playerLife = other.GetComponentInParent<PlayerLife>();
        _playerLife?.EnterSafeZone();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.isTrigger) return;

        if (other.GetComponentInParent<PlayerLife>() == _playerLife) Release();
    }

    // 존이 꺼지거나 파괴될 때 OnTriggerExit2D가 온다는 보장이 없다.
    // 돌려주지 않으면 플레이어가 영원히 무적으로 남는다.
    private void OnDisable() => Release();

    private void Release()
    {
        if (_playerLife == null) return;

        _playerLife.ExitSafeZone();
        _playerLife = null;
    }
}