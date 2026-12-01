using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 느려질 수 있는 쪽(플레이어)이 구현한다.
/// 장판이 여러 개 겹쳐도 효과가 곱해지지 않도록, 받는 쪽이 출처별로 배율을 들고 있다가
/// 그중 가장 작은 값 하나만 쓰면 된다.
/// </summary>
public interface ISlowable
{
    void AddSlow(Object source, float multiplier);
    void RemoveSlow(Object source);
}

/// <summary>
/// 코가사가 까는 감속 장판. 대미지는 없고, 위에 있는 동안 이동 속도만 줄인다.
/// lifetime이 지나면 풀로 돌아간다.
///
/// 프리팹 준비: 스프라이트 + Collider2D(Is Trigger 체크). 장판 크기는 프리팹 스케일로 정한다.
/// 트리거 판정에는 한쪽에 Rigidbody2D가 있어야 하는데, 플레이어에게 이미 있으면 장판에는 필요 없다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SlowZone : MonoBehaviour
{
    // 깔려 있는 장판 전부. 보스가 죽거나 꺼질 때 한 번에 치우려고 들고 있다.
    private static readonly HashSet<SlowZone> Active = new HashSet<SlowZone>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActive() => Active.Clear();

    [Tooltip("위에 있는 동안의 이동 속도 배율. 0.5면 절반.")]
    [SerializeField] private float multiplier = 0.5f;

    [SerializeField] private float lifetime = 5f;

    private readonly HashSet<ISlowable> _inside = new HashSet<ISlowable>();
    private float _expireTime;

    /// <summary>풀에서 꺼낸 직후에 부른다. 안 부르면 프리팹에 적힌 값으로 돈다.</summary>
    public void Init(float slowMultiplier, float zoneLifetime)
    {
        multiplier = slowMultiplier;
        lifetime = zoneLifetime;
        _expireTime = Time.time + lifetime;
    }

    /// <summary>깔려 있는 장판을 전부 치운다.</summary>
    public static void ClearAll()
    {
        // 치우는 도중에 OnDisable이 Active를 건드리므로 복사본을 돌린다
        SlowZone[] zones = new SlowZone[Active.Count];
        Active.CopyTo(zones);

        foreach (SlowZone zone in zones)
            if (zone != null) zone.Release();
    }

    // 풀에서 다시 나올 때마다 시계를 새로 건다
    private void OnEnable()
    {
        Active.Add(this);
        _expireTime = Time.time + lifetime;
    }

    private void Update()
    {
        if (Time.time >= _expireTime) Release();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 플레이어 콜라이더가 자식 오브젝트에 붙어 있어도 찾을 수 있게 부모까지 본다
        ISlowable target = other.GetComponentInParent<ISlowable>();
        if (target == null) return;

        if (_inside.Add(target)) target.AddSlow(this, multiplier);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        ISlowable target = other.GetComponentInParent<ISlowable>();
        if (target == null) return;

        if (_inside.Remove(target)) target.RemoveSlow(this);
    }

    // 플레이어가 장판 위에 선 채로 장판이 사라지면 Exit가 안 올 수 있다.
    // 그러면 영원히 느려지므로, 사라질 때 들고 있던 대상을 직접 풀어 준다.
    // Exit가 따로 와도 _inside에서 이미 빠져 있으니 두 번 풀리지 않는다.
    private void OnDisable()
    {
        Active.Remove(this);

        foreach (ISlowable target in _inside)
        {
            // 플레이어 오브젝트가 먼저 파괴됐으면 건너뛴다
            if (target is Object obj && obj == null) continue;

            target.RemoveSlow(this);
        }

        _inside.Clear();
    }

    private void Release()
    {
        if (!gameObject.activeInHierarchy) return;

        if (VamPoolManager.Instance != null) VamPoolManager.Instance.Despawn(gameObject);
        else Destroy(gameObject);
    }
}