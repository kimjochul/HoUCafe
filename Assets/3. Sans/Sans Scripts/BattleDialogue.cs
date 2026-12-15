using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 전투 중 어느 시점에 무슨 대사를 띄울지 관리한다.
/// BattleManager는 시점만 알려주고, 대사 내용은 전부 여기에 있다.
/// </summary>
public class BattleDialogue : MonoBehaviour
{
    public static BattleDialogue instance;

    /// <summary>보스 체력이 특정 비율 이하로 떨어졌을 때 나올 대사.</summary>
    [Serializable]
    public class HealthLine
    {
        [Tooltip("보스 체력이 이 퍼센트 이하로 떨어지면 발동합니다. (100 = 최대 체력)")]
        [Range(0, 100)] public int hpPercent = 50;

        [Tooltip("Boss Box에 띄울 대사. 여러 줄이면 Z로 하나씩 넘어갑니다.")]
        [TextArea(1, 3)] public string[] texts;

        [HideInInspector] public bool fired;
    }

    /// <summary>자비를 몇 번 이상 베풀었을 때 나올 대사.</summary>
    [Serializable]
    public class MercyStage
    {
        [Tooltip("자비를 정확히 이 횟수째 베풀었을 때 한 번만 이 대사가 나옵니다(1부터). 그 밖의 횟수에는 Mercy Lines.")]
        [FormerlySerializedAs("fromCount")]
        [Min(1)] public int atCount = 1;

        public DialogLine[] lines;
    }

    [Header("전투 시작 대사 (Boss Box)")]
    [Tooltip("씬에 들어오면 첫 패턴 전에 한 번 나옵니다. 비워두면 바로 전투가 시작됩니다.")]
    [TextArea(1, 3)] public string[] introLines;

    [Header("턴 시작 문구 (Player Box)")]
    [Tooltip("보스 패턴이 끝나고 플레이어 턴이 되면 항상 이 문구가 뜹니다.\nZ로 넘기는 대사가 아니라 그대로 표시되며, 행동을 고르면 덮어씌워집니다.")]
    [TextArea(1, 3)] public string turnStartText = "* 무엇을 할까?";

    [Tooltip("아이템을 쓰거나 X로 아이템 칸을 닫고 메뉴로 돌아왔을 때 뜨는 문구.")]
    [TextArea(1, 3)] public string backToMenuText = "* 무엇을 할까?";

    [Header("세계의 비밀 (이스터에그, Player Box)")]
    [Tooltip("첫 번째 비밀: 보스 턴에 박스 밖으로 떨어졌다 오면 턴 시작 문구 전에 뜬다.")]
    [TextArea(1, 3)] public string[] fellOutLines =
    {
        "* 이 세계의 첫 번째 비밀을 찾아냈다.",
        "* 벽 너머에도 길은 있었다."
    };

    [Tooltip("두 번째 비밀: 자비를 (Mercy To Spare - 1)번째 베풀었을 때 그 대사 뒤에 뜬다.")]
    [TextArea(1, 3)] public string[] mercySecretLines = { "* 이 세계의 두 번째 비밀을 발견했다." };

    [Tooltip("세 번째 비밀: 행동을 Acts To Instant Kill번 했을 때 그 문구 뒤에 뜬다. 다음 공격이 즉살이 된다.")]
    [TextArea(1, 3)] public string[] actSecretLines = { "* 이 세계의 세 번째 비밀을 발견했다." };

    [Header("쓰러뜨림 엔딩 (체력을 다 깎았을 때)")]
    [Tooltip("쓰러뜨린 뒤 요우무 대사(Boss Box). 점(.)과 띄어쓰기만 있는 줄에서는 눈을 감고, 말하는 줄에서는 눈을 뜬다.\n끝나면 요우무가 슉 사라지고 엔딩 버튼이 뜬다.")]
    [TextArea(1, 3)] public string[] defeatLines =
    {
        "...",
        "됐어. 오늘은 여기까지 할게.",
        "생각해보니...",
        "...",
        "... ...",
        "... ... ...",
        "착각하지 마.",
        "진 게 아니라 그만두는 거니까.",
        "유유코 님이 기다리셔. 간다."
    };

    [Header("즉살 루트 엔딩")]
    [Tooltip("이만큼 행동하면 다음 공격이 즉살이 된다(따로 알려 주지 않는다). 9면 행동 9번 + 10번째 턴에 공격.")]
    [Min(1)] public int actsToInstantKill = 9;

    [Tooltip("즉살 공격의 피해")]
    public int instantKillDamage = 99999;

