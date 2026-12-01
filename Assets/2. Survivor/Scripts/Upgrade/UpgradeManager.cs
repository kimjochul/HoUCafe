using UnityEngine;

/// <summary>
/// 레벨업 때 계통 선택지 두 개를 띄운다.
/// 왼쪽은 부적 강화, 오른쪽은 음양옥 강화로 고정이다. 추첨하지 않는다.
/// </summary>
public class UpgradeManager : MonoBehaviour
{
    /// <summary>강화창이 열려 있는 동안 발사를 막기 위해 다른 스크립트가 읽는다.</summary>
    public static UpgradeManager Instance { get; private set; }

    [Header("참조")]
    [SerializeField] private PlayerExp playerExp;
    [SerializeField] private PlayerStats stats;

    [Header("UI")]
    [Tooltip("증강창 루트. 이 스크립트를 여기에 붙이면 안 된다.")]
    [SerializeField] private GameObject panel;

    [SerializeField] private UpgradeSlot leftSlot;
    [SerializeField] private UpgradeSlot rightSlot;

    [Header("선택지")]
    [Tooltip("왼쪽 버튼에 들어갈 강화. 부적 계통.")]
    [SerializeField] private UpgradeData leftUpgrade;

    [Tooltip("오른쪽 버튼에 들어갈 강화. 음양옥 계통.")]
    [SerializeField] private UpgradeData rightUpgrade;

    public bool IsOpen { get; private set; }

    // 밀린 레벨업 수. 경험치를 한 번에 많이 먹으면 레벨이 두 번 오를 수 있다.
    // 세지 않으면 창이 한 번만 뜨고 나머지 증강은 조용히 사라진다.
    private int _pending;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        leftSlot.Bind(this);
        rightSlot.Bind(this);

        panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable() => playerExp.OnLevelUp += Open;
    private void OnDisable() => playerExp.OnLevelUp -= Open;

    /// <summary>PlayerExp가 넘겨주는 레벨 값은 지금 쓰지 않는다. 몇 번 올랐는지만 센다.</summary>
    private void Open(int level)
    {
        _pending++;

        if (!IsOpen) Show();
    }

    private void Show()
    {
        leftSlot.Show(leftUpgrade);
        rightSlot.Show(rightUpgrade);

        IsOpen = true;
        panel.SetActive(true);
        Time.timeScale = 0f;
    }

    /// <summary>슬롯이 클릭되면 호출된다. 밀린 게 남아 있으면 창을 닫지 않고 다시 띄운다.</summary>
    public void SelectUpgrade(UpgradeData data)
    {
        data.Apply(stats);

        _pending--;
        if (_pending > 0) return;   // 창은 그대로. 다음 선택을 받는다

        Close();
    }

    public void Close()
    {
        _pending = 0;
        IsOpen = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
    }
}