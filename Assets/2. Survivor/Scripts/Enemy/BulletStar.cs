using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스타사파이어가 쓰는 탄. 기본 동작은 Bullet 그대로고 스타 전용 비행만 여기에 쌓는다.
/// Bullet은 플레이어 부적까지 전부 공유하므로 패턴용 기능을 거기에 넣지 않는다.
/// 루나는 BulletLuna를 따로 쓴다. 보스마다 필요한 비행이 달라서 섞지 않는다.
///
/// 비행 모드
///   Straight : Bullet 그대로 직진. Launch로 들어간다.
///   Held     : 그 자리에 멈춘다. Hold로 들어간다.
///   Orbit    : 한 점을 돈다. 공전. 반지름을 조금씩 늘리거나 줄일 수 있다.
///   Free     : 직진에 옆흔들림을 얹는다. Wave로 들어간다.
///
/// Straight와 Free는 수명으로 스스로 사라진다. Held와 Orbit은 수명이 멈춰 있어
/// 누군가 다시 명령하거나 치워 줘야 하므로, ManagedBullets에 등록해 두고
/// ReleaseAllManaged로 한 번에 거둔다.
/// </summary>
public class BulletStar : Bullet
{
    private enum Mode
    {
        Straight,
        Held,
        Orbit,
        Free,
    }

    // 스스로 사라지지 않는 모드에 들어가 있는 탄 전부.
    // 보스가 패턴을 갈아타거나 죽을 때 이걸로 한 번에 거둔다.
    private static readonly HashSet<BulletStar> ManagedBullets = new HashSet<BulletStar>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetManaged() => ManagedBullets.Clear();

    private Mode _mode = Mode.Straight;

    // 공전
    private Transform _follow;      // 비어 있으면 _center 고정
    private Vector2 _center;
    private float _angle;           // 지금 각도(도)
    private float _radius;
    private float _degreesPerSecond;
    private float _radialSpeed;     // 초당 반지름 변화. 0이면 정원
    private float _maxRadius;       // 여기까지 벌어지면 사라진다. 0이면 제한 없음

    // 자유 비행
    private float _waveAmplitude;   // 진행 방향 옆으로 흔들리는 폭
    private float _waveSpeed;       // 초당 위상 변화(도)
    private float _wavePhase;

    private Vector2 Center => _follow != null ? (Vector2)_follow.position : _center;

    /// <summary>
    /// 발사될 때마다 하나씩 오른다.
    ///
    /// 풀은 꺼진 탄을 바로 다시 내준다. 그래서 "살아 있나"만 봐서는
    /// 내가 알던 그 탄인지, 같은 자리를 차지한 다른 탄인지 구별할 수 없다.
    /// 탄을 들고 다니며 명령하는 쪽은 이 번호를 같이 적어 두고 비교한다.
    /// </summary>
    public int Serial { get; private set; }

    // ───────────────────────── 모드 진입 ─────────────────────────

    /// <summary>
    /// 그 자리에 세운다. 움직이지도 않고 수명도 줄지 않는다.
    /// 수명이 멈추는 게 중요하다. 속도만 0으로 하면 세워 둔 채 기다리는 동안
    /// 수명이 다해 멋대로 사라진다.
    ///
    /// 콜라이더는 그대로 살아 있어서 세워 둔 탄에 플레이어가 닿으면 맞는다.
    /// </summary>
    public void Hold() => EnterMode(Mode.Held);

    /// <summary>
    /// 중심을 일정 반지름으로 돈다. 공전.
    ///
    /// follow에 보스 Transform을 주면 중심이 보스를 따라다닌다. 비우면 지금 자리에 고정된다.
    /// 자식으로 붙이지 않는 이유는 탄이 풀에서 나오기 때문이다.
    ///
    /// 각속도가 반지름과 무관해서 여러 발을 같이 돌려도 대형이 흐트러지지 않는다.
    /// 대신 멀수록 실제 이동 속도가 빨라진다. 반지름에 비례한다.
    ///
    /// radialSpeed가 0보다 크면 돌면서 천천히 멀어지고, 작으면 가까워진다. 0이면 정원.
    /// maxRadius를 넘으면 사라진다. 0을 주면 제한이 없고, 그때는 거둬 줘야 한다.
    /// </summary>
    public void Orbit(Transform follow, Vector2 center, float degreesPerSecond,
                      float radialSpeed = 0f, float maxRadius = 0f)
    {
        ReadPolar(follow, center);

        _degreesPerSecond = degreesPerSecond;
        _radialSpeed = radialSpeed;
        _maxRadius = maxRadius;

        EnterMode(Mode.Orbit);
    }

