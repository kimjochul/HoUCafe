using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// enemy 3. 죽으면 한 단계 작은 조각들로 쪼개진다.
///
/// 단계마다 scaleStep만큼 작아지고, 작아질수록 빨라지고, 체력은 줄어든다.
/// 체력은 원본(Max Health)에서 마지막 단계의 1까지 단계마다 고르게 줄어든다.
/// Max Health가 10이고 4번 쪼개지면 10 → 8 → 6 → 3 → 1. 마지막 조각은 한 대면 죽는다.
/// splitCounts가 {2,3,4,5}이고 프리팹 스케일이 5라면
///   5 → 4짜리 2개 → 3짜리 3개 → 2짜리 4개 → 1짜리 5개 → 소멸
/// 배열 길이가 곧 쪼개질 수 있는 횟수다.
///
/// 조각은 Instantiate(this)로 자기 자신을 복제해서 만든다.
/// 프리팹을 인스펙터에 꽂을 필요가 없고, 조각이 또 조각을 낳는 것도 저절로 된다.
/// </summary>
public class EnemySplit : Mob
{
    [Header("분열")]
    [Tooltip("단계별로 몇 개로 쪼개지는지. 배열 길이가 쪼개질 수 있는 횟수다.")]
    [SerializeField] private int[] splitCounts = { 2, 3, 4, 5 };

    [Tooltip("한 단계마다 줄어드는 스케일. 시작 크기는 프리팹에 찍힌 값을 그대로 쓴다.")]
    [SerializeField] private float scaleStep = 1f;

    [Tooltip("한 단계 작아질 때마다 더해지는 이동 속도.")]
    [SerializeField] private float speedPerStep = 0.8f;

    [Tooltip("조각이 흩어지는 반경. 0이면 한 점에서 겹쳐 나온다.")]
    [SerializeField] private float scatter = 0.7f;

    /// <summary>몇 번 쪼개져 나왔는지. 0이 원본. 직렬화하지 않으므로 복제본은 0으로 시작한다.</summary>
    private int _step;

    protected override void OnDie()
    {
        base.OnDie();

        // 마지막 단계는 더 쪼개지지 않고 사라진다
        if (splitCounts == null || _step >= splitCounts.Length) return;

        float childScale = transform.localScale.x - scaleStep;
        if (childScale <= 0f) return;

        int count = splitCounts[_step];
        Vector2 center = transform.position;

        for (int i = 0; i < count; i++)
        {
            Vector2 position = center + Random.insideUnitCircle * scatter;

            // 자기 자신을 복제한다. Instantiate는 직렬화된 값만 베껴 가므로
            // 조각은 지금 이 몸의 스케일과 속도를 물려받고 _step은 0으로 시작한다.
            // 바로 아래에서 제 단계로 고쳐 준다.
            EnemySplit piece = Instantiate(this, position, Quaternion.identity);
            piece.BecomePiece(_step + 1, childScale);
        }
    }

    /// <summary>
    /// 갓 복제된 조각이 자기 단계에 맞는 몸이 된다.
    /// Instantiate 직후(Awake는 끝났고 Start 전)라 첫 프레임부터 제 모습으로 나온다.
    /// </summary>
    private void BecomePiece(int step, float scale)
    {
        _step = step;

        // z는 건드리지 않는다. 0이 되면 스프라이트가 납작해진다.
        transform.localScale = new Vector3(scale, scale, transform.localScale.z);

        // 복제본은 부모의 지금 속도를 그대로 물려받았다.
        // 한 단계분만 얹으면 단계가 깊어질수록 저절로 누적된다.
        MoveSpeed += speedPerStep;

        // 체력: 원본에서 마지막 단계의 1까지 고르게 줄인다.
        // Awake가 이미 Max Health로 채웠으니 그 뒤에 덮어쓴다(Enemy.Awake 주석 참고)
        int lastStep = splitCounts.Length;
        float health = Mathf.Max(1f, Mathf.Round(Mathf.Lerp(MaxHealth, 1f, (float)step / lastStep)));
        GetComponent<Health>().SetMaxHealth(health);
    }
}