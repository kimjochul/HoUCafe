using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어의 수치(체력, 공격력)와 그 변화 이벤트를 담당한다.
/// 예전의 추가 공격력·방어력·재생력은 기획을 단순하게 하려고 없앴다(HP만 관리).
/// 이동/입력 같은 행동은 SansPlayer가 맡는다.
/// </summary>
public class SansPlayerStatus : MonoBehaviour
{
    public static SansPlayerStatus instance;

    [Header("Health")]
    [Tooltip("최대 체력. 게임 시작 시 currentHealth가 0이면 이 값으로 채워집니다.")]
    [Min(1)] public int maxHealth = 100;

    [Tooltip("현재 체력. 직접 대입하지 말고 TakeDamage / Heal을 쓰세요.")]
    public int currentHealth;

    [Tooltip("체력이 0이 되면 켜집니다. 죽은 동안에는 입력과 이동이 모두 멈춥니다.")]
    public bool isDead;

    [Header("Attack")]
    [Tooltip("행동(ACT)으로 쌓인 공격 배율. 1이면 그대로, 공격해도 사라지지 않는다.")]
    [Min(1f)] public float attackMultiplier = 1f;

    [Header("[TEST] 무적")]
    [Tooltip("켜면 맞아도 체력이 줄지 않고, 들어온 피해를 콘솔에 적는다.\n패턴이 끝나면 그 패턴에서 받은 피해 합계를 적는다. 테스트가 끝나면 끌 것.")]
    public bool testNoDeath;

    [Header("HP UI")]
    [Tooltip("체력바로 쓸 Image. Image Type을 Filled로 설정해두세요.")]
    public Image hpFillImage;

    [Tooltip("체력 수치를 \"현재/최대\" 형식으로 표시할 텍스트. (예: 100/100)")]
    public TMP_Text hpText;

    /// <summary>공격 게이지에서 나온 피해에 행동 배율을 곱한 최종 피해량</summary>
    public int ScaleAttack(int meterDamage) => Mathf.RoundToInt(meterDamage * attackMultiplier);

    /// <summary>체력이 바뀔 때마다 (현재, 최대) 로 발행됩니다.</summary>
    public event Action<int, int> OnHealthChanged;

    /// <summary>체력이 0이 되어 사망했을 때 발행됩니다.</summary>
    public event Action OnDied;
    
    /// <summary>피해를 입었을 때 발행됩니다. (실제로 깎인 피해량)</summary>
    public event Action<int> OnDamaged;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);

        if (currentHealth <= 0)
            currentHealth = maxHealth;
        
        OnHealthChanged += UpdateHpUI;
    }

    private void OnDestroy()
    {
        OnHealthChanged -= UpdateHpUI;
    }

    private void OnEnable()
    {
        Damage.OnPlayerDamaged += TakeDamage;
    }

    private void OnDisable()
    {
        Damage.OnPlayerDamaged -= TakeDamage;
    }

    private void Start()
    {
        UpdateHpUI(currentHealth, maxHealth);
    }

    private void OnValidate()
    {
        if (maxHealth < 1) maxHealth = 1;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }

    /// <summary>체력바(fillAmount)와 체력 텍스트를 현재 체력에 맞춘다.</summary>
    private void UpdateHpUI(int current, int max)
    {
        if (hpFillImage != null)
            hpFillImage.fillAmount = max > 0 ? (float)current / max : 0f;

        if (hpText != null)
            hpText.text = current + " / " + max;
    }

    // ─────────────────────────────────────────────
    //  체력
    // ─────────────────────────────────────────────

    /// <summary>데미지를 입힌다.</summary>
    public void TakeDamage(int amount)
    {
        if (isDead || amount <= 0) return;

        if (testNoDeath)
        {
            _patternDamage += amount;
            Debug.Log($"[TEST] 피격 {amount} (이번 패턴 합계 {_patternDamage})");
            OnDamaged?.Invoke(amount);
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnDamaged?.Invoke(amount);
        
        if (currentHealth <= 0) Die();
    }

    /// <summary>체력을 회복한다. 최대 체력을 넘지 않는다.</summary>
    public void Heal(int amount)
    {
        if (isDead || amount <= 0) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0;

        OnDied?.Invoke();
    }

    // ─────────────────────────────────────────────
    //  [TEST] 패턴별 피해 기록
    // ─────────────────────────────────────────────

    private int _patternDamage;

    /// <summary>패턴이 시작될 때 YoumuPattern이 부른다. 피해 합계를 0으로.</summary>
    public void BeginPatternDamage() => _patternDamage = 0;

    /// <summary>패턴이 끝날 때 YoumuPattern이 부른다. 테스트 무적이면 그 패턴에서 받은 피해 합계를 적는다.</summary>
    public void ReportPatternDamage(string patternLabel)
    {
        if (testNoDeath) Debug.Log($"[TEST] {patternLabel} - 체력 {_patternDamage} 소비함");
        _patternDamage = 0;
    }

    // ─────────────────────────────────────────────
    //  공격
    // ─────────────────────────────────────────────

    /// <summary>공격 배율을 factor배 한다(행동할 때마다 복리로 쌓인다).</summary>
    public void MultiplyAttack(float factor)
    {
        attackMultiplier *= factor;
    }
}
