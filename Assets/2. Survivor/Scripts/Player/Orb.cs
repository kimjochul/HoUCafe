using System;
using UnityEngine;

/// <summary>
/// 음양옥 하나. 스스로 시간을 재서 유도탄을 한 발씩 쏜다.
/// 위치와 회전은 OrbRing이 잡아주고, 발사는 전적으로 이 스크립트가 맡는다.
///
/// 유도탄은 다른 탄처럼 VamPoolManager에서 꺼내 쓴다. 그래서 풀 매니저 아래 자식으로 들어간다.
///
/// 음양옥 프리팹에 붙일 것.
/// </summary>
public class Orb : MonoBehaviour
{
    [Tooltip("HomingBullet 컴포넌트가 붙은 유도탄 프리팹.")]
    [SerializeField] private HomingBullet bulletPrefab;

    [Tooltip("적 레이어. 유도탄이 목표를 찾을 때 쓴다.")]
    [SerializeField] private LayerMask enemyMask;

    // 다 쓴 유도탄을 풀로 돌려보낸다. 발사마다 람다를 새로 만들지 않도록 한 번만 만든다.
    private static readonly Action<HomingBullet> ReleaseBullet =
        bullet => { if (bullet != null) VamPoolManager.Instance?.Despawn(bullet.gameObject); };

    private PlayerStats _stats;
    private PlayerBuffs _buffs;
    private float _timer;

    /// <summary>OrbRing이 생성 직후 호출한다.</summary>
    public void Init(PlayerStats stats)
    {
        _stats = stats;
        _buffs = stats != null ? stats.GetComponent<PlayerBuffs>() : null;
        _timer = 0f;
    }

    private void Update()
    {
        if (_stats == null || bulletPrefab == null) return;

        // 세상이 멈춰 있으면(강화창, 플레이어 사망) 쏘지 않는다.
        // deltaTime이 0이라 연사는 안 되지만, 손을 뗐다 누를 때마다 타이머가 0이라 한 발씩 나간다.
        if (Time.timeScale <= 0f) return;

        // 룰렛 벌칙으로 묶여 있으면 못 쏜다
        if (!AimInput.IsFiring || (_buffs != null && _buffs.IsFrozen))
        {
            _timer = 0f;   // 손을 떼면 다음 클릭에 바로 쏜다
            return;
        }

        _timer -= GameTime.PlayerDelta;   // 시간 느리게 중에도 연사 속도는 그대로
        if (_timer > 0f) return;

        Fire();
        _timer += Mathf.Max(0.01f, _stats.OrbFireInterval);
    }

    private void Fire()
    {
        // 처음 방향은 링 바깥쪽. 어차피 스폰 직후 목표를 찾아 방향을 튼다.
        Vector2 center = transform.parent != null ? transform.parent.position : transform.position;
        Vector2 outward = (Vector2)transform.position - center;
        if (outward.sqrMagnitude < 0.0001f) outward = transform.right;
        outward.Normalize();

        // 1.5발 같은 건 없으므로 버림한 정수가 나온다. PlayerStats가 계산해 준다.
        int count = _stats.HomingShotCount;

        // 사방으로 고르게 나눈다. 2발이면 180도, 3발이면 120도, 4발이면 90도 간격.
        // 1발이면 step이 360도라 결국 바깥쪽 한 방향이다.
        float step = 360f / count;

        for (int i = 0; i < count; i++)
            Shoot(Rotate(outward, step * i));
    }

    private void Shoot(Vector2 direction)
    {
        GameObject spawned = VamPoolManager.Instance?.Spawn(
            bulletPrefab.gameObject, transform.position, Quaternion.identity);

        // 플레이가 끝나는 중이면 풀이 null을 돌려준다
        if (spawned == null) return;

        spawned.GetComponent<HomingBullet>().Launch(transform.position, direction,
                                                    _stats.HomingDamage, enemyMask, ReleaseBullet);
    }

    private static Vector2 Rotate(Vector2 direction, float degrees)
    {
        if (degrees == 0f) return direction;

        float radian = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radian);
        float sin = Mathf.Sin(radian);

        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos);
    }
}