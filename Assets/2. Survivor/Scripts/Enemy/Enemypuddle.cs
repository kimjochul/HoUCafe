using UnityEngine;

/// <summary>
/// enemy 4. 죽은 자리에 장판을 남긴다.
///
/// 장판 쪽 동작은 SlowPuddle과 DamageOnTouch가 맡는다.
/// 이 적이 하는 일은 죽는 자리에 하나 꺼내 놓는 것뿐이다.
/// </summary>
public class EnemyPuddle : Mob
{
    [Tooltip("죽은 자리에 깔 장판 프리팹. 비워 두면 아무것도 안 남긴다.")]
    [SerializeField] private GameObject puddlePrefab;

    protected override void OnDie()
    {
        base.OnDie();

        if (puddlePrefab == null) return;

        // 이 오브젝트는 곧 치워지므로 자식으로 달지 않고 월드에 그냥 놓는다
        VamPoolManager.Instance?.Spawn(puddlePrefab, transform.position, Quaternion.identity);
    }
}