using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum BattleState { Idle, BossTurn, PlayerTurn, Finished }

/// <summary>
/// 보스 패턴 -> 플레이어 턴 -> 보스 패턴 순서를 관리한다.
/// 패턴 재생은 YoumuPattern, 메뉴는 SansUIManager, 박스 전환은 BoxManager가 담당한다.
/// </summary>
public class BattleManager : MonoBehaviour
{
    public static BattleManager instance;
    

    [Header("테스트")]
    [Tooltip("켜면 패턴을 재생하지 않고 Test Pattern Time 뒤에 바로 플레이어 턴이 된다. 빌드 전에 끌 것.")]
    public bool testQuickPatterns;

    [Min(0f)] public float testPatternTime = 0.1f;

    [Header("패턴 순서")]
    [Tooltip("보스가 사용할 패턴 번호를 순서대로 적으세요. 끝까지 가면 처음으로 돌아갑니다.\n비워두면 YoumuPattern에 있는 패턴 전부를 씁니다.")]
    public int[] patternOrder = { };

    [Tooltip("체크하면 위 목록(비어 있으면 전체 패턴)을 섞어서 한 번씩 다 돌고, 다 돌면 다시 섞습니다.\n" +
             "한 바퀴 안에서는 겹치지 않고, 바퀴가 바뀔 때도 같은 패턴이 연달아 나오지 않습니다.")]
    public bool randomOrder = true;

    [Tooltip("패턴 번호별로 Big Box를 쓸지 여부. 배열 인덱스 = 패턴 번호입니다.\n체크하지 않으면 Small Box를 씁니다.")]
    public bool[] useBigBox;

    [Header("막타 연출 (쓰러뜨림 엔딩)")]
    [Tooltip("막타 뒤 화면이 흔들리는 시간(초). 점점 잦아들며 제자리로 돌아온 뒤 대사가 시작된다.")]
    [Min(0f)] public float killShakeTime = 1.2f;

    [Tooltip("흔들리는 폭(유니티 칸). 클수록 크게 흔들린다.")]
    [Min(0f)] public float killShakeAmount = 0.5f;

    [Tooltip("1초에 흔들리는 횟수. 작을수록 느리게 흔들린다.")]
    [Min(0.1f)] public float killShakeSpeed = 5f;

    [Header("엔딩")]
    [Tooltip("전투 음악. 어느 엔딩이든 엔딩 연출이 시작되면 끈다.")]
    [SerializeField] private IntroLoopBGM bgm;

    [Header("즉살 연출")]
    [Tooltip("화면 전체를 덮는 이미지(맨 위). 꺼 둔다.")]
    public Image screenFlash;

    [Tooltip("검정·하양이 번갈아 깜빡이는 시간(초)")]
    [Min(0f)] public float flashTime = 5f;

    [Tooltip("한 번 바뀌는 간격(초). 작을수록 빠르게 깜빡인다.")]
    [Min(0.02f)] public float flashInterval = 0.15f;

    [Tooltip("마지막 하얀 화면이 스르르 걷히는 시간(초)")]
    [Min(0f)] public float flashFadeTime = 1.5f;

    [Header("엔딩 이름 (돌아가기 버튼 위에 뜬다)")]
    public string normalEndingTitle = "노말 엔딩";
    public string spareEndingTitle = "불살 엔딩";
    public string instantKillEndingTitle = "즉살 엔딩";

    [Header("카페")]
    [Tooltip("씬 3만 따로 실행했을 때 엔딩 뒤 열 카페 씬 번호(Build Settings)")]
    public int cafeSceneIndex = 1;

    [Header("연출 간격")]
    [Tooltip("패턴이 끝나고 메뉴가 뜨기까지의 대기 시간(초).")]
    public float delayBeforePlayerTurn = 0.6f;

    [Tooltip("플레이어 행동이 끝나고 다음 패턴이 시작되기까지의 대기 시간(초).")]
    public float delayBeforeBossTurn = 0.6f;

    [Tooltip("게임 시작 후 첫 패턴이 나오기까지의 대기 시간(초).")]
    public float startDelay = 1f;

    [Tooltip("씬에 들어와서 시작 대사가 나오기까지 그대로 기다리는 시간(초).")]
    public float introWait = 5f;

