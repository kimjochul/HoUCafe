using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 서니밀크. 패턴은 태양계 하나다.
/// 쓰러짐, 사격 제어는 부모(KogasaFace)가 한다. 여기는 이동과 패턴만 있다.
///
/// 태양계
///   경기장 한가운데를 해로 삼아 행성(탄)이 궤도를 하나씩 돈다. 해에서 꽃이 피듯 펼쳐져 제 궤도에 선다.
///   경기장이 가로로 긴 직사각형이라 궤도도 경기장 모양대로 가로로 늘린 동심 타원이다.
///   그래야 가장 바깥 궤도가 좌우 끝까지 닿아 구석에 숨을 수 없다. 바깥 궤도일수록 더 빨리 돈다.
///   그 사이사이를 살짝 기울어진 납작한 타원 둘이 가로지르며 훨씬 빨리 돈다.
///   서니를 쓰러뜨리면 행성이 전부 부서지고, 일어나면 해에서 다시 펼쳐진다.
///
/// 서니 본인은 해에 붙어 있지 않고 경기장 안을 돌아다닌다. 행성을 피하면서 쫓아가 잡아야 한다.
/// </summary>
public class SunnyFace : KogasaFace
{
    [Header("탄")]
    [Tooltip("VamSunny와 같은 탄을 넣는다. Bullet이 붙어 있어야 한다.")]
    [SerializeField] private GameObject bullet;

    [Header("이동")]
    [Tooltip("돌아다닐 범위의 한쪽 끝.")]
    [SerializeField] private Vector2 areaMin = new Vector2(-17f, -17f);

    [Tooltip("돌아다닐 범위의 반대쪽 끝.")]
    [SerializeField] private Vector2 areaMax = new Vector2(17f, 17f);

