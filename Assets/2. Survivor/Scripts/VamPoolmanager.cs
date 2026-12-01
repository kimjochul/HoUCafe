using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 프리팹별 오브젝트 창고. 탄이든 이펙트든 종류를 가리지 않는다.
///
/// Instantiate / Destroy 대신 Spawn / Despawn을 쓴다.
/// Despawn은 오브젝트를 파괴하지 않고 꺼서 창고에 넣고,
/// Spawn은 창고에 있으면 그걸 켜서 쓰고 없을 때만 새로 만든다.
///
/// 씬에 빈 GameObject로 하나 두면 된다. 깜빡하고 안 뒀어도
/// 처음 쓰이는 순간 알아서 생긴다. 인스펙터에 끼울 건 없다.
///
/// 만든 오브젝트는 전부 이 오브젝트의 자식으로 둔다. 하이어라키가 탄으로 뒤덮이지 않게.
/// 이 오브젝트는 (0,0,0)에 회전·크기 기본값으로 둘 것. 자식은 부모를 따라 움직인다.
///
/// 종료 중에는 Instance가 null을 돌려준다. 호출부는 전부 ?. 로 받는다.
/// </summary>
public class VamPoolManager : MonoBehaviour
{
    private static VamPoolManager _instance;

    // 플레이가 끝나는 중인지. 이때 GameObject를 새로 만들면
    // "Assertion failed: t.GetParent() == nullptr"가 뜬다.
    private static bool _shuttingDown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _shuttingDown = false;
    }

    /// <summary>
    /// 씬에 없으면 그 자리에서 만든다. 탄이 안 사라지는 사고를 막기 위해서다.
    /// 단, 플레이가 끝나는 중이면 만들지 않고 null을 돌려준다.
    /// </summary>
    public static VamPoolManager Instance
    {
        get
        {
            if (_instance != null) return _instance;
            if (_shuttingDown) return null;

            _instance = FindAnyObjectByType<VamPoolManager>();
            if (_instance != null) return _instance;

            _instance = new GameObject("[VamPoolManager]").AddComponent<VamPoolManager>();
            return _instance;
        }
    }

    // 프리팹 → 꺼져서 대기 중인 오브젝트들
    private readonly Dictionary<GameObject, Stack<GameObject>> _idle =
        new Dictionary<GameObject, Stack<GameObject>>();

    // 꺼낸 오브젝트 → 어느 프리팹에서 나왔는지. 돌려받을 때 어디로 넣을지 알아야 한다.
    private readonly Dictionary<GameObject, GameObject> _origin =
        new Dictionary<GameObject, GameObject>();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    // 에디터에서 정지를 누르거나 빌드가 종료될 때 가장 먼저 불린다
    private void OnApplicationQuit() => _shuttingDown = true;

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            Debug.LogError("[VamPoolManager] 프리팹이 비어 있다.", this);
            return null;
        }

        if (!_idle.TryGetValue(prefab, out Stack<GameObject> idle))
        {
            idle = new Stack<GameObject>();
            _idle[prefab] = idle;
        }

        GameObject instance = null;

        // 씬 전환 등으로 파괴된 게 섞여 있을 수 있으니 살아 있는 걸 찾을 때까지 버린다
        while (idle.Count > 0 && instance == null)
            instance = idle.Pop();

        if (instance == null)
        {
            // 월드 좌표 그대로 이 아래 자식으로 만든다
            instance = Instantiate(prefab, position, rotation, transform);
            _origin[instance] = prefab;
            return instance;
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        instance.SetActive(true);

        return instance;
    }

    /// <summary>다 쓴 오브젝트를 꺼서 창고에 넣는다. 창고에서 나온 게 아니면 그냥 파괴한다.</summary>
    public void Despawn(GameObject instance)
    {
        if (instance == null) return;

        // 이미 꺼져 있으면 창고에 들어가 있다는 뜻. 두 번 넣으면 같은 놈이 두 번 나온다.
        if (!instance.activeSelf) return;

        if (!_origin.TryGetValue(instance, out GameObject prefab))
        {
            Destroy(instance);
            return;
        }

        instance.SetActive(false);
        _idle[prefab].Push(instance);
    }
}