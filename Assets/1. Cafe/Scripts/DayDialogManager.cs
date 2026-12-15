using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Scene 1(영업 씬)에서 말하는 캐릭터.
/// 숫자를 직접 적어 둔다. 중간에 새 캐릭터를 끼워 넣어도 이미 적어 둔 대사의 화자가 밀리지 않는다.
/// 새 캐릭터는 안 쓴 숫자로 더한다.
/// </summary>
public enum DaySpeaker
{
    Narration = 0,   // 해설. 그림 없이 양쪽 다 흐리게
    Yukari = 1,
    Hou = 2,
    Yuyuko = 3,
    Youmu = 4,
    Kogasa = 5,
}

/// <summary>캐릭터와 그림, 서는 자리의 짝. DayDialogManager 인스펙터에서 한 번만 정한다.</summary>
[Serializable]
public struct DayPortrait
{
    public DaySpeaker speaker;
    public Sprite portrait;

    [Tooltip("체크하면 왼쪽, 아니면 오른쪽에 선다.")]
    public bool left;
}

/// <summary>Scene 1 대사 한 줄.</summary>
[Serializable]
public struct DayLine
{
    public DaySpeaker speaker;

    [TextArea(2, 4)]
    public string text;

    [Tooltip("이 줄을 넘길 때 실행할 함수. 넣으면 다음 줄로 바로 가지 않고, " +
             "그 함수가 DayDialogManager.ContinueDialog()를 불러야 다음 줄이 나온다. 비워 두면 평소대로.")]
    public UnityEvent onNext;
}

/// <summary>선택지 하나(대답 2개). DayDialogManager의 Choices 목록에 적고, On Next에서 ShowChoice(번호)로 띄운다.</summary>
[Serializable]
public struct DayChoice
{
    public string choice0;
    public string choice1;
}

/// <summary>
/// Scene 1(영업 씬)의 대화창. Scene 0의 CafeDialogManager와 따로 간다.
/// 왼쪽/오른쪽 그림, 가운데 대사. 말하는 쪽은 또렷하게, 듣는 쪽은 흐리게.
/// 대화를 열 때는 양쪽 다 비어 있고, 그쪽 캐릭터가 처음 말할 때 나타난다.
///
/// 바깥에서 쓰는 것:
///   Play(lines, onComplete) : 대사를 재생한다. 끝까지 넘기면 onComplete.
///   Advance()               : 다음 줄로. 대화창 버튼 OnClick에 연결해도 된다.
///   ContinueDialog()        : On Next에 넣은 함수가 끝났다고 알린다.
///   ShowChoice(번호)        : On Next에 넣는다. Choices 목록의 그 번호 선택지를 띄우고, 고르면 다음 줄로.
///   IsTalking               : 대화 중인지.
///   HidePortrait(캐릭터)    : 그 캐릭터가 서 있는 쪽 그림을 끈다(퇴장). 다시 말하면 다시 나타난다.
/// 진행(넘기기, 끝내기)은 DialogSystem이 맡는다. 넘기는 키는 인스펙터의 Dialog 칸에서 고른다.
/// </summary>
public class DayDialogManager : MonoBehaviour, IDialogView<DayLine>, IDialogEvents<DayLine>, IDialogSkip<DayLine>
{
    [Header("진행")]
    [SerializeField] private DialogSystem dialog = new DialogSystem(DialogSystem.Keys.LeftClick | DialogSystem.Keys.Space, 0.1f);

    [Header("캐릭터 그림")]
    [SerializeField] private DayPortrait[] portraits =
    {
        new DayPortrait { speaker = DaySpeaker.Yukari, left = true },
        new DayPortrait { speaker = DaySpeaker.Hou, left = false },
    };

    [Header("화면")]
    [Tooltip("대화창이 들어 있는 Canvas. 대화가 시작되면 켜고 끝나면 끈다. 늘 켜 둘 거면 비워 둔다.")]
    [SerializeField] private GameObject dialogCanvas;

    [Tooltip("대화창 전체. 대화가 없을 땐 꺼 둔다. 여기에 Button이 붙어 있으면 누를 때마다 다음 줄로 넘어간다(OnClick은 비워 둔다).")]
    [SerializeField] private GameObject talkUIObject;
    [SerializeField] private TextMeshProUGUI talkUI;
    [SerializeField] private Image leftImage;
    [SerializeField] private Image rightImage;

