using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SansUIManager : MonoBehaviour
{
    public Button fightButton;
    public Button actButton;
    public Button itemButton;
    public Button mercyButton;

    public Button[] itemButtons;

    [Header("아이템")]
    [Tooltip("아이템 버튼들을 담고 있는 부모 오브젝트")]
    public GameObject itemPanel;

    [Tooltip("선택된 아이템을 가리킬 화살표(ArrowPivot)")]
    public RectTransform arrow;

    [Tooltip("아이템별 가격. itemButtons와 같은 순서입니다.")]
    public int[] itemPrices;

    private bool inItemMode;
    private bool busy;          // 대화가 진행 중인 동안 입력 무시

    private SlotMachine slotMachine;

    private void Start()
    {
        if (slotMachine == null)
            slotMachine = FindFirstObjectByType<SlotMachine>();

        if (fightButton != null) fightButton.onClick.AddListener(Fight);
        if (actButton != null)   actButton.onClick.AddListener(Act);
        if (itemButton != null)  itemButton.onClick.AddListener(OpenItems);
        if (mercyButton != null) mercyButton.onClick.AddListener(Mercy);

        if (itemPanel != null) itemPanel.SetActive(false);

        for (int i = 0; i < itemButtons.Length; i++)
        {
            if (itemButtons[i] == null)
                continue;

            int index = i;
            itemButtons[i].onClick.AddListener(() => BuyItem(index));
        }
    }

    private void Update()
    {
        if (inItemMode && Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
            CloseItems();
    }

    // ───────── 전투 메뉴 ─────────

    /// <summary>플레이어 턴이 시작될 때 BattleManager가 호출한다.</summary>
    public void OpenBattleMenu()
    {
        busy = false;
        inItemMode = false;

        SetMenuInteractable(true);
        if (itemPanel != null) itemPanel.SetActive(false);

        fightButton.Select();
    }

    public void CloseBattleMenu()
    {
        inItemMode = false;

        SetMenuInteractable(false);
        if (itemPanel != null) itemPanel.SetActive(false);
    }

    /// <summary>메뉴 버튼 네 개의 선택 가능 여부를 한꺼번에 바꾼다.</summary>
    private void SetMenuInteractable(bool on)
    {
        if (fightButton != null) fightButton.interactable = on;
        if (actButton != null)   actButton.interactable = on;
        if (itemButton != null)  itemButton.interactable = on;
        if (mercyButton != null) mercyButton.interactable = on;
    }

    /// <summary>전투가 끝났을 때 BattleManager가 결과 문구를 띄운다.</summary>
    public void ShowResult(string message)
    {
        CloseBattleMenu();

        if (SansDialogManager.instance != null)
            SansDialogManager.instance.Play(DialogSpeaker.Player, message);
    }

    // ───────── 아이템 ─────────

    /// <summary>ITEM 버튼을 누르면 호출된다.</summary>
    public void OpenItems()
    {
        if (busy) return;

        ArrowFollow.arrow = arrow;
        inItemMode = true;

        if (itemPanel != null)
        {
            itemPanel.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemPanel.GetComponent<RectTransform>());
        }

        itemButtons[0].Select();
    }

    private void CloseItems()
    {
        inItemMode = false;
        if (itemPanel != null) itemPanel.SetActive(false);
        itemButton.Select();
    }

    private void BuyItem(int index)
    {
        if (busy) return;

        int price = itemPrices[index] * 9;

        if (SaveManager.Instance.Money < price)
        {
            RunDialog(new[] { "* 돈이 부족하다." }, false);
            return;
        }

        SaveManager.Instance.AddMoney(-price);
        UseItem(index);
    }

    /// <summary>아이템 효과. index별로 분기합니다.</summary>
    private void UseItem(int index)
    {
        SansPlayerStatus p = SansPlayerStatus.instance;

        switch (index)
        {
            case 0:  p.Heal(10);           break;   // 체력 10 회복
            case 1:  p.AddAttack(5);       break;   // 추가 공격력 +5
            case 2:  p.AddBaseRegen(1);    break;   // 체력 재생력 +1
            case 3:  p.HealPercent(10);    break;   // 최대 HP의 10% 회복 (소수점 버림)
            case 4:  p.AddAttack(10);      break;   // 추가 공격력 +10
            case 5:  p.AddBaseAttack(1);   break;   // 기본 공격력 +1
            case 6:  p.AddMaxHealth(5);    break;   // 최대 HP +5
            case 7:  p.AddDefense(5);      break;   // 추가 방어력 +5
            case 8:  p.AddBaseDefense(1);  break;   // 기본 방어력 +1
            case 9:  p.AddMaxHealth(10);   break;   // 최대 HP +10
            case 10: p.AddDefense(10);     break;   // 추가 방어력 +10

            case 11:
                UseSlotTicket();
                return;                             // 슬롯머신
        }

        // 아이템은 턴을 넘기지 않는다 (여러 개 사용 가능)
        RunDialog(new[] { "* 아이템을 사용했다." }, false);
    }

    private void UseSlotTicket()
    {
        busy = true;
        inItemMode = false;
        SetMenuInteractable(false);
        if (itemPanel != null) itemPanel.SetActive(false);

        slotMachine.onFinished = OnSlotFinished;

        // 필드 타입이 SlotMachine이므로 캐스팅
        if (slotMachine is SansSlotMachine sans) sans.Roll();
        else slotMachine.Open();
    }

    /// <summary>슬롯이 끝났을 때. 보스 체력 구간을 넘겼으면 대사를 먼저 띄운다.</summary>
    private void OnSlotFinished()
    {
        if (SansPlayerStatus.instance != null && SansPlayerStatus.instance.isDead) return;
        
        if (BattleDialogue.instance != null && BattleDialogue.instance.HasPendingBossLines)
        {
            BattleDialogue.instance.PlayPendingBossLines(ReturnToMenu);
            return;
        }

        ReturnToMenu();
    }

    // ───────── 턴을 소모하는 행동 ─────────

    /// <summary>FIGHT 버튼을 누르면 호출된다.</summary>
    public void Fight()
    {
        if (busy) return;

        int damage = SansPlayer.instance.Attack();

        RunDialog(new[]
        {
            "* 요우무를 공격했다!",
            $"* {damage}의 피해를 입혔다."
        }, true);
    }

    /// <summary>ACT 버튼을 누르면 호출된다. 세부 행동은 나중에 구현.</summary>
    public void Act()
    {
        if (busy) return;

        // TODO: 행동 목록 띄우기
        RunDialog(new[]
        {
            "* 요우무를 살펴봤다.",
            "* 검을 두 자루 들고 있다."
        }, true);
    }

    /// <summary>MERCY 버튼을 누르면 호출된다.</summary>
    public void Mercy()
    {
        if (busy) return;

        // TODO: 자비 판정
        RunDialog(new[]
        {
            "* 자비를 베풀려 했다.",
            "* ...하지만 통하지 않았다."
        }, true);
    }

    // ───────── 대화 ─────────

    /// <summary>
    /// DialogManager에 대사를 넘긴다. Z로 한 줄씩 넘어간다.
    /// endTurn이면 대화가 끝난 뒤 보스 턴으로, 아니면 메뉴로 돌아온다.
    /// </summary>
    private void RunDialog(string[] lines, bool endTurn)
    {
        busy = true;
        inItemMode = false;

        // 대화 중에는 메뉴 버튼이 다시 눌리지 않도록 막는다
        SetMenuInteractable(false);
        if (itemPanel != null) itemPanel.SetActive(false);

        if (SansDialogManager.instance == null)
        {
            Debug.LogWarning("[SansUIManager] 씬에 DialogManager가 없습니다.", this);
            FinishDialog(endTurn);
            return;
        }

        SansDialogManager.instance.Play(DialogSpeaker.Player, lines, () => FinishDialog(endTurn));
    }

    private void FinishDialog(bool endTurn)
    {
        if (!endTurn)
        {
            ReturnToMenu();
            return;
        }

        // 이번 공격으로 보스 체력 구간을 넘겼다면 보스 대사를 먼저 띄운다
        if (BattleDialogue.instance != null && BattleDialogue.instance.HasPendingBossLines)
        {
            BattleDialogue.instance.PlayPendingBossLines(EndTurn);
            return;
        }

        EndTurn();
    }

    private void EndTurn()
    {
        if (BattleManager.instance != null)
            BattleManager.instance.EndPlayerTurn();
    }

    /// <summary>턴을 넘기지 않는 행동이 끝났을 때 메뉴 상태로 되돌린다.</summary>
    private void ReturnToMenu()
    {
        // Play가 창을 닫았으니 턴 시작 문구로 되돌려 다시 띄운다
        if (BattleDialogue.instance != null)
            BattleDialogue.instance.ShowTurnStart();

        SetMenuInteractable(true);

        if (itemButton != null) itemButton.Select();
        busy = false;
    }
}