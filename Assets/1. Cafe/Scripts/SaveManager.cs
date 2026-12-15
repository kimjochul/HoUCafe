using System;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    // 실제 저장될 내부 데이터. 돈과 빚은 500억까지 담아야 해서 long(int는 약 21억까지)
    [SerializeField] private long _money = 100000;
    [SerializeField] private int _reputation = 10;
    [SerializeField] private long _debt = 50_000_000_000;

    // --- 이벤트 (옵저버 패턴) ---
    // 데이터가 변경될 때마다 구독자들에게 알림을 보냅니다.
    public event Action<long> OnMoneyChanged;
    public event Action<int> OnReputationChanged;
    public event Action<long> OnDebtChanged;

    // 외부에서 읽기만 가능한 Getter 프로퍼티
    public long Money => _money;
    public int Reputation => _reputation;
    public long Debt => _debt;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // 씬이 넘어가도 데이터가 유지되어야 하므로 아래 코드를 추가해 줍니다.
            DontDestroyOnLoad(gameObject); 
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // 씬 시작 시 UI들의 초기화를 위해 현재 값을 한 번씩 방송(Broadcast)합니다.
        OnMoneyChanged?.Invoke(_money);
        OnReputationChanged?.Invoke(_reputation);
        OnDebtChanged?.Invoke(_debt);
    }

    // --- 데이터 수정 로직 ---
    // 돈과 명성은 0 아래로 내려가지 않는다. 0에서 더 깎이면 0
    public void AddMoney(long amount)
    {
        long before = _money;
        _money = Math.Max(0, _money + amount);
        GameStats.RecordMoney(_money - before);   // 실제로 바뀐 만큼만 기록
        OnMoneyChanged?.Invoke(_money); // 구독 중인 UI들에게 갱신 지시
    }

    // 버튼 OnClick(인스펙터)은 long 인자를 못 넘겨서 int 버전을 따로 둔다. 튜토리얼 버튼이 쓴다
    public void AddMoney(int amount) => AddMoney((long)amount);

    public void AddReputation(int amount)
    {
        int before = _reputation;
        _reputation = Math.Max(0, _reputation + amount);
        GameStats.RecordReputation(_reputation - before);
        OnReputationChanged?.Invoke(_reputation);
        
        if (UIManager.Instance != null)
            UIManager.Instance.reputationText.text = $"{_reputation}";
    }

    public void ModifyDebt(long amount)
    {
        _debt += amount;
        OnDebtChanged?.Invoke(_debt);
    }
}