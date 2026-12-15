using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>아이템을 썼을 때의 효과.</summary>
public enum SansItemEffect
{
    Heal,       // HP를 Heal만큼 회복
    Roulette    // 러시안 룰렛(슬롯머신)
}

/// <summary>
/// 상점 아이템 하나. 고르면 확인창에 이름·설명·가격이 뜨고, 사용을 고르면 돈을 내고 효과가 적용된다.
/// 살 때마다 값이 Price Growth배로 오른다.
/// </summary>
[Serializable]
public class SansItem
{
    public string name;
    [TextArea(1, 3)] public string description;

    [Tooltip("처음 가격")]
    [Min(0)] public long price = 500;

    [Tooltip("살 때마다 가격에 곱하는 값. 10이면 500 → 5000 → 50000 ...")]
    [Min(1)] public long priceGrowth = 10;

    public SansItemEffect effect;

    [Tooltip("회복하는 HP (Heal일 때)")]
    [Min(0)] public int heal = 10;

    [Tooltip("아이템 목록에서 이 아이템을 고르는 버튼")]
    public Button button;

    /// <summary>지금 가격. 살 때마다 Price Growth배가 된다(이번 전투 동안).</summary>
    [NonSerialized] public long currentPrice = -1;
    public long CurrentPrice => currentPrice < 0 ? price : currentPrice;

    public void OnBought() => currentPrice = CurrentPrice * priceGrowth;
}

public class SansUIManager : MonoBehaviour
{
    public Button fightButton;
    public Button actButton;
    public Button itemButton;
    public Button mercyButton;

    [Header("아이템")]
    public SansItem[] items;

    [Tooltip("아이템 버튼들을 담고 있는 부모 오브젝트")]
    public GameObject itemPanel;

    [Tooltip("선택된 아이템을 가리킬 화살표(ArrowPivot)")]
    public RectTransform arrow;

    [Header("러시안 룰렛")]
    [Tooltip("요우무 체력이 최대의 이 % 이하가 되면 아이템 칸에 룰렛이 나타난다. 그 전엔 숨겨져 있다.")]
    [Range(0, 100)] public int rouletteUnlockPercent = 25;

    [Header("엔딩")]
    [Tooltip("전투가 끝나면 혼자 남는 \"원래 세상으로 돌아간다\" 버튼. 꺼 둔다.")]
    public Button endingButton;

    [Tooltip("엔딩 버튼을 가리킬 화살표")]
    public RectTransform endingArrow;

    [Tooltip("엔딩 버튼 위에 뜨는 엔딩 이름(노말 / 불살 / 즉살). 꺼 둔다.")]
    public TMP_Text endingTitle;

    [Header("공격")]
    [Tooltip("공격 버튼을 누르면 뜨는 언더테일식 공격 게이지")]
    public AttackMeter attackMeter;

    [Header("요우무 막기")]
    [Tooltip("공격 버튼을 누르면 요우무가 0~이 값 사이에서 막기 수치를 뽑는다. " +
             "게이지 피해에서 이만큼 빠지고, 게이지 피해 이상을 뽑으면 다 막아 낸다.")]
    [Min(0)] public int maxGuard = 9;

    [Tooltip("요우무가 공격을 다 막았을 때 문구")]
    public string blockedText = "* 요우무가 공격을 막아냈다.";

    [Header("구매 확인창")]
    [Tooltip("아이템을 고르면 뜨는 확인창. 사용/취소 중에 고른다.")]
    public GameObject confirmBox;

    public TMP_Text confirmText;
    public Button confirmUseButton;
    public Button confirmCancelButton;

    [Tooltip("확인창에서 사용/취소를 가리킬 화살표")]
    public RectTransform confirmArrow;

    [Tooltip("확인창 문구. {0} 이름, {1} 설명, {2} 가격")]
    [TextArea(2, 4)] public string confirmFormat = "{0} : {1}\n가격 ({2}원)";

    [Header("행동")]
    [Tooltip("행동(ACT)할 때마다 공격 배율에 곱하는 값. 1.24면 24%씩 복리로 강해진다.\n" +
             "공격력 10, 요우무 체력 200 기준: 공격만 20턴, 행동 14번 + 공격 1번이면 한 방(15턴).")]
    [Min(1f)] public float actAttackGrowth = 1.24f;

    private SlotMachine slotMachine;

