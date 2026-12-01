using UnityEngine;

/// <summary>
/// 연출이 끝나면 스스로 꺼져서 풀로 돌아간다. 폭발 이펙트에 붙인다.
///
/// 시간은 세 가지 방법으로 정할 수 있다. 위에서부터 우선이다.
/// 1. 애니메이션 마지막 프레임에 Animation Event로 Despawn()을 호출한다. 가장 정확하다.
/// 2. duration에 직접 초를 넣는다.
/// 3. 둘 다 안 하면 파티클이나 애니메이션 클립 길이를 읽어 자동으로 잰다.
///
/// 풀에서 다시 꺼내 쓰므로 OnEnable에서 애니메이션과 파티클을 처음부터 되돌린다.
/// 이걸 안 하면 두 번째부터 끝난 상태로 켜져서 아무것도 안 보인다.
/// </summary>
public class AnimationEndDespawn : MonoBehaviour
{
    [Tooltip("몇 초 뒤에 꺼질지. 0이면 파티클/애니메이션 길이를 재서 자동으로 정한다. " +
             "Animation Event로 Despawn()을 부를 거면 아주 큰 값을 넣어 보험으로 쓴다.")]
    [SerializeField] private float duration = 0f;

    private Animator _animator;
    private ParticleSystem _particle;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        _particle = GetComponentInChildren<ParticleSystem>();
    }

    private void OnEnable()
    {
        // 풀에서 재사용되므로 연출을 처음으로 되돌린다
        if (_animator != null)
        {
            _animator.Rebind();
            _animator.Update(0f);
        }

        if (_particle != null)
        {
            _particle.Clear(true);
            _particle.Play(true);
        }

        float wait = duration > 0f ? duration : Measure();
        Invoke(nameof(Despawn), Mathf.Max(0.05f, wait));
    }

    private void OnDisable()
    {
        // 예약이 남아 있으면 다음에 켜졌을 때 바로 꺼진다
        CancelInvoke(nameof(Despawn));
    }

    /// <summary>Animation Event에서 직접 부를 수 있다.</summary>
    public void Despawn()
    {
        CancelInvoke(nameof(Despawn));
        VamPoolManager.Instance?.Despawn(gameObject);
    }

    /// <summary>연출이 끝나는 데 걸리는 시간을 추측한다.</summary>
    private float Measure()
    {
        if (_particle != null)
        {
            ParticleSystem.MainModule main = _particle.main;
            return main.duration + main.startLifetime.constantMax;
        }

        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;

            float longest = 0f;
            foreach (AnimationClip clip in clips)
                if (clip != null && clip.length > longest) longest = clip.length;

            if (longest > 0f) return longest;
        }

        Debug.LogWarning("[AnimationEndDespawn] 길이를 알 수 없어 1초로 둔다. duration을 직접 넣어라.", this);
        return 1f;
    }
}