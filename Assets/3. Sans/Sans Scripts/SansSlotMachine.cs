using TMPro;
using UnityEngine;

/// <summary>
/// 러시안 룰렛. 돌릴 때 결과 후보를 만들어 칸에 보여 주고, 멈춘 칸대로 피해를 준다.
/// 후보: [플레이어 또는 요우무](반반)의 체력을 [Min~Max]만큼 감소.
/// 퍼센트 피해는 없앴다(계산이 눈에 안 들어와서 고정 수치만 쓴다).
/// </summary>
public class SansSlotMachine : SlotMachine
{
    [Header("결과 표시")]
    [Tooltip("slotA 안의 텍스트")]
    public TextMeshProUGUI textA;

    [Tooltip("slotB 안의 텍스트")]
    public TextMeshProUGUI textB;

    [Header("생성 규칙")]
    [Tooltip("한 번 돌릴 때 만들어둘 후보 개수")]
    public int optionCount = 10;

    [Tooltip("피해 범위 (최소, 최대 포함)")]
    public int minValue = 1;
    public int maxValue = 50;

    // 이번 회차 후보들
    private Option[] options;

    private struct Option
    {
        public bool targetPlayer;   // true면 플레이어, false면 요우무
        public int damage;

        public string Text => $"{(targetPlayer ? "플레이어" : "요우무")}의 체력을 {damage}만큼 감소";
    }

    protected override void Awake()
    {
        base.Awake();
        gradeCount = optionCount;
    }

    /// <summary>슬롯을 열기 전에 후보를 새로 뽑습니다.</summary>
    public void Roll()
    {
        options = new Option[optionCount];

        for (int i = 0; i < optionCount; i++)
        {
            options[i] = new Option
            {
                targetPlayer = Random.value < 0.5f,
                damage = Random.Range(minValue, maxValue + 1)
            };
        }

        gradeCount = optionCount;
        Open();
    }

    protected override void ShowGrade(RectTransform slot, int index)
    {
        if (options == null || index < 0 || index >= options.Length) return;

        TextMeshProUGUI t = (slot == slotA) ? textA : textB;
        if (t != null) t.text = options[index].Text;
    }

    protected override void GiveReward(TicketGrade grade)
    {
        int index = (int)grade;
        if (options == null || index < 0 || index >= options.Length) return;

        Option o = options[index];

        if (o.targetPlayer)
        {
            if (SansPlayerStatus.instance != null) SansPlayerStatus.instance.TakeDamage(o.damage);
        }
        else
        {
            if (YoumuStatus.instance != null) YoumuStatus.instance.TakeDamage(o.damage);
        }
    }
}