    private bool inItemMode;
    private int guard;          // 이번 공격에 요우무가 뽑은 막기 수치
    private bool busy;          // 대화가 진행 중인 동안 입력 무시
    private int confirmIndex = -1;   // 확인창에 띄운 아이템. -1이면 확인창이 닫혀 있다

    private void Start()
    {
        if (slotMachine == null)
            slotMachine = FindFirstObjectByType<SlotMachine>();

        if (fightButton != null) fightButton.onClick.AddListener(Fight);
        if (actButton != null)   actButton.onClick.AddListener(Act);
        if (itemButton != null)  itemButton.onClick.AddListener(OpenItems);
        if (mercyButton != null) mercyButton.onClick.AddListener(Mercy);

        if (itemPanel != null) itemPanel.SetActive(false);

        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].button == null)
                continue;

            int index = i;
            items[i].button.onClick.AddListener(() => OpenConfirm(index));
        }

        if (confirmUseButton != null)    confirmUseButton.onClick.AddListener(ConfirmUse);
        if (confirmCancelButton != null) confirmCancelButton.onClick.AddListener(ConfirmCancel);
        if (confirmBox != null) confirmBox.SetActive(false);

        AddSelectSound();
    }

    /// <summary>메뉴 네 버튼, 아이템 칸 버튼, 확인창 사용·취소 버튼을 누를 때 "띵"</summary>
    private void AddSelectSound()
    {
        var buttons = new System.Collections.Generic.List<Button>
            { fightButton, actButton, itemButton, mercyButton, confirmUseButton, confirmCancelButton };
        foreach (SansItem item in items) buttons.Add(item.button);

        foreach (Button button in buttons)
            if (button != null) button.onClick.AddListener(SansSfx.Select);
    }

    private void Update()
    {
        if (!inItemMode || Keyboard.current == null || !Keyboard.current.xKey.wasPressedThisFrame) return;

        // X: 확인창이 떠 있으면 확인창만, 아니면 아이템 목록을 닫는다
        if (confirmIndex >= 0) ConfirmCancel();
        else CloseItems();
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
        if (confirmIndex >= 0) CloseConfirm();

        SetMenuInteractable(false);
        if (itemPanel != null) itemPanel.SetActive(false);
    }

    /// <summary>
    /// 엔딩: 메뉴 버튼 네 개를 숨기고 "원래 세상으로 돌아간다" 버튼만 띄운다.
    /// 버튼은 Navigation이 None이라 방향키로는 어디로도 안 움직이고, Z로 눌러야만 onReturn이 불린다.
    /// </summary>
    public void ShowEndingButton(string title, Action onReturn)
    {
        CloseBattleMenu();

        if (endingTitle != null)
        {
            endingTitle.text = title;
            endingTitle.gameObject.SetActive(true);
        }

        foreach (Button b in new[] { fightButton, actButton, itemButton, mercyButton })
            if (b != null) b.gameObject.SetActive(false);

        if (endingButton == null)
        {
            onReturn?.Invoke();
            return;
        }

        endingButton.onClick.RemoveAllListeners();
        endingButton.onClick.AddListener(() =>
        {
            endingButton.interactable = false;   // 두 번 눌리지 않게
            onReturn?.Invoke();
        });

        ArrowFollow.arrow = endingArrow;
        if (endingArrow != null) endingArrow.gameObject.SetActive(true);
        endingButton.gameObject.SetActive(true);
        endingButton.Select();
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

        // 아이템 칸은 대화창 자리에 뜨니까, 떠 있던 턴 시작 문구를 지운다
        if (SansDialogManager.instance != null)
            SansDialogManager.instance.ShowText(DialogSpeaker.Player, string.Empty);

        RefreshRoulette();

        if (itemPanel != null)
        {
            itemPanel.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemPanel.GetComponent<RectTransform>());
        }

        items[0].button.Select();
    }

    private void CloseItems()
    {
        inItemMode = false;
        if (itemPanel != null) itemPanel.SetActive(false);

        // 메뉴로 돌아왔다는 문구를 띄운다
        if (BattleDialogue.instance != null)
            BattleDialogue.instance.ShowBackToMenu();

        itemButton.Select();
    }

    // ───────── 구매 확인창 ─────────

    /// <summary>아이템을 고르면 바로 쓰지 않고 이름·설명·가격을 보여 준다. 사용/취소는 Z로 고른다.</summary>
    private void OpenConfirm(int index)
    {
        if (busy || confirmBox == null) return;

        SansItem item = items[index];

        confirmIndex = index;

        confirmText.text = string.Format(confirmFormat, item.name, item.description, item.CurrentPrice);
        confirmBox.SetActive(true);

        // 화살표를 확인창 쪽으로 바꾼다
        if (arrow != null) arrow.gameObject.SetActive(false);
        ArrowFollow.arrow = confirmArrow;

        confirmUseButton.Select();
    }

    private void CloseConfirm()
    {
        confirmIndex = -1;
        if (confirmBox != null) confirmBox.SetActive(false);

        if (arrow != null) arrow.gameObject.SetActive(true);
        ArrowFollow.arrow = arrow;
    }

    private void ConfirmUse()
    {
        if (busy || confirmIndex < 0) return;

        SansItem item = items[confirmIndex];
        CloseConfirm();
        Buy(item);
    }

    /// <summary>취소하면 고르던 아이템으로 돌아간다.</summary>
    private void ConfirmCancel()
    {
        if (confirmIndex < 0) return;

        Button back = items[confirmIndex].button;
        CloseConfirm();
        back.Select();
    }

    private void Buy(SansItem item)
    {
        long price = item.CurrentPrice;
        if (SaveManager.Instance.Money < price)
        {
            RunDialog(new[] { "* 돈이 부족하다." }, false);
            return;
        }

        SaveManager.Instance.AddMoney(-price);
        item.OnBought();

        if (item.effect == SansItemEffect.Roulette)
        {
            UseSlotTicket();
            return;
        }

        SansPlayerStatus.instance.Heal(item.heal);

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

    /// <summary>룰렛 버튼은 요우무 체력이 Roulette Unlock Percent 이하일 때만 보인다(숨겨진 버튼으로는 이동도 안 된다).</summary>
    private void RefreshRoulette()
    {
        bool unlocked = RouletteUnlocked;

        foreach (SansItem item in items)
            if (item.effect == SansItemEffect.Roulette && item.button != null)
                item.button.gameObject.SetActive(unlocked);
    }

    /// <summary>요우무 체력이 Roulette Unlock Percent 이하인지.</summary>
    private bool RouletteUnlocked
        => YoumuStatus.instance != null && YoumuStatus.instance.IsAtOrBelow(rouletteUnlockPercent);

    /// <summary>슬롯이 끝났을 때. 보스 체력 구간을 넘겼으면 대사를 먼저 띄운다.</summary>
    private void OnSlotFinished()
    {
        if (SansPlayerStatus.instance != null && SansPlayerStatus.instance.isDead) return;

        if (BattleDialogue.instance != null && BattleDialogue.instance.HasPendingBossLines)
        {
            BattleDialogue.instance.PlayPendingBossLines(AfterSlot);
            return;
        }

        AfterSlot();
    }

    /// <summary>룰렛으로 요우무가 쓰러졌으면 그 자리에서 전투를 끝내고, 아니면 메뉴로 돌아간다.</summary>
    private void AfterSlot()
    {
        if (BattleManager.instance != null && BattleManager.instance.CheckBattleEnd()) return;

        ReturnToMenu();
    }

    // ───────── 턴을 소모하는 행동 ─────────

    /// <summary>FIGHT 버튼을 누르면 호출된다.</summary>
    /// <summary>
    /// FIGHT 버튼을 누르면 호출된다. 공격 게이지(AttackMeter)를 Z로 멈추면 그 피해로 베기 연출(YoumuHitEffect)을 하고,
    /// 끝나면 들어간 피해를 알려 주고 턴을 넘긴다.
    /// </summary>
    public void Fight()
    {
        if (busy) return;

        busy = true;
        SetMenuInteractable(false);

        // 연출 중에는 대화창을 비워 둔다
        if (SansDialogManager.instance != null)
            SansDialogManager.instance.ShowText(DialogSpeaker.Player, string.Empty);

        // 요우무가 막기 수치를 뽑고 막을 자세를 잡는다
        guard = UnityEngine.Random.Range(0, maxGuard + 1);
        if (YoumuHitEffect.instance != null) YoumuHitEffect.instance.Guard();

        if (attackMeter != null) attackMeter.Play(Strike);
        else Strike(10);
    }

    /// <summary>게이지가 멈췄다. 그 피해로 요우무를 벤다.</summary>
    private void Strike(int meterDamage)
    {
        // 행동을 다 쌓은 뒤의 일격은 게이지와 상관없이 즉살
        BattleDialogue lines = BattleDialogue.instance;
        bool instantKill = lines != null && lines.InstantKillReady;
        YoumuHitEffect effect = YoumuHitEffect.instance;

        // 요우무가 뽑은 막기 수치만큼 빠진다. 남는 게 없으면 막아 낸다. 즉살 일격은 막지 못한다
        int left = meterDamage - guard;
        if (!instantKill && left <= 0)
        {
            if (effect != null) effect.PlayBlocked(ShowBlocked);
            else ShowBlocked();
            return;
        }

        int Hit() => instantKill
            ? SansPlayer.instance.AttackFixed(lines.instantKillDamage)
            : SansPlayer.instance.Attack(left);

        Action<int> after = instantKill ? _ => BattleManager.instance.InstantKill() : AfterStrike;

        if (effect == null)
        {
            after(Hit());
            return;
        }

        effect.Play(Hit, after);
    }

    /// <summary>베기 연출이 끝났다. 요우무가 쓰러졌으면 피해 문구 없이 바로 엔딩으로, 아니면 피해를 알려 준다.</summary>
    private void AfterStrike(int damage)
    {
        if (BattleManager.instance != null && BattleManager.instance.CheckBattleEnd()) return;

        ShowFightResult(damage);
    }

    private void ShowBlocked() => RunDialog(new[] { blockedText }, true);

    private void ShowFightResult(int damage)
    {
        RunDialog(new[] { $"* 요우무는 {damage}의 데미지를 입었다." }, true);
    }

    /// <summary>
    /// ACT 버튼을 누르면 호출된다. 요우무를 살펴보고(BattleDialogue의 Act Lines를 하나씩),
    /// 할 때마다 공격 배율이 Act Attack Growth배 된다.
    /// </summary>
    public void Act()
    {
        if (busy) return;

        SansPlayerStatus.instance.MultiplyAttack(actAttackGrowth);

        BattleDialogue lines = BattleDialogue.instance;
        RunDialog(lines != null ? lines.NextActLines() : new[] { "* 요우무를 살펴봤다." }, true);
    }

    /// <summary>
    /// MERCY 버튼을 누르면 호출된다. 횟수에 따라 대사가 바뀌고,
    /// Mercy To Spare번째에는 마지막 대사 뒤에 전투가 끝난다.
    /// </summary>
    public void Mercy()
    {
        if (busy) return;

        BattleDialogue lines = BattleDialogue.instance;
        if (lines == null)
        {
            RunDialog(new[] { "* 자비를 베푼다." }, true);
            return;
        }

        DialogLine[] mercy = lines.NextMercyLines(out bool spared);
        if (spared) RunDialog(mercy, () => BattleManager.instance.Spare());
        else RunDialog(mercy, () => FinishDialog(true));
    }

    // ───────── 대화 ─────────

    /// <summary>
    /// DialogManager에 대사를 넘긴다. Z로 한 줄씩 넘어간다.
    /// endTurn이면 대화가 끝난 뒤 보스 턴으로, 아니면 메뉴로 돌아온다.
    /// </summary>
    private void RunDialog(string[] lines, bool endTurn)
    {
        DialogLine[] playerLines = new DialogLine[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            playerLines[i] = new DialogLine(DialogSpeaker.Player, lines[i]);

        RunDialog(playerLines, () => FinishDialog(endTurn));
    }

    /// <summary>말하는 쪽이 섞인 대사를 띄우고, 끝나면 onDone을 부른다.</summary>
    private void RunDialog(DialogLine[] lines, Action onDone)
    {
        busy = true;
        inItemMode = false;

        // 대화 중에는 메뉴 버튼이 다시 눌리지 않도록 막는다
        SetMenuInteractable(false);
        if (itemPanel != null) itemPanel.SetActive(false);

        if (lines == null || lines.Length == 0 || SansDialogManager.instance == null)
        {
            if (SansDialogManager.instance == null)
                Debug.LogWarning("[SansUIManager] 씬에 DialogManager가 없습니다.", this);
            onDone();
            return;
        }

        SansDialogManager.instance.Play(lines, onDone);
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
        // Play가 창을 닫았으니 메뉴로 돌아왔다는 문구를 띄운다
        if (BattleDialogue.instance != null)
            BattleDialogue.instance.ShowBackToMenu();

        SetMenuInteractable(true);

        if (itemButton != null) itemButton.Select();
        busy = false;
    }
}