    [Tooltip("말하지 않는 쪽의 알파값.")]
    [Range(0f, 1f)]
    [SerializeField] private float dimAlpha = 0.5f;

    [Tooltip("켜면 On Next 이벤트 동안 대화창을 숨겼다가 ContinueDialog 때 다시 띄운다.")]
    [SerializeField] private bool hideTalkDuringEvent = true;

    [Header("선택지 (2개 고정)")]
    [Tooltip("[Button] Choice 0, [Button] Choice 1 순서로. 버튼 OnClick은 비워 둔다(여기서 자동으로 연결한다). " +
             "글자는 각 버튼 자식의 Text를 찾아서 바꾼다.")]
    [SerializeField] private Button[] choiceButtons = new Button[2];

    [Tooltip("선택지 목록. On Next에서 ShowChoice(번호)로 띄운다. 번호는 Element 번호(0부터).")]
    [SerializeField] private DayChoice[] choices = new DayChoice[0];

    private bool _holding;     // On Next 함수가 ContinueDialog를 불러 주길 기다리는 중
    private bool _choosing;    // 선택지가 떠 있는 중

    /// <summary>대화가 진행 중인지.</summary>
    public bool IsTalking => dialog.IsPlaying;

    private void Awake()
    {
        // 씬에 켜 둔 채로 저장해도 시작할 땐 안 보이게
        if (talkUIObject != null) talkUIObject.SetActive(false);

        // 대화창이 버튼이면 누를 때 다음 줄로. 코드에서 거니까 OnClick 칸은 비워 둔다
        Button talkButton = talkUIObject != null ? talkUIObject.GetComponent<Button>() : null;
        if (talkButton != null) talkButton.onClick.AddListener(Advance);

        for (int i = 0; i < choiceButtons.Length; i++)
        {
            if (choiceButtons[i] == null) continue;
            int index = i;   // 람다가 i를 그대로 잡지 않도록 복사
            choiceButtons[i].onClick.AddListener(() => PickChoice(index));
        }
        HideChoices();
    }

    // ───────────────────────── 바깥에서 부르는 것 ─────────────────────────

