using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>특정 날짜에 일어나는 이벤트 하나. 그날 영업이 끝나고 영수증을 닫으면 대화한다.</summary>
[Serializable]
public class DayEvent
{
    [Tooltip("이벤트가 일어나는 날. DayManager의 Day 숫자와 같다(1일째 = 1).\n" +
             "0은 씬에 들어오자마자(첫 영업 전) 하는 대화다.")]
    [Min(0)]
    public int day = 1;

    [Tooltip("할 대화. 0일차는 씬 시작 때, 나머지는 그날 영업이 끝났을 때 나온다. 줄마다 On Next로 연출(서명, 해금 등)을 끼울 수 있다.")]
    public DayLine[] lines;

    [Tooltip("대화가 끝난 뒤 실행할 함수(레시피 해금, 돈 지급 등). 1일차부터는 다음 날 Open 버튼이 나오기 직전에 불린다. 비워 둬도 된다.")]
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
///   1일차~   : 그날 영업이 끝나고(Close, 시간 다 됨) 영수증을 닫으면 대화를 하고,
///             끝까지 넘기면 On Finished를 부른 뒤 Open 버튼이 나온다.
///   상황 대화 : Talks에 이름(Key)과 대사를 적고, 코드에서 Play("이름", 끝나면) 으로 부른다.
///
/// 날짜 이벤트 대화에는 유카리가 찾아온다(Yukari Prefab을 넣었을 때).
///   손님처럼 입구 → 출발점으로 들어와 호유를 향해 걷고, 거리가 Talk Distance가 되면 대화를 시작한다.
///   유카리가 들어올 때부터 대화가 완전히 끝날 때까지 호유는 못 움직인다. 끝나면 유카리는 걸어 나간다.
///   대화 도중에 내보내려면 그 줄의 On Next에 DayEventManager.YukariLeave를 넣는다.
///   대화창이 숨겨진 채로 유카리가 나가고, 문밖으로 사라지면 대화창이 다시 떠서 다음 줄이 나온다.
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

    [Tooltip("엔딩 대화의 Talks 이름. 빚을 다 갚았고 마지막 날짜 이벤트가 지난 뒤에 유카리가 와서 한다. " +
             "그 대화의 On Finished에 엔딩 크레딧(EndingPanel.Show)을 넣는다.")]
    [SerializeField] private string endingTalkKey = "Ending";

    [Header("날짜 이벤트 때 찾아오는 유카리")]
    [Tooltip("YukariVisitor가 붙은 유카리 프리팹. 비워 두면 유카리 없이 대화만 한다.")]
    [SerializeField] private YukariVisitor yukariPrefab;

    [Tooltip("유카리와 보스 손님(유유코, 코가사, 요우무)이 호유와 이만큼 가까워지면 멈추고 대화를 시작한다.")]
    [SerializeField] private float talkDistance = 2f;

    /// <summary>찾아온 캐릭터(유카리, 보스 손님)가 호유와 이만큼 가까워지면 멈추고 대화한다.</summary>
    public float TalkDistance => talkDistance;

    /// <summary>날짜 이벤트 대화가 진행 중인지. 다른 입력을 막을 때 본다.</summary>
    public bool IsPlaying { get; private set; }

    private YukariVisitor _yukari;   // 지금 가게에 와 있는 유카리(대화 도중에 나가면 null)
    private Vector3 _start, _door;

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

    /// <summary>날짜 이벤트 중 가장 늦은 날. 엔딩 대화는 이날이 지난 뒤에만 나온다.</summary>
    public int LastEventDay
    {
        get
        {
            int last = 0;
            foreach (DayEvent e in events)
                if (e != null && e.day > last) last = e.day;
            return last;
        }
    }

    /// <summary>엔딩 대화가 Talks에 있는지.</summary>
    public bool HasEnding => FindTalk(endingTalkKey) != null;

