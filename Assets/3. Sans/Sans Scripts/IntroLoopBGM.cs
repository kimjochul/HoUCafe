using UnityEngine;

/// <summary>
/// 인트로를 한 번 재생한 뒤 루프 구간을 끊김 없이 반복하는 BGM.
/// 두 클립을 오디오 시계(dspTime) 기준으로 이어 붙여 예약하므로 프레임 속도와 상관없이 이음새가 정확하다.
/// 클립은 Load Type: Decompress On Load, Preload Audio Data 체크로 둔다.
/// </summary>
public class IntroLoopBGM : MonoBehaviour
{
    [Tooltip("한 번만 재생할 앞부분")]
    public AudioClip introClip;

    [Tooltip("인트로가 끝나면 무한 반복할 구간")]
    public AudioClip loopClip;

    [Range(0f, 1f)]
    [SerializeField] private float volume = 1f;

    public bool playOnStart = true;

    [Tooltip("Play()를 부른 뒤 실제로 소리가 나기까지 여유(초). 너무 짧으면 첫 예약을 놓칠 수 있다.")]
    [Min(0.01f)] public float scheduleDelay = 0.1f;

    private AudioSource introSource;
    private AudioSource loopSource;

    /// <summary>볼륨. 바꾸면 두 소스에 바로 반영된다.</summary>
    public float Volume
    {
        get => volume;
        set
        {
            volume = Mathf.Clamp01(value);
            ApplyVolume();
        }
    }

    private void Awake()
    {
        introSource = CreateSource(introClip, false);
        loopSource = CreateSource(loopClip, true);
        ApplyVolume();
    }

    private void Start()
    {
        if (playOnStart) Play();
    }

    // 톱니 설정의 배경음 볼륨이 바뀌면 바로 반영
    private void OnEnable() => SoundVolume.Changed += ApplyVolume;
    private void OnDisable() => SoundVolume.Changed -= ApplyVolume;

    // 인스펙터에서 슬라이더를 움직여도 바로 들리게
    private void OnValidate() => ApplyVolume();

    /// <summary>처음(인트로)부터 다시 튼다.</summary>
    public void Play()
    {
        Stop();
        if (loopClip == null) return;

        double start = AudioSettings.dspTime + scheduleDelay;

        if (introClip != null)
        {
            introSource.PlayScheduled(start);
            start += (double)introClip.samples / introClip.frequency;   // 샘플 단위로 정확한 길이
        }

        loopSource.PlayScheduled(start);
    }

    public void Stop()
    {
        if (introSource != null) introSource.Stop();
        if (loopSource != null) loopSource.Stop();
    }

    private AudioSource CreateSource(AudioClip clip, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.loop = loop;
        return source;
    }

    private void ApplyVolume()
    {
        float v = volume * SoundVolume.Bgm;
        if (introSource != null) introSource.volume = v;
        if (loopSource != null) loopSource.volume = v;
    }
}