    [Tooltip("요우무가 쓰러진 뒤(사라지기 전) 요우무 대사")]
    [TextArea(1, 3)] public string[] instantKillBossLines = { "..." };

    [Tooltip("요우무가 사라진 뒤 플레이어 대사. 끝나면 카페로 돌아간다.")]
    [TextArea(1, 3)] public string[] instantKillPlayerLines = { "...", "... ...", "... ... ..." };

    /// <summary>행동을 Acts To Instant Kill번 했는지. 다음 공격이 즉살이 된다.</summary>
    public bool InstantKillReady => actCount >= actsToInstantKill;

    [Header("보스 체력 대사 (Boss Box)")]
    [Tooltip("체력 구간별 대사. 순서는 상관없고, 각 구간은 한 번씩만 발동합니다.")]
    public HealthLine[] bossHealthLines;

    [Tooltip("체크하면 한 번에 여러 구간을 넘겨도 대사가 하나만 나옵니다.")]
    public bool onlyOneAtATime = false;

    [Header("행동 (ACT, Player Box)")]
    [Tooltip("행동할 때마다 맨 먼저 나오는 줄.")]
    [TextArea(1, 3)] public string actIntro = "* 요우무를 살펴봤다.";

    [Tooltip("행동할 때마다 하나씩 순서대로 나옵니다.")]
    [TextArea(1, 3)] public string[] actLines;

    [Tooltip("Act Lines를 다 쓴 뒤로 계속 나오는 줄.")]
    [TextArea(1, 3)] public string actExhausted = "* 더 이상 알아낼 게 없다.";

    [Tooltip("세 번째 비밀을 발견한 뒤(즉살 준비)로 행동하면 이 줄만 나온다. 이제 남은 건 공격뿐이다.")]
    [TextArea(1, 3)] public string actAfterSecret = "* 더 이상 할 게 없다.";

    [Header("자비 (MERCY)")]
    [Tooltip("자비를 이만큼 베풀면 전투가 끝납니다. 즉살 루트(행동 9번 + 공격)와 같은 10턴에 맞췄습니다.")]
    [Min(1)] public int mercyToSpare = 10;

    [Tooltip("정해 둔 횟수째에만 한 번 나오는 특수 자비 대사.")]
    public MercyStage[] mercyStages;

    [Tooltip("특수 대사가 없는 횟수에 나오는 기본 대사.")]
    public DialogLine[] mercyLines =
    {
        new DialogLine(DialogSpeaker.Player, "* 자비를 베푼다."),
        new DialogLine(DialogSpeaker.Player, "* 별 반응을 보이지 않는다.")
    };

    [Tooltip("Mercy To Spare번째 자비에 나오는 대사. 끝나면 요우무가 슉 사라지고 엔딩 버튼이 뜬다.")]
    public DialogLine[] spareLines;

    private int actCount;
    private int mercyCount;

    // 체력 구간을 넘겼지만 아직 띄우지 않은 대사
    private readonly List<string> pendingBossLines = new List<string>();

