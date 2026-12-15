using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 말하는 캐릭터. 초상화는 VamDialogManager에 한 번만 꽂아 두고 여기서는 이름만 고른다.
///
/// 캐릭터를 늘리려면 여기에 한 줄, VamDialogManager의 초상화 칸에 한 줄,
/// PortraitOf의 switch에 한 줄. 세 군데다.
/// </summary>
public enum DialogueSpeaker
{
    Player,
    Yukari,
    Sunny,
    Luna,
    Star,
    Kogasa
}

/// <summary>
/// 줄을 넘긴 뒤, 다음 줄을 보여 주기 전에 일어날 연출. 대부분의 줄은 None이다.
/// 무엇을 할지는 GameManager가 정한다(SetCueHandler). 대화창은 언제인지만 알린다.
/// </summary>
public enum DialogueCue
{
    None,

    /// <summary>쓰러졌을 때의 패널이 뜨고 화면이 암전된다. 대화창과 상대 초상화만 남는다.</summary>
    Blackout,

    /// <summary>다시 밝아지고 패널에 이어하기 버튼이 나타났다가 패널이 닫힌다.</summary>
    RevealContinue,
}

/// <summary>대사 한 줄. 말하는 사람을 고르고 내용을 적는다.</summary>
[Serializable]
public struct DialogueLine
{
    public DialogueSpeaker speaker;

    [TextArea(2, 4)]
    public string text;

    [Tooltip("0보다 크면 이만큼(초) 뒤에 저절로 넘어가고, 그동안은 넘길 수 없다. 0이면 입력을 기다린다.")]
    [Min(0f)]
    public float autoAdvance;

    [Tooltip("이 줄을 넘긴 뒤 일어날 연출. 보통은 None.")]
    public DialogueCue cue;
}

/// <summary>대사 묶음 하나. 인스펙터에서 배열 안에 배열을 펼쳐 쓰려고 감싼다.</summary>
[Serializable]
public struct DialogueSet
{
    public DialogueLine[] lines;
}

