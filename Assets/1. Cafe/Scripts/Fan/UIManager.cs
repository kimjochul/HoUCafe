using System;
using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;
    
    [Header("UI References")]
    public TextMeshProUGUI moneyText;
    
    // 배열 대신 부모 역할을 할 GameObject 하나만 받습니다.
    public TextMeshProUGUI reputationText;
    public GameObject stars;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void OnEnable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged += UpdateMoneyUI;
            SaveManager.Instance.OnReputationChanged += UpdateReputationUI;
        }
        
        if (DayManager.Instance != null)
        {
            DayManager.Instance.OnDayEnded += RefreshUI;
        }
    }
    
    private void Start()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged -= UpdateMoneyUI; 
            SaveManager.Instance.OnMoneyChanged += UpdateMoneyUI;
            
            SaveManager.Instance.OnReputationChanged -= UpdateReputationUI;
            SaveManager.Instance.OnReputationChanged += UpdateReputationUI;

            UpdateMoneyUI(SaveManager.Instance.Money);
            UpdateReputationUI(SaveManager.Instance.Reputation);
        }
    }

    private void OnDisable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.OnMoneyChanged -= UpdateMoneyUI;
            SaveManager.Instance.OnReputationChanged -= UpdateReputationUI;
        }
    }

    private void UpdateMoneyUI(long currentMoney)
    {
        moneyText.text = currentMoney.ToString("N0");
    }

    private void UpdateReputationUI(int currentReputation)
    {
        // 별 기준은 DayManager 인스펙터의 규칙(Star Reputation)에서 정한다. 정산 보너스, 최대 손님 수와 같은 기준
        int targetStarCount = DayManager.Rules.StarsOf(currentReputation);

        // stars 오브젝트 아래에 있는 자식 오브젝트의 총 개수를 가져옵니다.
        int childCount = stars.transform.childCount;

        for (int i = 0; i < childCount; i++)
        {
            // 인덱스 순서대로 자식 오브젝트에 접근하여 켜거나 끕니다.
            stars.transform.GetChild(i).gameObject.SetActive(i < targetStarCount);
        }
    }
    
    private void RefreshUI()
    {
        if (SaveManager.Instance != null)
        {
            UpdateMoneyUI(SaveManager.Instance.Money);
            UpdateReputationUI(SaveManager.Instance.Reputation);
        }
    }
}