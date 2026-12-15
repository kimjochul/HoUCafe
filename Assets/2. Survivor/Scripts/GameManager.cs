using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 진행 전체를 맡는다.
///
/// 시작 대화
/// → [ 상자 깔기 → 다 부수고 잠시 뒤(그동안 경험치를 줍는다) 플레이어 오른쪽에 등장 이펙트 → 보스 등장
///     → 둘 다 멈춘 채 대화 → 경기장(BossArena)을 펼치고 보스 가동
///     → 보스 체력 0(붙잡힘) → 대화 → 보스 사라짐 → 플레이어 자리에 맵을 다시 세운다(PlayArea) ] × 스테이지 수
/// → 카페로 돌아간다(클리어). 마지막 스테이지의 Boss End 대사가 끝 인사다.
///
/// 대화는 시간을 멈추지 않는다. 보스만 대사가 끝날 때까지 멈춰 세워 둔다.
///
/// 스테이지마다 무엇이 나오는지는 StageManager가 들고 있다. 여기서는 순서대로 꺼내 쓰기만 한다.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("플레이어")]
    [SerializeField] private Transform player;
    [SerializeField] private PlayerLife playerLife;
    [SerializeField] private PlayerExp playerExp;

    [Header("게임 오버 (죽으면 뜨는 창, 꺼 둔다)")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Button retryButton;      // 다시 하기
    [SerializeField] private Button giveUpButton;     // 카페로 돌아가기

    [Tooltip("이어하기 버튼. 그 자리에서 체력을 다 채우고 계속한다. ChallengeLog.ContinueFrom번째 도전부터 보인다. " +
             "비워 두면 Retry 버튼을 복제해 Retry와 Give Up 위 가운데에 만든다.")]
    [SerializeField] private Button continueButton;

    [Tooltip("이어하기가 처음 열리는 연출에서, 버튼이 나타난 뒤 패널이 닫히기까지(실제 초).")]
    [SerializeField] private float continueRevealHold = 1.5f;

    [Tooltip("죽고 나서 창이 뜰 때까지(실제 초). 죽는 애니메이션(Hou_Dead) 길이에 맞춘다.")]
    [SerializeField] private float gameOverDelay = 1.5f;

    [Header("대화")]
    [Tooltip("대사는 전부 이쪽에 적는다. 여기서는 언제 말할지만 정한다.")]
    [SerializeField] private VamDialogManager dialog;

    [Tooltip("씬에 들어와서 첫 대사가 나오기까지 아무것도 안 움직이고 기다리는 시간(초).")]
    [SerializeField] private float introWait = 5f;

    [Header("스킬 보상 (써니, 루나를 잡으면 하나씩)")]
    [SerializeField] private PlayerSkill playerSkill;
    [SerializeField] private SkillRewardPopup skillReward;

    [Header("스테이지")]
    [Tooltip("스테이지 구성과 스테이지 전용 기믹은 전부 이쪽에 있다. 여기서는 순서와 때만 정한다.")]
    [SerializeField] private StageManager stageManager;

    [Tooltip("EnemySpawner가 붙은 적 생성 상자 프리팹.")]
    [SerializeField] private EnemySpawner boxPrefab;

    [Header("배치 범위")]
    [SerializeField] private Vector2 areaMin = new Vector2(-17f, -17f);
    [SerializeField] private Vector2 areaMax = new Vector2(17f, 17f);

    [Tooltip("플레이어에게서 최소 이만큼 떨어뜨린다. 시작하자마자 코앞에 깔리는 걸 막는다.")]
    [SerializeField] private float minDistanceFromPlayer = 6f;

    [Tooltip("상자끼리 최소 이만큼 떨어뜨린다. 한곳에 뭉치는 걸 막는다.")]
    [SerializeField] private float minDistanceBetweenBoxes = 4f;

    [Header("보스 등장")]
    [Tooltip("상자를 다 부순 뒤 보스가 나타나기까지(초). 그동안 경험치를 줍는다.")]
    [SerializeField] private float bossSpawnDelay = 5f;

    [Tooltip("보스가 나타나는 자리. 플레이어 기준(오른쪽). 등장 이펙트(VamBoss의 Spawn Effect)가 먼저 이 자리에서 돈다.")]
    [SerializeField] private Vector2 bossSpawnOffset = new Vector2(6f, 0f);

    [Tooltip("보스전 경기장. 비워 두면 씬에서 찾고, 없으면 기본값으로 하나 만든다.")]
    [SerializeField] private BossArena arena;

    [Tooltip("보스 등장 이펙트, 잡히는 이펙트가 끝난 뒤 대사가 뜨기까지(초).")]
    [Min(0f)]
    [SerializeField] private float bossDialogDelay = 1f;

    public Transform Player => player;
    public PlayerExp Exp => playerExp;

    public bool IsGameOver { get; private set; }

    // 아직 안 부서진 상자. 부서지면 빠지므로 개수가 곧 남은 상자 수다.
    private readonly List<EnemySpawner> _boxes = new List<EnemySpawner>();

    private GameObject _boss;
    private Health _bossHealth;
    private bool _bossAlive;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable() => playerLife.OnDied += GameOver;
    private void OnDisable() => playerLife.OnDied -= GameOver;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Awake가 아니라 Start. 플레이어 위치를 읽어야 해서 다른 Awake가 끝난 뒤여야 한다.
    private void Start()
    {
        if (arena == null) arena = FindAnyObjectByType<BossArena>();
        if (arena == null) arena = new GameObject("Boss Arena").AddComponent<BossArena>();
        if (PlayArea.Instance == null)
            Debug.LogWarning("[GameManager] 씬에 PlayArea가 없다(맵 벽 Wall에 붙일 것). 보스전 때 맵 벽이 경기장을 자를 수 있다.", this);

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (retryButton != null) retryButton.onClick.AddListener(Retry);
        if (giveUpButton != null) giveUpButton.onClick.AddListener(GiveUp);

        if (continueButton == null) continueButton = CreateContinueButton();
        if (continueButton != null)
        {
            continueButton.onClick.AddListener(Continue);
            continueButton.gameObject.SetActive(false);
        }

        // 이번이 몇 번째 도전인지 센다. 다시하기로 씬을 새로 열어도 하나 늘어난다
        ChallengeLog.BeginAttempt();
        if (dialog != null) dialog.SetCueHandler(HandleCue);

        StartCoroutine(RunGame());
    }

    // ───────────────────────── 진행 ─────────────────────────

    // 쓰러져도 이 흐름은 끝나지 않는다. 게임 오버면 시간이 0이라 그 자리에서 멈춰 있을 뿐이다.
    // 다시하기와 포기는 씬을 떠나고, 이어하기(Continue)는 시간을 되돌려 멈춘 자리에서 그대로 잇는다.
    private IEnumerator RunGame()
    {
        // 스테이지 구성이 이쪽에 있으니 없으면 진행할 수가 없다
        if (stageManager == null)
        {
            Debug.LogError("[GameManager] stageManager가 비어 있다. 스테이지를 진행할 수 없다.", this);
            yield break;
        }

        // 들어오자마자 말하지 않는다. 시간을 멈춘 채로 잠깐 그대로 둔다
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(introWait);
        Time.timeScale = 1f;

        // 몇 번째 도전인지에 따라 유카리의 첫마디가 다르다
        if (dialog != null) yield return dialog.PlayIntro(ChallengeLog.Attempts);

        for (int i = 0; i < stageManager.StageCount; i++)
        {

            StageSetup setup = stageManager.GetSetup(i);

            // 0. 이 스테이지 전용 기믹을 돌린다. 뭐가 도는지는 StageManager만 안다.
            stageManager.Begin(i);
            StageBgm.Play(i);   // 첫 스테이지 곡(유카리 대화가 끝난 뒤). 다음 스테이지부터는 보스 대화가 끝날 때 이미 바뀌어 있다

            // 1. 상자를 깔고 다 부술 때까지 기다린다
            SpawnBoxes(setup);
            yield return new WaitUntil(() => _boxes.Count == 0);

            // 2. 돌아다니던 잡몹을 거둔다. 상자가 떨군 경험치는 남는다
            Mob.ClearAll();

            // 3. 잠시 뒤(그동안 경험치를 줍는다) 플레이어 오른쪽에 등장 이펙트가 돌고 보스가 나타난다.
            //    이펙트가 시작될 때부터 플레이어는 멈춘다
            yield return new WaitForSeconds(bossSpawnDelay);
            SetPlayerLocked(true);
            yield return SpawnBossWithEffect(setup.bossPrefab);
            yield return new WaitForSeconds(bossDialogDelay);

            // 4. 대화한다. 대화창이 떠 있는 동안은 곡을 멈췄다가 끝나면 천천히 다시 키운다
            StageBgm.Mute();
            if (dialog != null) yield return dialog.PlayBossStart(i + 1);
            StageBgm.Resume();

            // 5. 경기장을 펼친다. 카메라가 천천히 물러나는(줌아웃) 동안은 둘 다 기다리고, 다 물러나면 싸운다
            if (_boss != null)
            {
                OpenArena();
                yield return new WaitForSeconds(arena.ZoomSeconds);
    
                SetPlayerLocked(false);
                SetBossFrozen(_boss, false);

                yield return new WaitUntil(() => !_bossAlive);
                }
            else SetPlayerLocked(false);

            // 6. 보스를 잡은 뒤 대화. 보스는 붙잡힌 채 그 자리에 세워 둔다.
            //    닿아서 피가 까이거나 스크립트가 움직이면 안 되니 대사 동안처럼 멈춘다.
            SetBossFrozen(_boss, true);
            yield return WaitBossCaught();
            yield return new WaitForSeconds(bossDialogDelay);
            StageBgm.Mute();
            if (dialog != null) yield return dialog.PlayBossEnd(i + 1);

            // 얻을 스킬이 남았으면 획득 창. 확인을 눌러야 다음으로 간다
            yield return GrantSkillReward();

            // 대화(와 획득 창)가 끝나면 다음 스테이지 곡이 작은 소리에서 천천히 커진다. 마지막 보스 뒤엔 조용히 카페로
            if (i + 1 < stageManager.StageCount) StageBgm.Play(i + 1);

            // 7. 대화가 끝나면 잡히는 이펙트의 끝(Catch End)을 보여 주고 사라진다.
            //    경기장을 걷고, 플레이어가 선 자리를 가운데로 맵을 다시 세운다
            yield return VanishBoss();
            ClearBoss();
            CloseArena();

            // 8. 스테이지 전용 기믹을 거둔다
            stageManager.End();
        }

        // 마지막 보스의 Boss End 대화까지 끝났다. 클리어하고 카페로
        Debug.Log("[GameManager] 모든 스테이지를 마쳤다.", this);
        yield return StageBgm.FadeOut();   // 곡을 천천히 줄이고 카페로. 카페 곡은 거기서 천천히 커진다
        BossInvitation.Return(true);
    }

    private IEnumerator GrantSkillReward()
    {
        if (skillReward != null) yield return skillReward.GrantNext(playerSkill);
    }

    // ───────────────────────── 상자 ─────────────────────────

    private void SpawnBoxes(StageSetup setup)
    {
        ClearBoxes();

        if (boxPrefab == null)
        {
            Debug.LogError("[GameManager] boxPrefab이 비어 있다.", this);
            return;
        }

        for (int i = 0; i < setup.boxCount; i++)
        {
            // 상자는 스테이지마다 다시 깔리니 풀에서 꺼내 돌려쓴다
            GameObject spawned = VamPoolManager.Instance?.Spawn(
                boxPrefab.gameObject, PickBoxPosition(), Quaternion.identity);

            // 플레이가 끝나는 중이면 풀이 null을 돌려준다
            if (spawned == null) break;

            EnemySpawner box = spawned.GetComponent<EnemySpawner>();

            // 상자 프리팹은 한 종류로 돌려쓰고, 나올 적만 스테이지마다 갈아 넣는다
            box.SetEnemies(setup.enemyPrefabs);

            box.OnBroken += HandleBoxBroken;

            _boxes.Add(box);
        }
    }

    private void HandleBoxBroken(EnemySpawner box)
    {
        box.OnBroken -= HandleBoxBroken;
        _boxes.Remove(box);
    }

    private void ClearBoxes()
    {
        foreach (EnemySpawner box in _boxes)
        {
            if (box == null) continue;

            box.OnBroken -= HandleBoxBroken;
            EnemySpawner.Release(box.gameObject);
        }

        _boxes.Clear();
    }

    /// <summary>
    /// 조건에 맞는 자리를 몇 번 뽑아본다. 계속 실패하면 마지막으로 뽑은 자리를 그냥 쓴다.
    /// 범위가 좁거나 상자가 많으면 영원히 못 찾을 수 있어서 횟수를 제한한다.
    /// </summary>
    private Vector2 PickBoxPosition()
    {
        const int maxTries = 40;

        Vector2 candidate = Vector2.zero;

        for (int attempt = 0; attempt < maxTries; attempt++)
        {
            // 맵은 보스전이 끝날 때마다 플레이어 자리로 옮겨 간다(PlayArea). 없으면 인스펙터 범위
            Vector2 min = PlayArea.Instance != null ? PlayArea.Instance.SpawnMin : areaMin;
            Vector2 max = PlayArea.Instance != null ? PlayArea.Instance.SpawnMax : areaMax;
            candidate = new Vector2(UnityEngine.Random.Range(min.x, max.x), UnityEngine.Random.Range(min.y, max.y));

            if (IsTooCloseToPlayer(candidate)) continue;
            if (IsTooCloseToOtherBox(candidate)) continue;

            return candidate;
        }

        return candidate;
    }

    private bool IsTooCloseToPlayer(Vector2 position)
    {
        if (player == null) return false;

        return Vector2.Distance(position, player.position) < minDistanceFromPlayer;
    }

    private bool IsTooCloseToOtherBox(Vector2 position)
    {
        foreach (EnemySpawner box in _boxes)
        {
            if (box == null) continue;

            if (Vector2.Distance(position, box.transform.position) < minDistanceBetweenBoxes)
                return true;
        }

        return false;
    }

    // ───────────────────────── 보스 ─────────────────────────

    /// <summary>
    /// 플레이어 오른쪽(Boss Spawn Offset)에 보스의 등장 이펙트를 먼저 틀고, 이펙트가 끝나면 그 자리에 보스를 세운다.
    /// 이펙트는 보스 프리팹의 VamBoss가 들고 있다. 없으면 바로 나타난다.
    /// </summary>
    /// <summary>스스로 꺼지지 않는 이펙트(AnimationEndDespawn이 없는 것)를 남은 시간 뒤에 거둔다.</summary>
    private static IEnumerator DespawnLeftover(GameObject effect, float seconds)
    {
        if (seconds > 0f) yield return new WaitForSeconds(seconds);

        if (effect != null && effect.activeSelf) VamPoolManager.Instance?.Despawn(effect);
    }

    private IEnumerator SpawnBossWithEffect(GameObject prefab)
    {
        ClearBoss();
        if (prefab == null) yield break;

        Vector2 at = (player != null ? (Vector2)player.position : Vector2.zero) + bossSpawnOffset;

        VamBoss info = prefab.GetComponent<VamBoss>();
        if (info == null || info.SpawnEffect == null)
        {
            SpawnBoss(prefab, at);
            yield break;
        }

        // 이펙트가 번쩍하는 순간(SpawnAppearDelay)에 보스가 나타난다. 이펙트는 그 뒤에도 끝까지 돌고, 다 돌 때까지 기다린다
        GameObject effect = VamPoolManager.Instance?.Spawn(info.SpawnEffect, at, Quaternion.identity);
        yield return new WaitForSeconds(info.SpawnAppearDelay);

        float left = info.SpawnEffectSeconds - info.SpawnAppearDelay;
        if (effect != null) StartCoroutine(DespawnLeftover(effect, left));

        SpawnBoss(prefab, at);
        yield return new WaitForSeconds(left);
    }

    /// <summary>쓰러진 보스의 잡히는 이펙트가 붙잡는 동작을 마칠 때까지 기다린다.</summary>
    private IEnumerator WaitBossCaught()
    {
        VamBoss vamBoss = _boss != null ? _boss.GetComponent<VamBoss>() : null;
        if (vamBoss != null) yield return vamBoss.WaitCaught();
    }

    /// <summary>보스를 멈춰 세운 채로 띄운다.</summary>
    private void SpawnBoss(GameObject prefab, Vector2 at)
    {
        _boss = Instantiate(prefab, at, Quaternion.identity);

        // 대사가 끝날 때까지는 서 있기만 한다
        SetBossFrozen(_boss, true);

        _bossHealth = _boss.GetComponent<Health>();
        if (_bossHealth == null)
        {
            Debug.LogError("[GameManager] 보스 프리팹에 Health가 없다. 보스전이 안 끝난다.", this);
            return;
        }

        _bossAlive = true;
        _bossHealth.OnDied += HandleBossDied;
    }

    private void HandleBossDied() => _bossAlive = false;

    // 동방처럼 한 화면에서 싸운다. 플레이어와 보스 사이 한가운데에 경기장을 펼치고, 맵 벽은 걷는다
    private void OpenArena()
    {
        Vector2 center = ((Vector2)player.position + (Vector2)_boss.transform.position) * 0.5f;
        PlayArea.Instance?.OpenForArena(center);
        arena.Begin(center, player);
    }

    // 경기장을 걷고 플레이어 자리에 맵을 다시 세운다
    private void CloseArena()
    {
        arena.End();
        if (player != null) PlayArea.Instance?.CloseAround(player.position);
    }

    private void SetPlayerLocked(bool locked)
    {
        VamPlayer vamPlayer = player != null ? player.GetComponent<VamPlayer>() : null;
        if (vamPlayer != null) vamPlayer.SetLocked(locked);
    }

    /// <summary>
    /// 보스를 세워 둔다. 콜라이더를 끄고 동작 스크립트를 멈춘다.
    /// 스프라이트는 건드리지 않으니 화면에는 그대로 서 있다.
    ///
    /// 보스 스크립트가 뭔지 알 필요 없게 통째로 껐다 켠다.
    /// 2~4스테이지 보스를 다른 스크립트로 짜도 여기는 고칠 게 없다.
    /// Health만 빼놓는다. 죽음을 듣고 있는 쪽이라 꺼지면 곤란하다.
    /// </summary>
    private static void SetBossFrozen(GameObject boss, bool frozen)
    {
        if (boss == null) return;

        foreach (Collider2D collider in boss.GetComponentsInChildren<Collider2D>(true))
            collider.enabled = !frozen;

        foreach (MonoBehaviour behaviour in boss.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour is Health) continue;

            behaviour.enabled = !frozen;
        }
    }

    /// <summary>VamBoss면 잡히는 이펙트가 끝날 때까지 기다렸다 치운다. 아니면 ClearBoss가 그냥 치운다.</summary>
    private IEnumerator VanishBoss()
    {
        if (_boss == null) yield break;

        VamBoss vamBoss = _boss.GetComponent<VamBoss>();
        if (vamBoss != null) yield return vamBoss.Vanish();
    }

    private void ClearBoss()
    {
        if (_bossHealth != null)
        {
            _bossHealth.OnDied -= HandleBossDied;
            _bossHealth = null;
        }

        // Vanish로 이미 사라졌으면 null이다
        if (_boss != null) Destroy(_boss);

        _boss = null;
        _bossAlive = false;
    }

    // ───────────────────────── 끝 ─────────────────────────

    private void GameOver()
    {
        IsGameOver = true;
        Time.timeScale = 0f;
        StartCoroutine(ShowGameOver());
    }

    // 시간이 멈춰 있으니 실제 시간으로 기다린다. 그동안 죽는 애니메이션이 돈다
    private IEnumerator ShowGameOver()
    {
        yield return new WaitForSecondsRealtime(gameOverDelay);

        if (continueButton != null) continueButton.gameObject.SetActive(ChallengeLog.ContinueUnlocked);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
    }

    /// <summary>
    /// 이어하기. 쓰러진 자리에서 체력을 다 채워 일어나고, 멈춰 있던 진행을 그대로 잇는다.
    /// 상자, 보스, 경기장, 탄은 쓰러질 때 모습 그대로다. 일어나자마자 맞지 않게 잠깐 무적이 걸린다.
    /// </summary>
    private void Continue()
    {
        if (!IsGameOver) return;

        IsGameOver = false;
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        Time.timeScale = 1f;
        playerLife.Revive();
    }

    /// <summary>
    /// 이어하기 버튼을 따로 넣지 않았을 때 Retry를 복제해 만든다.
    /// Retry와 Give Up이 나란히 있으니 그 둘의 가운데, 한 줄 위(버튼 높이 + 20)에 둔다.
    /// </summary>
    private Button CreateContinueButton()
    {
        if (retryButton == null) return null;

        Button copy = Instantiate(retryButton, retryButton.transform.parent);
        copy.name = "[Button] Continue";

        // 인스펙터 OnClick이 복제돼 따라왔으면(다시하기 등) 끈다. 코드로 단 리스너는 복제되지 않는다
        for (int i = 0; i < copy.onClick.GetPersistentEventCount(); i++)
            copy.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);

        TMPro.TMP_Text label = copy.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (label != null) label.text = "Continue";

        RectTransform retry = (RectTransform)retryButton.transform;
        RectTransform rect = (RectTransform)copy.transform;

        Vector2 center = retry.anchoredPosition;
        if (giveUpButton != null) center = (center + ((RectTransform)giveUpButton.transform).anchoredPosition) * 0.5f;

        rect.anchoredPosition = center + Vector2.up * (retry.rect.height + 20f);
        return copy;
    }

    // ───────────────────────── 이어하기가 열리는 연출 ─────────────────────────

    /// <summary>
    /// 대사 줄에 붙은 연출(DialogueCue)을 한다. 유카리가 대화 도중 게임 오버 화면에 손을 대
    /// 이어하기 버튼을 만들어 주는 장면이다. 대화창은 언제인지만 알리고, 무엇을 할지는 여기서 정한다.
    /// </summary>
    private IEnumerator HandleCue(DialogueCue cue)
    {
        switch (cue)
        {
            case DialogueCue.Blackout:
                return Blackout();

            case DialogueCue.RevealContinue:
                return RevealContinue();

            default:
                return null;
        }
    }

    /// <summary>
    /// 쓰러지지도 않았는데 게임 오버 창이 불쑥 뜨고, 곧 화면이 깜깜해진다. 대화창과 유카리만 남는다.
    /// 창의 버튼은 눌리지 않게 막는다. 연출일 뿐이다.
    /// </summary>
    private IEnumerator Blackout()
    {
        SetDeadPanelButtonsInteractable(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);

        yield return new WaitForSecondsRealtime(0.4f);   // 창이 뜬 걸 알아챌 틈
        yield return dialog.Darken(true);
    }

    /// <summary>
    /// 유카리가 깜깜한 동안 버튼을 만들어 둔다. 그래서 다시 밝아질 때 창에는 이미 이어하기 버튼이 붙어 있다.
    /// 잠깐 보여 준 뒤 창을 닫고 대화를 잇는다.
    /// </summary>
    private IEnumerator RevealContinue()
    {
        if (continueButton != null) continueButton.gameObject.SetActive(true);

        yield return dialog.Darken(false);
        yield return new WaitForSecondsRealtime(continueRevealHold);

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        SetDeadPanelButtonsInteractable(true);
    }

    private void SetDeadPanelButtonsInteractable(bool on)
    {
        if (retryButton != null) retryButton.interactable = on;
        if (giveUpButton != null) giveUpButton.interactable = on;
        if (continueButton != null) continueButton.interactable = on;
    }

    // 카페에서 왔으면 이 씬만 다시 연다. 이 씬만 따로 플레이 중이면 그냥 다시 불러온다
    private void Retry()
    {
        if (BossInvitation.InBossScene)
        {
            BossInvitation.Retry();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    private void GiveUp() => BossInvitation.Return(false);

    // 에디터에서 배치 범위를 눈으로 확인한다.
    private void OnDrawGizmosSelected()
    {
        Vector2 center = (areaMin + areaMax) * 0.5f;
        Vector2 size = areaMax - areaMin;

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(center, size);
    }
}