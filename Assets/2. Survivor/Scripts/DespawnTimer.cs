using UnityEngine;

/// <summary>
/// 풀에서 꺼낸 이펙트를 정해진 시간 뒤에 풀로 돌려보낸다.
///
/// 스스로 꺼지는 장치(AnimationEndDespawn)가 없는 이펙트도 Play 한 줄로 틀고 잊을 수 있다.
/// 처음 꺼낼 때 이 컴포넌트를 붙이고, 같은 오브젝트가 풀에서 다시 나오면 붙은 걸 다시 쓴다.
/// 이미 다른 이유로 풀에 돌아가 있으면 아무것도 안 한다(풀이 꺼진 오브젝트는 두 번 받지 않는다).
/// </summary>
public sealed class DespawnTimer : MonoBehaviour
{
    /// <summary>
    /// prefab을 풀에서 꺼내 at에 틀고, seconds 뒤에 거둔다. seconds가 0 이하면 거두지 않는다.
    /// prefab이 비었거나 풀이 없으면 null.
    /// </summary>
    public static GameObject Play(GameObject prefab, Vector2 at, float seconds)
    {
        VamPoolManager pool = VamPoolManager.Instance;
        if (prefab == null || pool == null) return null;

        GameObject effect = pool.Spawn(prefab, at, Quaternion.identity);
        if (effect == null || seconds <= 0f) return effect;

        if (!effect.TryGetComponent(out DespawnTimer timer)) timer = effect.AddComponent<DespawnTimer>();
        timer.Arm(seconds);

        return effect;
    }

    private void Arm(float seconds)
    {
        CancelInvoke(nameof(Release));
        Invoke(nameof(Release), seconds);
    }

    // 먼저 꺼지면 예약을 지운다. 남겨 두면 풀에서 다시 나왔을 때 엉뚱한 때에 꺼진다
    private void OnDisable() => CancelInvoke(nameof(Release));

    private void Release()
    {
        VamPoolManager pool = VamPoolManager.Instance;
        if (pool != null) pool.Despawn(gameObject);
    }
}
