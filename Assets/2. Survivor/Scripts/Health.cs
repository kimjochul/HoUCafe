using System;
using UnityEngine;

/// <summary>
/// 체력 컴포넌트. 최대 체력은 소유자가 주입한다.
/// </summary>
public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private float currentHealth;

    /// <summary>남은 체력. 보스 페이즈 판정처럼 남은 양을 직접 보는 곳에서 쓴다.</summary>
    public float Current => currentHealth;

    public bool IsDead => currentHealth <= 0f;

    public event Action<Vector2> OnDamaged;
    public event Action OnDied;

    public void SetMaxHealth(float value)
    {
        currentHealth = Mathf.Max(1f, value);
    }

    public void TakeDamage(float amount, Vector2 sourcePosition)
    {
        if (IsDead || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);

        Vector2 knockDir = (Vector2)transform.position - sourcePosition;
        OnDamaged?.Invoke(knockDir.sqrMagnitude > 0.0001f ? knockDir.normalized : Vector2.right);

        if (currentHealth <= 0f) OnDied?.Invoke();
    }
}