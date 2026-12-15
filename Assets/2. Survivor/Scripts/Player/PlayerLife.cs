using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 플레이어 생명력. 수치 체력이 아니라 "칸" 단위다.
/// 하트 5개 × 2칸 = 10회 피격. 어떤 공격이든 1칸만 깎인다.
///
/// 무적이 걸리는 길은 둘. 맞아서 생기는 시간제 무적과, SafeZone 안에 서 있는 동안.
/// 둘 중 하나라도 켜져 있으면 TakeDamage가 그냥 돌아서고 반투명해진다.
/// 레이어도 콜라이더도 건드리지 않는다. 무적인지 아닌지는 이 플래그 하나뿐이다.
/// 닿는 것 자체는 막지 않으므로 탄은 평소대로 플레이어에게 막혀 사라진다.
/// </summary>
public class PlayerLife : MonoBehaviour, IDamageable
{
    [Header("생명")]
    [Tooltip("하트 이미지 개수. PlayerUI의 hearts 배열과 개수를 맞출 것")]
    [SerializeField] private int heartCount = 5;

    [Tooltip("하트 하나당 버틸 수 있는 피격 횟수")]
    [SerializeField] private int hitsPerHeart = 2;

    [Header("무적")]
    [SerializeField] private float invincibleDuration = 2f;

    [Tooltip("무적 동안 적용할 알파값")]
    [SerializeField] private float invincibleAlpha = 0.5f;

    /// <summary>UI 갱신용. 인자는 남은 피격 횟수.</summary>
    public event Action<int> OnHitsChanged;

    public event Action OnDied;

    /// <summary>이어하기로 되살아났을 때. 쓰러진 모습을 되돌리는 데 쓴다.</summary>
    public event Action OnRevived;

    /// <summary>맞아서 한 칸 깎였을 때(죽는 한 방은 OnDied만). 피격 애니메이션용.</summary>
    public event Action OnHit;

    private int _currentHits;
    private bool _hitInvincible;    // 맞아서 걸린 시간제 무적
    private int _safeZoneCount;     // 지금 들어가 있는 무적 존 수. 겹칠 수 있어 센다

    private bool IsInvincible => _hitInvincible || _safeZoneCount > 0;
    private bool IsDead => _currentHits <= 0;

    /// <summary>가득 찼을 때의 칸 수.</summary>
    public int MaxHits => heartCount * hitsPerHeart;

    private SpriteRenderer _spriteRenderer;

    private void Awake()
    {
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        _currentHits = heartCount * hitsPerHeart;
    }

    // UI 쪽 OnEnable이 먼저 끝나야 구독이 걸려 있다. 그래서 Awake가 아니라 여기서 알린다.
    private void Start() => OnHitsChanged?.Invoke(_currentHits);

    // 꺼지면 코루틴이 죽는다. 무적인 채로 멈추면 다시 켤 때 반투명한 채로 시작한다.
    private void OnDisable()
    {
        _hitInvincible = false;
        _safeZoneCount = 0;

        ShowInvincible();
    }

    /// <summary>amount는 무시한다. 어떤 공격이든 1칸. sourcePosition도 안 쓴다(넉백을 없앴다).</summary>
    public void TakeDamage(float amount, Vector2 sourcePosition)
    {
        if (IsDead || IsInvincible) return;

        _currentHits--;
        OnHitsChanged?.Invoke(_currentHits);
        SurvivorSfx.Hit();

        if (IsDead)
        {
            OnDied?.Invoke();
            return;   // 죽었으면 무적 연출은 생략
        }

        OnHit?.Invoke();
        StartCoroutine(HitInvincibility());
    }

    /// <summary>hits칸 회복한다. 가득 찬 위로는 안 오른다. 죽은 뒤에는 되살리지 않는다.</summary>
    public void Heal(int hits)
    {
        if (IsDead || hits <= 0) return;

        _currentHits = Mathf.Min(MaxHits, _currentHits + hits);
        OnHitsChanged?.Invoke(_currentHits);
    }

    /// <summary>
    /// 쓰러진 자리에서 체력을 가득 채워 되살린다(이어하기). 살아 있으면 아무것도 안 한다.
    /// 일어나자마자 맞지 않게 피격 무적을 한 번 걸어 준다.
    /// </summary>
    public void Revive()
    {
        if (!IsDead) return;

        _currentHits = MaxHits;
        OnHitsChanged?.Invoke(_currentHits);
        OnRevived?.Invoke();

        StartCoroutine(HitInvincibility());
    }

    /// <summary>
    /// 지금 칸 수를 절반으로. 올림이라 7칸이면 4칸, 1칸이면 그대로 1칸이다(이걸로는 죽지 않는다).
    /// 무적이어도 깎인다. 맞는 게 아니라 벌칙이니까.
    /// </summary>
    public void Halve()
    {
        if (IsDead) return;

        _currentHits = (_currentHits + 1) / 2;
        OnHitsChanged?.Invoke(_currentHits);
    }

    /// <summary>SafeZone에 들어갈 때 부른다.</summary>
    public void EnterSafeZone()
    {
        _safeZoneCount++;

        ShowInvincible();
    }

    /// <summary>SafeZone에서 나올 때 부른다. 0 아래로는 안 내려간다.</summary>
    public void ExitSafeZone()
    {
        _safeZoneCount = Mathf.Max(0, _safeZoneCount - 1);

        ShowInvincible();
    }

    private IEnumerator HitInvincibility()
    {
        _hitInvincible = true;
        ShowInvincible();

        // 플레이어 시간으로 잰다. 시간 느리게가 걸려 있어도 무적이 늘어나지 않는다.
        for (float left = invincibleDuration; left > 0f; left -= GameTime.PlayerDelta)
            yield return null;

        _hitInvincible = false;
        ShowInvincible();
    }

    /// <summary>
    /// 무적이면 반투명하게. 보이는 것만 맡는다.
    ///
    /// 무적이 두 갈래라 한쪽이 끝났다고 무조건 되돌리면 안 된다.
    /// 피격 무적이 끝나도 아직 존 안이면 무적이므로 둘을 합친 결과만 본다.
    /// </summary>
    private void ShowInvincible()
    {
        Color color = _spriteRenderer.color;
        color.a = IsInvincible ? invincibleAlpha : 1f;
        _spriteRenderer.color = color;
    }
}