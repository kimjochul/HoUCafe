using System.Collections;
using UnityEngine;

/// <summary>
/// enemy 1. 플레이어가 가까이 오면 몸이 부푼다.
///
/// 1초에 걸쳐 inflatedScale까지 커지고, holdTime 동안 그대로 버티다가,
/// 다시 1초에 걸쳐 원래 크기로 돌아온다. 그 뒤 cooldown이 지나면 또 부푼다.
///
/// 콜라이더는 transform 스케일을 그대로 따라가므로, 부푼 동안은
/// 접촉 판정 범위도 같이 커진다. 따로 건드릴 게 없다.
/// </summary>
public class EnemyInflate : Mob
{
    [Header("부풀기")]
    [Tooltip("플레이어가 이 거리 안에 들어오면 부풀기 시작한다.")]
    [SerializeField] private float triggerDistance = 6f;

    [Tooltip("최대로 부풀었을 때의 스케일. 기본 스케일은 프리팹에 설정된 값을 그대로 쓴다.")]
    [SerializeField] private Vector2 inflatedScale = new Vector2(20f, 20f);

    [SerializeField] private float growTime = 1f;
    [SerializeField] private float holdTime = 2f;
    [SerializeField] private float shrinkTime = 1f;

    [Tooltip("원래 크기로 돌아온 뒤 다시 부풀기까지 쉬는 시간.")]
    [SerializeField] private float cooldown = 3f;

    private Vector3 _baseScale;
    private bool _inflating;
    private float _nextTriggerTime;

    protected override void Awake()
    {
        base.Awake();

        // 프리팹에 찍힌 크기가 기본값이다. 5,5로 만들어 뒀으면 그게 기본.
        _baseScale = transform.localScale;
    }

    protected override void OnSpawn()
    {
        // 부푼 채로 죽었다가 풀에서 다시 나오면 거대한 몸으로 등장한다
        transform.localScale = _baseScale;

        _inflating = false;
        _nextTriggerTime = 0f;
    }

    /// <summary>
    /// 거리 검사를 Update가 아니라 여기서 한다.
    /// 이동 자체가 물리 스텝마다 도니까 거리도 그때 보면 되고,
    /// 살아 있는지 Target이 있는지는 base가 이미 걸러서 들여보낸다.
    /// 적이 수백 마리 깔리는 게임이라 Update 하나를 더 다는 게 그냥 비용이다.
    /// </summary>
    protected override Vector2 StepMove()
    {
        TryInflate();

        return base.StepMove();
    }

    private void TryInflate()
    {
        if (_inflating || Time.time < _nextTriggerTime) return;

        // 제곱끼리 비교한다. 매 스텝 도는 자리라 루트를 뽑을 이유가 없다.
        float sqrDistance = ((Vector2)Target.position - (Vector2)transform.position).sqrMagnitude;
        if (sqrDistance > triggerDistance * triggerDistance) return;

        StartCoroutine(Inflate());
    }

    private IEnumerator Inflate()
    {
        _inflating = true;

        // z는 건드리지 않는다. Vector2를 그대로 쓰면 z가 0이 돼 스프라이트가 납작해진다.
        Vector3 big = new Vector3(inflatedScale.x, inflatedScale.y, _baseScale.z);

        yield return ScaleTo(_baseScale, big, growTime);
        yield return new WaitForSeconds(holdTime);
        yield return ScaleTo(big, _baseScale, shrinkTime);

        _nextTriggerTime = Time.time + cooldown;
        _inflating = false;
    }

    private IEnumerator ScaleTo(Vector3 from, Vector3 to, float duration)
    {
        if (duration <= 0f)
        {
            transform.localScale = to;
            yield break;
        }

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            transform.localScale = Vector3.Lerp(from, to, elapsed / duration);
            yield return null;
        }

        // 마지막 프레임이 딱 떨어지지 않으므로 끝값을 한 번 더 박아 넣는다
        transform.localScale = to;
    }
}