using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 배경음악 하나와 효과음 하나.
///   Play()       : 효과음 한 번. 버튼 클릭, E/Q 같은 단발성 상호작용. 여러 번 겹쳐도 서로 끊지 않는다
///   StartLoop()  : 도마질처럼 붙어서 계속하는 작업 동안 효과음을 끝날 때마다 다시 튼다
///   StopLoop()   : 반복을 그 자리에서 끊는다
///   PlayBgm()    : 배경음악. 시작할 때 저절로 튼다
///                  Bgm Playlist가 있으면 곡을 섞어서 한 곡씩(한 바퀴 안에서 안 겹침), 없으면 Bgm 한 곡을 반복
///   MuteForTalk(bool) : 카페 대화창이 떠 있는 동안 곡을 잦아들게 해 멈추고, 닫히면 멈춘 자리부터 천천히 키운다
///   PauseBgm() / ResumeBgm() : 보스 씬에 들어갈 때 멈췄다가, 돌아오면 멈춘 자리부터 Resume Fade Seconds 동안 천천히 커진다
/// 버튼 소리는 버튼마다 붙은 ButtonClickSound가 Play()를 부른다(Tools → Sound → 모든 버튼에 클릭 소리 넣기).
/// 씬이 바뀌어도 남는다. 다른 씬에 또 있으면 나중 것은 지운다.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    [Tooltip("Bgm Playlist가 비어 있을 때 반복할 곡")]
    [SerializeField] private AudioClip bgm;

    [Tooltip("채우면 이 곡들을 무작위 순서로 하나씩 튼다. 한 바퀴를 다 돌기 전엔 같은 곡이 안 나온다.")]
    [SerializeField] private AudioClip[] bgmPlaylist;

    [SerializeField] private AudioClip sfx;

    [Tooltip("처음 실행할 때의 배경음 볼륨. 그 뒤로는 톱니 설정의 배경음 슬라이더 값이 그대로 볼륨이 된다.")]
    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.5f;

    [Tooltip("처음 실행할 때의 효과음 볼륨. 그 뒤로는 톱니 설정의 버튼음 슬라이더 값이 그대로 볼륨이 된다.")]
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;

    [Tooltip("보스 씬에서 돌아와 카페 음악이 다시 커지는 시간(초)")]
    [Min(0f)] [SerializeField] private float resumeFadeSeconds = 2f;

    [Tooltip("카페 대화창이 뜰 때 곡이 잦아드는 시간(초)")]
    [Min(0f)] [SerializeField] private float talkMuteSeconds = 0.3f;

    private AudioSource _bgm;    // 배경음악
    private AudioSource _sfx;    // 단발 효과음(겹쳐 울린다)
    private AudioSource _loop;   // 계속하는 작업 동안 반복

    private readonly List<AudioClip> _bag = new List<AudioClip>();   // 이번 바퀴에 남은 곡
    private AudioClip _lastTrack;
    private Coroutine _playlist;
    private bool _bgmPaused;     // 보스 씬에 가 있어서 멈춤
    private bool _talkMuted;     // 카페 대화 중이라 멈춤
    private float _bgmFade = 1f;   // 다시 켤 때 0 → 1
    private Coroutine _fadeIn;

    private bool HasPlaylist => bgmPlaylist != null && bgmPlaylist.Length > 0;

    private void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        _bgm = NewSource(!HasPlaylist);
        _sfx = NewSource(false);
        _loop = NewSource(true);
        _loop.clip = sfx;

        SoundVolume.SetDefaults(bgmVolume, sfxVolume);   // 저장된 값이 없을 때만 슬라이더 시작값이 된다
        ApplyVolume();
        SoundVolume.Changed += ApplyVolume;   // 톱니 설정의 배경음·버튼음

        PlayBgm();
    }

    private void OnDestroy()
    {
        if (instance == this) SoundVolume.Changed -= ApplyVolume;
    }

    private void ApplyVolume()
    {
        // 슬라이더 = 실제 볼륨
        _bgm.volume = SoundVolume.Bgm * _bgmFade;
        _sfx.volume = SoundVolume.Ui;
        _loop.volume = SoundVolume.Ui;
    }

    private AudioSource NewSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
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
        _bgmPaused = false;

        if (HasPlaylist)
        {
            if (_playlist == null) _playlist = StartCoroutine(PlaylistRoutine());
            return;
        }

        if (bgm == null || (_bgm.isPlaying && _bgm.clip == bgm)) return;
        _bgm.clip = bgm;
        _bgm.Play();
    }

    public void StopBgm()
    {
        if (_playlist != null) StopCoroutine(_playlist);
        _playlist = null;
        _bgm.Stop();
    }

    public void PauseBgm()
    {
        _bgmPaused = true;
        StopFade();
        _bgm.Pause();
    }

    public void ResumeBgm()
    {
        _bgmPaused = false;
        if (!_talkMuted) UnPauseWithFade();
    }

    /// <summary>카페 대화창이 열리면 true, 닫히면 false. DayDialogManager가 부른다.</summary>
    public void MuteForTalk(bool talking)
    {
        if (_talkMuted == talking) return;
        _talkMuted = talking;

        if (talking)
        {
            StopFade();
            _fadeIn = StartCoroutine(FadeOutAndPause());
        }
        else if (!_bgmPaused) UnPauseWithFade();
    }

    private void UnPauseWithFade()
    {
        if (_bgm.clip == null || _bgm.isPlaying) return;

        _bgm.UnPause();
        StopFade();
        _fadeIn = StartCoroutine(FadeIn());
    }

    private void StopFade()
    {
        if (_fadeIn != null) StopCoroutine(_fadeIn);
        _fadeIn = null;
    }

    // 뚝 끊기는 소리가 나지 않을 만큼만 잦아든 뒤 멈춘다. 다시 켤 땐 FadeIn이 0부터 키운다
    private IEnumerator FadeOutAndPause()
    {
        float from = _bgmFade;
        for (float t = 0f; t < talkMuteSeconds; t += Time.unscaledDeltaTime)
        {
            _bgmFade = from * (1f - t / talkMuteSeconds);
            ApplyVolume();
            yield return null;
        }

        _bgmFade = 0f;
        ApplyVolume();
        _bgm.Pause();
        _fadeIn = null;
    }

    // 게임이 멈춘 채로 돌아와도 커지게 실제 시간으로
    private IEnumerator FadeIn()
    {
        for (float t = 0f; t < resumeFadeSeconds; t += Time.unscaledDeltaTime)
        {
            _bgmFade = t / resumeFadeSeconds;
            ApplyVolume();
            yield return null;
        }

        _bgmFade = 1f;
        ApplyVolume();
        _fadeIn = null;
    }

    // ───────── 플레이리스트 ─────────

    /// <summary>한 곡이 끝나면 다음 곡. 일시정지 중에는 isPlaying이 false라 멈춘 동안은 넘기지 않는다.</summary>
    private IEnumerator PlaylistRoutine()
    {
        while (true)
        {
            AudioClip track = NextTrack();
            if (track == null) { _playlist = null; yield break; }

            _bgm.clip = track;
            _bgm.Play();
            yield return null;   // 스트리밍 곡이 재생 상태로 바뀔 때까지 한 프레임

            yield return new WaitUntil(() => !_bgm.isPlaying && !_bgmPaused && !_talkMuted);
        }
    }

    /// <summary>곡을 섞어 한 바퀴씩 꺼낸다. 새 바퀴의 첫 곡이 방금 곡이면 맨 끝과 바꿔 연달아 나오지 않게 한다.</summary>
    private AudioClip NextTrack()
    {
        if (_bag.Count == 0)
        {
            foreach (AudioClip clip in bgmPlaylist)
                if (clip != null) _bag.Add(clip);
            if (_bag.Count == 0) return null;

            for (int i = _bag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
            }

            if (_bag.Count > 1 && _bag[0] == _lastTrack) (_bag[0], _bag[_bag.Count - 1]) = (_bag[_bag.Count - 1], _bag[0]);
        }

        _lastTrack = _bag[0];
        _bag.RemoveAt(0);
        return _lastTrack;
    }
}