    /// <summary>
    /// 진행 방향의 옆으로 사인파를 그리며 간다. Launch로 쏜 뒤에 부른다.
    /// phase를 주면 그 위상에서 시작한다. 여러 발의 위상을 어긋내면 줄이 파도처럼 보인다.
    /// </summary>
    public void Wave(float amplitude, float degreesPerSecond, float phase = 0f)
    {
        _waveAmplitude = amplitude;
        _waveSpeed = degreesPerSecond;
        _wavePhase = phase;

        EnterMode(Mode.Free);
    }

    /// <summary>특수 모드에 있던 탄에 Launch를 부르면 그 자리에서 다시 직진한다.</summary>
    public override void Launch(Vector2 direction, float damage,
                                float speedOverride = 0f, float lifeOverride = 0f)
    {
        Serial++;

        ClearFree();

        EnterMode(Mode.Straight);

        base.Launch(direction, damage, speedOverride, lifeOverride);
    }

    /// <summary>
    /// 스스로 사라지지 않는 모드에 있는 탄을 전부 치운다.
    /// 보스가 패턴을 갈아탈 때와 꺼질 때 부른다. 부르지 않으면 화면에 영원히 남는다.
    /// </summary>
    public static void ReleaseAllManaged()
    {
        // 치우는 도중에 OnDisable이 집합을 건드리므로 복사본을 돈다
        BulletStar[] managed = new BulletStar[ManagedBullets.Count];
        ManagedBullets.CopyTo(managed);

        foreach (BulletStar target in managed)
            if (target != null) VamPoolManager.Instance?.Despawn(target.gameObject);
    }

    // ───────────────────────── 비행 ─────────────────────────

    protected override void Update()
    {
        switch (_mode)
        {
            case Mode.Held:
                return;

            case Mode.Orbit:
                MoveAlongOrbit();
                return;

            case Mode.Free:
                MoveFree();
                return;

        }

        base.Update();
    }

    private void MoveAlongOrbit()
    {
        _angle += _degreesPerSecond * Time.deltaTime;
        _radius = Mathf.Max(0.1f, _radius + _radialSpeed * Time.deltaTime);

        if (_maxRadius > 0f && _radius > _maxRadius)
        {
            VamPoolManager.Instance?.Despawn(gameObject);
            return;
        }

        PlaceAt(Center + Polar(_angle, _radius));
    }

    /// <summary>직진에 옆흔들림을 얹는다. 앞으로 가는 것과 수명은 base가 맡는다.</summary>
    private void MoveFree()
    {
        base.Update();

        // 수명이 다해 풀로 돌아갔으면 더 건드리지 않는다
        if (_waveAmplitude <= 0f || !gameObject.activeSelf) return;

        // 사인값의 차이만큼 옆으로 민다. 위치를 매번 다시 계산하지 않으므로 오차가 쌓이지 않는다.
        float before = Mathf.Sin(_wavePhase * Mathf.Deg2Rad);
        _wavePhase += _waveSpeed * Time.deltaTime;
        float after = Mathf.Sin(_wavePhase * Mathf.Deg2Rad);

        Vector2 side = new Vector2(-Direction.y, Direction.x);

        transform.position += (Vector3)(side * (_waveAmplitude * (after - before)));
    }

    // ───────────────────────── 공용 ─────────────────────────

    /// <summary>지금 자리를 중심 기준 극좌표로 읽어 둔다. 모드가 바뀌어도 자리가 튀지 않게.</summary>
    private void ReadPolar(Transform follow, Vector2 center)
    {
        _follow = follow;
        _center = center;

        Vector2 offset = (Vector2)transform.position - Center;

        _angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;

        // 중심에 딱 겹쳐 있으면 반지름이 0이라 아무리 돌려도 제자리다
        _radius = Mathf.Max(0.1f, offset.magnitude);
    }

    /// <summary>옮기면서 스프라이트가 실제 진행 방향을 보게 한다.</summary>
    private void PlaceAt(Vector2 next)
    {
        SetDirection(next - (Vector2)transform.position);

        transform.position = next;
    }

    private static Vector2 Polar(float degree, float radius)
    {
        float radian = degree * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radian), Mathf.Sin(radian)) * radius;
    }

    private void ClearFree()
    {
        _waveAmplitude = 0f;
        _waveSpeed = 0f;
        _wavePhase = 0f;
    }

    private void EnterMode(Mode mode)
    {
        _mode = mode;

        // 직진과 자유 비행은 수명으로 스스로 끝난다. 나머지는 수명이 멈춰 있다.
        bool needsRelease = mode == Mode.Held || mode == Mode.Orbit;

        if (needsRelease) ManagedBullets.Add(this);
        else ManagedBullets.Remove(this);
    }

    // 풀로 돌아가거나 파괴되면 목록에서 빠진다
    protected override void OnDisable()
    {
        base.OnDisable();
        ManagedBullets.Remove(this);

        // 다음에 꺼내 쓸 때 전 생의 모드가 남아 있으면 안 된다
        _mode = Mode.Straight;
        _follow = null;
        _radialSpeed = 0f;
        _maxRadius = 0f;

        ClearFree();
    }
}