using TMPro;
using UnityEngine;

/// <summary>
/// 슬롯을 열 때 결과 후보 10개를 생성하고, 그 문구를 칸에 표시합니다.
/// 형식: [대상]의 체력을 [수치][단위]만큼 감소
/// </summary>

/*
Slot A 아래에 Image를 붙이고 또 image 아래 text를 붙여서  만들긴 했거든. 근데 여기 효과는 하나야.
[요우무, 또는 플레이어]의 체력을 [??][,%]만큼 감소
[요우무, 또는 플레이어]에는 랜덤 2분의 1확률로 요우무, 또는 플레이어가 지정되고,
 [??] 에는 1~99 중의 숫자가 랜덤으로 들어가고, [,%]에는 [??]만큼의 체력이 깎일지, 아니면 [??]만큼의 퍼센티지가 깎일지 하는 거야.
아이템 11을 누른 순간 위의 조건을 따져서 10개를 만들고 그걸 룰렛으로 돌리게 하고 싶어.
 */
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

    [Tooltip("감소 수치 범위 (최소, 최대 포함)")]
    public int minValue = 1;
    public int maxValue = 99;

    // 이번 회차 후보들
    private Option[] options;

    private struct Option
    {
        public bool targetPlayer;      // true면 플레이어, false면 요우무
        public int value;              // 1~99
        public bool percent;           // true면 %, false면 고정 수치
        public bool useCurrentHealth;  // percent일 때: true면 현재 체력 기준, false면 최대 체력 기준

        public string Text
        {
            get
            {
                string who = targetPlayer ? "플레이어" : "요우무";

                if (!percent)
                    return $"{who}의 체력을 {value}만큼 감소";

                string basis = useCurrentHealth ? "현재" : "최대";
                return $"{who}의 체력을 {basis} 체력의 {value}%만큼 감소";
            }
        }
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
                value = Random.Range(minValue, maxValue + 1),
                percent = Random.value < 0.5f,
                useCurrentHealth = Random.value < 0.5f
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
        Apply(o);
    }

    private void Apply(Option o)
    {
        if (o.targetPlayer)
        {
            SansPlayerStatus p = SansPlayerStatus.instance;
            if (p == null) return;

            int basis = o.useCurrentHealth ? p.currentHealth : p.maxHealth;
            p.TakeDamage(CalcAmount(o, basis));
        }
        else
        {
            YoumuStatus y = YoumuStatus.instance;
            if (y == null) return;

            int basis = o.useCurrentHealth ? y.currentHealth : y.maxHealth;
            y.TakeDamage(CalcAmount(o, basis));
        }
    }

    /// <summary>실제로 깎을 수치를 계산합니다. 퍼센트면 basis 기준으로 환산합니다.</summary>
    private int CalcAmount(Option o, int basis)
    {
        if (!o.percent) return o.value;

        // 0.5 이상은 1로 올리고, 0.5 미만은 버린다
        return Mathf.FloorToInt(basis * o.value / 100f + 0.5f);
    }
}