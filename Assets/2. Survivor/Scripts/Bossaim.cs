using UnityEngine;

/// <summary>
/// 보스 셋이 똑같이 들고 있던 계산을 한곳에 모았다.
/// 세 군데에 흩어져 있으면 조준 규칙 하나를 고칠 때 세 번 고쳐야 하고,
/// 한 군데를 빠뜨리면 보스마다 다르게 도는 걸 한참 뒤에야 알아챈다.
/// </summary>
public static class BossAim
{
    /// <summary>각도(도)를 단위 방향 벡터로.</summary>
    public static Vector2 FromAngle(float degree)
    {
        float radian = degree * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radian), Mathf.Sin(radian));
    }

    /// <summary>from에서 to를 본 방향. 겹쳐 있으면 오른쪽.</summary>
    public static Vector2 Toward(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        return delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.right;
    }

    /// <summary>플레이어 자리. 없으면 fallback을 돌려줘 탄이 엉뚱한 데로 안 가게 한다.</summary>
    public static Vector2 PlayerPosition(Vector2 fallback)
    {
        Transform player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        return player != null ? (Vector2)player.position : fallback;
    }

    /// <summary>풀로 돌아가면 꺼진다. 꺼진 탄에 명령을 내리면 안 보이는 곳에서 날아간다.</summary>
    public static bool IsAlive(Component target) => target != null && target.gameObject.activeSelf;
}