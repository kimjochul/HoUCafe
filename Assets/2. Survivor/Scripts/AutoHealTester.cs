using UnityEngine;

/// <summary>
/// 테스트 전용: 체력이 Heal At Hits칸(기본 1칸 = 반 칸)까지 깎이면 그 자리에서 최대치로 채운다.
/// 죽지 않고 끝까지 진행해 보려고 넣었다. 씬 2의 Test 오브젝트에 붙어 있다. 다 쓰면 이 파일과 컴포넌트를 지운다.
/// 한 방에 0칸이 되는 공격은 막지 못한다(반 칸씩 깎이니 실제로는 거의 없다).
/// </summary>
public class AutoHealTester : MonoBehaviour
{
    [Tooltip("남은 칸이 이 이하가 되면 채운다. 1이면 반 칸 남았을 때.")]
    [Min(1)]
    [SerializeField] private int healAtHits = 1;

    private PlayerLife _life;

    private void Start()
    {
        _life = GameManager.Instance != null ? GameManager.Instance.Player.GetComponent<PlayerLife>() : null;
        if (_life != null) _life.OnHitsChanged += HandleHitsChanged;
    }

    private void OnDestroy()
    {
        if (_life != null) _life.OnHitsChanged -= HandleHitsChanged;
    }

    private void HandleHitsChanged(int hits)
    {
        if (hits > 0 && hits <= healAtHits) _life.Heal(_life.MaxHits);
    }
}