    public BattleState State { get; private set; } = BattleState.Idle;

    private YoumuPattern boss;
    private SansUIManager ui;
    private BoxManager boxes;
    
    private int orderIndex;
    private readonly List<int> bag = new List<int>();   // 이번 바퀴에 남은 패턴(목록 칸 번호)
    private int lastPick = -1;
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

        // 첫 패턴을 미리 정한다. 시작 대사 동안은 무조건 좁은 박스(Small Box)
        pendingPattern = NextPatternIndex();
        if (boxes != null) boxes.SetImmediate(false);

        // 대사 동안에는 움직이지 못하게 막는다
        if (SansPlayer.instance != null) SansPlayer.instance.SetControlEnabled(false);

        // 들어오자마자 말하지 않고 잠깐 그대로 둔다
        yield return new WaitForSeconds(introWait);

        // ---- 전투 시작 대사 ----
        if (BattleDialogue.instance != null)
            yield return BattleDialogue.instance.PlayIntro();

        // 대사가 끝나고 첫 패턴이 넓은 박스를 쓰면 그때 넓힌다
        if (boxes != null && UsesBigBox(pendingPattern)) boxes.SetImmediate(true);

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

        if (testQuickPatterns) StartCoroutine(QuickPattern());
        else boss.PlayPatternButton(currentPattern);
    }

    /// <summary>테스트용: 패턴 없이 잠깐 기다렸다가 패턴이 끝난 것처럼 처리한다.</summary>
    private IEnumerator QuickPattern()
    {
        yield return new WaitForSeconds(testPatternTime);
        OnPatternFinished();
    }

    private int NextPatternIndex()
    {
        // 목록이 비어 있으면 YoumuPattern의 패턴 전부(0 ~ PatternCount-1)
        bool useList = patternOrder != null && patternOrder.Length > 0;
        int count = useList ? patternOrder.Length : (boss != null ? boss.PatternCount : 0);
        if (count == 0) return 0;

        int pick;
        if (randomOrder)
        {
            if (bag.Count == 0) RefillBag(count);
            pick = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
        }
        else pick = orderIndex++ % count;

        lastPick = pick;
        return useList ? patternOrder[pick] : pick;
    }

    /// <summary>
    /// 0 ~ count-1을 한 번씩 넣고 섞는다(Fisher–Yates). 뒤에서부터 꺼낸다.
    /// 새 바퀴의 첫 패턴이 방금 나온 패턴이면 맨 앞과 바꿔 연달아 나오지 않게 한다.
    /// </summary>
    private void RefillBag(int count)
    {
        for (int i = 0; i < count; i++) bag.Add(i);

        for (int i = count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (bag[i], bag[j]) = (bag[j], bag[i]);
        }

        int first = bag.Count - 1;
        if (count > 1 && bag[first] == lastPick) (bag[first], bag[0]) = (bag[0], bag[first]);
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

        // 메뉴를 조작하는 동안에는 캐릭터가 움직이지 않게 한다
        if (SansPlayer.instance != null) SansPlayer.instance.SetControlEnabled(false);

        // 이스터에그: 이번 패턴에서 박스 밖으로 떨어졌으면 가운데로 되돌려 두고 비밀 문구를 먼저 띄운다
        bool fellOut = SansPlayer.instance != null && SansPlayer.instance.FellOut;
        if (fellOut) SansPlayer.instance.ReturnFromFall();

        // 턴 시작 문구를 띄운다 (이전 턴의 공격 문구를 덮어쓴다)
        if (BattleDialogue.instance != null)
            yield return BattleDialogue.instance.ShowTurnStartAndWait(fellOut);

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

    // ───────── 쓰러뜨림 엔딩 ─────────

    /// <summary>
    /// 체력을 다 깎았다. 그 자리에서 눈을 감고 대사(Defeat Lines) → 슉 사라짐 → 엔딩 버튼.
    /// "..."처럼 점만 있는 줄에서는 눈을 감고(고민), 말하는 줄에서는 눈을 뜬다.
    /// </summary>
    private IEnumerator DefeatRoutine()
    {
        if (ui != null) ui.CloseBattleMenu();
        StopMusic();

        YoumuHitEffect youmu = YoumuHitEffect.instance;

        // 막타: 화면이 느리고 크게 흔들리다 제자리로 돌아온 뒤 대사
        yield return ShakeScreen(killShakeTime, killShakeAmount, killShakeSpeed);

        if (youmu != null) youmu.SetEyesClosed(true);

        void OnLine(DialogLine line)
        {
            if (youmu != null) youmu.SetEyesClosed(IsSilent(line.text));
        }

        SansDialogManager dialog = SansDialogManager.instance;
        if (dialog != null) dialog.LineShown += OnLine;

        if (BattleDialogue.instance != null) yield return Say(DialogSpeaker.Boss, BattleDialogue.instance.defeatLines);

        if (dialog != null) dialog.LineShown -= OnLine;
        if (youmu != null) yield return youmu.Vanish();

        ShowEnding(normalEndingTitle);
    }

    /// <summary>
    /// 화면 전체를 흔든다. 처음이 가장 크고 끝으로 갈수록 잦아들어 원래 자리로 돌아온다.
    /// 카메라만 흔들면 Screen Space Overlay 캔버스(대화창·메뉴·HP)는 가만히 있으므로,
    /// 그 캔버스들의 내용도 같은 양만큼 같이 옮긴다. amount는 유니티 칸 단위.
    /// </summary>
    private static IEnumerator ShakeScreen(float time, float amount, float speed)
    {
        if (time <= 0f) yield break;

        Camera cam = Camera.main;
        Transform camT = cam != null ? cam.transform : null;
        Vector3 camHome = camT != null ? camT.localPosition : Vector3.zero;

        // 유니티 1칸이 화면에서 몇 픽셀인지
        float pixelsPerUnit = cam != null && cam.orthographic ? Screen.height / (cam.orthographicSize * 2f) : 100f;

        var ui = new List<(RectTransform rect, Vector2 home, float scale)>();
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;

            float scale = Mathf.Max(0.0001f, canvas.scaleFactor);
            foreach (Transform child in canvas.transform)
                if (child is RectTransform rect) ui.Add((rect, rect.anchoredPosition, scale));
        }

        for (float elapsed = 0f; elapsed < time; elapsed += Time.deltaTime)
        {
            float fade = 1f - elapsed / time;
            float phase = elapsed * speed * Mathf.PI * 2f;

            // 가로와 세로를 다른 박자로 흔들어 한쪽으로만 움직이지 않게
            Vector2 offset = new Vector2(Mathf.Sin(phase), Mathf.Sin(phase * 0.7f + 1f) * 0.6f) * (amount * fade * fade);

            // 카메라가 +로 가면 화면 속 세상은 -로 보인다. UI도 같은 쪽으로 옮겨 한 덩어리로 흔들리게
            if (camT != null) camT.localPosition = camHome + (Vector3)offset;
            foreach (var (rect, home, scale) in ui)
                if (rect != null) rect.anchoredPosition = home - offset * (pixelsPerUnit / scale);

            yield return null;
        }

        if (camT != null) camT.localPosition = camHome;
        foreach (var (rect, home, _) in ui)
            if (rect != null) rect.anchoredPosition = home;
    }

    /// <summary>점(.)과 띄어쓰기만 있는 줄인지 ("...", "... ...")</summary>
    private static bool IsSilent(string text) => !string.IsNullOrEmpty(text) && text.Trim('.', ' ', '…').Length == 0;

    // ───────── 즉살 루트 ─────────

    /// <summary>행동을 다 쌓은 뒤의 일격으로 요우무가 쓰러졌다. 대사 없이 쓰러지고 사라진 뒤 엔딩 버튼.</summary>
    public void InstantKill()
    {
        if (State == BattleState.Finished) return;

        State = BattleState.Finished;
        StartCoroutine(InstantKillRoutine());
    }

    private IEnumerator InstantKillRoutine()
    {
        if (ui != null) ui.CloseBattleMenu();
        StopMusic();

        BattleDialogue lines = BattleDialogue.instance;
        YoumuHitEffect youmu = YoumuHitEffect.instance;

        // 피해 숫자가 사라지면 → 화면이 검정·하양으로 깜빡이다 하얀 화면에서 걷히고, 그 사이 요우무는 쓰러져 있다
        // → 요우무: ... → 흐릿하게 사라진다 → 플레이어: ... / ... ... / ... ... ...
        if (youmu != null) yield return youmu.WaitDamageHidden();
        yield return FlashScreen(youmu);
        if (lines != null) yield return Say(DialogSpeaker.Boss, lines.instantKillBossLines);
        if (youmu != null) yield return youmu.FadeOut();
        if (lines != null) yield return Say(DialogSpeaker.Player, lines.instantKillPlayerLines);

        ShowEnding(instantKillEndingTitle);
    }

    /// <summary>검정 ↔ 하양을 Flash Time 동안 깜빡이고, 하얀 화면에서 쓰러진 요우무로 바꾼 뒤 스르르 걷는다.</summary>
    private IEnumerator FlashScreen(YoumuHitEffect youmu)
    {
        if (screenFlash == null)
        {
            if (youmu != null) youmu.ShowDead();
            yield break;
        }

        screenFlash.gameObject.SetActive(true);
        SoundSettingsPanel.SetHidden(true);   // 화면 전체가 번쩍이는데 톱니만 떠 있으면 어색하다

        bool white = false;
        for (float t = 0f; t < flashTime; t += flashInterval)
        {
            screenFlash.color = white ? Color.white : Color.black;
            white = !white;
            yield return new WaitForSeconds(flashInterval);
        }

        // 하얀 화면으로 끝내고, 덮여 있는 동안 그림을 바꾼다
        screenFlash.color = Color.white;
        if (youmu != null) youmu.ShowDead();

        for (float t = 0f; t < flashFadeTime; t += Time.deltaTime)
        {
            screenFlash.color = new Color(1f, 1f, 1f, 1f - t / flashFadeTime);
            yield return null;
        }

        screenFlash.gameObject.SetActive(false);
        SoundSettingsPanel.SetHidden(false);
    }

    // ───────── 엔딩 (세 루트 공통) ─────────

    private void StopMusic()
    {
        if (bgm != null) bgm.Stop();
    }

    /// <summary>엔딩 이름과 "원래 세상으로 돌아간다" 버튼만 남긴다. Z로 누르면 카페로 돌아간다.</summary>
    private void ShowEnding(string title)
    {
        if (ui != null) ui.ShowEndingButton(title, () => ReturnToCafe(true));
        else ReturnToCafe(true);
    }

    private static IEnumerator Say(DialogSpeaker speaker, string[] texts)
    {
        if (SansDialogManager.instance == null || texts == null || texts.Length == 0) yield break;

        bool done = false;
        SansDialogManager.instance.Play(speaker, texts, () => done = true);
        yield return new WaitUntil(() => done);
    }

    /// <summary>카페로 돌아간다. 카페에서 초대장으로 들어온 게 아니면(씬 3만 따로 실행) 카페 씬을 연다.</summary>
    private void ReturnToCafe(bool cleared)
    {
        Physics2D.gravity = new Vector2(0f, -9.81f);   // 전역 값이라 씬이 바뀌어도 남는다
        Time.timeScale = 1f;

        if (BossInvitation.InBossScene) BossInvitation.Return(cleared);
        else SceneManager.LoadScene(cafeSceneIndex);
    }

    /// <summary>자비로 전투를 끝낸다. SansUIManager가 마지막 자비 대사를 마치고 부른다. 슉 사라짐 → 엔딩 버튼.</summary>
    public void Spare()
    {
        if (State == BattleState.Finished) return;

        State = BattleState.Finished;
        StartCoroutine(SpareRoutine());
    }

    private IEnumerator SpareRoutine()
    {
        if (ui != null) ui.CloseBattleMenu();
        StopMusic();
        if (YoumuHitEffect.instance != null) yield return YoumuHitEffect.instance.Vanish();

        ShowEnding(spareEndingTitle);
    }

    // ───────── 종료 판정 ─────────

    /// <summary>승패가 갈렸으면 true를 반환하고 전투를 멈춘다. 룰렛처럼 턴 중간에 승패가 날 때 SansUIManager도 부른다.</summary>
    public bool CheckBattleEnd()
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
            StartCoroutine(DefeatRoutine());
            return true;
        }

        return false;
    }
}