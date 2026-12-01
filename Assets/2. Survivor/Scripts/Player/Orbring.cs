using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 음양옥 링. 개수에 맞춰 음양옥을 만들고 플레이어 주위를 돌린다.
/// 1개면 혼자, 2개면 180도, 3개면 120도 간격으로 균등하게 벌어진다.
///
/// 발사는 관여하지 않는다. 음양옥 각자가 Orb.cs로 알아서 쏜다.
/// 플레이어의 자식 오브젝트에 붙이고, 음양옥은 이 오브젝트의 자식으로 생성된다.
/// </summary>
public class OrbRing : MonoBehaviour
{
    [SerializeField] private PlayerStats stats;

    [Tooltip("Orb 컴포넌트가 붙은 음양옥 프리팹.")]
    [SerializeField] private Orb orbPrefab;

    [Tooltip("플레이어에서 음양옥까지 거리.")]
    [SerializeField] private float radius = 1.8f;

    [Tooltip("링이 도는 속도(초당 각도).")]
    [SerializeField] private float rotateSpeed = 90f;

    private readonly List<Orb> _orbs = new();
    private float _angle;

    private void OnEnable()
    {
        stats.OnOrbCountChanged += Rebuild;
        Rebuild();
    }

    private void OnDisable()
    {
        stats.OnOrbCountChanged -= Rebuild;
    }

    /// <summary>개수가 바뀔 때마다 음양옥을 더하거나 덜어낸다.</summary>
    private void Rebuild()
    {
        int want = Mathf.Max(0, stats.OrbCount);

        while (_orbs.Count > want)
        {
            int last = _orbs.Count - 1;
            if (_orbs[last] != null) Destroy(_orbs[last].gameObject);

            _orbs.RemoveAt(last);
        }

        while (_orbs.Count < want)
        {
            Orb orb = Instantiate(orbPrefab, transform);
            orb.Init(stats);
            _orbs.Add(orb);
        }

        Place();
    }

    private void Update()
    {
        if (_orbs.Count == 0) return;

        _angle += rotateSpeed * GameTime.PlayerDelta;   // 플레이어 쪽이라 시간 느리게에 안 느려진다
        Place();
    }

    /// <summary>개수에 맞춰 360도를 n등분해 배치한다.</summary>
    private void Place()
    {
        if (_orbs.Count == 0) return;

        float step = 360f / _orbs.Count;

        for (int i = 0; i < _orbs.Count; i++)
        {
            if (_orbs[i] == null) continue;

            float radians = (_angle + step * i) * Mathf.Deg2Rad;
            _orbs[i].transform.localPosition =
                new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * radius;
        }
    }
}