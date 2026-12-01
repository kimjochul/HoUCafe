using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 일정 간격으로 오브젝트를 생성해 가로로 흘려보냅니다.
/// 이 게임오브젝트가 켜져 있는 동안만 생성하므로,
/// YoumuPattern의 PatternStep.obj에 넣으면 그 단계 동안만 탄이 나옵니다.
/// </summary>
public class LineSpawner : MonoBehaviour
{
    [Header("생성할 오브젝트")]
    [Tooltip("생성할 프리팹. 씬에 있는 오브젝트를 넣어도 되지만 프리팹으로 만들어 두는 편이 안전합니다.")]
    public GameObject prefab;

    [Header("위치")]
    [Tooltip("생성될 x좌표. 이 스포너를 원점으로 하는 로컬 좌표입니다.")]
    public float spawnX = 10f;

    [Tooltip("이 x좌표에 도달하면 비활성화됩니다. 이 스포너를 원점으로 하는 로컬 좌표입니다.\nSpawn X보다 크게 잡으면 왼쪽에서 오른쪽으로 흐릅니다.")]
    public float despawnX = -10f;

    [Tooltip("생성될 y좌표 후보. 이 중 하나가 무작위로 선택됩니다. 이 스포너 기준 로컬 좌표입니다.")]
    public float[] spawnYPositions = { 0.7f, -0.5f, -1.7f };

    [Header("타이밍")]
    [Tooltip("이동 속도 (유닛/초).")]
    public float moveSpeed = 5f;

    [Tooltip("생성 간격(초). 몇 초마다 한 줄씩 내보낼지입니다.")]
    public float spawnDuration = 0.5f;

    [Tooltip("몇 초 동안 생성할지(초). 20이면 20초 동안 계속 뽑아냅니다.\n이 시간이 끝나면 생성만 멈추고, 이미 나간 탄이 전부 화면 밖으로 빠져나간 뒤에 스스로 꺼집니다.\n0으로 두면 꺼질 때까지 무제한으로 생성합니다.")]
    [Min(0f)] public float spawnTime = 0f;

    [Tooltip("체크하면 켜지자마자 첫 번째를 생성합니다.\n해제하면 Spawn Duration만큼 기다린 뒤 첫 생성이 나옵니다.")]
    public bool spawnImmediately = true;
    
    [Tooltip("한 번에 몇 줄에서 동시에 생성할지. 3줄 중 2줄이면 2.\nY 후보 개수보다 크면 전부 나옵니다.")]
    [Min(1)] public int spawnCount = 2;

    [Tooltip("체크하면 직전과 완전히 똑같은 조합이 연속으로 나오지 않습니다.")]
    public bool avoidSameCombo = true;
    
    // 재사용 풀. 꺼져 있는 놈이 있으면 새로 만들지 않고 다시 씁니다.
    private readonly List<GameObject> pool = new List<GameObject>();

    // 직전에 뽑은 줄 인덱스 (조합 중복 방지용)
    private readonly List<int> lastPick = new List<int>();

    // 뽑기용 임시 리스트
    private readonly List<int> candidates = new List<int>();
    
    private void OnEnable()
    {
        StartCoroutine(SpawnLoop());
    }

