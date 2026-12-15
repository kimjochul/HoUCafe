using System;
using UnityEngine;

/// <summary>
/// 경험치 누적과 레벨업 판정.
/// 누적 경험치가 levelUpExp에 적힌 값에 도달할 때마다 레벨이 오른다.
///
/// 경험치는 0.1 단위까지 받는다(분열하는 적의 조각처럼 작은 젬). 안에서는 0.1을 1로 치는 정수로 센다.
/// float로 0.1을 열 번 더하면 1.0이 아니라 0.99999…가 돼서 레벨업 문턱에 딱 맞게 닿지 않기 때문이다.
/// </summary>
public class PlayerExp : MonoBehaviour
{
    [Tooltip("누적 경험치가 이 값에 닿으면 레벨이 오른다. 오름차순으로 적을 것. " +
             "마지막 값을 넘기면 더 이상 레벨업하지 않는다.")]
    [SerializeField] private int[] levelUpExp = { 16, 32, 48, 64, 80, 96, 128 };

    private const int Scale = 10;   // 0.1 단위로 센다

    private int _level;       // 0부터 시작
    private int _totalTenths; // 깎이지 않는 누적값(0.1 단위)

    // 표시용 누적 경험치
    private float TotalExp => (float)_totalTenths / Scale;

    /// <summary>
    /// UI 갱신용. (누적 경험치(소수 가능), 다음 레벨 경험치, 게이지 0~1)
    /// 숫자는 누적으로 보여주고(0/16 → 16/32) 게이지는 레벨마다 0부터 다시 찬다.
    /// 다음 레벨이 없으면 두 번째 인자가 0으로 온다.
    /// </summary>
    public event Action<float, int, float> OnExpChanged;

    /// <summary>레벨업 시 새 레벨을 함께 보낸다.</summary>
    public event Action<int> OnLevelUp;

    /// <summary>더 오를 수 없는 레벨. 레벨 비례 보정을 계산하는 쪽이 읽는다.</summary>
    public int MaxLevel => levelUpExp.Length;

    private bool IsMaxLevel => _level >= MaxLevel;

    /// <summary>지금 경험치 바의 최대치(다음 레벨 경험치). 600/1100이면 1100. 최대 레벨이면 0.</summary>
    public int NextLevelExp => IsMaxLevel ? 0 : levelUpExp[_level];

    private void Start()
    {
        // Awake가 아니라 Start여야 UI 쪽 OnEnable 구독이 이미 걸려 있다.
        Notify();
    }

    /// <summary>경험치를 더한다. 0.1 단위로 반올림한다.</summary>
    public void AddExp(float amount)
    {
        int tenths = Mathf.RoundToInt(amount * Scale);
        if (tenths <= 0) return;

        _totalTenths += tenths;

        // 한 번에 여러 구간을 넘길 수도 있으므로 while
        while (!IsMaxLevel && _totalTenths >= levelUpExp[_level] * Scale)
        {
            _level++;
            OnLevelUp?.Invoke(_level);
        }

        // 레벨업 처리가 끝난 뒤에 알린다.
        // 중간에 쏘면 요구치가 옛 레벨 기준이라 게이지가 튄다.
        Notify();
    }

    private void Notify()
    {
        // 최대 레벨이면 다음 단계가 없다. 0을 보내 UI가 Max 표기를 하게 한다.
        if (IsMaxLevel)
        {
            OnExpChanged?.Invoke(TotalExp, 0, 1f);
            return;
        }

        // 이번 레벨 구간의 시작점. 0레벨이면 0부터다.
        int start = _level > 0 ? levelUpExp[_level - 1] : 0;
        int next = levelUpExp[_level];

        // 게이지는 구간 기준이라 레벨이 오를 때마다 0부터 다시 찬다
        int span = Mathf.Max(1, next - start);

        OnExpChanged?.Invoke(TotalExp, next, (TotalExp - start) / span);
    }
}