using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어의 수치(체력, 공격력, 방어력, 재생력)와 그 변화 이벤트를 담당한다.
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

    [Header("Stats")]
    [Tooltip("기본 공격력. 공격해도 사라지지 않고 계속 유지됩니다.")]
    [Min(0)] public int baseAttack = 10;

    [Tooltip("아이템으로 더해진 추가 공격력. 한 번 공격하면 0으로 사라집니다.")]
    [Min(0)] public int bonusAttack = 0;

    [Tooltip("기본 방어력. 계속 유지됩니다.")]
    [Min(0)] public int baseDefense = 0;

    [Tooltip("아이템으로 더해진 추가 방어력. 보스 패턴이 끝나면 0으로 사라집니다.")]
    [Min(0)] public int bonusDefense = 0;

    [Tooltip("기본 체력 재생력. 플레이어 턴이 올 때마다 이만큼 회복합니다.")]
    [Min(0)] public int baseRegen = 0;

    [Tooltip("아이템으로 더해진 추가 재생력. 한 번 재생하면 0으로 사라집니다.")]
    [Min(0)] public int bonusRegen = 0;

    [Header("HP UI")]
    [Tooltip("체력바로 쓸 Image. Image Type을 Filled로 설정해두세요.")]
    public Image hpFillImage;

    [Tooltip("체력 수치를 \"현재/최대\" 형식으로 표시할 텍스트. (예: 100/100)")]
    public TMP_Text hpText;

    /// <summary>실제 적용되는 공격력 (기본 + 추가)</summary>
    public int TotalAttack => baseAttack + bonusAttack;

    /// <summary>실제 적용되는 방어력 (기본 + 추가)</summary>
    public int TotalDefense => baseDefense + bonusDefense;

    /// <summary>실제 적용되는 재생력 (기본 + 추가)</summary>
    public int TotalRegen => baseRegen + bonusRegen;

    /// <summary>체력이 바뀔 때마다 (현재, 최대) 로 발행됩니다.</summary>
    public event Action<int, int> OnHealthChanged;

    /// <summary>공격력/방어력/재생력이 바뀔 때 발행됩니다.</summary>
    public event Action OnStatsChanged;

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

    /// <summary>데미지를 입힌다. 방어력만큼 감소하되 최소 1은 들어간다.</summary>
    public void TakeDamage(int amount)
    {
        if (isDead || amount <= 0) return;

        int finalDamage = Mathf.Max(1, amount - TotalDefense);

        currentHealth = Mathf.Max(0, currentHealth - finalDamage);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnDamaged?.Invoke(finalDamage);
        
        if (currentHealth <= 0) Die();
    }

    /// <summary>체력을 회복한다. 최대 체력을 넘지 않는다.</summary>
    public void Heal(int amount)
    {
        if (isDead || amount <= 0) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>최대 체력 대비 퍼센트만큼 회복한다. 소수점은 버린다.</summary>
    public void HealPercent(int percent)
        => Heal(Mathf.FloorToInt(maxHealth * percent / 100f));

    /// <summary>최대 체력을 올린다. 늘어난 만큼 현재 체력도 함께 채운다.</summary>
    public void AddMaxHealth(int amount)
    {
        if (amount <= 0) return;

        maxHealth += amount;

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnStatsChanged?.Invoke();
    }

    private void Die()
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0;

        OnDied?.Invoke();
    }

    // ─────────────────────────────────────────────
    //  스탯
    // ─────────────────────────────────────────────

    /// <summary>추가 공격력을 올린다. 공격하면 사라진다.</summary>
    public void AddAttack(int amount)
    {
        bonusAttack = Mathf.Max(0, bonusAttack + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>추가 방어력을 올린다. 보스 패턴이 끝나면 사라진다.</summary>
    public void AddDefense(int amount)
    {
        bonusDefense = Mathf.Max(0, bonusDefense + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>추가 재생력을 올린다. 한 번 재생하면 사라진다.</summary>
    public void AddRegen(int amount)
    {
        bonusRegen = Mathf.Max(0, bonusRegen + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>기본 공격력을 올린다. (영구)</summary>
    public void AddBaseAttack(int amount)
    {
        baseAttack = Mathf.Max(0, baseAttack + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>기본 방어력을 올린다. (영구)</summary>
    public void AddBaseDefense(int amount)
    {
        baseDefense = Mathf.Max(0, baseDefense + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>기본 재생력을 올린다. (영구)</summary>
    public void AddBaseRegen(int amount)
    {
        baseRegen = Mathf.Max(0, baseRegen + amount);
        OnStatsChanged?.Invoke();
    }

    /// <summary>공격에 쓸 피해량을 반환하고 추가 공격력을 소모한다.</summary>
    public int ConsumeAttack()
    {
        int damage = TotalAttack;

        bonusAttack = 0;
        OnStatsChanged?.Invoke();

        return damage;
    }

    /// <summary>
    /// 보스 패턴이 끝나고 플레이어 턴이 시작될 때 호출.
    /// 추가 방어력을 소모하고 재생력만큼 회복한다.
    /// </summary>
    public void StartPlayerTurn()
    {
        bonusDefense = 0;

        int regen = TotalRegen;
        if (regen > 0) Heal(regen);

        bonusRegen = 0;
        OnStatsChanged?.Invoke();
    }
}