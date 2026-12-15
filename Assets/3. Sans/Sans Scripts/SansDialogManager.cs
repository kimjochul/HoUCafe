using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>누가 말하는지.</summary>
public enum DialogSpeaker { Player, Boss }

/// <summary>대사 한 줄. 인스펙터에서도 편집할 수 있습니다.</summary>
[Serializable]
public struct DialogLine
{
    public DialogSpeaker speaker;

    [TextArea(1, 4)]
    public string text;

    public DialogLine(DialogSpeaker speaker, string text)
    {
        this.speaker = speaker;
        this.text = text;
    }
}

/// <summary>
/// 샌즈전 대화창. 플레이어 / 보스 대화창을 번갈아 띄운다.
/// 마지막 줄까지 넘기면 onComplete 콜백을 부른다. 씬마다 하나씩 두고 쓴다.
///
/// 진행(넘기기, 끝내기, 끊기)은 DialogSystem이 맡는다. 여기는 두 대화창을 켜고 끄는 일만 한다.
/// 바깥에서 쓰던 함수(Play, ShowText, Stop, WaitForInput, IsPlaying, instance)는 그대로다.
/// </summary>
public class SansDialogManager : MonoBehaviour, IDialogView<DialogLine>
{
    public static SansDialogManager instance;

    [Header("진행")]
    [SerializeField] private DialogSystem dialog = new DialogSystem(DialogSystem.Keys.Z | DialogSystem.Keys.Enter, 0.15f);

    [Header("플레이어 대화창")]
    [Tooltip("Image Player Dialog box")]
    public GameObject playerBox;

    [Tooltip("Text Player Dialog Text")]
    public TMP_Text playerText;

    [Header("보스 대화창")]
    [Tooltip("Image Boss Dialog box")]
    public GameObject bossBox;

    [Tooltip("Text Boss Dialog Text")]
    public TMP_Text bossText;

    [Header("설정")]
    [Tooltip("체크하면 대화가 끝날 때 두 창을 모두 닫습니다.")]
    public bool hideOnFinish = true;

    /// <summary>대화가 진행 중인지. 다른 스크립트가 입력을 막을 때 참고하세요.</summary>
    public bool IsPlaying => dialog.IsPlaying;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);

        dialog.Advanced += SansSfx.Select;   // Z로 넘길 때 "띵"
        ShowBox(null);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ───────── 외부에서 호출 ─────────

    /// <summary>여러 줄을 순서대로 띄운다. 진행 중인 대화가 있으면 끊고 새로 시작한다.</summary>
    public void Play(DialogLine[] lines, Action onComplete = null)
    {
        StartCoroutine(dialog.Play(lines, this, onComplete));
    }

    /// <summary>한 명이 여러 줄을 말할 때 쓰는 간편 버전.</summary>
    public void Play(DialogSpeaker speaker, string[] texts, Action onComplete = null)
        => Play(ToLines(speaker, texts), onComplete);

    /// <summary>
    /// 코루틴에서 기다릴 때 쓴다. yield return 하면 마지막 줄을 넘길 때 끝난다.
    /// Stop이나 다른 대화로 끊겨도 끝난다(기다리던 쪽이 멈춰 버리지 않는다).
    /// 진행은 부르는 쪽의 코루틴에서 돈다.
    /// </summary>
    public IEnumerator PlayRoutine(DialogSpeaker speaker, string[] texts)
        => dialog.Play(ToLines(speaker, texts), this);

    private static DialogLine[] ToLines(DialogSpeaker speaker, string[] texts)
    {
        if (texts == null || texts.Length == 0) return null;

        DialogLine[] lines = new DialogLine[texts.Length];
        for (int i = 0; i < texts.Length; i++)
            lines[i] = new DialogLine(speaker, texts[i]);

        return lines;
    }

    /// <summary>한 줄짜리.</summary>
    public void Play(DialogSpeaker speaker, string text, Action onComplete = null)
        => Play(speaker, new[] { text }, onComplete);

    /// <summary>
    /// 넘기기 대기 없이 문구만 띄운다. 메뉴 안내처럼 계속 떠 있어야 하는 텍스트용.
    /// 진행 중인 대화가 있으면 중단하고 덮어쓴다.
    /// </summary>
    public void ShowText(DialogSpeaker speaker, string text)
    {
        dialog.Stop();

        ShowBox(speaker);
        SetText(speaker, text);
    }

    /// <summary>대사 한 줄이 화면에 뜰 때마다 불린다(줄마다 연출을 바꾸고 싶을 때).</summary>
    public event Action<DialogLine> LineShown;

    /// <summary>진행 중인 대화를 즉시 중단한다. 콜백은 호출하지 않는다.</summary>
    public void Stop() => dialog.Stop();

    /// <summary>Z(또는 Enter)를 누를 때까지 기다린다. 다른 스크립트에서 쓸 수 있게 공개.</summary>
    public IEnumerator WaitForInput() => dialog.WaitForInput();

    // ───────── 화면 (IDialogView) ─────────

    void IDialogView<DialogLine>.Open(IReadOnlyList<DialogLine> lines) { }

    void IDialogView<DialogLine>.Show(DialogLine line, int index)
    {
        ShowBox(line.speaker);
        SetText(line.speaker, line.text);
        LineShown?.Invoke(line);
    }

    void IDialogView<DialogLine>.Close()
    {
        if (hideOnFinish) ShowBox(null);
    }

    private void SetText(DialogSpeaker speaker, string text)
    {
        TMP_Text target = speaker == DialogSpeaker.Player ? playerText : bossText;
        if (target == null) return;

        target.text = text;

        // 타이핑 연출을 쓰는 경우 이전 값이 남아 글자가 잘리는 것을 막는다
        target.maxVisibleCharacters = int.MaxValue;
    }

    /// <summary>말하는 쪽 창만 켠다. null이면 둘 다 끈다. 꺼지는 창의 글자는 지운다.</summary>
    private void ShowBox(DialogSpeaker? speaker)
    {
        bool showPlayer = speaker == DialogSpeaker.Player;
        bool showBoss = speaker == DialogSpeaker.Boss;

        // 꺼지는 쪽은 글자를 비운다.
        // 안 그러면 다음에 창이 켜질 때 이전 대사가 잠깐 보인다.
        if (!showPlayer && playerText != null) playerText.text = string.Empty;
        if (!showBoss && bossText != null) bossText.text = string.Empty;

        if (playerBox != null) playerBox.SetActive(showPlayer);
        if (bossBox != null) bossBox.SetActive(showBoss);
    }
}