    /// <summary>엔딩 대화: 유카리가 찾아와서 대화한다. 끝나면 그 대화의 On Finished(엔딩 크레딧), 그다음 onComplete.</summary>
    public void PlayEnding(Action onComplete)
    {
        KeyedTalk talk = FindTalk(endingTalkKey);
        if (talk == null) onComplete?.Invoke();
        else if (yukariPrefab == null || FanManager.Instance == null) PlayLines(talk.lines, talk.onFinished, onComplete);
        else StartCoroutine(VisitAndTalk(talk.lines, talk.onFinished, onComplete));
    }

    private KeyedTalk FindTalk(string key) => Array.Find(talks, t => t != null && t.key == key);

    /// <summary>
    /// 그날 이벤트 대화를 띄운다. 끝까지 넘기면 그날의 On Finished, 그다음 onComplete를 부른다.
    /// 이벤트가 없거나 대화창이 없으면 바로 onComplete(영업이 막히지 않게).
    /// </summary>
    public void Play(int day, Action onComplete)
    {
        DayEvent dayEvent = Find(day);
        if (dayEvent == null) onComplete?.Invoke();
        else if (yukariPrefab == null || FanManager.Instance == null) PlayLines(dayEvent.lines, dayEvent.onFinished, onComplete);
        else StartCoroutine(VisitAndTalk(dayEvent.lines, dayEvent.onFinished, onComplete));
    }

    // 유카리가 들어와 호유 앞까지 걸어오고 → 대화 → 끝나면 호유를 풀어 주고 유카리는 나간다
    private IEnumerator VisitAndTalk(DayLine[] lines, UnityEvent onFinished, Action onComplete)
    {
        IsPlaying = true;

        Player player = FindAnyObjectByType<Player>();
        if (player != null) player.Lock();

        FanManager fans = FanManager.Instance;
        _door = fans.doorPoint;
        _start = fans.startPoint;

        YukariVisitor yukari = Instantiate(yukariPrefab, fans.fanSpawner);
        yukari.transform.localPosition = _door;
        _yukari = yukari;

        yield return yukari.WalkLocal(_start);
        if (player != null) yield return yukari.Approach(player.transform, talkDistance);

        bool talked = false;
        PlayLines(lines, onFinished, () => talked = true);
        yield return new WaitUntil(() => talked);

        if (player != null) player.Unlock();

        // 대화 도중에 YukariLeave로 이미 나갔으면 그대로
        if (_yukari != null)
        {
            _yukari.Leave(_start, _door);
            _yukari = null;
        }

        IsPlaying = false;
        onComplete?.Invoke();
    }

    /// <summary>
    /// 대화 도중에 유카리를 내보낸다. 대사 한 줄의 On Next에 넣는다(예: "그럼 난 이만 갈게").
    /// 대화창이 숨겨진 채로 유카리가 출발점 → 입구로 걸어 나가고, 사라지면 다음 줄로 넘어간다.
    /// 나가는 순간 대화창의 유카리 그림은 지워지고, 나가는 동안은 화면에 그림이 하나도 없다.
    /// 유카리가 없으면 바로 다음 줄.
    /// </summary>
    public void YukariLeave()
    {
        if (dialogManager != null)
        {
            dialogManager.HidePortrait(DaySpeaker.Yukari);   // 유카리 그림은 지우고
            dialogManager.HidePortraitsDuringEvent();        // 나가는 동안은 호유 그림도 숨긴다
        }

        if (_yukari == null)
        {
            if (dialogManager != null) dialogManager.ContinueDialog();
            return;
        }

        YukariVisitor yukari = _yukari;
        _yukari = null;
        yukari.Leave(() => { if (dialogManager != null) dialogManager.ContinueDialog(); }, _start, _door);
    }

    /// <summary>
    /// Talks에서 그 이름의 대화를 띄운다. 끝까지 넘기면 그 대화의 On Finished, 그다음 onComplete.
    /// 이름이 없거나 대화창이 없으면 바로 onComplete(게임이 막히지 않게).
    /// </summary>
    public void Play(string key, Action onComplete)
    {
        KeyedTalk talk = FindTalk(key);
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