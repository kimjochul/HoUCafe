using UnityEngine;

public class Damage : MonoBehaviour
{
    [Tooltip("플레이어에게 입힐 피해량.")]
    public int damage;

    [Header("도트 데미지인가?")]
    [Tooltip("켜면 닿아 있는 동안 계속 피해를 줍니다(장판/레이저 등).\n끄면 닿는 순간 한 번만 피해를 줍니다(총알 등).")]
    public bool dotHit;

    [Tooltip("도트 데미지가 몇 초마다 들어갈지.\n0으로 두면 물리 프레임마다(초당 50회) 들어가서 순식간에 죽으니 주의하세요.\n0.3~0.5 정도가 무난합니다.")]
    [Min(0f)] public float dotInterval = 0.4f;

    private float dotTimer;
    
    public static event System.Action<int> OnPlayerDamaged;

    // 풀에서 재사용될 때 이전 타이머가 남지 않도록 초기화
    private void OnEnable()
    {
        dotTimer = dotInterval;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayer(other)) return;

        ApplyDamage();

        // 도트라면 여기서부터 다음 타격까지 카운트 시작
        dotTimer = dotInterval;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!dotHit) return;
        if (!IsPlayer(other)) return;

        // 간격이 0이면 매 물리 프레임마다 들어감
        if (dotInterval <= 0f)
        {
            ApplyDamage();
            return;
        }

        dotTimer -= Time.fixedDeltaTime;
        if (dotTimer <= 0f)
        {
            dotTimer = dotInterval;
            ApplyDamage();
        }
    }

    private bool IsPlayer(Collider2D other)
    {
        return other.gameObject.layer == LayerMask.NameToLayer("Player");
    }
    
    private void ApplyDamage()
    {
        OnPlayerDamaged?.Invoke(damage);
    }
}