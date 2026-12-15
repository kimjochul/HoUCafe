using System.Collections;
using UnityEngine;

/// <summary>
/// 서바이버 스테이지 배경음. 스테이지 번호(0 써니 → 1 루나 → 2 스타 → 3 코가사)마다 곡이 하나씩.
/// 언제 무엇을 틀지는 진행 쪽(GameManager)이 정한다. 씬에 없으면 아무 일도 없다.
///   Play(번호) : 그 곡을 작은 소리에서 Fade Seconds 동안 키운다. 다른 곡이 나오고 있었으면 그 곡은 같이 줄인다
///   Mute()     : 대화창이 뜰 때. Mute Seconds 동안 잦아들고 멈춘다
///   Resume()   : 대화가 끝나면. 멈춘 자리부터 Fade Seconds 동안 다시 커진다
///   FadeOut()  : 씬 2를 다 깨고 카페로 갈 때. 끝까지 줄어들 때까지 기다릴 수 있다
/// 시간은 실제 시간으로 잰다(게임 오버나 강화창으로 멈춰도 흐른다). 볼륨은 톱니 설정의 배경음 값을 곱한다.
/// </summary>
public class StageBgm : MonoBehaviour
{
    private enum End { Keep, Pause, Stop }

    private static StageBgm instance;

    [Tooltip("스테이지 순서대로(0 써니, 1 루나, 2 스타, 3 코가사)")]
    public AudioClip[] stageClips;

    [Range(0f, 1f)] public float volume = 0.6f;

    [Tooltip("곡이 작은 소리에서 커지는 시간(초). 곡을 바꾸거나 카페로 갈 때 줄이는 시간도 같다.")]
    [Min(0f)] public float fadeSeconds = 3f;

    [Tooltip("대화창이 뜰 때 곡이 잦아드는 시간(초). 뚝 끊기는 소리가 나지 않을 만큼만.")]
    [Min(0f)] public float muteSeconds = 0.3f;

    private AudioSource current;    // 지금 곡
    private AudioSource previous;   // 줄어드는 중인 앞 곡
    private int playing = -1;
    private bool muted;
    private float level;            // 지금 곡의 크기(0~1). 여기에 볼륨을 곱한다
    private Coroutine fade;

    private float Target => volume * SoundVolume.Bgm;

    private void Awake()
    {
        instance = this;
        current = NewSource();
        previous = NewSource();
    }

    private void OnEnable() => SoundVolume.Changed += ApplyVolume;
    private void OnDisable() => SoundVolume.Changed -= ApplyVolume;

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static void Play(int stage) => instance?.PlayStage(stage);
    public static void Mute() => instance?.MuteNow();
    public static void Resume() => instance?.ResumeNow();

    public static IEnumerator FadeOut()
    {
        if (instance == null) yield break;

        instance.playing = -1;
        yield return instance.StartFade(instance.fadeSeconds, 0f, End.Stop);
    }

    // 같은 곡이면 멈춘 자리부터 다시. 다른 곡이면 처음부터 작은 소리로 시작한다
    private void PlayStage(int stage)
    {
        if (stage == playing) { ResumeNow(); return; }
        if (stageClips == null || stage < 0 || stage >= stageClips.Length || stageClips[stage] == null) return;
        playing = stage;

        // 들리던 곡이 있으면 넘겨서 같이 줄이고, 멈춰 있던 곡은 그냥 끈다
        previous.Stop();
        if (!muted && current.isPlaying) (current, previous) = (previous, current);
        else current.Stop();
        muted = false;

        current.clip = stageClips[stage];
        level = 0f;
        current.volume = 0f;
        current.Play();
        StartFade(fadeSeconds, 1f, End.Keep);
    }

    private void MuteNow()
    {
        if (muted || !current.isPlaying) return;

        muted = true;
        previous.Stop();
        StartFade(muteSeconds, 0f, End.Pause);
    }

    private void ResumeNow()
    {
        if (!muted) return;

        muted = false;
        current.UnPause();
        StartFade(fadeSeconds, 1f, End.Keep);
    }

    private Coroutine StartFade(float seconds, float to, End end)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Fade(seconds, to, end));
        return fade;
    }

    // 지금 곡의 크기를 to까지 바꾼다. 앞 곡이 남아 있으면 같은 시간 동안 0까지 줄인다
    private IEnumerator Fade(float seconds, float to, End end)
    {
        float from = level;
        float previousFrom = previous.isPlaying ? previous.volume : 0f;

        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = t / seconds;
            level = Mathf.Lerp(from, to, k);
            current.volume = Target * level;
            previous.volume = previousFrom * (1f - k);
            yield return null;
        }

        level = to;
        current.volume = Target * level;
        previous.Stop();

        if (end == End.Pause) current.Pause();
        if (end == End.Stop) current.Stop();
        fade = null;
    }

    private void ApplyVolume()
    {
        if (current != null) current.volume = Target * level;
    }

    private AudioSource NewSource()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        return source;
    }
}
