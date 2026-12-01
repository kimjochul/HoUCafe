using System.Collections;
using UnityEngine;

public enum BattleState { Idle, BossTurn, PlayerTurn, Finished }

/// <summary>
/// 보스 패턴 -> 플레이어 턴 -> 보스 패턴 순서를 관리한다.
/// 패턴 재생은 YoumuPattern, 메뉴는 SansUIManager, 박스 전환은 BoxManager가 담당한다.
/// </summary>
public class BattleManager : MonoBehaviour
{
    public static BattleManager instance;
    

    [Header("패턴 순서")]
    [Tooltip("보스가 사용할 패턴 번호를 순서대로 적으세요. 끝까지 가면 처음으로 돌아갑니다.")]
    public int[] patternOrder = { 0, 1, 2, 3 };

    [Tooltip("체크하면 순서를 무시하고 위 목록에서 무작위로 하나 고릅니다.")]
    public bool randomOrder = false;

    [Tooltip("패턴 번호별로 Big Box를 쓸지 여부. 배열 인덱스 = 패턴 번호입니다.\n체크하지 않으면 Small Box를 씁니다.")]
    public bool[] useBigBox;

    [Header("연출 간격")]
    [Tooltip("패턴이 끝나고 메뉴가 뜨기까지의 대기 시간(초).")]
    public float delayBeforePlayerTurn = 0.6f;

    [Tooltip("플레이어 행동이 끝나고 다음 패턴이 시작되기까지의 대기 시간(초).")]
    public float delayBeforeBossTurn = 0.6f;

    [Tooltip("게임 시작 후 첫 패턴이 나오기까지의 대기 시간(초).")]
    public float startDelay = 1f;

    public BattleState State { get; private set; } = BattleState.Idle;

    private YoumuPattern boss;
    private SansUIManager ui;
    private BoxManager boxes;
    
    private int orderIndex;
    private int currentPattern = -1;   // 지금(또는 방금) 재생한 패턴
    private int pendingPattern;        // 다음에 재생할 패턴

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (boss == null) boss = FindFirstObjectByType<YoumuPattern>();
        if (ui == null) ui = FindFirstObjectByType<SansUIManager>();
        if (boxes == null) boxes = FindFirstObjectByType<BoxManager>();

        StartCoroutine(BeginBattle());
    }

    private IEnumerator BeginBattle()
    {
        if (ui != null) ui.CloseBattleMenu();

        // 첫 패턴을 미리 정하고 박스를 즉시 맞춘다
        pendingPattern = NextPatternIndex();
        if (boxes != null) boxes.SetImmediate(UsesBigBox(pendingPattern));

        // 대사 동안에는 움직이지 못하게 막는다
        if (SansPlayer.instance != null) SansPlayer.instance.SetControlEnabled(false);

        // ---- 전투 시작 대사 ----
        if (BattleDialogue.instance != null)
            yield return BattleDialogue.instance.PlayIntro();

        yield return new WaitForSeconds(startDelay);

        StartBossTurn();
    }

    // ───────── 보스 턴 ─────────

    private void StartBossTurn()
    {
        if (CheckBattleEnd()) return;

        State = BattleState.BossTurn;
        currentPattern = pendingPattern;

        if (ui != null) ui.CloseBattleMenu();
        if (SansPlayer.instance != null) SansPlayer.instance.SetControlEnabled(true);

        boss.PlayPatternButton(currentPattern);
    }

    private int NextPatternIndex()
    {
        if (patternOrder == null || patternOrder.Length == 0) return 0;

        if (randomOrder)
            return patternOrder[Random.Range(0, patternOrder.Length)];

        int index = patternOrder[orderIndex % patternOrder.Length];
        orderIndex++;
        return index;
    }

    /// <summary>해당 패턴이 Big Box를 쓰는지.</summary>
    private bool UsesBigBox(int patternIndex)
    {
        return boss != null && boss.UsesBigBox(patternIndex);
    }

    /// <summary>YoumuPattern이 패턴을 다 끝냈을 때 호출한다.</summary>
    public void OnPatternFinished()
    {
        if (State != BattleState.BossTurn) return;

        StartCoroutine(ToPlayerTurn());
    }

    // ───────── 플레이어 턴 ─────────

    private IEnumerator ToPlayerTurn()
    {
        yield return new WaitForSeconds(delayBeforePlayerTurn);

        if (CheckBattleEnd()) yield break;

        // 전투 박스 -> Dialog Box (Small이었으면 늘어나는 연출)
        if (boxes != null)
            yield return boxes.ToDialog(UsesBigBox(currentPattern));

        State = BattleState.PlayerTurn;

        // 추가 방어력 소모 + 재생력만큼 회복
        if (SansPlayerStatus.instance != null)
            SansPlayerStatus.instance.StartPlayerTurn();

        // 메뉴를 조작하는 동안에는 캐릭터가 움직이지 않게 한다
        if (SansPlayer.instance != null) SansPlayer.instance.SetControlEnabled(false);

        // 턴 시작 문구를 띄운다 (이전 턴의 공격 문구를 덮어쓴다)
        if (BattleDialogue.instance != null)
            yield return BattleDialogue.instance.ShowTurnStartAndWait();

        if (ui != null) ui.OpenBattleMenu();
    }

    /// <summary>SansUIManager가 행동(공격/행동/자비)을 마쳤을 때 호출한다.</summary>
    public void EndPlayerTurn()
    {
        if (State != BattleState.PlayerTurn) return;

        StartCoroutine(ToBossTurn());
    }

    private IEnumerator ToBossTurn()
    {
        State = BattleState.Idle;
        
        if (SansDialogManager.instance != null)
            SansDialogManager.instance.Stop();

        if (ui != null) ui.CloseBattleMenu();

        // 다음 패턴을 먼저 정해야 어느 박스로 줄일지 알 수 있다
        pendingPattern = NextPatternIndex();

        if (boxes != null)
            yield return boxes.ToBattle(UsesBigBox(pendingPattern));

        yield return new WaitForSeconds(delayBeforeBossTurn);

        StartBossTurn();
    }

    // ───────── 종료 판정 ─────────

    /// <summary>승패가 갈렸으면 true를 반환하고 전투를 멈춘다.</summary>
    private bool CheckBattleEnd()
    {
        SansPlayerStatus p = SansPlayerStatus.instance;
        YoumuStatus y = YoumuStatus.instance;

        if (p != null && p.isDead)
        {
            State = BattleState.Finished;
            if (ui != null) ui.CloseBattleMenu();   // 사망 UI는 DeadManager가 띄운다
            return true;
        }

        if (y != null && y.currentHealth <= 0)
        {
            State = BattleState.Finished;
            if (ui != null) ui.ShowResult("요우무를 쓰러뜨렸다!");
            return true;
        }

        return false;
    }
}