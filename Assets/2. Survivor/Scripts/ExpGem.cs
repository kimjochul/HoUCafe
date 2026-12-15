using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 적이 죽으면 떨어지는 경험치 젬.
/// 플레이어의 자석 트리거가 Attract()를 부르면 코루틴으로 따라간다.
/// 풀에서 스폰되든 씬에 직접 배치되든 동일하게 동작한다.
/// </summary>
public class ExpGem : MonoBehaviour
{
    [SerializeField] private float magnetSpeed = 12f;
    [SerializeField] private float pickupDistance = 0.3f;

    // 경험치는 젬 프리팹이 정한다. 떨어뜨리는 쪽은 몇 개를 떨어뜨릴지만 정한다.
    // 1짜리와 10짜리를 쓰려면 Amount만 다른 프리팹을 두 개 만들면 된다. 0.1처럼 소수도 된다(0.1 단위).
    // 풀은 프리팹마다 따로라서, 10짜리 프리팹에서 나온 젬은 다시 꺼내도 10이다.
    [Tooltip("이 젬이 주는 경험치. 0.1 단위까지(0.1, 0.5, 1, 10 …).")]
    [Min(0.1f)]
    [SerializeField] private float amount = 1f;

    private Action<ExpGem> _onRelease;
    private Coroutine _magnetRoutine;
    private bool _consumed;   // [추가] 이미 먹혔는지

    /// <summary>
    /// 풀에서 스폰될 때만 호출된다. 씬 배치 젬은 이걸 거치지 않는다.
    /// 경험치는 건드리지 않는다. 프리팹에 적힌 Amount를 그대로 준다.
    /// </summary>
    public void Init(Vector2 position, Action<ExpGem> onRelease)
    {
        transform.position = position;
        _onRelease = onRelease;

        _magnetRoutine = null;
        _consumed = false;
    }

    /// <summary>
    /// 플레이어의 자석 트리거가 호출한다.
    /// 한 번 끌리기 시작하면 범위를 벗어나도 계속 따라간다.
    /// </summary>
    public void Attract(Transform player)
    {
        // [변경] _onRelease null 검사 제거.
        //        씬에 배치된 젬은 _onRelease가 없는 게 정상이다.
        if (_consumed) return;
        if (_magnetRoutine != null) return;   // 이미 따라오는 중

        _magnetRoutine = StartCoroutine(MagnetRoutine(player));
    }

    private IEnumerator MagnetRoutine(Transform player)
    {
        while (true)
        {
            // 플레이어가 사라지면 그 자리에 멈춘다
            if (player == null)
            {
                _magnetRoutine = null;
                yield break;
            }

            transform.position = Vector2.MoveTowards(
                transform.position, player.position, magnetSpeed * Time.deltaTime);

            float sqrDistance =
                ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude;

            if (sqrDistance <= pickupDistance * pickupDistance) break;

            yield return null;
        }

        Consume();
    }

    private void Consume()
    {
        if (_consumed) return;
        _consumed = true;

        _magnetRoutine = null;

        GameManager.Instance.Exp.AddExp(amount);

        // [변경] 풀에서 왔으면 반납하고, 씬에 직접 놓인 거면 그냥 파괴한다.
        //        이래야 테스트용으로 씬에 뿌려둔 젬도 정상 동작한다.
        if (_onRelease != null)
        {
            Action<ExpGem> release = _onRelease;
            _onRelease = null;
            release(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}