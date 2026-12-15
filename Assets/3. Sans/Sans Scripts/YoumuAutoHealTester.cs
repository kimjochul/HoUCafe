using UnityEngine;

/// <summary>
/// 테스트 전용: 플레이어 체력이 Heal At 이하(0 포함)로 떨어지면 그 자리에서 Refill To까지 채운다.
/// 죽지 않고 끝까지 진행해 보려고 넣었다. 씬 3의 [Test] Youmu 오브젝트에 붙어 있다. 다 쓰면 이 파일과 컴포넌트를 지운다.
/// 체력이 바뀌었다는 알림을 받는 순간 채우므로, 한 방에 0이 되는 공격도 쓰러지기 전에 채워진다.
/// </summary>
public class YoumuAutoHealTester : MonoBehaviour
{
    [Tooltip("체력이 이 값 이하가 되면 채운다.")]
    [Min(0)]
    [SerializeField] private int healAt = 1;

    [Tooltip("이 값까지 채운다.")]
    [Min(1)]
    [SerializeField] private int refillTo = 80;

    private SansPlayerStatus _status;

    private void Start()
    {
        _status = SansPlayerStatus.instance;
        if (_status != null) _status.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDestroy()
    {
        if (_status != null) _status.OnHealthChanged -= HandleHealthChanged;
    }

    private void HandleHealthChanged(int current, int max)
    {
        if (current <= healAt) _status.Heal(refillTo - current);
    }
}
