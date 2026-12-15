using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 테스트 전용: 버튼으로 2, 3, 4스테이지 보스전으로 바로 간다. Test 오브젝트에 붙이고 버튼 세 개를 넣는다(OnClick은 비워 둔다).
/// 다른 스크립트는 하나도 고치지 않았다. 필요한 비공개 값과 함수는 리플렉션으로 건드린다.
/// 그래서 이 파일만 지우면 흔적 없이 사라진다. (테스트 도구라서 허용하는 방식이다. 게임 코드에서는 쓰지 않는다)
///
/// 누르면
///   1. GameManager의 진행을 멈추고 상자, 잡몹, 보스, 경기장, 대화를 치운다
///   2. 플레이어 성장을 처음으로: 강화 수치, 레벨, 경험치를 지우고 체력을 채운다
///   3. 그 스테이지 상자까지 다 부쉈을 때의 경험치를 넣는다 → 레벨업이 차례로 일어나 강화창이 레벨 수만큼 뜬다
///      경험치는 StageManager의 상자 수 × 상자 프리팹의 젬 수 × 젬 경험치로 계산한다.
///      값을 바꿔도 따로 고칠 필요가 없다. 잡몹 몫을 더 얹고 싶으면 Extra Exp Per Stage
///   4. 그 스테이지의 상자는 건너뛰고 바로 보스가 나온다(시작 대화도 건너뛴다).
///      그 보스를 잡은 뒤로는 GameManager와 같은 순서로 다음 스테이지를 상자부터 진행한다
///
/// 한 번이라도 누르면 그때부터 안 죽는다. 맞으면 콘솔에 찍고 체력을 다시 채운다.
/// 보스를 잡으면 보스전 동안 몇 번 맞았는지 콘솔에 찍는다.
///
/// 도전 횟수 버튼: 누르면 Jump To Attempt번째 도전으로 씬을 다시 연다(다시하기와 같은 길).
/// 유카리의 횟수별 첫마디와 이어하기 연출(11번째)을 바로 볼 수 있다. 숫자는 플레이 중에도 인스펙터에서 바꿔도 된다.
/// 버튼을 안 넣으면 Stage 4 버튼을 복제해 그 아래에 만든다.
///
/// 즉사 버튼: 무적이든 안 죽는 모드든 상관없이 그 자리에서 쓰러진다. 게임 오버 창과 이어하기를 바로 볼 수 있다.
/// 버튼을 안 넣으면 Stage 3 버튼을 복제해 그 아래에 만든다.
///
/// P: 체력을 최대치까지 채운다(버튼이 숨어 있어도 된다).
///
/// 숫자 0~3: 그 스테이지(0부터)를 상자부터 시작한다. 바로 앞 스테이지 보스를 막 잡은 것처럼
///   그 보스의 처치 대화 → 스킬 획득 창(있으면) → 그 스테이지 곡으로 이어진다. 0은 대화 없이 처음 스테이지부터.
///   성장(경험치, 스킬)은 앞 스테이지들을 다 깬 만큼으로 맞춘다. 보스가 숫자로 패턴을 고르는 테스트 키와 겹친다.
/// </summary>
public class StageJumpTester : MonoBehaviour
{
    [SerializeField] private Button stage2Button;
    [SerializeField] private Button stage3Button;
    [SerializeField] private Button stage4Button;

    [Tooltip("지나온 스테이지마다 상자 경험치에 더 얹을 몫(잡몹을 잡아 얻는 양). 0이면 상자 몫만.")]
    [SerializeField] private float extraExpPerStage = 0f;

    [Header("도전 횟수")]
    [Tooltip("도전 횟수 버튼을 누르면 이 번째 도전으로 씬을 다시 연다. 11이면 이어하기가 열리는 연출.")]
    [Min(1)]
    [SerializeField] private int jumpToAttempt = ChallengeLog.ContinueFrom;