    [Tooltip("초당 이동 거리.")]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("목표에 이만큼 가까워지면 다음 목표를 새로 고른다.")]
    [SerializeField] private float arriveDistance = 0.3f;

    /// <summary>
    /// 궤도 하나에 행성 하나. 크기는 경기장 절반 크기에 대한 비율이라 경기장 크기를 바꿔도 맞춰진다.
    /// </summary>
    private readonly struct Orbit
    {
        public readonly float Wide;     // 가로 반지름 = 경기장 가로 절반 x 이 값
        public readonly float Tall;     // 세로 반지름 = 경기장 세로 절반 x 이 값
        public readonly float Speed;    // 초당 각도
        public readonly float MaxTilt;  // 이만큼(도)까지 무작위로 기운다. 0이면 반듯하다

        public Orbit(float wide, float tall, float speed, float maxTilt = 0f)
        {
            Wide = wide;
            Tall = tall;
            Speed = speed;
            MaxTilt = maxTilt;
        }
    }

    /// <summary>
    /// 궤도들. 앞의 다섯은 경기장 모양 그대로 줄인 동심 타원으로, 바깥일수록 빠르다.
    /// 지금 경기장(가로 절반 13.3, 세로 절반 7.5)이면 가로로 2.4칸, 세로로 1.35칸 간격이고
    /// 가장 바깥이 가로 12, 세로 6.75다.
    /// 뒤의 둘은 그 사이를 가로지르는 납작한 타원이고 훨씬 빠르다.
    ///
    /// 써니 탄은 벽에 닿으면 터진다. 그래서 어느 궤도든 경기장의 90% 안에 들어오게 잡았다.
    /// 납작한 타원은 30도까지만 기울인다. 더 기울면 긴 쪽 끝이 위아래 벽에 걸린다.
    /// </summary>
    private static readonly Orbit[] Orbits =
    {
        new Orbit(0.18f, 0.18f, 20f),
        new Orbit(0.36f, 0.36f, 27f),
        new Orbit(0.54f, 0.54f, 34f),
        new Orbit(0.72f, 0.72f, 41f),
        new Orbit(0.90f, 0.90f, 48f),
        new Orbit(0.75f, 0.40f, 55f, 30f),     // 가로지르는 타원(가로 10, 세로 3). 끝에서 초당 약 9.6칸
        new Orbit(0.48f, 0.27f, 85f, 30f),     // 가로지르는 타원(가로 6.4, 세로 2). 끝에서 초당 약 9.5칸
    };

    /// <summary>행성 하나. 타원 위의 매개변수 각도로 자리를 정한다.</summary>
    private struct Planet
    {
        public Bullet Shot;
        public Vector2 Radius;          // 가로, 세로 반지름(칸)
        public float Tilt;              // 타원이 기운 각도(라디안)
        public float Angle;             // 지금 궤도 위 각도(라디안)
        public float AngularSpeed;      // 초당 라디안. 바깥 궤도일수록 크다
    }

    private readonly List<Planet> _planets = new List<Planet>(8);

    /// <summary>경기장이 없을 때(테스트로 혼자 띄웠을 때) 쓸 크기. 지금 경기장과 같다.</summary>
    private static readonly Vector2 DefaultHalf = new Vector2(13.33f, 7.5f);

    private Vector2 _moveTarget;

    protected override void OnEnable()
    {
        base.OnEnable();
        _moveTarget = PickMoveTarget();
    }

    // ───────────────────────── 태양계 ─────────────────────────

    /// <summary>
    /// 행성을 해에 모아 꺼내고, bloomTime 동안 제 궤도까지 펼친 뒤 그대로 끝없이 돌린다.
    ///
    /// 실제 행성은 바깥이 느리지만, 여기선 바깥일수록 빨라야 안쪽으로 파고들 틈이 생긴다.
    ///
    /// 행성은 직진하지 않는다. 매 프레임 여기서 자리를 정해 준다.
    /// 탄의 속도는 아주 작게, 수명은 아주 길게 줘서 탄 스스로는 움직이지도 사라지지도 않게 한다.
    /// 플레이어에 맞은 행성은 풀로 돌아가므로 IsMine으로 걸러 낸다.
    /// </summary>
    protected override IEnumerator Pattern()
    {
        float bloomTime = 1.5f;         // 해에서 제 궤도까지 펼쳐지는 시간

        Vector2 sun = BossArena.Active ? BossArena.Origin : (Vector2)transform.position;
        float direction = Random.value < 0.5f ? 1f : -1f;   // 모든 행성이 같은 쪽으로 돈다

        SpawnPlanets(direction, BossArena.Active ? BossArena.HalfSize : DefaultHalf);

        for (float elapsed = 0f; ; elapsed += Time.deltaTime)
        {
            // 펼쳐지는 동안 0에서 1로. 끝에서 살살 멈추게 감속한다
            float t = Mathf.Clamp01(elapsed / bloomTime);
            float spread = 1f - (1f - t) * (1f - t);

            MovePlanets(sun, spread, Time.deltaTime);
            yield return null;
        }
    }

    private void SpawnPlanets(float direction, Vector2 half)
    {
        _planets.Clear();

        foreach (Orbit orbit in Orbits)
        {
            Bullet shot = SpawnBullet();
            if (shot == null) return;

            // 시작 각도는 궤도마다 무작위다. 가로지르는 타원은 기울기도 매번 다르다
            _planets.Add(new Planet
            {
                Shot = shot,
                Radius = new Vector2(half.x * orbit.Wide, half.y * orbit.Tall),
                Tilt = Random.Range(-orbit.MaxTilt, orbit.MaxTilt) * Mathf.Deg2Rad,
                Angle = Random.Range(0f, Mathf.PI * 2f),
                AngularSpeed = orbit.Speed * Mathf.Deg2Rad * direction,
            });
        }
    }

    /// <summary>각도를 굴리고 자리를 정한다. spread가 1보다 작으면 해 쪽으로 그만큼 당겨진 자리다.</summary>
    private void MovePlanets(Vector2 sun, float spread, float dt)
    {
        for (int i = 0; i < _planets.Count; i++)
        {
            Planet planet = _planets[i];
            if (!IsMine(planet.Shot)) continue;

            planet.Angle += planet.AngularSpeed * dt;
            _planets[i] = planet;

            // 타원 위 자리를 기울기만큼 돌린다
            Vector2 local = new Vector2(Mathf.Cos(planet.Angle) * planet.Radius.x,
                                        Mathf.Sin(planet.Angle) * planet.Radius.y);
            float cos = Mathf.Cos(planet.Tilt);
            float sin = Mathf.Sin(planet.Tilt);
            Vector2 rotated = new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);

            planet.Shot.transform.position = sun + rotated * spread;
        }
    }

    /// <summary>
    /// 행성이 될 탄 한 발. 자리는 MovePlanets가 정하니 탄 스스로는 거의 안 움직이고 안 사라지게 꺼낸다.
    /// 속도와 수명에 0을 주면 프리팹 값을 쓰므로 아주 작은 값과 아주 큰 값을 준다.
    /// </summary>
    private Bullet SpawnBullet()
    {
        const float still = 0.0001f;
        const float forever = 100000f;

        if (bullet == null)
        {
            Debug.LogError("[SunnyFace] 탄 프리팹이 비어 있다.", this);
            return null;
        }

        Vector2 sun = BossArena.Active ? BossArena.Origin : (Vector2)transform.position;
        GameObject spawned = VamPoolManager.Instance?.Spawn(bullet, sun, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return null;

        // 프리팹에 Bullet이 없으면 명령을 못 받고 제자리에 남는다. 확인 없이 부르면 바로 터진다.
        if (!spawned.TryGetComponent(out Bullet shot))
        {
            Debug.LogError($"[SunnyFace] {bullet.name}에 Bullet이 없다.", bullet);
            VamPoolManager.Instance?.Despawn(spawned);
            return null;
        }

        shot.Launch(Vector2.right, 1f, still, forever);
        Own(shot);

        return shot;
    }

    // ───────────────────────── 이동 ─────────────────────────

    /// <summary>VamSunny와 같다. 범위 안의 아무 지점을 골라 그쪽으로 가고, 닿으면 새 지점을 고른다.</summary>
    protected override void Move()
    {
        // 목적지가 경기장 밖이면 안쪽으로 당긴다(벽에 붙어 멈추지 않게)
        _moveTarget = BossArena.Clamp(_moveTarget, areaMin, areaMax);

        Vector2 next = Vector2.MoveTowards(transform.position, _moveTarget, moveSpeed * Time.deltaTime);

        next = BossArena.Clamp(next, areaMin, areaMax);

        transform.position = next;

        if ((next - _moveTarget).sqrMagnitude <= arriveDistance * arriveDistance)
            _moveTarget = PickMoveTarget();
    }

    private Vector2 PickMoveTarget()
    {
        Vector2 min = BossArena.Active ? BossArena.AreaMin : areaMin;
        Vector2 max = BossArena.Active ? BossArena.AreaMax : areaMax;
        return new Vector2(Random.Range(min.x, max.x), Random.Range(min.y, max.y));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube((areaMin + areaMax) * 0.5f, areaMax - areaMin);
    }
}
