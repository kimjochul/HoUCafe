using UnityEngine;

/// <summary>
/// 씬 2 효과음. 플레이어 발사, 플레이어 피격, 잡몹 처치.
/// 부르는 쪽은 SurvivorSfx.Shoot() 같은 한 줄만 안다. 씬에 없으면 아무 소리도 안 난다.
/// 버튼 클릭은 카페 AudioManager가 낸다. 씬 2를 바로 켜서 그게 없을 때만 clickClip을 쓴다.
/// 잡몹은 한꺼번에 여럿 죽으니 killGap 안에 겹친 처치음은 한 번만 낸다.
/// </summary>
public class SurvivorSfx : MonoBehaviour
{
    private static SurvivorSfx instance;

    [SerializeField] private AudioClip shootClip;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioClip killClip;
    [Tooltip("카페 버튼 소리와 같은 클립. AudioManager가 없을 때만 쓴다.")]
    [SerializeField] private AudioClip clickClip;

    [SerializeField, Range(0f, 1f)] private float shootVolume = 0.25f;
    [SerializeField, Range(0f, 1f)] private float hitVolume = 0.8f;
    [SerializeField, Range(0f, 1f)] private float killVolume = 0.45f;
    [SerializeField] private float killGap = 0.05f;

    private AudioSource source;
    private float lastKill = -1f;

    private void Awake()
    {
        instance = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        ButtonClickSound.Fallback = Click;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        ButtonClickSound.Fallback = null;
    }

    public static void Shoot() => Play(instance?.shootClip, instance?.shootVolume ?? 0f);
    public static void Hit() => Play(instance?.hitClip, instance?.hitVolume ?? 0f);

    private static void Click() => Play(instance?.clickClip, 1f);

    public static void Kill()
    {
        if (instance == null || Time.unscaledTime - instance.lastKill < instance.killGap) return;
        instance.lastKill = Time.unscaledTime;
        Play(instance.killClip, instance.killVolume);
    }

    private static void Play(AudioClip clip, float volume)
    {
        if (instance == null || clip == null) return;
        instance.source.PlayOneShot(clip, volume * SoundVolume.Ui);   // 톱니 설정의 버튼음(효과음)
    }
}