    /// <summary>대사를 처음부터 재생한다. 끝까지 넘기면 onComplete. 대사가 비어 있으면 바로 onComplete.</summary>
    public void Play(IReadOnlyList<DayLine> lines, Action onComplete = null)
    {
        if (lines == null || lines.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        if (dialogCanvas != null) dialogCanvas.SetActive(true);

        // 꺼진 오브젝트에서는 코루틴을 시작할 수 없다. 대화가 안 나오는 가장 흔한 원인이라 바로 알린다
        if (!gameObject.activeInHierarchy)
        {
            Debug.LogError($"[DayDialogManager] '{name}'이(가) 꺼져 있어서(또는 꺼진 부모 안에 있어서) 대화를 시작할 수 없다. " +
                           "DayDialogManager를 늘 켜져 있는 오브젝트로 옮길 것. 게임이 멈추지 않게 대화 없이 넘어간다.", this);
            onComplete?.Invoke();
            return;
        }

        StartCoroutine(dialog.Play(lines, this, onComplete));
    }

    /// <summary>다음 줄로 넘긴다. 대화 중이 아니면 아무 일도 없다.</summary>
    public void Advance() => dialog.Advance();

    /// <summary>On Next에 넣은 함수가 끝났다고 알린다. 기다리는 중이 아니면 아무 일도 없다.</summary>
    public void ContinueDialog() => _holding = false;

    /// <summary>
    /// On Next에 넣는다. Choices 목록의 index번 선택지를 버튼에 띄우고,
    /// 어느 쪽을 누르든 다음 줄로 간다.
    /// </summary>
    public void ShowChoice(int index)
    {
        if (choices == null || index < 0 || index >= choices.Length)
        {
            Debug.LogError($"[DayDialogManager] Choices에 {index}번 선택지가 없다. 그냥 다음 줄로 간다.", this);
            ContinueDialog();
            return;
        }

        _choosing = true;

        // On Next 동안 대화창을 숨기는 설정이어도, 선택지는 대화창 안에 있으니 다시 켠다
        if (talkUIObject != null) talkUIObject.SetActive(true);

        // 선택지는 대사창 안에 뜨니, 직전 대사는 지운다. 고른 뒤 다음 줄이 나오면서 다시 채워진다
        if (talkUI != null) talkUI.text = "";

        string[] texts = { choices[index].choice0, choices[index].choice1 };
        for (int i = 0; i < choiceButtons.Length && i < texts.Length; i++)
        {
            if (choiceButtons[i] == null) continue;
            SetLabel(choiceButtons[i], texts[i]);
            choiceButtons[i].gameObject.SetActive(true);
        }
    }

    private bool _portraitsHidden;   // 이번 On Next 동안 양쪽 그림을 숨겼는지

    /// <summary>
    /// 지금 On Next를 기다리는 동안 양쪽 그림을 다 숨긴다(퇴장 연출처럼 화면에 아무것도 없어야 할 때).
    /// 다음 대사로 넘어가면 그림이 있는 쪽은 다시 보인다.
    /// </summary>
    public void HidePortraitsDuringEvent()
    {
        _portraitsHidden = true;
        if (leftImage != null) leftImage.gameObject.SetActive(false);
        if (rightImage != null) rightImage.gameObject.SetActive(false);
    }

    /// <summary>그 캐릭터가 서 있는 쪽(왼쪽/오른쪽) 그림을 끈다. 대화 중에 퇴장할 때. 그 캐릭터가 다시 말하면 다시 나타난다.</summary>
    public void HidePortrait(DaySpeaker speaker)
    {
        if (TryGetPortrait(speaker, out DayPortrait portrait))
            SetSprite(portrait.left ? leftImage : rightImage, null);
    }

    // ───────────────────────── 화면 (IDialogView) ─────────────────────────

    void IDialogView<DayLine>.Open(IReadOnlyList<DayLine> lines)
    {
        if (AudioManager.instance != null) AudioManager.instance.MuteForTalk(true);   // 대화 중엔 카페 음악을 멈춘다

        if (talkUIObject != null)
        {
            talkUIObject.SetActive(true);
            if (!talkUIObject.activeInHierarchy)
                Debug.LogWarning($"[DayDialogManager] '{talkUIObject.name}'을 켰지만 부모가 꺼져 있어 안 보인다. " +
                                 "Dialog Canvas 칸에 그 Canvas를 넣거나 부모를 켜 둘 것.", talkUIObject);
        }

        SetSprite(leftImage, null);
        SetSprite(rightImage, null);
    }

    /// <summary>
    /// 대사 속 {이름} 자리에 넣을 말. 대화 도중 함수가 채운다(예: EventReward.CheckRecipes가 {recipe}).
    /// </summary>
    public static readonly Dictionary<string, string> Vars = new Dictionary<string, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVars() => Vars.Clear();

    private static string Fill(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
        foreach (KeyValuePair<string, string> pair in Vars)
            text = text.Replace("{" + pair.Key + "}", pair.Value);
        return text;
    }

    // {이름}만 적힌 줄이 빈 말로 채워지면 건너뛴다(예: 레시피를 안 열었을 때의 {recipeComplain})
    bool IDialogSkip<DayLine>.Skip(DayLine line, int index) =>
        !string.IsNullOrEmpty(line.text) && line.text.IndexOf('{') >= 0 && string.IsNullOrWhiteSpace(Fill(line.text));

    void IDialogView<DayLine>.Show(DayLine line, int index)
    {
        if (talkUI != null) talkUI.text = Fill(line.text);

        if (line.speaker == DaySpeaker.Narration)
        {
            // 해설: 이미 나온 사람만 흐리게. 안 나온 쪽은 계속 비어 있다
            SetAlpha(leftImage, dimAlpha);
            SetAlpha(rightImage, dimAlpha);
            return;
        }

        if (!TryGetPortrait(line.speaker, out DayPortrait portrait))
        {
            Debug.LogWarning($"[DayDialogManager] {line.speaker}의 그림이 Portraits 표에 없다.", this);
            return;
        }

        // 말하는 쪽 자리에 그림을 세우고(처음이면 여기서 나타난다) 또렷하게, 반대쪽은 흐리게
        SetSprite(portrait.left ? leftImage : rightImage, portrait.portrait);
        SetAlpha(leftImage, portrait.left ? 1f : dimAlpha);
        SetAlpha(rightImage, portrait.left ? dimAlpha : 1f);
    }

    void IDialogView<DayLine>.Close()
    {
        _holding = false;   // 이벤트를 기다리던 중에 끊겼으면 기다림도 푼다
        _choosing = false;
        HideChoices();

        if (talkUI != null) talkUI.text = "";
        if (talkUIObject != null) talkUIObject.SetActive(false);
        if (dialogCanvas != null) dialogCanvas.SetActive(false);

        if (AudioManager.instance != null) AudioManager.instance.MuteForTalk(false);
    }

    // ───────────────────────── 줄 사이 이벤트 (On Next) ─────────────────────────

    IEnumerator IDialogEvents<DayLine>.AfterLine(DayLine line, int index) =>
        DialogSystem.HasCalls(line.onNext) ? Hold(line.onNext) : null;

    private IEnumerator Hold(UnityEvent onNext)
    {
        // 함수 안에서 곧바로 ContinueDialog를 불러도 놓치지 않게 먼저 기다리는 상태로 둔다
        _holding = true;

        // 대화창을 끄면 이 오브젝트까지 꺼지는 배치면 숨기지 않는다(코루틴이 같이 죽는다)
        bool hide = hideTalkDuringEvent && talkUIObject != null && !transform.IsChildOf(talkUIObject.transform);
        if (hide) talkUIObject.SetActive(false);

        // 함수에서 에러가 나도 대화가 멈추지 않게, 에러를 띄우고 다음 줄로
        try { onNext.Invoke(); }
        catch (Exception e)
        {
            Debug.LogException(e, this);
            _holding = false;
        }

        // 함수가 ContinueDialog를 안 부르면 대화가 멈춘 채로 남는다. 10초 넘게 기다리면 어느 함수인지 알린다
        float warnAt = Time.unscaledTime + 10f;
        while (_holding)
        {
            if (warnAt > 0f && Time.unscaledTime >= warnAt)
            {
                Debug.LogWarning($"[{GetType().Name}] On Next({DialogSystem.DescribeCalls(onNext)})가 10초째 ContinueDialog를 안 불러 대화가 멈춰 있다. " +
                                 "그 줄 On Next에 다음 줄로 넘겨 주는 함수만 넣었는지 확인할 것.", this);
                warnAt = 0f;
            }
            yield return null;
        }

        if (hide && dialog.IsPlaying) talkUIObject.SetActive(true);

        // 숨겼던 그림 되살리기(HidePortrait로 지운 쪽은 그림이 없어서 그대로 꺼져 있다)
        if (_portraitsHidden)
        {
            _portraitsHidden = false;
            if (leftImage != null) leftImage.gameObject.SetActive(leftImage.sprite != null);
            if (rightImage != null) rightImage.gameObject.SetActive(rightImage.sprite != null);
        }
    }

    // ───────────────────────── 선택지 ─────────────────────────

    private void PickChoice(int index)
    {
        if (!_choosing) return;   // 두 번 눌리는 것 방지

        _choosing = false;
        HideChoices();

        // 버튼을 누른 그 클릭이 다음 줄 넘기기로까지 처리되지 않게 한 프레임 뒤에 이어 간다
        StartCoroutine(ContinueNextFrame());
    }

    private IEnumerator ContinueNextFrame()
    {
        yield return null;
        ContinueDialog();
    }

    private void HideChoices()
    {
        foreach (Button button in choiceButtons)
            if (button != null) button.gameObject.SetActive(false);
    }

    private static void SetLabel(Button button, string text)
    {
        TMP_Text tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) { tmp.text = text; return; }

        Text legacy = button.GetComponentInChildren<Text>(true);
        if (legacy != null) legacy.text = text;
    }

    // ───────────────────────── 안 ─────────────────────────

    private bool TryGetPortrait(DaySpeaker speaker, out DayPortrait result)
    {
        if (portraits != null)
        {
            foreach (DayPortrait pair in portraits)
            {
                if (pair.speaker != speaker) continue;
                result = pair;
                return true;
            }
        }

        result = default;
        return false;
    }

    private static void SetSprite(Image image, Sprite sprite)
    {
        if (image == null) return;

        image.sprite = sprite;
        image.gameObject.SetActive(sprite != null);
    }

    private static void SetAlpha(Image image, float alpha)
    {
        if (image == null) return;

        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}