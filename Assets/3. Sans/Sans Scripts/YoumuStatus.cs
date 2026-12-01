using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class YoumuStatus : MonoBehaviour
{
    public static YoumuStatus instance;

    [SerializeField] private int _currentHealth;
    public int maxHealth = 100;

    [Tooltip("체력바 이미지. Image Type을 Filled로 설정하세요.")]
    public Image healthBar;

    [Tooltip("100 / 100 형태로 표시됩니다.")]
    public TextMeshProUGUI healthText;

    /// <summary>체력이 바뀔 때마다 (현재, 최대) 로 호출됩니다.</summary>
    public event Action<int, int> OnHealthChanged;

    public int currentHealth
    {
        get => _currentHealth;
        set
        {
            int clamped = Mathf.Clamp(value, 0, maxHealth);
            if (clamped == _currentHealth) return;

            _currentHealth = clamped;
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }
    }

    private void Awake()
    {
        instance = this;

        if (_currentHealth <= 0)
            _currentHealth = maxHealth;
    }

    private void OnEnable()
    {
        OnHealthChanged += UpdateHealthUI;
    }

    private void OnDisable()
    {
        OnHealthChanged -= UpdateHealthUI;
    }

    private void Start()
    {
        // 시작 시 한 번 반영
        UpdateHealthUI(_currentHealth, maxHealth);
    }

    private void UpdateHealthUI(int current, int max)
    {
        if (healthBar != null && max > 0)
            healthBar.fillAmount = (float)current / max;

        if (healthText != null)
            healthText.text = $"{current} / {max}";
    }

    /// <summary>고정 수치만큼 깎습니다.</summary>
    public void TakeDamage(int amount) => currentHealth -= amount;

    /// <summary>최대 체력 대비 퍼센트만큼 깎습니다.</summary>
    public void TakeDamagePercent(int percent)
        => currentHealth -= Mathf.RoundToInt(maxHealth * percent / 100f);
}