using System;
using UnityEngine;

/// <summary>증강이 무엇을 바꾸는지.</summary>
public enum UpgradeEffect
{
    /// <summary>부적 공격력을 더한다.</summary>
    BulletDamageAdd,

    /// <summary>부적이 나가는 줄 수를 더한다.</summary>
    BulletLineAdd,

    /// <summary>음양옥 개수를 더한다.</summary>
    OrbCountAdd,

    /// <summary>유도탄 공격력을 더한다.</summary>
    HomingDamageAdd,

    /// <summary>
    /// 음양옥 하나가 쏘는 유도탄 수를 더한다. 소수를 넣을 수 있다.
    /// 0.5를 넣으면 두 번 먹을 때마다 한 발 늘어난다.
    /// </summary>
    HomingCountAdd,

    /// <summary>
    /// 음양옥 개수와 유도탄 수를 번갈아 하나씩 올린다. 값은 쓰지 않는다.
    /// 둘을 한꺼번에 올리면 유도탄이 개수 × 발수라 레벨의 제곱으로 불어난다.
    /// </summary>
    OrbOrShotAdd,
}

/// <summary>효과 하나. 한 증강이 여러 개를 가진다.</summary>
[Serializable]
public struct UpgradeEffectEntry
{
    public UpgradeEffect effect;
    public float value;
}

/// <summary>
/// 레벨업 때 고르는 계통 하나. 부적 강화와 음양옥 강화 두 개만 만들면 된다.
/// Project 창에서 우클릭 → Create → Game → Upgrade 로 만든다.
/// </summary>
[CreateAssetMenu(fileName = "Upgrade", menuName = "Game/Upgrade")]
public class UpgradeData : ScriptableObject
{
    [SerializeField] private string title;

    [TextArea]
    [SerializeField] private string description;

    [SerializeField] private Sprite icon;

    [Header("효과")]
    [Tooltip("한 번 고르면 여기 적힌 효과가 전부 한꺼번에 적용된다.")]
    [SerializeField] private UpgradeEffectEntry[] effects;

    public string Title => title;
    public string Description => description;
    public Sprite Icon => icon;

    public void Apply(PlayerStats stats)
    {
        if (stats == null || effects == null) return;

        foreach (UpgradeEffectEntry entry in effects)
        {
            switch (entry.effect)
            {
                case UpgradeEffect.BulletDamageAdd:
                    stats.AddBulletDamage(entry.value);
                    break;

                case UpgradeEffect.BulletLineAdd:
                    stats.AddBulletLines(Mathf.RoundToInt(entry.value));
                    break;

                case UpgradeEffect.OrbCountAdd:
                    stats.AddOrbs(Mathf.RoundToInt(entry.value));
                    break;

                case UpgradeEffect.HomingDamageAdd:
                    stats.AddHomingDamage(entry.value);
                    break;

                // 반올림하지 않는다. 소수가 쌓이는 게 이 효과의 요점이다.
                case UpgradeEffect.HomingCountAdd:
                    stats.AddHomingCount(entry.value);
                    break;

                case UpgradeEffect.OrbOrShotAdd:
                    stats.AddOrbOrShot();
                    break;
            }
        }
    }
}