using System;
using UnityEngine;

/// <summary>
/// 플레이어 수치의 단일 출처.
/// 레벨업 때 고르는 두 계통(부적 / 음양옥)이 이 값만 건드린다.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Header("부적 계통")]
    [Tooltip("부적 한 발의 공격력.")]
    [SerializeField] private float bulletDamage = 1f;

    [Tooltip("동시에 나가는 줄 수. 1이면 한 줄, 2면 두 줄.")]
    [SerializeField] private int bulletLines = 1;

    [Header("음양옥 계통")]
    [Tooltip("플레이어 주위를 도는 음양옥 개수. 시작값 0개.")]
    [SerializeField] private int orbCount = 0;

    [Tooltip("음양옥 하나가 유도탄을 쏘는 간격(초). 증강으로는 바뀌지 않는 고정값이다.")]
    [SerializeField] private float orbFireInterval = 0.6f;

    [Tooltip("유도탄 한 발의 공격력.")]
    [SerializeField] private float homingDamage = 1f;

    [Tooltip("음양옥 하나가 한 번에 쏘는 유도탄 수. 소수점은 버린다. " +
             "증강이 0.5씩 올리므로 두 번 먹을 때마다 한 발 늘어난다. " +
             "1 → 1.5(아직 1발) → 2(2발) → 2.5(아직 2발) → 3(3발)")]
    [SerializeField] private float homingCount = 1f;

    public float BulletDamage => bulletDamage;
    public int BulletLines => bulletLines;

    public int OrbCount => orbCount;
    public float OrbFireInterval => orbFireInterval;
    public float HomingDamage => homingDamage;

    /// <summary>
    /// 실제로 나가는 발수. 1.5면 1발이다.
    ///
    /// 0.0001을 더하고 버린다. 0.5씩만 더하면 2진수로 딱 떨어져 문제가 없지만,
    /// 증강 값을 0.3 같은 걸로 바꾸면 열 번 쌓았을 때 2.9999...가 돼서
    /// 3발이 될 타이밍에 2발이 나온다. 그걸 막는 몫이다.
    /// </summary>
    public int HomingShotCount => Mathf.Max(1, Mathf.FloorToInt(homingCount + 0.0001f));

    /// <summary>음양옥 개수가 바뀌면 OrbRing이 링을 다시 만든다.</summary>
    public event Action OnOrbCountChanged;

    public void AddBulletDamage(float amount) => bulletDamage = Mathf.Max(0f, bulletDamage + amount);

    public void AddBulletLines(int amount) => bulletLines = Mathf.Max(1, bulletLines + amount);

    public void AddOrbs(int amount)
    {
        int next = Mathf.Max(0, orbCount + amount);
        if (next == orbCount) return;

        orbCount = next;

        OnOrbCountChanged?.Invoke();
    }

    public void AddHomingDamage(float amount) => homingDamage = Mathf.Max(0f, homingDamage + amount);

    public void AddHomingCount(float amount) => homingCount = Mathf.Max(1f, homingCount + amount);

    /// <summary>
    /// 음양옥이 발수보다 적으면 음양옥을, 아니면 발수를 하나 올린다.
    /// 0개·1발에서 시작하면 1개·1발 → 1개·2발 → 2개·2발 → 2개·3발 … 순서로 번갈아 오른다.
    /// 상태만 보고 고르므로 따로 횟수를 세지 않는다.
    /// </summary>
    public void AddOrbOrShot()
    {
        if (orbCount < HomingShotCount) AddOrbs(1);
        else AddHomingCount(1f);
    }
}