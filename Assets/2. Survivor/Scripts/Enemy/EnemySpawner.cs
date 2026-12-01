using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Serialization;
using Random = UnityEngine.Random;

/// <summary>
/// 맵에 배치되는 적 생성 상자. 프리팹에 이 스크립트와 Health만 붙이면 동작한다.
/// 플레이어가 공격해서 Health가 0이 되면 부서지고 더 이상 적이 나오지 않는다.
/// 부서진 상자는 풀로 돌아가고, 다음 스테이지에서 다시 꺼내 쓴다.
///
/// 부서지면 경험치 젬을 gemCount개 떨어뜨린다. 언제 부수든 받는 양은 같다.
/// </summary>
[RequireComponent(typeof(Health))]
public class EnemySpawner : MonoBehaviour
{
    [Header("내구도")]
    [SerializeField] private float maxHealth = 60f;

    [Header("스폰")]
    [Tooltip("씬에 상자를 직접 놓고 테스트할 때 쓰는 목록. " +
             "GameManager가 깐 상자는 스테이지 명단을 받아 쓰므로 이 값을 쓰지 않는다.")]
    [SerializeField] private Mob[] fallbackEnemies;

    [SerializeField] private float spawnInterval = 2f;

    [Tooltip("박스 주변 이 반경 안의 랜덤 위치에 스폰")]
    [SerializeField] private float spawnScatter = 0.8f;

    // [삭제] activationRange — 플레이어 거리와 무관하게 항상 스폰한다.
    // [삭제] aliveLimit — 마릿수 제한 없음.
    // [삭제] healthGrowthPerMinute / damageGrowthPerMinute — 적 스탯은 프리팹 값 고정.

    [Header("파괴 보상")]
    [Tooltip("부서질 때 떨어뜨릴 젬 프리팹. 비워 두면 아무것도 안 떨어뜨린다.")]
    [SerializeField] private ExpGem gemPrefab;

    [Tooltip("부서질 때 떨어뜨릴 젬 수. 젬 하나의 경험치는 젬 프리팹의 Amount가 정한다.")]
    [FormerlySerializedAs("expStock")]  // 예전 이름. 프리팹에 넣어 둔 값을 그대로 이어받는다
    [SerializeField] private int gemCount = 8;

    [Tooltip("젬이 흩어지는 반경. 0이면 한 점에 겹쳐 쌓인다.")]
    [SerializeField] private float gemScatter = 1f;

    private class Pooled
    {
        public ObjectPool<Mob> Pool;
        public Action<Mob> Release;
    }

    // 풀은 static. 박스가 여러 개여도 같은 프리팹은 풀 하나를 공유한다.
    private static readonly Dictionary<Mob, Pooled> Pools = new();

    // 젬이 주워지면 풀로 돌아간다. 떨어뜨릴 때마다 람다를 새로 만들지 않도록 한 번만 만든다.
    private static readonly Action<ExpGem> ReleaseGem =
        gem => { if (gem != null) VamPoolManager.Instance?.Despawn(gem.gameObject); };

    /// <summary>이 상자가 부서졌다. GameManager가 남은 상자 수를 센다.</summary>
    public event Action<EnemySpawner> OnBroken;

    private Health _health;
    private Mob[] _assigned;
    private float _nextSpawnTime;

    // [삭제] private int _aliveCount; — aliveLimit이 없어져 셀 이유가 없다.

    // 씬을 다시 시작하면 static 풀에 파괴된 오브젝트 참조가 남는다.
    // 도메인 리로드를 꺼둔 프로젝트에서도 안전하도록 초기화한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPools() => Pools.Clear();

    private void Awake()
    {
        _health = GetComponent<Health>();
        _health.OnDied += Die;
    }

    /// <summary>
    /// 이 상자가 내보낼 적. GameManager가 넘겨준 게 있으면 그걸, 없으면 인스펙터 기본값.
    /// 인스펙터 값을 런타임에 덮어쓰지 않는다. 덮어쓰면 디버깅할 때 보이는 값과 실제가 달라진다.
    /// </summary>
    private Mob[] SpawnList => _assigned ?? fallbackEnemies;

