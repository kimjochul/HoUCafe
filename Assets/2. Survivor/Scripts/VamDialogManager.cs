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

/// <summary>대사 한 줄. 말하는 사람을 고르고 내용을 적는다.</summary>
[Serializable]
public struct DialogueLine
{
    public DialogueSpeaker speaker;

    [TextArea(2, 4)]
    public string text;
}

/// <summary>
/// 뱀서라이크의 대사와 대화창.
/// 왼쪽 아래 플레이어, 오른쪽 아래 상대, 가운데 대사 글상자.
/// 말하는 쪽은 또렷하게, 듣는 쪽은 흐리게 보여 준다.
///
/// 진행(넘기기, 끝내기)은 DialogSystem이 맡는다. 여기는 대사 데이터와 화면만 가진다.
/// 시간은 멈추지 않는다. 대화 중에도 플레이어는 움직이고 쏠 수 있다.
/// 멈춰 둬야 하는 쪽(보스)은 GameManager가 따로 세워 둔다.
///
/// GameManager는 언제 말할지만 정하고, 뭘 말할지는 여기만 안다.
/// </summary>
public class VamDialogManager : MonoBehaviour, IDialogView<DialogueLine>
{
    [Header("진행")]
    [SerializeField] private DialogSystem dialog = new DialogSystem(DialogSystem.Keys.Space | DialogSystem.Keys.LeftClick, 0f);

    [Header("시작")]
    [Tooltip("씬에 들어오자마자 할 대사.")]
    [SerializeField] private DialogueLine[] intro;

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

    [Tooltip("말하지 않는 쪽의 알파값.")]
    [Range(0f, 1f)]
    [SerializeField] private float dimAlpha = 0.5f;

    [SerializeField] private TMP_Text dialogueText;

    /// <summary>대화가 진행 중인지.</summary>
    public bool IsPlaying => dialog.IsPlaying;

    private void Awake()
    {
        // Awake에서 꺼야 씬에 켜둔 채로 저장해도 시작할 때 안 보인다
        if (panel != null) panel.SetActive(false);
    }

    // ───────────────────────── 바깥에서 부르는 것 ─────────────────────────

    /// <summary>씬 시작 대사.</summary>
    public IEnumerator PlayIntro() => dialog.Play(intro, this);

    /// <summary>보스가 나타나 서 있는 동안의 대사. 스테이지 번호는 1부터. 적어 둔 게 없으면 그냥 넘어간다.</summary>
    public IEnumerator PlayBossStart(int stage) => dialog.Play(BossStartOf(stage), this);

    /// <summary>보스를 잡은 뒤의 대사. 스테이지 번호는 1부터.</summary>
    public IEnumerator PlayBossEnd(int stage) => dialog.Play(BossEndOf(stage), this);

    /// <summary>다음 줄로 넘긴다. 화면의 버튼에 연결해서 써도 된다.</summary>
    public void Advance() => dialog.Advance();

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
        SetPortrait(FirstPortrait(lines));
    }

    void IDialogView<DialogueLine>.Show(DialogueLine line, int index)
    {
        if (dialogueText != null) dialogueText.text = line.text;

        bool playerSpeaking = line.speaker == DialogueSpeaker.Player;

        // 플레이어 대사일 땐 상대를 그대로 둔다. 흐려지기만 하고 자리는 지킨다.
        if (!playerSpeaking) SetPortrait(PortraitOf(line.speaker));

        SetAlpha(playerImage, playerSpeaking ? 1f : dimAlpha);
        SetAlpha(otherImage, playerSpeaking ? dimAlpha : 1f);
    }

    void IDialogView<DialogueLine>.Close()
    {
        if (panel != null) panel.SetActive(false);
    }

    /// <summary>이 대화에서 처음 말하는 상대의 초상화. 혼잣말뿐이면 null.</summary>
    private Sprite FirstPortrait(IReadOnlyList<DialogueLine> lines)
    {
        foreach (DialogueLine line in lines)
            if (line.speaker != DialogueSpeaker.Player) return PortraitOf(line.speaker);

        return null;
    }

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

    /// <summary>오른쪽 초상화를 갈아끼운다. 상대가 없으면 아예 숨긴다.</summary>
    private void SetPortrait(Sprite portrait)
    {
        if (otherImage == null) return;

        otherImage.sprite = portrait;
        otherImage.gameObject.SetActive(portrait != null);
    }

    private static void SetAlpha(Image image, float alpha)
    {
        if (image == null) return;

        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}