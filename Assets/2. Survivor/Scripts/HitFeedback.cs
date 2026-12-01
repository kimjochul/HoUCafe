using System.Collections;
using UnityEngine;

/// <summary>
/// 피격 시 스프라이트를 하얗게 번쩍이고 뒤로 밀어낸다.
/// 점멸은 Custom/SpriteFlash 셰이더의 _FlashAmount를 조작한다.
/// SpriteRenderer.color는 곱셈 틴트라 흰 스프라이트를 더 밝게 만들 수 없기 때문.
///
/// isKnockback을 끄면 점멸만 하고 꿈쩍도 하지 않는다. 보스나 덩치 큰 몹에 쓴다.
///
/// Update / FixedUpdate를 두지 않는다. 몹이 수백 마리면 아무 일도 안 하는
/// 개체까지 매 프레임 호출되기 때문. 맞았을 때만 코루틴이 돌고 연출이 끝나면 저절로 멈춘다.
/// </summary>
[RequireComponent(typeof(Health))]
public class HitFeedback : MonoBehaviour
{
    [Header("피격 점멸")]
    [SerializeField] private float flashDuration = 0.08f;
    [SerializeField] private Color flashColor = Color.white;

    [Header("넉백")]
    [Tooltip("끄면 맞아도 밀려나지 않는다. 점멸은 그대로 나온다.")]
    [SerializeField] private bool isKnockback = true;

    [SerializeField] private float knockbackDistance = 0.4f;
    [SerializeField] private float knockbackDuration = 0.12f;

    private static readonly int FlashColorID = Shader.PropertyToID("_FlashColor");
    private static readonly int FlashAmountID = Shader.PropertyToID("_FlashAmount");

    // 미리 만들어 두고 재사용한다. yield 할 때마다 new 하면 그게 쓰레기가 된다.
    // 상태가 없는 객체라 모든 개체가 하나를 같이 쓴다.
    private static readonly WaitForFixedUpdate WaitForFixed = new WaitForFixedUpdate();

    private Health _health;
    private SpriteRenderer _spriteRenderer;
    private MaterialPropertyBlock _propertyBlock;

    private float _flashEndTime;
    private Vector2 _knockVelocity;
    private float _knockEndTime;
    private Coroutine _routine;

    /// <summary>
    /// 넉백 중인지. Enemy가 이걸 보고 자기 이동을 잠시 멈춘다.
    /// 넉백을 끈 몹은 항상 false라 맞는 중에도 계속 걸어온다.
    /// </summary>
    public bool IsKnockedBack => isKnockback && Time.time < _knockEndTime;

    private void Awake()
    {
        _health = GetComponent<Health>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        // MaterialPropertyBlock: 머티리얼 복제 없이 렌더러별 값만 덮어쓴다.
        // 적 200마리가 같은 머티리얼을 공유해도 배칭이 유지된다.
        _propertyBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        _health.OnDamaged += HandleDamaged;

        // 풀에서 꺼내 쓸 때 이전 연출이 남아 있지 않게 초기화한다
        _flashEndTime = 0f;
        _knockEndTime = 0f;
        _routine = null;
        SetFlashAmount(0f);
    }

    private void OnDisable()
    {
        _health.OnDamaged -= HandleDamaged;

        // 비활성화되면 유니티가 코루틴을 알아서 멈춘다. 참조만 비워 두면 된다.
        _routine = null;
    }

    private void HandleDamaged(Vector2 knockDirection)
    {
        _flashEndTime = Time.time + flashDuration;
        SetFlashAmount(1f);

        // 넉백을 끈 몹은 위치를 손대지 않는다. 점멸만 나간다.
        if (isKnockback)
        {
            _knockEndTime = Time.time + knockbackDuration;
            _knockVelocity = knockDirection * (knockbackDistance / knockbackDuration);
        }

        // 이미 돌고 있으면 끝나는 시각만 늘어난다.
        // 연타로 맞을 때마다 코루틴을 새로 만들지 않기 위한 것.
        if (_routine == null) _routine = StartCoroutine(PlayRoutine());
    }

    /// <summary>
    /// 넉백이 위치를 옮기는 일이라 물리 스텝에 맞춰 돈다.
    /// 점멸 종료도 같은 자리에서 본다. 0.02초 늦게 꺼지는 건 눈에 안 띈다.
    /// </summary>
    private IEnumerator PlayRoutine()
    {
        while (_flashEndTime > 0f || IsKnockedBack)
        {
            yield return WaitForFixed;

            if (IsKnockedBack)
                transform.position += (Vector3)(_knockVelocity * Time.fixedDeltaTime);

            if (_flashEndTime > 0f && Time.time >= _flashEndTime)
            {
                _flashEndTime = 0f;
                SetFlashAmount(0f);
            }
        }

        _routine = null;
    }

    private void SetFlashAmount(float amount)
    {
        _spriteRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetColor(FlashColorID, flashColor);
        _propertyBlock.SetFloat(FlashAmountID, amount);
        _spriteRenderer.SetPropertyBlock(_propertyBlock);
    }
}