    /// <summary>
    /// GameManager가 상자를 깔면서 이 스테이지의 적 명단을 넘긴다.
    /// 풀에서 꺼낸 직후(OnEnable 다음)에 불린다. 첫 스폰은 그 뒤 Update라 제때 반영된다.
    /// </summary>
    public void SetEnemies(Mob[] prefabs)
    {
        if (prefabs == null || prefabs.Length == 0) return;

        _assigned = prefabs;
    }

    /// <summary>
    /// 상자는 스테이지마다 다시 깔리므로 풀에서 돌려쓴다.
    /// 새로 만들어졌을 때도, 풀에서 다시 꺼냈을 때도 여기를 지나니 이전 스테이지의 흔적을 지운다.
    /// </summary>
    private void OnEnable()
    {
        _health.SetMaxHealth(maxHealth);

        // 이전 스테이지 명단이 남아 있으면 안 된다. 이번 스테이지 명단은 꺼낸 직후 SetEnemies로 들어온다.
        _assigned = null;

        // 박스마다 첫 스폰을 흩어놓는다. 안 그러면 모든 박스가 같은 프레임에 동시에 뱉는다.
        _nextSpawnTime = Time.time + Random.value * spawnInterval;
    }

    // 풀로 돌아갈 때 구독자를 비운다. 이전 스테이지의 GameManager 구독이 남아
    // 다음에 꺼냈을 때 부서지면 상자 수를 두 번 깎는 일이 없게.
    private void OnDisable() => OnBroken = null;

    private void Update()
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.IsGameOver) return;

        // [삭제] 플레이어 거리 검사 블록.

        if (Time.time < _nextSpawnTime) return;
        if (SpawnList.Length == 0) return;

        _nextSpawnTime = Time.time + spawnInterval;
        Spawn(game.Player);
    }

    private void Spawn(Transform player)
    {
        Mob[] list = SpawnList;
        Mob prefab = list[Random.Range(0, list.Length)];

        Pooled pooled = GetPooled(prefab);
        Mob enemy = pooled.Pool.Get();

        Vector2 spawnPos = (Vector2)transform.position + Random.insideUnitCircle * spawnScatter;

        enemy.Init(spawnPos, player, pooled.Release);
    }

    private Pooled GetPooled(Mob prefab)
    {
        if (Pools.TryGetValue(prefab, out Pooled existing)) return existing;

        Pooled pooled = new Pooled();
        pooled.Pool = new ObjectPool<Mob>(
            createFunc: () => Instantiate(prefab),
            actionOnGet: enemy => enemy.gameObject.SetActive(true),
            actionOnRelease: enemy => enemy.gameObject.SetActive(false),
            
            actionOnDestroy: enemy =>
            {
                if (enemy != null) Destroy(enemy.gameObject);
            },

            defaultCapacity: 64,
            maxSize: 512);

        // 반납 콜백은 풀마다 한 번만 만들어 재사용 (스폰마다 클로저 할당 방지)
        pooled.Release = enemy => pooled.Pool.Release(enemy);

        Pools[prefab] = pooled;
        return pooled;
    }

    private void Die()
    {
        DropExpGems();

        OnBroken?.Invoke(this);

        // 다음 스테이지에서 다시 깔리니 부수지 않고 풀로 돌려보낸다
        Release(gameObject);
    }

    /// <summary>상자를 풀로 돌려보낸다. 풀이 이미 사라졌으면(씬이 내려가는 중) 그냥 지운다.</summary>
    public static void Release(GameObject box)
    {
        if (VamPoolManager.Instance != null) VamPoolManager.Instance.Despawn(box);
        else Destroy(box);
    }

    /// <summary>젬을 gemCount개 떨어뜨린다. 0이면 아무것도 안 나온다.</summary>
    private void DropExpGems()
    {
        if (gemPrefab == null || gemCount <= 0) return;

        Vector2 center = transform.position;

        for (int i = 0; i < gemCount; i++)
        {
            Vector2 position = center + Random.insideUnitCircle * gemScatter;

            GameObject spawned = VamPoolManager.Instance?.Spawn(
                gemPrefab.gameObject, position, Quaternion.identity);

            if (spawned == null) return;   // 플레이가 끝나는 중

            spawned.GetComponent<ExpGem>().Init(position, ReleaseGem);
        }
    }
}