    /// <summary>
    /// 이 스포너가 꺼질 때 날아다니던 탄들을 전부 확실히 꺼둡니다.
    /// 부모가 꺼지면 자식은 화면에서 사라지지만 activeSelf는 true로 남아 있어서,
    /// 그냥 두면 다음에 켤 때 멈춰 있던 그 자리에서 그대로 되살아납니다.
    /// (풀 재사용 판정도 activeSelf를 보기 때문에 여기서 꺼줘야 다시 쓸 수 있습니다.)
    /// </summary>
    private void OnDisable()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null)
                pool[i].SetActive(false);
        }
    }

    private IEnumerator SpawnLoop()
    {
        if (prefab == null)
        {
            Debug.LogWarning("[LineSpawner] Prefab이 비어 있습니다.", this);
            yield break;
        }

        if (!spawnImmediately)
            yield return new WaitForSeconds(spawnDuration);

        // spawnTime이 0이면 무제한, 아니면 그 시간 동안만 생성
        float endTime = Time.time + spawnTime;

        while (spawnTime <= 0f || Time.time < endTime)
        {
            SpawnOne();
            yield return new WaitForSeconds(spawnDuration);
        }

        // 생성은 끝났지만 아직 날아가는 중인 탄이 있으므로 전부 빠져나갈 때까지 기다린다
        while (AnyAlive())
            yield return null;

        // 남은 게 없으니 스스로 꺼진다
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 아직 살아서 날아가고 있는 오브젝트가 하나라도 있는지.
    /// </summary>
    private bool AnyAlive()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].activeSelf)
                return true;
        }
        return false;
    }

    private void SpawnOne()
    {
        if (spawnYPositions == null || spawnYPositions.Length == 0)
        {
            Debug.LogWarning("[LineSpawner] Spawn Y Positions가 비어 있습니다.", this);
            return;
        }

        PickLines();

        for (int i = 0; i < candidates.Count; i++)
            SpawnAt(spawnYPositions[candidates[i]]);

        lastPick.Clear();
        lastPick.AddRange(candidates);
    }

    /// <summary>
    /// Y 후보 중 spawnCount개를 중복 없이 뽑아 candidates에 담습니다.
    /// </summary>
    private void PickLines()
    {
        int lineCount = spawnYPositions.Length;
        int take = Mathf.Clamp(spawnCount, 1, lineCount);

        // 같은 조합이 연속으로 나오면 최대 몇 번까지 다시 뽑을지
        int retry = (avoidSameCombo && lastPick.Count == take && take < lineCount) ? 8 : 0;

        do
        {
            candidates.Clear();
            for (int i = 0; i < lineCount; i++) candidates.Add(i);

            // 앞쪽 take개만 셔플해서 뽑는다
            for (int i = 0; i < take; i++)
            {
                int j = Random.Range(i, lineCount);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            candidates.RemoveRange(take, lineCount - take);

            retry--;
        }
        while (retry >= 0 && IsSameAsLast());

        candidates.Sort();   // 위에서부터 순서대로 생성 (선택 사항)
    }

    private bool IsSameAsLast()
    {
        if (lastPick.Count != candidates.Count) return false;

        for (int i = 0; i < candidates.Count; i++)
            if (!lastPick.Contains(candidates[i])) return false;

        return true;
    }

    /// <summary>
    /// 지정한 y좌표에 하나 생성합니다.
    /// </summary>
    private void SpawnAt(float y)
    {
        GameObject obj = GetFromPool();

        LineMover mover = obj.GetComponent<LineMover>();
        if (mover == null) mover = obj.AddComponent<LineMover>();

        // 위치는 켜고 난 뒤에 Setup에서 잡는다.
        // 꺼져 있는 동안 트랜스폼만 옮기면 리지드바디가 이전 위치로 되돌려버린다.
        obj.SetActive(true);

        // 부모 기준(로컬) 좌표로 배치해야 부모의 X 스케일 반전이 그대로 적용된다
        mover.Setup(moveSpeed, despawnX, new Vector3(spawnX, y, 0f));
    }

    /// <summary>
    /// 꺼져 있는 오브젝트를 재사용하고, 없으면 새로 만듭니다.
    /// </summary>
    private GameObject GetFromPool()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].activeSelf)
                return pool[i];
        }

        // 이 스포너의 자식으로 생성한다
        GameObject created = Instantiate(prefab, transform);
        created.SetActive(false);
        pool.Add(created);
        return created;
    }

    private void OnDrawGizmosSelected()
    {
        if (spawnYPositions == null) return;

        // 생성 좌표가 로컬 기준이므로 기즈모도 스포너 기준으로 그린다
        Gizmos.matrix = transform.localToWorldMatrix;

        for (int i = 0; i < spawnYPositions.Length; i++)
        {
            float y = spawnYPositions[i];
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(new Vector3(spawnX, y, 0f), new Vector3(despawnX, y, 0f));
            Gizmos.DrawWireSphere(new Vector3(spawnX, y, 0f), 0.15f);
        }

        Gizmos.matrix = Matrix4x4.identity;
    }
}