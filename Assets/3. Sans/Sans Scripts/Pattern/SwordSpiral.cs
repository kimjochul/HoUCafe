using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 원점에서 여러 방향으로 칼을 뿜어낸다.
/// 이 오브젝트가 회전하면서 발사 각도가 조금씩 돌아가고,
/// 발사된 칼은 부모를 떠나 그 순간의 방향으로 직진한다. (전체 모양은 나선)
/// </summary>
public class SwordSpiral : MonoBehaviour
{
    [Header("칼")]
    [Tooltip("위(+Y)를 보고 있는 칼 프리팹.")]
    public GameObject swordPrefab;

    [Tooltip("한 번에 몇 갈래로 뻗을지. 4면 십자 모양입니다.")]
    [Min(1)] public int branchCount = 4;

    [Tooltip("첫 갈래의 각도(도). 0이면 위쪽부터 시작합니다.")]
    public float startAngle = 0f;

    [Header("이동")]
    [Tooltip("칼이 뻗어나가는 속도 (유닛/초).")]
    public float moveSpeed = 5f;

    [Tooltip("발사 지점에서 이 거리만큼 멀어지면 사라집니다.")]
    public float despawnDistance = 15f;

    [Header("발사")]
    [Tooltip("몇 초마다 한 세트씩 발사할지.")]
    [Min(0.01f)] public float fireInterval = 0.5f;

    [Tooltip("체크하면 켜지자마자 첫 세트를 발사합니다.")]
    public bool fireImmediately = true;

    [Header("회전")]
    [Tooltip("발사 각도가 도는 속도 (도/초). 음수면 반대 방향으로 돕니다.\n0이면 매번 같은 방향으로만 나갑니다.")]
    public float rotateSpeed = 30f;

    // 발사된 칼들을 담아둘 곳. 이 오브젝트가 아니라 바깥이어야
    // 이 오브젝트를 꺼도 칼이 함께 사라지지 않는다.
    private Transform container;

    // 재사용 풀
    private readonly List<GameObject> pool = new List<GameObject>();

    // 현재 발사 각도
    private float currentAngle;

    private void Awake()
    {
        // 칼을 담을 컨테이너를 씬 최상위에 하나 만든다
        GameObject go = new GameObject($"{name}_Swords");
        container = go.transform;
    }

    private void OnEnable()
    {
        currentAngle = 0f;
        StartCoroutine(FireLoop());
    }

    // OnDisable은 두지 않는다.
    // 이 오브젝트가 꺼지면 코루틴은 유니티가 알아서 멈추므로 발사는 중단되고,
    // 이미 나간 칼은 각자 despawnDistance에 도달하면 스스로 꺼진다.

    private void OnDestroy()
    {
        if (container != null) Destroy(container.gameObject);
    }

    private void Update()
    {
        // 발사 각도만 돌린다. 이미 나간 칼에는 영향이 없다.
        currentAngle += rotateSpeed * Time.deltaTime;
    }

    private IEnumerator FireLoop()
    {
        if (swordPrefab == null)
        {
            Debug.LogWarning("[SwordSpiral] Sword Prefab이 비어 있습니다.", this);
            yield break;
        }

        if (!fireImmediately)
            yield return new WaitForSeconds(fireInterval);

        while (true)
        {
            FireOnce();
            yield return new WaitForSeconds(fireInterval);
        }
    }

    /// <summary>한 세트(branchCount개)를 동시에 발사한다.</summary>
    private void FireOnce()
    {
        float step = 360f / branchCount;

        for (int i = 0; i < branchCount; i++)
        {
            GameObject sword = GetFromPool();

            float angle = startAngle + currentAngle + step * i;

            // 발사 지점은 이 오브젝트의 현재 위치(월드)
            sword.transform.SetPositionAndRotation(transform.position, Quaternion.Euler(0f, 0f, angle));
            sword.SetActive(true);

            SwordMover mover = sword.GetComponent<SwordMover>();
            if (mover == null) mover = sword.AddComponent<SwordMover>();

            mover.Setup(moveSpeed, despawnDistance);
        }
    }

    private GameObject GetFromPool()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].activeSelf)
                return pool[i];
        }

        // 이 오브젝트가 아니라 컨테이너의 자식으로 만든다
        GameObject created = Instantiate(swordPrefab, container);
        created.SetActive(false);
        pool.Add(created);
        return created;
    }

    /// <summary>
    /// 칼 하나의 전진 로직. SwordSpiral이 생성할 때 자동으로 붙이므로
    /// 프리팹에 직접 붙일 필요는 없다.
    /// </summary>
    public class SwordMover : MonoBehaviour
    {
        private float speed = 5f;
        private float despawnDistance = 15f;
        private Vector3 startPos;
        private Vector3 direction;

        public void Setup(float moveSpeed, float distance)
        {
            speed = moveSpeed;
            despawnDistance = distance;

            startPos = transform.position;

            // 발사 순간의 방향을 붙잡아둔다. 이후 회전에 영향받지 않는다.
            direction = transform.up;
        }

        private void Update()
        {
            transform.position += direction * (speed * Time.deltaTime);

            if ((transform.position - startPos).sqrMagnitude >= despawnDistance * despawnDistance)
                gameObject.SetActive(false);
        }
    }
}