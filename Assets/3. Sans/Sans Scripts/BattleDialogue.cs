using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전투 중 어느 시점에 무슨 대사를 띄울지 관리한다.
/// BattleManager는 시점만 알려주고, 대사 내용은 전부 여기에 있다.
/// </summary>
public class BattleDialogue : MonoBehaviour
{
    public static BattleDialogue instance;

    /// <summary>보스 체력이 특정 비율 이하로 떨어졌을 때 나올 대사.</summary>
    [Serializable]
    public class HealthLine
    {
        [Tooltip("보스 체력이 이 퍼센트 이하로 떨어지면 발동합니다. (100 = 최대 체력)")]
        [Range(0, 100)] public int hpPercent = 50;

        [Tooltip("Boss Box에 띄울 대사. 여러 줄이면 Z로 하나씩 넘어갑니다.")]
        [TextArea(1, 3)] public string[] texts;

        [HideInInspector] public bool fired;
    }

    [Header("전투 시작 대사 (Boss Box)")]
    [Tooltip("씬에 들어오면 첫 패턴 전에 한 번 나옵니다. 비워두면 바로 전투가 시작됩니다.")]
    [TextArea(1, 3)] public string[] introLines;

    [Header("턴 시작 문구 (Player Box)")]
    [Tooltip("보스 패턴이 끝나고 플레이어 턴이 되면 항상 이 문구가 뜹니다.\nZ로 넘기는 대사가 아니라 그대로 표시되며, 행동을 고르면 덮어씌워집니다.")]
    [TextArea(1, 3)] public string turnStartText = "* 무엇을 할까?";

    [Header("보스 체력 대사 (Boss Box)")]
    [Tooltip("체력 구간별 대사. 순서는 상관없고, 각 구간은 한 번씩만 발동합니다.")]
    public HealthLine[] bossHealthLines;

    [Tooltip("체크하면 한 번에 여러 구간을 넘겨도 대사가 하나만 나옵니다.")]
    public bool onlyOneAtATime = false;

    // 체력 구간을 넘겼지만 아직 띄우지 않은 대사
    private readonly List<string> pendingBossLines = new List<string>();

    /// <summary>아직 띄우지 않은 보스 대사가 있는지.</summary>
    public bool HasPendingBossLines => pendingBossLines.Count > 0;

    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (YoumuStatus.instance != null)
            YoumuStatus.instance.OnHealthChanged += OnBossHealthChanged;
    }

    private void OnDestroy()
    {
        if (YoumuStatus.instance != null)
            YoumuStatus.instance.OnHealthChanged -= OnBossHealthChanged;
    }

    // ───────── 전투 시작 대사 ─────────

    /// <summary>전투 시작 대사를 재생한다. 없으면 즉시 끝난다.</summary>
    public IEnumerator PlayIntro()
    {
        yield return PlayLines(DialogSpeaker.Boss, introLines);
    }

    // ───────── 턴 시작 문구 ─────────

    /// <summary>플레이어 턴 시작 문구를 띄운다. Z로 넘기지 않고 그대로 표시된다.</summary>
    public void ShowTurnStart()
    {
        if (SansDialogManager.instance == null) return;

        SansDialogManager.instance.ShowText(DialogSpeaker.Player, turnStartText);
    }
    
    /// <summary>턴 시작 문구를 띄우고 Z를 누를 때까지 기다린다.</summary>
    public IEnumerator ShowTurnStartAndWait()
    {
        if (SansDialogManager.instance == null) yield break;

        SansDialogManager.instance.ShowText(DialogSpeaker.Player, turnStartText);
        yield return SansDialogManager.instance.WaitForInput();
    }

    // ───────── 보스 체력 대사 ─────────

    /// <summary>
    /// 보스가 맞을 때마다 호출된다. 구간을 넘겼으면 대사를 예약해둔다.
    /// 공격 도중에 바로 띄우면 흐름이 끊기므로 재생은 나중에 한다.
    /// </summary>
    private void OnBossHealthChanged(int current, int max)
    {
        if (max <= 0 || bossHealthLines == null) return;

        float percent = (float)current / max * 100f;

        for (int i = 0; i < bossHealthLines.Length; i++)
        {
            HealthLine h = bossHealthLines[i];
            if (h == null || h.fired) continue;
            if (percent > h.hpPercent) continue;

            h.fired = true;

            if (h.texts != null)
                pendingBossLines.AddRange(h.texts);

            if (onlyOneAtATime) break;
        }
    }

    /// <summary>
    /// 예약된 보스 대사를 재생하고 목록을 비운다. 없으면 즉시 끝난다.
    /// 플레이어 행동 대사가 끝난 뒤에 호출하세요.
    /// </summary>
    public IEnumerator PlayPendingBossLines()
    {
        if (pendingBossLines.Count == 0) yield break;

        string[] texts = pendingBossLines.ToArray();
        pendingBossLines.Clear();

        yield return PlayLines(DialogSpeaker.Boss, texts);
    }

    /// <summary>코루틴을 못 쓰는 곳에서 콜백으로 받고 싶을 때.</summary>
    public void PlayPendingBossLines(Action onComplete)
    {
        StartCoroutine(PlayPendingRoutine(onComplete));
    }

    private IEnumerator PlayPendingRoutine(Action onComplete)
    {
        yield return PlayPendingBossLines();
        onComplete?.Invoke();
    }

    // ───────── 공통 ─────────

    /// <summary>대사 묶음을 재생하고 끝날 때까지 기다린다. 대화가 끊겨도 같이 끝난다.</summary>
    public IEnumerator PlayLines(DialogSpeaker speaker, string[] texts)
    {
        if (SansDialogManager.instance == null) yield break;

        yield return SansDialogManager.instance.PlayRoutine(speaker, texts);
    }
}