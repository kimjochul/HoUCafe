using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class FanManager : MonoBehaviour
{
    public static FanManager Instance;
    
    public List<Chair> chairs = new List<Chair>();
    
    [Header("소환 위치")]
    [Tooltip("손님이 붙는 부모. 아래 경로 좌표는 모두 이 오브젝트 기준 로컬 좌표다.")]
    public Transform fanSpawner;

    [Header("이동 경로 (fanSpawner 기준 로컬 좌표)")]
    [Tooltip("세로 통로의 X. 왼쪽, 가운데, 오른쪽.")]
    public float[] laneXs = { -1.8f, -1f, -0.1f };

    [Tooltip("테이블 줄의 Y. 위, 가운데, 아래. Unity는 위로 갈수록 +다.")]
    public float[] rowYs = { 0.3f, -0.2f, -0.7f };

    [Tooltip("입구. 손님이 여기서 생기고, 나갈 때 여기까지 걸어와서 사라진다.")]
    public Vector2 doorPoint = new Vector2(-1.5f, -1.5f);

    [Tooltip("출발점(OPEN 팻말 위). 입구에서 여기까지 올라온 뒤, 이 Y의 줄을 따라 가로로 움직인다.")]
    public Vector2 startPoint = new Vector2(-1.5f, -0.7f);

    [Tooltip("의자에서 앉는 자리까지 가로로 떨어진 거리. 왼쪽 의자는 -, 오른쪽 의자는 +로 붙는다.")]
    public float seatOffsetX = 0.22f;
    
    [Header("팬 종류")]
    public GameObject normalFanPrefab;
    public GameObject moeFanPrefab;
    public GameObject trollFanPrefab;
    public GameObject richFanPrefab;

    [Header("팬 종류 확률 (채팅 손님은 이 확률로 정한다. 합이 100일 필요는 없다)")]
    [Min(0)] public float normalWeight = 60f;
    [Min(0)] public float moeWeight = 15f;
    [Min(0)] public float richWeight = 15f;
    [Min(0)] public float trollWeight = 10f;
    
    [Header("보스몹")]
    public GameObject yuyukoPrefab;

    [Header("테스트용 자동 손님")]
    [Tooltip("켜면 채팅 없이도 예전처럼 손님이 일정 시간마다 온다(방송 없이 테스트할 때). 평소에는 끈다.")]
    public bool autoSpawnForTest = false;

    [Header("Spawn Settings")]
    public float maxSpawnTime = 15f; 
    public float minSpawnTime = 4f;  
    public float targetReputation = 400f; 
    public float safeSpawnBuffer = 105f; 

    private Coroutine _spawnCoroutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    // 손님은 치지직 채팅으로만 온다. 자동 손님은 테스트할 때만
    public void StartSpawning()
    {
        if (_spawnCoroutine != null) 
            StopCoroutine(_spawnCoroutine);

        if (!autoSpawnForTest) return;
        _spawnCoroutine = StartCoroutine(AutoSpawnRoutine());
    }

    // ───────────────────────── 최대 손님 ─────────────────────────

    /// <summary>가게 안 손님 수(자리를 맡은 손님. 나가는 중인 손님과 유유코는 빼고).</summary>
    public int GuestsInside
    {
        get
        {
            int count = 0;
            foreach (Chair chair in chairs)
                if (chair != null && chair.currentFan != null && !(chair.currentFan is Yuyuko)) count++;
            return count;
        }
    }

    /// <summary>지금 명성(별)으로 가게 안에 있을 수 있는 최대 손님 수. 의자 수가 상한.</summary>
    public int MaxGuests
    {
        get
        {
            CafeRules rules = DayManager.Rules;
            int reputation = SaveManager.Instance != null ? SaveManager.Instance.Reputation : 0;
            return Mathf.Min(rules.MaxGuests(rules.StarsOf(reputation)), chairs.Count);
        }
    }

    public bool IsFull => GuestsInside >= MaxGuests;

    /// <summary>확률(Weight)대로 손님 종류를 고른다. 프리팹이 비어 있는 종류는 안 나온다.</summary>
    public GameObject RandomFanPrefab()
    {
        GameObject[] prefabs = { normalFanPrefab, moeFanPrefab, richFanPrefab, trollFanPrefab };
        float[] weights = { normalWeight, moeWeight, richWeight, trollWeight };

        // 프리팹이 없거나 확률이 0 이하인 종류는 0으로 친다
        float total = 0f;
        for (int i = 0; i < prefabs.Length; i++)
        {
            if (prefabs[i] == null || weights[i] < 0f) weights[i] = 0f;
            total += weights[i];
        }
        if (total <= 0f) return normalFanPrefab;

        float pick = Random.value * total;
        for (int i = 0; i < prefabs.Length; i++)
        {
            if (weights[i] <= 0f) continue;
            if (pick < weights[i]) return prefabs[i];
            pick -= weights[i];
        }

        // Random.value가 딱 1이면 여기까지 온다. 확률이 있는 마지막 종류
        for (int i = prefabs.Length - 1; i >= 0; i--)
            if (weights[i] > 0f) return prefabs[i];
        return normalFanPrefab;
    }

    public void StopSpawning()
    {
        if (_spawnCoroutine != null)
        {
            StopCoroutine(_spawnCoroutine);
            _spawnCoroutine = null;
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // ★ 테스트용 입력 키 (원하는 손님 골라서 스폰). 에디터와 Development Build에서만 들어간다.
    // 정식 빌드에서 시청자 화면에 1~5를 누르면 손님·보스가 튀어나오지 않게 컴파일에서 뺀다
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.digit1Key.wasPressedThisFrame) SpawnAndMoveFans(normalFanPrefab);
        if (keyboard.digit2Key.wasPressedThisFrame) SpawnAndMoveFans(moeFanPrefab);
        if (keyboard.digit3Key.wasPressedThisFrame) SpawnAndMoveFans(trollFanPrefab);
        if (keyboard.digit4Key.wasPressedThisFrame) SpawnAndMoveFans(richFanPrefab);
        if (keyboard.digit5Key.wasPressedThisFrame) SpawnYuyuko();
    }
#endif

    public bool SpawnYuyuko()
    {
        if (Yuyuko.Current != null) return false;   
        if (GetRandomEmptyChair() == null) return false;

        SpawnAndMoveFans(yuyukoPrefab);                
        return true;
    }
    
    private float GetCurrentSpawnTime()
    {
        float currentRep = SaveManager.Instance.Reputation;
        float t = Mathf.Clamp01(currentRep / targetReputation);
        return Mathf.Lerp(maxSpawnTime, minSpawnTime, t);
    }

    private IEnumerator AutoSpawnRoutine()
    {
        while (true)
        {
            if (DayManager.Instance.CurrentTimer < safeSpawnBuffer)
            {
                yield return new WaitForSeconds(1f);
                continue;
            }

            float waitTime = GetCurrentSpawnTime();
            yield return new WaitForSeconds(waitTime);
            yield return new WaitUntil(() => !TimeStop.IsStopped);

            if (DayManager.Instance.CurrentTimer >= safeSpawnBuffer && GetRandomEmptyChair() != null)
            {
                // 종류는 확률대로(빈 값 전달)
                SpawnAndMoveFans();
            }
        }
    }
    
    /// <summary>
    /// 빈 의자에 손님을 하나 부른다. 부른 손님을 돌려준다(못 불렀으면 null).
    /// prefabToSpawn이 비어 있으면 종류는 확률대로. 영업 중이 아니거나 가게가 꽉 찼으면(최대 손님 수) 부르지 않는다. 유유코는 예외.
    /// orderIndex가 0 이상이면 그 레시피를 주문한다(채팅 손님). 아니면 열린 레시피 중 무작위.
    /// </summary>
    public FanBase SpawnAndMoveFans(GameObject prefabToSpawn = null, int orderIndex = -1)
    {
        bool isBoss = prefabToSpawn != null && prefabToSpawn == yuyukoPrefab;

        // 손님은 영업 중에만 들어온다(테스트 키, 채팅 모두). 그래야 판 돈이 전부 오늘 정산에 잡힌다. 유유코는 예외
        if (!isBoss && (DayManager.Instance == null || !DayManager.Instance.IsOpen)) return null;
        if (!isBoss && IsFull) return null;

        Chair emptyChair = GetRandomEmptyChair();
        if (emptyChair == null) return null;

        // 열린 레시피가 없으면 손님이 주문을 못 정해서 걷지 않고 그 자리에 서 있게 된다. 아예 부르지 않는다
        if (RecipeManager.Instance == null || !RecipeManager.Instance.HasOpenedRecipe())
        {
            Debug.LogWarning("[FanManager] 열린 레시피가 하나도 없어 손님을 부르지 않았다. RecipeManager의 Is Opened를 확인할 것.", this);
            return null;
        }

        emptyChair.isUsed = true;

        // 전달받은 프리팹이 없으면 확률대로
        if (prefabToSpawn == null) 
            prefabToSpawn = RandomFanPrefab();

        // 입구에서 생긴다
        GameObject fanObj = Instantiate(prefabToSpawn, fanSpawner);
        fanObj.transform.localPosition = Door;
        fanObj.transform.localScale = Vector3.one;
        
        FanBase fanBrain = fanObj.GetComponent<FanBase>();
        if (fanBrain != null)
        {
            fanBrain.forcedOrderIndex = orderIndex;
            fanBrain.SetupGuest(emptyChair); 
            GameStats.RecordGuest(fanBrain);   // 엔딩 기록
            
            // 낮에는 돈을 지갑에 넣지 않는다. 오늘 매출(DayManager)에만 쌓고, 영업이 끝날 때 정산으로 한 번에 받는다
            // 명성은 한 그릇당, 화난 손님당 정해진 만큼(DayManager의 규칙)
            fanBrain.OnPayCompleted += (amount) => 
            {
                int fameGained = DayManager.Rules.reputationPerSale;
                SaveManager.Instance.AddReputation(fameGained);
                DayManager.Instance.AddIncomeData(amount, fameGained);
            };

            fanBrain.OnAngryExited += (penalty) =>
            {
                int loss = DayManager.Rules.reputationLossPerAngry;
                SaveManager.Instance.AddReputation(-loss);
                Debug.Log($"[명성] {fanBrain.name}이(가) 화나서 나감: -{loss} (주문 {fanBrain.orderItem?.itemName}, 남은 명성 {SaveManager.Instance.Reputation})", fanBrain);
            };
            
            DayManager.Instance.AddGuestCount();

            fanBrain.OnAngryExited += (penalty) =>
            {
                DayManager.Instance.AddLeaveGuestCount();
            };
        }

        return fanBrain;
    }

    /// <summary>
    /// 보스 손님(코가사, 요우무)을 빈 의자에 부른다. 영업 중이 아니어도 온다(초대장을 받는 건 영업이 끝난 뒤다).
    /// 돈과 명성, 손님 수에는 잡히지 않는다(돈을 안 낸다). 빈 의자가 없거나 주문을 못 정하면 null.
    /// </summary>
    public BossVisitor SpawnVisitor(BossVisitor prefab)
    {
        if (prefab == null) return null;

        Chair emptyChair = GetRandomEmptyChair();
        if (emptyChair == null) return null;

        BossVisitor visitor = Instantiate(prefab, fanSpawner);
        visitor.transform.localPosition = Door;
        visitor.transform.localScale = Vector3.one;
        visitor.SetupGuest(emptyChair);

        // 주문을 못 정했으면(열린 레시피 없음) 걷지 않는다. 의자를 돌려주고 없던 일로
        if (visitor.StateMachine.CurrentState == null)
        {
            visitor.LeaveChair();
            Destroy(visitor.gameObject);
            return null;
        }

        return visitor;
    }

    // ───────────────────────── 이동 경로 ─────────────────────────
    // 대각선 없이 직각으로만 움직인다. 좌표는 모두 fanSpawner 기준 로컬.

    /// <summary>
    /// 의자까지 가는 경로. (입구에 있으면 출발점까지 올라와서) 아래 줄을 따라 가로 → 통로를 따라 세로 → 의자로 직선.
    /// 앉아 있던 손님이면 먼저 원래 의자의 통로로 나온다. 같은 통로면 아래 줄로 내려가지 않고 바로 세로로 간다.
    /// </summary>
    public List<Vector3> PathToSeat(FanBase fan, Chair chair)
    {
        var path = new List<Vector3>();
        Vector3 seat = SeatPosition(chair);
        Vector3 aisle = AisleOf(seat);

        Vector3 from;
        if (IsAt(fan.transform.localPosition, Door))
        {
            path.Add(Start);   // 방금 생긴 손님: 입구에서 출발점까지 먼저 올라온다
            from = Start;
        }
        else
        {
            from = StepOutOfSeat(fan, path);
        }

        if (!Same(from.x, aisle.x))
        {
            if (!Same(from.y, startPoint.y)) path.Add(new Vector3(from.x, startPoint.y, 0f)); // 아래 줄로 내려가서
            path.Add(new Vector3(aisle.x, startPoint.y, 0f));                                   // 가로로 통로까지
        }

        path.Add(aisle);   // 통로를 따라 그 줄까지
        path.Add(seat);    // 의자로 직선

        fan.seatAisle = aisle;
        return path;
    }

    /// <summary>나가는 경로. 통로로 나와 → 아래 줄로 내려가 → 출발점 → 입구.</summary>
    public List<Vector3> PathToExit(FanBase fan)
    {
        var path = new List<Vector3>();
        Vector3 from = StepOutOfSeat(fan, path);

        if (!Same(from.y, startPoint.y)) path.Add(new Vector3(from.x, startPoint.y, 0f));
        path.Add(Start);
        path.Add(Door);
        return path;
    }

    /// <summary>의자에 앉는 자리. 의자 위치에서 왼쪽 의자는 왼쪽으로, 오른쪽 의자는 오른쪽으로 seatOffsetX만큼.</summary>
    public Vector3 SeatPosition(Chair chair)
    {
        Vector3 local = fanSpawner.InverseTransformPoint(chair.transform.position);
        local.x += chair.isLeft ? -seatOffsetX : seatOffsetX;
        local.z = 0f;
        return local;
    }

    /// <summary>그 자리에서 가장 가까운 통로 X와 줄 Y가 만나는 지점(9개 중 하나).</summary>
    public Vector3 AisleOf(Vector3 seat) => new Vector3(Nearest(laneXs, seat.x), Nearest(rowYs, seat.y), 0f);

    // 앉아 있으면 의자의 통로 지점으로 나오는 걸 경로에 넣는다. 걷던 중(통로도 아래 줄도 아닌 곳)이면 가장 가까운 통로로.
    // 돌려주는 값은 그다음 이동의 출발 위치
    private Vector3 StepOutOfSeat(FanBase fan, List<Vector3> path)
    {
        Vector3 here = fan.transform.localPosition;

        Vector3 aisle;
        if (fan.isSeated) aisle = fan.seatAisle;
        else if (!IsOnLane(here.x) && !Same(here.y, startPoint.y)) aisle = AisleOf(here);
        else return here;

        path.Add(aisle);
        return aisle;
    }

    private Vector3 Door => new Vector3(doorPoint.x, doorPoint.y, 0f);
    private Vector3 Start => new Vector3(startPoint.x, startPoint.y, 0f);
    private static bool IsAt(Vector3 a, Vector3 b) => Same(a.x, b.x) && Same(a.y, b.y);

    private bool IsOnLane(float x)
    {
        foreach (float laneX in laneXs)
            if (Same(laneX, x)) return true;
        return false;
    }

    private static float Nearest(float[] values, float target)
    {
        float best = target, bestDistance = float.MaxValue;
        foreach (float value in values)
        {
            float distance = Mathf.Abs(value - target);
            if (distance < bestDistance) { bestDistance = distance; best = value; }
        }
        return best;
    }

    private static bool Same(float a, float b) => Mathf.Abs(a - b) < 0.001f;

    // 씬 뷰에서 FanManager를 고르면 통로 지점 9개(노랑), 출발점(초록), 각 의자에서 쓸 통로(하늘색 선)가 보인다.
    // 좌표가 맞는지 플레이 전에 눈으로 확인하는 용도
    private void OnDrawGizmosSelected()
    {
        if (fanSpawner == null) return;

        Gizmos.matrix = fanSpawner.localToWorldMatrix;
        const float size = 0.06f;

        Gizmos.color = Color.yellow;
        foreach (float x in laneXs)
            foreach (float y in rowYs)
                Gizmos.DrawWireSphere(new Vector3(x, y, 0f), size);

        Gizmos.color = Color.green;
        Gizmos.DrawSphere(Start, size);
        Gizmos.DrawLine(Door, Start);
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(Door, size);

        Gizmos.color = Color.cyan;
        foreach (Chair chair in chairs)
        {
            if (chair == null) continue;
            Vector3 seat = SeatPosition(chair);
            Gizmos.DrawLine(seat, AisleOf(seat));
            Gizmos.DrawWireCube(seat, Vector3.one * size);
        }
    }

    /// <summary>
    /// 빈 의자 중 하나를 고르게 무작위로 고른다. 없으면 null.
    /// 유유코는 빈 의자가 날 때까지 매 프레임 이걸 부르므로, 빈 의자 목록(List)을 새로 만들지 않고
    /// 한 번 훑으면서 고른다(저수지 샘플링: k번째 빈 의자를 1/k 확률로 바꿔 든다 → 모든 빈 의자가 같은 확률).
    /// </summary>
    public Chair GetRandomEmptyChair()
    {
        Chair picked = null;
        int emptyCount = 0;

        foreach (Chair chair in chairs)
        {
            if (chair == null || chair.isUsed || chair.isBroken) continue;

            emptyCount++;
            if (Random.Range(0, emptyCount) == 0) picked = chair;
        }

        return picked;
    }
}