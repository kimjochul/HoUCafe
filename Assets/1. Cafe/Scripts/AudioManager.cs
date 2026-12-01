using UnityEngine;

/// <summary>
/// 배경음악 하나와 효과음 하나.
///   Play()       : 효과음 한 번. 버튼 클릭, E/Q 같은 단발성 상호작용. 여러 번 겹쳐도 서로 끊지 않는다
///   StartLoop()  : 도마질처럼 붙어서 계속하는 작업 동안 효과음을 끝날 때마다 다시 튼다
///   StopLoop()   : 반복을 그 자리에서 끊는다
///   PlayBgm()    : 배경음악(반복). 시작할 때 저절로 튼다
/// 버튼 소리는 버튼마다 붙은 ButtonClickSound가 Play()를 부른다(Tools → Sound → 모든 버튼에 클릭 소리 넣기).
/// 씬이 바뀌어도 남는다. 다른 씬에 또 있으면 나중 것은 지운다.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    [SerializeField] private AudioClip bgm;
    [SerializeField] private AudioClip sfx;

    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.5f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;

    private AudioSource _bgm;    // 배경음악
    private AudioSource _sfx;    // 단발 효과음(겹쳐 울린다)
    private AudioSource _loop;   // 계속하는 작업 동안 반복

    private void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        _bgm = NewSource(bgmVolume, true);
        _sfx = NewSource(sfxVolume, false);
        _loop = NewSource(sfxVolume, true);
        _loop.clip = sfx;

        PlayBgm();
    }

    private AudioSource NewSource(float volume, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.volume = volume;
        source.loop = loop;
        return source;
    }

    public void Play()
    {
        if (sfx != null) _sfx.PlayOneShot(sfx);
    }

    public void StartLoop()
    {
        if (!_loop.isPlaying && _loop.clip != null) _loop.Play();
    }

    public void StopLoop() => _loop.Stop();

    public void PlayBgm()
    {
        if (bgm == null || (_bgm.isPlaying && _bgm.clip == bgm)) return;
        _bgm.clip = bgm;
        _bgm.Play();
    }

    public void StopBgm() => _bgm.Stop();
}