    /// <summary>아직 띄우지 않은 보스 대사가 있는지.</summary>
    public bool HasPendingBossLines => pendingBossLines.Count > 0;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (YoumuStatus.instance != null)
            YoumuStatus.instance.OnHealthChanged += OnBossHealthChanged;
    }

    private void OnDestroy()
    {
        if (YoumuStatus.instance != null)
            YoumuStatus.instance.OnHealthChanged -= OnBossHealthChanged;
    }

    // ───────── 전투 시작 대사 ─────────

    /// <summary>전투 시작 대사를 재생한다. 없으면 즉시 끝난다.</summary>
    public IEnumerator PlayIntro()
    {
        yield return PlayLines(DialogSpeaker.Boss, introLines);
    }

    // ───────── 턴 시작 문구 ─────────

    /// <summary>플레이어 턴 시작 문구를 띄운다. Z로 넘기지 않고 그대로 표시된다.</summary>
    public void ShowTurnStart()
    {
        if (SansDialogManager.instance == null) return;

        SansDialogManager.instance.ShowText(DialogSpeaker.Player, turnStartText);
    }
    
    /// <summary>같은 턴 안에서 메뉴로 돌아왔을 때의 문구를 띄운다(아이템 사용·취소 뒤).</summary>
    public void ShowBackToMenu()
    {
        if (SansDialogManager.instance == null) return;

        SansDialogManager.instance.ShowText(DialogSpeaker.Player, backToMenuText);
    }

    /// <summary>턴 시작 문구를 띄우고 Z를 누를 때까지 기다린다.</summary>
    public IEnumerator ShowTurnStartAndWait(bool fellOut = false)
    {
        if (SansDialogManager.instance == null) yield break;

        // 이스터에그: 박스 밖에 다녀왔으면 한 줄 먼저
        if (fellOut)
        {
            foreach (string line in fellOutLines)
            {
                SansDialogManager.instance.ShowText(DialogSpeaker.Player, line);
                yield return SansDialogManager.instance.WaitForInput();
            }
        }

        SansDialogManager.instance.ShowText(DialogSpeaker.Player, turnStartText);
        yield return SansDialogManager.instance.WaitForInput();
    }

    // ───────── 행동 · 자비 ─────────

    /// <summary>
    /// 이번 행동의 대사. 부를 때마다 Act Lines를 하나씩 넘기고, 다 쓰면 Act Exhausted.
    /// 세 번째 비밀을 발견한 뒤로는 Act After Secret만 나오고 행동 횟수도 더 세지 않는다.
    /// </summary>
    public string[] NextActLines()
    {
        if (InstantKillReady) return new[] { actAfterSecret };

        string detail = actLines != null && actCount < actLines.Length ? actLines[actCount] : actExhausted;
        actCount++;

        var lines = new List<string> { actIntro, detail };

        // 세 번째 비밀: Acts To Instant Kill번째 행동에서 한 번
        if (actCount == actsToInstantKill && actSecretLines != null)
            lines.AddRange(actSecretLines);

        return lines.ToArray();
    }

    /// <summary>자비를 한 번 베푼다. 이번이 Mercy To Spare번째면 spared가 true이고 Spare Lines를 돌려준다.</summary>
    public DialogLine[] NextMercyLines(out bool spared)
    {
        mercyCount++;
        spared = mercyCount >= mercyToSpare;
        if (spared) return spareLines;

        // 정해 둔 횟수면 그 대사를 그 턴에 한 번만, 아니면 기본 대사
        MercyStage special = null;
        if (mercyStages != null)
            foreach (MercyStage stage in mercyStages)
                if (stage != null && stage.atCount == mercyCount) special = stage;

        DialogLine[] lines = special?.lines ?? mercyLines ?? Array.Empty<DialogLine>();

        // 두 번째 비밀: 끝나기 바로 전 자비에서 한 번
        if (mercyCount == mercyToSpare - 1 && mercySecretLines != null && mercySecretLines.Length > 0)
        {
            var withSecret = new List<DialogLine>(lines);
            foreach (string line in mercySecretLines)
                withSecret.Add(new DialogLine(DialogSpeaker.Player, line));
            lines = withSecret.ToArray();
        }

        return lines;
    }

    // ───────── 보스 체력 대사 ─────────

    /// <summary>
    /// 보스가 맞을 때마다 호출된다. 구간을 넘겼으면 대사를 예약해둔다.
    /// 공격 도중에 바로 띄우면 흐름이 끊기므로 재생은 나중에 한다.
    /// </summary>
    private void OnBossHealthChanged(int current, int max)
    {
        if (max <= 0 || bossHealthLines == null) return;

        float percent = (float)current / max * 100f;

        for (int i = 0; i < bossHealthLines.Length; i++)
        {
            HealthLine h = bossHealthLines[i];
            if (h == null || h.fired) continue;
            if (percent > h.hpPercent) continue;

            h.fired = true;

            if (h.texts != null)
                pendingBossLines.AddRange(h.texts);

            if (onlyOneAtATime) break;
        }
    }

    /// <summary>
    /// 예약된 보스 대사를 재생하고 목록을 비운다. 없으면 즉시 끝난다.
    /// 플레이어 행동 대사가 끝난 뒤에 호출하세요.
    /// </summary>
    public IEnumerator PlayPendingBossLines()
    {
        if (pendingBossLines.Count == 0) yield break;

        string[] texts = pendingBossLines.ToArray();
        pendingBossLines.Clear();

        yield return PlayLines(DialogSpeaker.Boss, texts);
    }

    /// <summary>코루틴을 못 쓰는 곳에서 콜백으로 받고 싶을 때.</summary>
    public void PlayPendingBossLines(Action onComplete)
    {
        StartCoroutine(PlayPendingRoutine(onComplete));
    }

    private IEnumerator PlayPendingRoutine(Action onComplete)
    {
        yield return PlayPendingBossLines();
        onComplete?.Invoke();
    }

    // ───────── 공통 ─────────

    /// <summary>대사 묶음을 재생하고 끝날 때까지 기다린다. 대화가 끊겨도 같이 끝난다.</summary>
    public IEnumerator PlayLines(DialogSpeaker speaker, string[] texts)
    {
        if (SansDialogManager.instance == null) yield break;

        yield return SansDialogManager.instance.PlayRoutine(speaker, texts);
    }
}