    [Tooltip("비워 두면 Stage 4 버튼을 복제해 그 아래에 만든다.")]
    [SerializeField] private Button attemptButton;

    [Header("즉사")]
    [Tooltip("비워 두면 Stage 3 버튼을 복제해 그 아래에 만든다.")]
    [SerializeField] private Button dieButton;

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    // 강화 전 수치(PlayerStats의 비공개 필드 이름 → 처음 값)
    private static readonly string[] StatFields = { "bulletDamage", "bulletLines", "homingDamage", "homingCount" };
    private readonly Dictionary<string, object> _startStats = new Dictionary<string, object>();
    private int _startOrbs;

    // 안 죽는 모드. 첫 버튼을 누를 때 켠다
    private PlayerLife _life;
    private int _stageHits;     // 이번 스테이지에서 맞은 수
    private int _bossHits;      // 이번 보스전에서 맞은 수
    private bool _inBossFight;

    private InputAction _healKey;
    private InputAction _stageKey;

    private void OnEnable()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD   // 테스트 단축키(P, 0~3)는 정식 빌드에서 뺀다
        _healKey = new InputAction("TestHeal", InputActionType.Button, "<Keyboard>/p");
        _healKey.performed += _ => HealFull();
        _healKey.Enable();

        _stageKey = new InputAction("TestStage", InputActionType.Button);
        for (int i = 0; i <= 3; i++) _stageKey.AddBinding($"<Keyboard>/{i}");
        _stageKey.performed += context => StartStage(int.Parse(context.control.name));
        _stageKey.Enable();
#endif
    }

    private void OnDisable()
    {
        _healKey?.Dispose();
        _stageKey?.Dispose();
    }

    /// <summary>체력을 최대치까지 채운다. 쓰러진 뒤에는 되살리지 않는다(PlayerLife.Heal 규칙).</summary>
    public void HealFull()
    {
        PlayerLife life = GameManager.Instance != null ? GameManager.Instance.Player.GetComponent<PlayerLife>() : null;
        if (life != null) life.Heal(life.MaxHits);
    }

    private void Awake()
    {
        // 버튼을 복제해 만들면 원래 버튼의 OnClick(보스 소환 등)이 딸려 온다. 이 버튼들에서는 끈다
        foreach (Button button in new[] { stage2Button, stage3Button, stage4Button })
            if (button != null)
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    button.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);

        if (stage2Button != null) stage2Button.onClick.AddListener(() => Jump(2));
        if (stage3Button != null) stage3Button.onClick.AddListener(() => Jump(3));
        if (stage4Button != null) stage4Button.onClick.AddListener(() => Jump(4));

        if (attemptButton == null) attemptButton = CloneBelow(stage4Button, "[Button] Attempt");
        if (attemptButton != null)
        {
            attemptButton.onClick.AddListener(JumpToAttempt);
            SetLabel(attemptButton, $"도전 {jumpToAttempt}회");
        }

        if (dieButton == null) dieButton = CloneBelow(stage3Button, "[Button] Die");
        if (dieButton != null)
        {
            dieButton.onClick.AddListener(DieNow);
            SetLabel(dieButton, "즉사");
        }
    }

    /// <summary>
    /// 그 자리에서 쓰러진다. 남은 칸을 1로 만들고 무적을 풀어 한 대 맞힌다.
    /// 맞아서 쓰러지는 길(OnDied → 게임 오버)을 그대로 타니 실제로 죽었을 때와 똑같다.
    /// </summary>
    public void DieNow()
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.IsGameOver) return;

        PlayerLife life = game.Player.GetComponent<PlayerLife>();
        if (life == null) return;

        Set(life, "_currentHits", 1);
        Set(life, "_hitInvincible", false);
        Set(life, "_safeZoneCount", 0);
        life.TakeDamage(1f, game.Player.position);

        Debug.Log("[StageJumpTester] 즉사.", this);
    }

    // 인스펙터에서 숫자를 바꾸면 버튼 글자도 따라 바뀐다
    private void OnValidate()
    {
        if (attemptButton != null) SetLabel(attemptButton, $"도전 {jumpToAttempt}회");
    }

    // ───────── 도전 횟수 ─────────

    /// <summary>
    /// jumpToAttempt번째 도전으로 씬을 다시 연다. 씬이 열리며 횟수를 하나 올리므로 하나 모자라게 맞춰 두고,
    /// GameManager의 다시하기(Retry)로 연다. 카페에서 왔든 이 씬만 돌리든 같은 길이다.
    /// </summary>
    public void JumpToAttempt()
    {
        GameManager game = GameManager.Instance;
        if (game == null) return;

        typeof(ChallengeLog).GetProperty(nameof(ChallengeLog.Attempts)).GetSetMethod(true)
            .Invoke(null, new object[] { jumpToAttempt - 1 });

        Debug.Log($"[StageJumpTester] {jumpToAttempt}번째 도전으로 다시 연다.", this);

        Time.timeScale = 1f;
        Call(game, "Retry");
    }

    /// <summary>source를 복제해 바로 아래(높이 + 10)에 놓는다. 복제된 인스펙터 OnClick은 끈다.</summary>
    private static Button CloneBelow(Button source, string name)
    {
        if (source == null) return null;

        Button copy = Instantiate(source, source.transform.parent);
        copy.name = name;

        for (int i = 0; i < copy.onClick.GetPersistentEventCount(); i++)
            copy.onClick.SetPersistentListenerState(i, UnityEventCallState.Off);

        RectTransform from = (RectTransform)source.transform;
        ((RectTransform)copy.transform).anchoredPosition = from.anchoredPosition + Vector2.down * (from.rect.height + 10f);
        return copy;
    }

    private static void SetLabel(Button button, string text)
    {
        TMPro.TMP_Text label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (label != null) label.text = text;
    }

    private void Start()
    {
        // 강화를 먹기 전 수치를 기억해 둔다
        PlayerStats stats = GameManager.Instance != null ? GameManager.Instance.Player.GetComponent<PlayerStats>() : null;
        if (stats == null) return;

        foreach (string field in StatFields) _startStats[field] = Get<object>(stats, field);
        _startOrbs = stats.OrbCount;
    }

    /// <summary>stage스테이지(1부터)로 간다.</summary>
    public void Jump(int stage)
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.Player == null || game.IsGameOver) return;

        StageManager stages = Get<StageManager>(game, "stageManager");
        int index = Mathf.Clamp(stage - 1, 0, stages.StageCount - 1);

        // 1. 진행을 멈추고 치운다
        VamDialogManager dialog = StopProgress(game, stages);

        // 2~3. 성장을 처음부터 다시. 건너뛴 보스에게서 얻었을 스킬은 창 없이 바로 준다
        ResetGrowth(game, index);
        PlayerSkill skill = game.Player.GetComponent<PlayerSkill>();
        for (int k = 0; k < index && skill != null; k++) skill.UnlockNext();
        EnableNoDeath(game.Player);

        // 4. 그 스테이지부터 진행. GameManager에서 돌려야 다음에 누를 때 StopAllCoroutines로 같이 멈춘다
        game.StartCoroutine(RunFrom(game, stages, dialog, index, true));

        Debug.Log($"[StageJumpTester] {index + 1}스테이지 보스전으로 이동. 경험치 {ExpThrough(game, index)}", this);
    }

    /// <summary>
    /// index번 스테이지(0부터)를 상자부터 시작한다. 앞 스테이지 보스를 막 잡은 것처럼 처치 대화와 스킬 획득 창을 거친다.
    /// 성장은 앞 스테이지들을 다 깬 만큼: 경험치는 그 스테이지들의 상자 몫, 스킬은 그 앞 보스들 몫까지(마지막 하나는 창으로 받는다).
    /// </summary>
    public void StartStage(int index)
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.Player == null || game.IsGameOver) return;

        StageManager stages = Get<StageManager>(game, "stageManager");
        if (index < 0 || index >= stages.StageCount) return;

        VamDialogManager dialog = StopProgress(game, stages);

        ResetGrowth(game, index - 1);
        PlayerSkill skill = game.Player.GetComponent<PlayerSkill>();
        if (skill != null)
        {
            Set(skill, "slowUnlocked", false);
            Set(skill, "starUnlocked", false);
            for (int k = 0; k < index - 1; k++) skill.UnlockNext();
            Call(skill, "RefreshUI");
        }

        game.StartCoroutine(StartStageRoutine(game, stages, dialog, index));

        Debug.Log($"[StageJumpTester] {index}스테이지를 처음부터. 경험치 {ExpThrough(game, index - 1)}", this);
    }

    private IEnumerator StartStageRoutine(GameManager game, StageManager stages, VamDialogManager dialog, int index)
    {
        if (index > 0)
        {
            StageBgm.Mute();
            if (dialog != null) yield return dialog.PlayBossEnd(index);   // 앞 스테이지(index - 1) 보스의 처치 대화
            yield return (IEnumerator)Call(game, "GrantSkillReward");
        }

        yield return RunFrom(game, stages, dialog, index, false);
    }

    // GameManager의 진행을 멈추고 상자, 잡몹, 보스, 경기장, 대화를 치운다
    private VamDialogManager StopProgress(GameManager game, StageManager stages)
    {
        game.StopAllCoroutines();
        VamDialogManager dialog = Get<VamDialogManager>(game, "dialog");
        if (dialog != null) Get<DialogSystem>(dialog, "dialog").Stop();
        Call(game, "ClearBoxes");
        Mob.ClearAll();
        Call(game, "ClearBoss");
        if (BossArena.Active) Call(game, "CloseArena");
        Call(game, "SetPlayerLocked", false);
        stages.End();
        return dialog;
    }

    // ───────── 안 죽는 모드 ─────────

    private void EnableNoDeath(Transform player)
    {
        _stageHits = 0;
        _bossHits = 0;
        _inBossFight = false;

        if (_life != null) return;

        _life = player.GetComponent<PlayerLife>();
        if (_life != null) _life.OnHit += HandleHit;
    }

    private void OnDestroy()
    {
        if (_life != null) _life.OnHit -= HandleHit;
    }

    // 한 칸 깎인 직후에 불린다. 바로 다 채워 두니 0칸까지 갈 일이 없다
    private void HandleHit()
    {
        _stageHits++;
        if (_inBossFight) _bossHits++;

        string where = _inBossFight ? $"보스전 {_bossHits}번째" : $"스테이지 {_stageHits}번째";
        Debug.Log($"<color=orange>[StageJumpTester] 맞음 ({where})</color>", this);

        _life.Heal(_life.MaxHits);
    }

    private void ResetGrowth(GameManager game, int index)
    {
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.Close();   // 열린 강화창과 밀린 레벨업을 비운다

        Transform player = game.Player;

        PlayerStats stats = player.GetComponent<PlayerStats>();
        if (stats != null && _startStats.Count > 0)
        {
            foreach (KeyValuePair<string, object> pair in _startStats) Set(stats, pair.Key, pair.Value);
            stats.AddOrbs(_startOrbs - stats.OrbCount);   // 음양옥 링도 다시 만들어진다
        }

        PlayerLife life = player.GetComponent<PlayerLife>();
        if (life != null) life.Heal(life.MaxHits);

        PlayerExp exp = game.Exp;
        Set(exp, "_level", 0);
        Set(exp, "_totalTenths", 0);
        Call(exp, "Notify");
        exp.AddExp(ExpThrough(game, index));
    }

    // index번 스테이지(0부터)의 상자까지 다 부쉈을 때 모았을 경험치: 그 스테이지까지의 상자 수 × 상자 하나의 젬 경험치
    private float ExpThrough(GameManager game, int index)
    {
        StageManager stages = Get<StageManager>(game, "stageManager");
        EnemySpawner box = Get<EnemySpawner>(game, "boxPrefab");

        float perBox = 0f;
        ExpGem gem = box != null ? Get<ExpGem>(box, "gemPrefab") : null;
        if (gem != null) perBox = Get<int>(box, "gemCount") * Get<float>(gem, "amount");

        float total = 0f;
        for (int i = 0; i <= index; i++) total += stages.GetSetup(i).boxCount * perBox + extraExpPerStage;
        return total;
    }

    // GameManager.RunGame과 같은 순서. 시작 대화가 빠지고, skipFirstBoxes면 first번 스테이지는 상자 없이 보스부터 돈다
    private IEnumerator RunFrom(GameManager game, StageManager stages, VamDialogManager dialog, int first, bool skipFirstBoxes)
    {
        var boxes = Get<List<EnemySpawner>>(game, "_boxes");
        BossArena arena = Get<BossArena>(game, "arena");
        float spawnDelay = Get<float>(game, "bossSpawnDelay");

        for (int i = first; i < stages.StageCount; i++)
        {
            StageSetup setup = stages.GetSetup(i);
            stages.Begin(i);
            StageBgm.Play(i);
            _stageHits = 0;

            // 처음 건너온 스테이지는 상자를 건너뛴다. 경험치는 ResetGrowth가 이미 채웠다
            if (i != first || !skipFirstBoxes)
            {
                Call(game, "SpawnBoxes", setup);
                yield return new WaitUntil(() => boxes.Count == 0 || game.IsGameOver);
                if (game.IsGameOver) yield break;

                Mob.ClearAll();
                yield return new WaitForSeconds(spawnDelay);
            }

            Call(game, "SetPlayerLocked", true);
            yield return (IEnumerator)Call(game, "SpawnBossWithEffect", setup.bossPrefab);
            if (game.IsGameOver) yield break;
            yield return new WaitForSeconds(Get<float>(game, "bossDialogDelay"));

            StageBgm.Mute();
            if (dialog != null) yield return dialog.PlayBossStart(i + 1);
            StageBgm.Resume();

            GameObject boss = Get<GameObject>(game, "_boss");
            if (boss != null)
            {
                Call(game, "OpenArena");
                yield return new WaitForSeconds(arena.ZoomSeconds);

                Call(game, "SetPlayerLocked", false);
                Call(game, "SetBossFrozen", boss, false);

                _bossHits = 0;
                _inBossFight = true;
                yield return new WaitUntil(() => !Get<bool>(game, "_bossAlive") || game.IsGameOver);
                _inBossFight = false;
                if (game.IsGameOver) yield break;

                Debug.Log($"<color=yellow>[StageJumpTester] {i + 1}스테이지 보스 처치! 보스전 중 {_bossHits}번 맞음 " +
                          $"(스테이지 전체 {_stageHits}번)</color>", this);
            }
            else Call(game, "SetPlayerLocked", false);

            Call(game, "SetBossFrozen", boss, true);
            yield return (IEnumerator)Call(game, "WaitBossCaught");
            yield return new WaitForSeconds(Get<float>(game, "bossDialogDelay"));
            StageBgm.Mute();
            if (dialog != null) yield return dialog.PlayBossEnd(i + 1);
            yield return (IEnumerator)Call(game, "GrantSkillReward");
            if (i + 1 < stages.StageCount) StageBgm.Play(i + 1);

            yield return (IEnumerator)Call(game, "VanishBoss");
            Call(game, "ClearBoss");
            Call(game, "CloseArena");
            stages.End();
        }

        yield return StageBgm.FadeOut();
        BossInvitation.Return(true);
    }

    // ───────── 리플렉션 도우미 ─────────

    private static T Get<T>(object target, string field) =>
        (T)target.GetType().GetField(field, Any).GetValue(target);

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Any).SetValue(target, value);

    private static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Any).Invoke(target, args);
}
