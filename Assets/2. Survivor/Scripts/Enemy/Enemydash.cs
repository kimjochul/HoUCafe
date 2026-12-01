using System.Collections;
using UnityEngine;

/// <summary>
/// enemy 2. 평소에는 보통 적처럼 쫓아오다가, 주기적으로 한 번씩 돌진한다.
///
///   추적(chaseTime) → 멈춤(windupTime) → 직진(dashDistance) → 멈춤(recoverTime) → 반복
///
/// 돌진은 추적이 아니다. 멈춤이 끝나는 순간의 플레이어 방향으로 한 번 조준하고,
/// 그 뒤로는 그 직선으로만 간다. 플레이어가 옆으로 피하면 그대로 지나쳐 간다.
/// 그래서 멈춰 선 순간이 피할 타이밍이 된다.
/// </summary>
public class EnemyDash : Mob
{
    private enum Phase
    {
        Chase,
        Still,
        Dash,
    }

    [Header("돌진")]
    [Tooltip("평소처럼 쫓아다니는 시간.")]
    [SerializeField] private float chaseTime = 4f;

    [Tooltip("돌진 직전에 멈춰 서 있는 시간. 플레이어에게 피할 틈을 준다.")]
    [SerializeField] private float windupTime = 0.4f;

    [Tooltip("한 번 돌진으로 나아가는 거리.")]
    [SerializeField] private float dashDistance = 6f;

    [Tooltip("돌진 중 속도. 기본 이동 속도와 무관한 절대값이다.")]
    [SerializeField] private float dashSpeed = 18f;

    [Tooltip("돌진이 끝나고 멈춰 있는 시간.")]
    [SerializeField] private float recoverTime = 0.6f;

    private Phase _phase = Phase.Chase;
    private Vector2 _dashDirection;

    /// <summary>돌진이 아직 가야 할 거리. 실제로 움직인 만큼만 줄어든다.</summary>
    private float _dashRemaining;

    // OnEnable에서 시작하므로 풀에 들어가(비활성) 코루틴이 저절로 끊기고,
    // 다시 꺼내 쓸 때 처음부터 새로 돈다. 따로 멈출 필요가 없다.
    protected override void OnSpawn()
    {
        _phase = Phase.Chase;

        StartCoroutine(DashLoop());
    }

    protected override Vector2 StepMove()
    {
        switch (_phase)
        {
            case Phase.Still:
                return Vector2.zero;

            // 조준해 둔 방향으로만 간다. 플레이어를 다시 보지 않으니 넘어가도 그대로 간다.
            case Phase.Dash:
            {
                // 남은 거리를 실제로 움직인 만큼만 깎는다.
                // 시간으로 끝내면 돌진 도중에 맞아 넉백으로 멈춘 시간까지 흘러가서
                // 맞을 때마다 돌진 거리가 짧아진다.
                float step = Mathf.Min(dashSpeed * Time.fixedDeltaTime, _dashRemaining);
                _dashRemaining -= step;

                return _dashDirection * step;
            }
        }

        return base.StepMove();
    }

    private IEnumerator DashLoop()
    {
        while (true)
        {
            _phase = Phase.Chase;
            yield return new WaitForSeconds(chaseTime);

            _phase = Phase.Still;
            yield return new WaitForSeconds(windupTime);

            // 멈춤이 끝나는 이 순간의 위치로 조준이 고정된다
            _dashDirection = AimAtTarget();
            _dashRemaining = dashDistance;
            _phase = Phase.Dash;
            yield return WaitForDash();

            _phase = Phase.Still;
            yield return new WaitForSeconds(recoverTime);
        }
    }

    /// <summary>
    /// 거리를 다 갈 때까지 기다린다.
    /// 플레이어가 사라지면 StepMove 자체가 안 불려 영영 안 끝나므로 시간 상한을 같이 둔다.
    /// 제때 끝나면 상한에는 닿지 않는다.
    /// </summary>
    private IEnumerator WaitForDash()
    {
        float limit = Time.time + dashDistance / Mathf.Max(0.01f, dashSpeed) * 4f;

        while (_dashRemaining > 0f && Time.time < limit) yield return null;
    }

    private Vector2 AimAtTarget()
    {
        if (Target == null) return Vector2.right;

        Vector2 to = (Vector2)Target.position - (Vector2)transform.position;
        return to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.right;
    }
}