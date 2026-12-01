using UnityEngine;

/// <summary>
/// 피격 시 스프라이트를 잠깐 하얗게 번쩍인다.
/// Custom/SpriteFlash 셰이더의 _FlashAmount를 조작한다.
/// (SpriteRenderer.color는 곱셈 틴트라 원래 색보다 밝게 만들 수 없다.)
///
/// 도트로 연달아 맞으면 복구 예약이 매번 다시 잡히므로,
/// 닿아 있는 동안은 계속 하얗고 떨어진 뒤 flashDuration만큼 지나면 돌아온다.
/// </summary>
[RequireComponent(typeof(SansPlayerStatus))]
public class SansHitFeedback : MonoBehaviour
{
    [Header("피격 점멸")]
    [Tooltip("하얗게 유지할 시간(초). 다시 맞으면 이 시간이 처음부터 다시 셉니다.")]
    [Min(0f)] public float flashDuration = 0.1f;

    [Tooltip("점멸할 색. 보통 흰색입니다.")]
    public Color flashColor = Color.white;

    private SpriteRenderer spriteRenderer;

    private static readonly int FlashColorID = Shader.PropertyToID("_FlashColor");
    private static readonly int FlashAmountID = Shader.PropertyToID("_FlashAmount");

    private SansPlayerStatus status;
    private MaterialPropertyBlock propertyBlock;

    private void Awake()
    {
        status = GetComponent<SansPlayerStatus>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        // MaterialPropertyBlock: 머티리얼을 복제하지 않고 렌더러별 값만 덮어쓴다.
        // 같은 머티리얼을 쓰는 오브젝트가 많아도 배칭이 깨지지 않는다.
        propertyBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (status != null) status.OnDamaged += HandleDamaged;

        SetFlashAmount(0f);
    }

    private void OnDisable()
    {
        if (status != null) status.OnDamaged -= HandleDamaged;

        // 하얀 채로 꺼지면 다음에 켤 때도 하얗게 보인다
        CancelInvoke(nameof(StopFlash));
        SetFlashAmount(0f);
    }

    private void HandleDamaged(int amount)
    {
        SetFlashAmount(1f);

        // 이전 예약을 취소하고 다시 잡는다 -> 도트로 계속 맞으면 계속 하얗게 유지된다
        CancelInvoke(nameof(StopFlash));
        Invoke(nameof(StopFlash), flashDuration);
    }

    private void StopFlash()
    {
        SetFlashAmount(0f);
    }

    private void SetFlashAmount(float amount)
    {
        if (spriteRenderer == null) return;

        spriteRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(FlashColorID, flashColor);
        propertyBlock.SetFloat(FlashAmountID, amount);
        spriteRenderer.SetPropertyBlock(propertyBlock);
    }
}