/// <summary>
/// 뱀서라이크의 대사와 대화창.
/// 왼쪽 아래 플레이어, 오른쪽 아래 상대, 가운데 대사 글상자.
/// 말하는 쪽은 또렷하게, 듣는 쪽은 흐리게 보여 준다.
///
/// 진행(넘기기, 끝내기)은 DialogSystem이 맡는다. 여기는 대사 데이터와 화면만 가진다.
/// 시간은 멈추지 않는다. 대화 중에도 플레이어는 움직일 수 있지만 쏘지는 못한다(AimInput을 막는다).
/// 멈춰 둬야 하는 쪽(보스)은 GameManager가 따로 세워 둔다.
///
/// GameManager는 언제 말할지만 정하고, 뭘 말할지는 여기만 안다.
/// </summary>
public class VamDialogManager : MonoBehaviour,
    IDialogView<DialogueLine>, IDialogEvents<DialogueLine>, IDialogAuto<DialogueLine>
{
    [Header("진행")]
    [SerializeField] private DialogSystem dialog = new DialogSystem(DialogSystem.Keys.Space | DialogSystem.Keys.LeftClick, 0f);

    [Header("시작")]
    [Tooltip("씬에 들어오자마자 할 대사. 도전 횟수(ChallengeLog)마다 다르다. " +
             "0번이 첫 도전, 1번이 두 번째 도전… 횟수가 칸 수보다 많으면 마지막 칸을 계속 쓴다.")]
    [SerializeField] private DialogueSet[] intros;

    // BossStart는 보스가 나타나 서 있는 동안, BossEnd는 보스를 잡은 뒤.
    // 비워 두면 그 대목은 그냥 넘어간다.

    [Header("1스테이지")]
    [SerializeField] private DialogueLine[] stage1BossStart;
    [SerializeField] private DialogueLine[] stage1BossEnd;

    [Header("2스테이지")]
    [SerializeField] private DialogueLine[] stage2BossStart;
    [SerializeField] private DialogueLine[] stage2BossEnd;

    [Header("3스테이지")]
    [SerializeField] private DialogueLine[] stage3BossStart;
    [SerializeField] private DialogueLine[] stage3BossEnd;

    [Header("4스테이지")]
    [SerializeField] private DialogueLine[] stage4BossStart;
    [SerializeField] private DialogueLine[] stage4BossEnd;

    [Header("화면")]
    [Tooltip("대화창 전체를 담은 오브젝트. 대화가 없을 땐 꺼둔다.")]
    [SerializeField] private GameObject panel;

    [Tooltip("왼쪽 아래 플레이어 초상화. 스프라이트는 여기 붙은 Image에 미리 꽂아 둔다.")]
    [SerializeField] private Image playerImage;

    [Tooltip("오른쪽 아래 상대 초상화. 스프라이트는 아래 칸에서 갈아끼우니 비워 둬도 된다.")]
    [SerializeField] private Image otherImage;

    [Header("상대 초상화")]
    [SerializeField] private Sprite yukariPortrait;
    [SerializeField] private Sprite sunnyPortrait;
    [SerializeField] private Sprite lunaPortrait;
    [SerializeField] private Sprite starPortrait;
    [SerializeField] private Sprite kogasaPortrait;

    [Header("상대 초상화 크기")]
    [Tooltip("유카리, 코가사. 씬에 놓아둔 [Image] Character 자리 그대로.")]
    [SerializeField] private Vector2 portraitSize = new Vector2(500f, 500f);

    [Tooltip("요정 셋(써니, 루나, 스타). 그림 비율이 달라 크기를 따로 둔다.")]
    [SerializeField] private Vector2 fairySize = new Vector2(320f, 480f);

    [Tooltip("요정 그림은 발끝이 그림 바닥에 닿아 있어서 이만큼 위로 올린다.")]
    [SerializeField] private float fairyRaise = 100f;

    [Tooltip("말하지 않는 쪽의 알파값.")]
    [Range(0f, 1f)]
    [SerializeField] private float dimAlpha = 0.5f;

    [SerializeField] private TMP_Text dialogueText;

    [Header("암전")]
    [Tooltip("어두워지거나 밝아지는 데 걸리는 시간(초, 실제 시간).")]
    [Min(0f)]
    [SerializeField] private float darkenSeconds = 0.6f;

    [Tooltip("암전하는 동안 대화창 캔버스를 올릴 순서. 검은 막은 이것보다 하나 아래에 깐다. " +
             "다른 캔버스(게임 화면 10, 치지직 20)보다 커야 그것들을 다 덮는다.")]
    [SerializeField] private int blackoutSortingOrder = 1000;

    private Func<DialogueCue, IEnumerator> _cueHandler;
    private CanvasGroup _blackout;      // 처음 암전할 때 만든다
    private Canvas _dialogCanvas;
    private int _dialogSortingOrder;
    private Vector2 _portraitPosition;  // 씬에 놓아둔 상대 초상화 자리

    /// <summary>대화가 진행 중인지.</summary>
    public bool IsPlaying => dialog.IsPlaying;

    private void Awake()
    {
        // 대화 중엔 클릭이 대사 넘기기라 탄이 나가지 않게 한다
        AimInput.SetBlocker(() => IsPlaying);

        if (otherImage != null) _portraitPosition = otherImage.rectTransform.anchoredPosition;

        // Awake에서 꺼야 씬에 켜둔 채로 저장해도 시작할 때 안 보인다
        if (panel != null) panel.SetActive(false);
    }

    // 씬을 나가면 막는 걸 푼다(AimInput은 static이라 씬이 바뀌어도 남는다)
    private void OnDestroy() => AimInput.SetBlocker(null);

    // ───────────────────────── 바깥에서 부르는 것 ─────────────────────────

    /// <summary>씬 시작 대사. attempt번째 도전(1부터)에 맞는 묶음을 고른다.</summary>
    public IEnumerator PlayIntro(int attempt) => dialog.Play(IntroOf(attempt), this);

    /// <summary>줄에 붙은 연출(DialogueCue)을 맡을 쪽을 건다. 그쪽이 돌려준 코루틴이 끝나야 다음 줄로 간다.</summary>
    public void SetCueHandler(Func<DialogueCue, IEnumerator> handler) => _cueHandler = handler;

    /// <summary>
    /// 화면을 암전하거나(on) 다시 밝힌다. 암전하면 검은 막이 모든 화면을 덮고,
    /// 대화창(글상자와 상대 초상화)만 그 위에 남는다. 플레이어 초상화는 숨긴다.
    /// 시간이 멈춰 있어도 돈다(실제 시간).
    /// </summary>
    public IEnumerator Darken(bool on)
    {
        if (on) RaiseAboveBlackout(true);

        float from = on ? 0f : 1f;
        float to = on ? 1f : 0f;

        for (float t = 0f; t < darkenSeconds; t += Time.unscaledDeltaTime)
        {
            _blackout.alpha = Mathf.Lerp(from, to, t / darkenSeconds);
            yield return null;
        }

        _blackout.alpha = to;

        if (!on) RaiseAboveBlackout(false);
    }

    /// <summary>보스가 나타나 서 있는 동안의 대사. 스테이지 번호는 1부터. 적어 둔 게 없으면 그냥 넘어간다.</summary>
    public IEnumerator PlayBossStart(int stage) => dialog.Play(BossStartOf(stage), this);

    /// <summary>보스를 잡은 뒤의 대사. 스테이지 번호는 1부터.</summary>
    public IEnumerator PlayBossEnd(int stage) => dialog.Play(BossEndOf(stage), this);

    /// <summary>다음 줄로 넘긴다. 화면의 버튼에 연결해서 써도 된다.</summary>
    public void Advance() => dialog.Advance();

    private DialogueLine[] IntroOf(int attempt)
    {
        if (intros == null || intros.Length == 0) return null;

        int index = Mathf.Clamp(attempt - 1, 0, intros.Length - 1);
        return intros[index].lines;
    }

    private DialogueLine[] BossStartOf(int stage)
    {
        switch (stage)
        {
            case 1: return stage1BossStart;
            case 2: return stage2BossStart;
            case 3: return stage3BossStart;
            case 4: return stage4BossStart;
            default: return null;
        }
    }

    private DialogueLine[] BossEndOf(int stage)
    {
        switch (stage)
        {
            case 1: return stage1BossEnd;
            case 2: return stage2BossEnd;
            case 3: return stage3BossEnd;
            case 4: return stage4BossEnd;
            default: return null;
        }
    }

    // ───────────────────────── 화면 (IDialogView) ─────────────────────────

    // 첫 줄이 플레이어 대사여도 상대가 이미 서 있어야 하니, 먼저 나올 초상화를 찾아 걸어 둔다.
    // 이게 없으면 직전 스테이지 캐릭터가 한 줄 동안 남는다.
    void IDialogView<DialogueLine>.Open(IReadOnlyList<DialogueLine> lines)
    {
        if (panel != null) panel.SetActive(true);
        SetPortrait(FirstSpeaker(lines));
    }

    void IDialogView<DialogueLine>.Show(DialogueLine line, int index)
    {
        if (dialogueText != null) dialogueText.text = line.text;

        bool playerSpeaking = line.speaker == DialogueSpeaker.Player;

        // 플레이어 대사일 땐 상대를 그대로 둔다. 흐려지기만 하고 자리는 지킨다.
        if (!playerSpeaking) SetPortrait(line.speaker);

        SetAlpha(playerImage, playerSpeaking ? 1f : dimAlpha);
        SetAlpha(otherImage, playerSpeaking ? dimAlpha : 1f);
    }

    void IDialogView<DialogueLine>.Close()
    {
        if (panel != null) panel.SetActive(false);
    }

    // 저절로 넘어가는 줄
    float IDialogAuto<DialogueLine>.AutoAdvance(DialogueLine line, int index) => line.autoAdvance;

    // 줄을 넘긴 뒤의 연출. 맡을 쪽이 없으면 그냥 넘어간다
    IEnumerator IDialogEvents<DialogueLine>.AfterLine(DialogueLine line, int index) =>
        line.cue != DialogueCue.None && _cueHandler != null ? _cueHandler(line.cue) : null;

    // ───────────────────────── 암전 ─────────────────────────

    /// <summary>
    /// 암전 동안 대화창을 검은 막 위로 올리고 플레이어 초상화를 숨긴다. off면 되돌린다.
    /// 모든 캔버스가 Screen Space - Overlay라 정렬 순서(sortingOrder)만으로 위아래가 정해진다.
    /// </summary>
    private void RaiseAboveBlackout(bool raise)
    {
        if (_blackout == null) _blackout = CreateBlackout();

        if (_dialogCanvas == null && panel != null)
        {
            _dialogCanvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            _dialogSortingOrder = _dialogCanvas.sortingOrder;
        }

        _blackout.gameObject.SetActive(raise);
        if (_dialogCanvas != null) _dialogCanvas.sortingOrder = raise ? blackoutSortingOrder : _dialogSortingOrder;
        if (playerImage != null) playerImage.gameObject.SetActive(!raise);
    }

    /// <summary>
    /// 화면 전체를 덮는 검은 막. 대화창 바로 아래 순서의 캔버스로 만든다. 클릭은 막지 않는다.
    ///
    /// 다른 캔버스 안에 두면 안 된다. 캔버스 안의 캔버스는 화면 크기를 따르지 않고(기본 100x100)
    /// 정렬 순서도 부모를 따라서, 가운데 작은 네모만 까매진다. 그래서 맨 위(부모 없음)에 따로 두고,
    /// 카페에서 이 씬을 얹어 열었을 때 카페 쪽에 남지 않게 이 씬으로 옮겨 둔다.
    /// </summary>
    private CanvasGroup CreateBlackout()
    {
        GameObject root = new GameObject("Blackout", typeof(Canvas), typeof(CanvasGroup));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = blackoutSortingOrder - 1;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(root.transform, false);

        RectTransform rect = (RectTransform)fill.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = fill.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        root.SetActive(false);
        return group;
    }

    /// <summary>이 대화에서 처음 말하는 상대. 혼잣말뿐이면 Player(초상화 없음).</summary>
    private static DialogueSpeaker FirstSpeaker(IReadOnlyList<DialogueLine> lines)
    {
        foreach (DialogueLine line in lines)
            if (line.speaker != DialogueSpeaker.Player) return line.speaker;

        return DialogueSpeaker.Player;
    }

    private static bool IsFairy(DialogueSpeaker speaker) =>
        speaker == DialogueSpeaker.Sunny || speaker == DialogueSpeaker.Luna || speaker == DialogueSpeaker.Star;

    /// <summary>캐릭터에 걸어둔 초상화. 플레이어는 왼쪽 Image가 따로 들고 있어서 null.</summary>
    private Sprite PortraitOf(DialogueSpeaker speaker)
    {
        switch (speaker)
        {
            case DialogueSpeaker.Yukari: return yukariPortrait;
            case DialogueSpeaker.Sunny: return sunnyPortrait;
            case DialogueSpeaker.Luna: return lunaPortrait;
            case DialogueSpeaker.Star: return starPortrait;
            case DialogueSpeaker.Kogasa: return kogasaPortrait;
            default: return null;
        }
    }

    /// <summary>오른쪽 초상화를 그 캐릭터로 갈아끼운다. 요정이면 크기와 높이를 요정용으로. 상대가 없으면 아예 숨긴다.</summary>
    private void SetPortrait(DialogueSpeaker speaker)
    {
        if (otherImage == null) return;

        Sprite portrait = PortraitOf(speaker);
        otherImage.sprite = portrait;
        otherImage.gameObject.SetActive(portrait != null);

        bool fairy = IsFairy(speaker);
        otherImage.rectTransform.sizeDelta = fairy ? fairySize : portraitSize;
        otherImage.rectTransform.anchoredPosition = _portraitPosition + (fairy ? Vector2.up * fairyRaise : Vector2.zero);
    }

    private static void SetAlpha(Image image, float alpha)
    {
        if (image == null) return;

        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}