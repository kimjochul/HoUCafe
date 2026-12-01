using UnityEngine;

/// <summary>
/// 테스트용 보스 소환기. 빈 GameObject에 붙이고, 버튼 OnClick에 Spawn()을 연결한다.
///
/// 보스만 띄운다. 경기장 벽과 카메라는 씬에 미리 깔려 있는 걸 쓴다.
/// 체력은 건드리지 않는다. 보스 프리팹에 설정된 값 그대로 나온다.
/// 보스 프리팹에 Health가 붙어 있으면 죽을 때 알아서 치운다.
/// </summary>
public class BossSpawnTester : MonoBehaviour
{
    [Tooltip("소환할 보스 프리팹.")]
    [SerializeField] private GameObject bossPrefab;

    [Tooltip("비우면 씬에서 VamPlayer를 찾아 쓴다.")]
    [SerializeField] private Transform player;

    [Tooltip("플레이어 기준 소환 위치.")]
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 3f);

    private static bool _quitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetQuitting() => _quitting = false;

    private void OnApplicationQuit() => _quitting = true;

    private GameObject _boss;
    private Health _bossHealth;

    /// <summary>버튼 OnClick에 연결한다.</summary>
    public void Spawn()
    {
        // 버튼이 제대로 연결됐는지부터 확인할 수 있게 무조건 한 줄 남긴다
        Debug.Log("[BossSpawnTester] Spawn() 호출됨", this);

        if (_boss != null)
        {
            Debug.Log("[BossSpawnTester] 이미 보스가 나와 있어서 무시했다", this);
            return;
        }

        if (bossPrefab == null)
        {
            Debug.LogError("[BossSpawnTester] bossPrefab이 비어 있다.", this);
            return;
        }

        Transform origin = ResolvePlayer();
        if (origin == null)
        {
            Debug.LogError("[BossSpawnTester] 플레이어를 찾지 못했다.", this);
            return;
        }

        Vector2 spawnPosition = (Vector2)origin.position + spawnOffset;

        _boss = Instantiate(bossPrefab, spawnPosition, Quaternion.identity);

        _bossHealth = _boss.GetComponent<Health>();
        if (_bossHealth != null)
        {
            _bossHealth.OnDied += HandleBossDied;
        }
        else
        {
            Debug.LogWarning("[BossSpawnTester] 보스 프리팹에 Health가 없다. 죽어도 정리가 안 된다.", this);
        }
    }

    // 대사가 없으니 잡으면 바로 끝낸다. VamBoss면 잡히는 이펙트를 끝까지 보여 주고 사라진다.
    private void HandleBossDied()
    {
        VamBoss vamBoss = _boss != null ? _boss.GetComponent<VamBoss>() : null;
        if (vamBoss != null)
        {
            _bossHealth.OnDied -= HandleBossDied;
            _bossHealth = null;
            _boss = null;

            StartCoroutine(vamBoss.Vanish());
            return;
        }

        Cleanup();
    }

    // 테스트 중 이 오브젝트를 끌 때 보스가 남지 않게 한다.
    private void OnDisable()
    {
        if (_boss == null) return;

        // 플레이 종료나 씬 언로드 중이면 유니티가 알아서 다 치운다.
        // 그 와중에 Destroy를 부르면 경고와 어서션만 쌓인다.
        // scene.isLoaded는 에디터 정지로는 false가 되지 않아 _quitting이 따로 필요하다.
        if (_quitting || !gameObject.scene.isLoaded) return;

        Cleanup();
    }

    private void Cleanup()
    {
        if (_bossHealth != null)
        {
            _bossHealth.OnDied -= HandleBossDied;
            _bossHealth = null;
        }

        if (_boss != null)
        {
            Destroy(_boss);
            _boss = null;
        }
    }

    private Transform ResolvePlayer()
    {
        if (player != null) return player;

        VamPlayer found = FindAnyObjectByType<VamPlayer>();
        if (found != null) player = found.transform;

        return player;
    }
}