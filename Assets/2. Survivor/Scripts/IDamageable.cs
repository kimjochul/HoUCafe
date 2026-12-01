using UnityEngine;

/// <summary>
/// 피해를 받을 수 있는 대상. Health와 PlayerLife가 구현한다.
/// sourcePosition은 넉백 방향을 계산하는 데 쓴다.
/// </summary>
public interface IDamageable
{
    void TakeDamage(float amount, Vector2 sourcePosition);
}