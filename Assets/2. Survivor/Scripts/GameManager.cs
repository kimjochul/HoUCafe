using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 진행 전체를 맡는다.
///
/// 시작 대화
/// → [ 상자 깔기 → 다 부수면 보스가 세워진 채로 등장 + 대화 → 대화 끝나면 보스 가동
///     → 보스 체력 0(붙잡힘) → 대화 → 보스 사라짐 ] × 스테이지 수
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

    [Tooltip("죽고 나서 창이 뜰 때까지(실제 초). 죽는 애니메이션(Hou_Dead) 길이에 맞춘다.")]
    [SerializeField] private float gameOverDelay = 1.5f;

    [Header("대화")]
    [Tooltip("대사는 전부 이쪽에 적는다. 여기서는 언제 말할지만 정한다.")]
    [SerializeField] private VamDialogManager dialog;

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

    [Tooltip("보스가 나오는 자리. 플레이어 기준.")]
    [SerializeField] private Vector2 bossSpawnOffset = new Vector2(0f, 5f);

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
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (retryButton != null) retryButton.onClick.AddListener(Retry);
        if (giveUpButton != null) giveUpButton.onClick.AddListener(GiveUp);

        StartCoroutine(RunGame());
    }

    // ───────────────────────── 진행 ─────────────────────────

    private IEnumerator RunGame()
    {
        // 스테이지 구성이 이쪽에 있으니 없으면 진행할 수가 없다
        if (stageManager == null)
        {
            Debug.LogError("[GameManager] stageManager가 비어 있다. 스테이지를 진행할 수 없다.", this);
            yield break;
        }

        if (dialog != null) yield return dialog.PlayIntro();

        for (int i = 0; i < stageManager.StageCount; i++)
        {
            if (IsGameOver) yield break;

            StageSetup setup = stageManager.GetSetup(i);

            // 0. 이 스테이지 전용 기믹을 돌린다. 뭐가 도는지는 StageManager만 안다.
            stageManager.Begin(i);

            // 1. 상자를 깔고 다 부술 때까지 기다린다
            SpawnBoxes(setup);
            yield return new WaitUntil(() => _boxes.Count == 0 || IsGameOver);
            if (IsGameOver) yield break;

            // 2. 돌아다니던 잡몹을 거둔다.
            Mob.ClearAll();

            // 3. 보스를 세워 둔 채로 띄우고, 그 앞에서 대화한다
            SpawnBoss(setup.bossPrefab);
            if (dialog != null) yield return dialog.PlayBossStart(i + 1);
            if (IsGameOver) yield break;

            // 4. 대화가 끝나면 보스를 풀어준다
            if (_boss != null)
            {
                SetBossFrozen(_boss, false);

                yield return new WaitUntil(() => !_bossAlive || IsGameOver);
                if (IsGameOver) yield break;
            }

            // 5. 보스를 잡은 뒤 대화. 보스는 붙잡힌 채 그 자리에 세워 둔다.
            //    닿아서 피가 까이거나 스크립트가 움직이면 안 되니 대사 동안처럼 멈춘다.
            SetBossFrozen(_boss, true);
            if (dialog != null) yield return dialog.PlayBossEnd(i + 1);

            // 6. 대화가 끝나면 잡히는 이펙트의 끝(Catch End)을 보여 주고 사라진다
            yield return VanishBoss();
            ClearBoss();

            // 7. 스테이지 전용 기믹을 거둔다
            stageManager.End();
        }

        // 마지막 보스의 Boss End 대화까지 끝났다. 클리어하고 카페로
        Debug.Log("[GameManager] 모든 스테이지를 마쳤다.", this);
        BossInvitation.Return(true);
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
            candidate = new Vector2(
                UnityEngine.Random.Range(areaMin.x, areaMax.x),
                UnityEngine.Random.Range(areaMin.y, areaMax.y));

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

    /// <summary>보스를 멈춰 세운 채로 띄운다. 프리팹이 비어 있으면 보스전을 건너뛴다.</summary>
    private void SpawnBoss(GameObject prefab)
    {
        ClearBoss();

        if (prefab == null) return;

        Vector2 origin = player != null ? (Vector2)player.position : Vector2.zero;
        _boss = Instantiate(prefab, origin + bossSpawnOffset, Quaternion.identity);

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
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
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