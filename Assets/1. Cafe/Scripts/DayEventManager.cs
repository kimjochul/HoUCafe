using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>특정 날짜에 일어나는 이벤트 하나. 그날 영업을 열기 전에 대화부터 한다.</summary>
[Serializable]
public class DayEvent
{
    [Tooltip("이벤트가 일어나는 날. DayManager의 Day 숫자와 같다(1일째 = 1).\n" +
             "0은 씬에 들어오자마자(첫 영업 전) 하는 대화다.")]
    [Min(0)]
    public int day = 1;

    [Tooltip("할 대화. 0일차는 씬 시작 때, 나머지는 그날 영업 시작 버튼을 눌렀을 때 나온다. 줄마다 On Next로 연출(서명 등)을 끼울 수 있다.")]
    public DayLine[] lines;

    [Tooltip("대화가 끝난 뒤 실행할 함수(레시피 해금, 돈 지급 등). 1일차부터는 영업 시작 직전에 불린다. 비워 둬도 된다.")]
    public UnityEvent onFinished;
}

/// <summary>날짜가 아니라 상황에 맞춰 부르는 대화 하나(보스 등장 등). 코드에서 이름(Key)으로 부른다.</summary>
[Serializable]
public class KeyedTalk
{
    [Tooltip("코드에서 부르는 이름. 예: Yuyuko")]
    public string key;

    public DayLine[] lines;

    [Tooltip("대화가 끝난 뒤 실행할 함수. 비워 둬도 된다.")]
    public UnityEvent onFinished;
}

/// <summary>
/// 지정한 날짜에만 영업 전 대화를 띄운다.
///
///   0일차    : 씬에 들어오자마자 대화. 끝나면 영업 시작 버튼이 나온다.
///   1일차~   : 영업 시작 버튼을 누르면, 그날이 여기 적힌 날이면 대화를 먼저 하고
///             끝까지 넘기면 On Finished를 부른 뒤 영업이 시작된다. 이벤트가 없는 날은 바로 시작한다.
///   상황 대화 : Talks에 이름(Key)과 대사를 적고, 코드에서 Play("이름", 끝나면) 으로 부른다.
/// 대화는 씬의 DayDialogManager가 보여 준다.
/// </summary>
public class DayEventManager : MonoBehaviour
{
    public static DayEventManager Instance { get; private set; }

    [Tooltip("대화를 보여 줄 DayDialogManager. 비워 두면 씬에서 찾는다.")]
    [SerializeField] private DayDialogManager dialogManager;

    [Tooltip("날짜별 이벤트. 순서는 상관없다. 같은 날을 두 번 적으면 위의 것만 쓴다.")]
    [SerializeField] private DayEvent[] events = new DayEvent[0];

    [Tooltip("상황 대화(보스 등장 등). 코드에서 Play(\"이름\")으로 부른다.")]
    [SerializeField] private KeyedTalk[] talks = new KeyedTalk[0];

    /// <summary>날짜 이벤트 대화가 진행 중인지. 다른 입력을 막을 때 본다.</summary>
    public bool IsPlaying { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[DayEventManager] 씬에 둘 이상 있다. 이것은 지운다.", this);
            Destroy(this);
            return;
        }

        Instance = this;
        if (dialogManager == null) dialogManager = FindAnyObjectByType<DayDialogManager>();
        if (dialogManager == null) Debug.LogError("[DayEventManager] 씬에 DayDialogManager가 없다. 이벤트 대화를 띄울 수 없다.", this);

        WarnDuplicateDays();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>그날 이벤트가 있는지.</summary>
    public bool HasEvent(int day) => Find(day) != null;

    /// <summary>
    /// 그날 이벤트 대화를 띄운다. 끝까지 넘기면 그날의 On Finished, 그다음 onComplete를 부른다.
    /// 이벤트가 없거나 대화창이 없으면 바로 onComplete(영업이 막히지 않게).
    /// </summary>
    public void Play(int day, Action onComplete)
    {
        DayEvent dayEvent = Find(day);
        if (dayEvent == null) onComplete?.Invoke();
        else PlayLines(dayEvent.lines, dayEvent.onFinished, onComplete);
    }

    /// <summary>
    /// Talks에서 그 이름의 대화를 띄운다. 끝까지 넘기면 그 대화의 On Finished, 그다음 onComplete.
    /// 이름이 없거나 대화창이 없으면 바로 onComplete(게임이 막히지 않게).
    /// </summary>
    public void Play(string key, Action onComplete)
    {
        KeyedTalk talk = Array.Find(talks, t => t != null && t.key == key);
        if (talk == null)
        {
            Debug.LogWarning($"[DayEventManager] Talks에 '{key}' 대화가 없다. 대화 없이 넘어간다.", this);
            onComplete?.Invoke();
            return;
        }

        PlayLines(talk.lines, talk.onFinished, onComplete);
    }

    private void PlayLines(DayLine[] lines, UnityEvent onFinished, Action onComplete)
    {
        if (dialogManager == null)
        {
            onComplete?.Invoke();
            return;
        }

        IsPlaying = true;
        dialogManager.Play(lines, () =>
        {
            IsPlaying = false;
            onFinished?.Invoke();
            onComplete?.Invoke();
        });
    }

    private DayEvent Find(int day)
    {
        if (events == null) return null;

        foreach (DayEvent dayEvent in events)
            if (dayEvent != null && dayEvent.day == day) return dayEvent;

        return null;
    }

    private void WarnDuplicateDays()
    {
        if (events == null) return;

        for (int i = 0; i < events.Length; i++)
            for (int j = i + 1; j < events.Length; j++)
                if (events[i] != null && events[j] != null && events[i].day == events[j].day)
                    Debug.LogWarning($"[DayEventManager] {events[i].day}일 이벤트가 두 번 적혀 있다({i}번, {j}번). {i}번만 쓴다.", this);
    }
}