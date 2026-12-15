using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 카페 씬에서 말하는 캐릭터. 유카리는 왼쪽, 호우는 오른쪽에 선다.
/// Narration은 캐릭터가 아니라 해설이다. 그림 없이 두 사람 다 흐리게 둔다.
/// 캐릭터를 늘리려면 여기에 한 줄 더하고, CafeDialogManager의 Portraits 표에 그림을 한 줄 넣고,
/// IsLeft에서 어느 쪽에 설지 정한다.
/// </summary>
public enum CafeSpeaker
{
    Yukari,     // 왼쪽
    Hou,        // 오른쪽
    HouCrying0,        // 오른쪽
    HouCrying1,        // 오른쪽
    HouCrying2,
    HouCrying3,
    Narration,  // 해설. 양쪽 다 흐리게. 새 캐릭터는 이 위에 넣지 말고 맨 아래에 더한다(적어 둔 대사가 밀리지 않게)
}

/// <summary>캐릭터와 그림의 짝. CafeDialogManager 인스펙터에서 한 번만 정한다.</summary>
[Serializable]
public struct CafePortrait
{
    public CafeSpeaker speaker;
    public Sprite portrait;
}

/// <summary>카페 대사 한 줄. 말하는 캐릭터를 고르고 내용을 적는다.</summary>
[Serializable]
public struct CafeLine
{
    public CafeSpeaker speaker;

    [TextArea(2, 4)]
    public string text;

    [Tooltip("이 줄을 클릭해 넘길 때 실행할 함수(예: Sign). 넣으면 다음 줄로 바로 가지 않고, " +
             "그 함수가 CafeDialogManager.ContinueDialog()를 불러야 다음 줄이 나온다. 비워 두면 평소대로.")]
    public UnityEvent onNext;
}

/// <summary>대화 하나. talks 배열의 번호가 TalkAction(id)의 id다.</summary>
[Serializable]
public class CafeTalk
{
    public CafeLine[] lines;
}

/// <summary>
/// 카페에서 말 거는 대화. 왼쪽 아래 유카리, 오른쪽 아래 호우, 가운데 대사.
/// 말하는 쪽은 또렷하게, 듣는 쪽은 흐리게 보여 준다(뱀서 대화창과 같은 방식).
/// 대화를 열 때는 양쪽 다 비어 있다. 그쪽 캐릭터가 처음 말할 때 비로소 나타나고, 그 뒤로는 대화가 끝날 때까지 남는다.
///
/// 바깥에서 쓰는 법은 그대로다. 누를 때마다 TalkAction(id)를 부른다.
///   처음 부르면 대화창을 열고 첫 줄, 다음부터는 한 줄씩, 마지막 줄 다음에 부르면 닫는다.
/// 진행은 DialogSystem이 맡는다. 키 입력은 쓰지 않고(Keys = None) TalkAction이 넘긴다.
///
/// 대사 줄의 On Next 칸에 함수(예: Sign)를 넣으면, 그 줄을 넘길 때 그 함수가 불리고 대사가 거기서 멈춘다.
/// 그 함수(또는 그 함수가 시작한 코루틴)가 끝에서 ContinueDialog()를 부르면 다음 줄이 나온다.
/// 그동안 TalkAction 클릭으로는 넘어가지 않는다. 대화를 쪼갤 필요가 없다.
/// </summary>
public class CafeDialogManager : MonoBehaviour, IDialogView<CafeLine>, IDialogEvents<CafeLine>
{
    [Header("진행")]
    [SerializeField] private DialogSystem dialog = new DialogSystem(DialogSystem.Keys.None, 0f);

    [Header("캐릭터 그림")]
    [Tooltip("캐릭터마다 그림을 하나씩 짝지어 둔다.")]
    public CafePortrait[] portraits =
    {
        new CafePortrait { speaker = CafeSpeaker.Yukari },
        new CafePortrait { speaker = CafeSpeaker.Hou },
    };

    [Header("대사")]
    [Tooltip("번호가 곧 TalkAction(id)의 id다.")]
    public CafeTalk[] talks = new CafeTalk[0];

    [Header("화면")]
    public GameObject talkUIObject;
    public TextMeshProUGUI talkUI;

    [Tooltip("왼쪽 아래 그림(유카리).")]
    [FormerlySerializedAs("playerImage")]
    public Image leftImage;

    [Tooltip("오른쪽 아래 그림(호우). 예전 아이콘 Image가 그대로 이어진다.")]
    [FormerlySerializedAs("otherImage")]
    [FormerlySerializedAs("talkIconUIimage")]
    public Image rightImage;

    [Tooltip("말하지 않는 쪽의 알파값.")]
    [Range(0f, 1f)]
    public float dimAlpha = 0.5f;

    [Tooltip("대화를 끝까지 넘겼을 때(마지막 줄까지 읽고 한 번 더 눌렀을 때) 켤 캔버스. 비워 두면 안 쓴다.")]
    public GameObject realStartCanvas;

    [Tooltip("켜면 이벤트(서명, 유카리 등장 등) 동안 대화창과 캐릭터 그림을 숨겼다가 ContinueDialog 때 다시 띄운다.")]
    public bool hideTalkDuringEvent = true;

    // 예전 형식. "예전 대사를 새 칸으로 옮기기"에서만 읽는다.
    [HideInInspector] public string[] talkText0;
    [HideInInspector] public string[] talkText1;

    /// <summary>다음에 보여 줄 줄 번호(예전과 같은 뜻). 대화가 없으면 0.</summary>
    public int talkIndex;

    private CafeTalk _current;          // 지금 진행 중인 대화
    private bool _holding;              // 이벤트가 ContinueDialog를 불러 주길 기다리는 중

    /// <summary>대화가 진행 중인지.</summary>
    public bool IsTalking => dialog.IsPlaying;

    /// <summary>왼쪽에 서는 캐릭터인지. 나머지(해설 제외)는 오른쪽.</summary>
    private static bool IsLeft(CafeSpeaker speaker) => speaker == CafeSpeaker.Yukari;

    // ───────────────────────── 바깥에서 부르는 것 ─────────────────────────

    /// <summary>누를 때마다 부른다. 대화가 없으면 시작하고, 있으면 다음 줄로 넘긴다.</summary>
    public void TalkAction(int id)
    {
        if (dialog.IsPlaying)
        {
            dialog.Advance();
            return;
        }

        if (talks == null || id < 0 || id >= talks.Length || talks[id] == null)
        {
            Debug.LogWarning($"[CafeDialogManager] {id}번 대화가 없다.", this);
            return;
        }

        _current = talks[id];
        StartCoroutine(dialog.Play(_current.lines, this, OnTalkFinished));
    }

    /// <summary>예전 코드 호환용. index번째 줄의 글자, 끝을 넘으면 null.</summary>
    public string GetTalk(int id, int index)
    {
        if (talks == null || id < 0 || id >= talks.Length || talks[id]?.lines == null) return null;
        CafeLine[] lines = talks[id].lines;
        return index < lines.Length ? lines[index].text : null;
    }

    // ───────────────────────── 화면 (IDialogView) ─────────────────────────

    // 처음엔 양쪽 다 비워 둔다. 각자 처음 말할 때 ShowSpeaker가 세운다.
    void IDialogView<CafeLine>.Open(IReadOnlyList<CafeLine> lines)
    {
        if (talkUIObject != null) talkUIObject.SetActive(true);

        SetSprite(leftImage, null);
        SetSprite(rightImage, null);
    }

    void IDialogView<CafeLine>.Show(CafeLine line, int index)
    {
        talkIndex = index + 1;

        if (talkUI != null) talkUI.text = line.text;

        // 해설이면 이미 나와 있는 사람만 흐리게. 아직 안 나온 쪽은 계속 비어 있다
        if (line.speaker == CafeSpeaker.Narration)
        {
            SetAlpha(leftImage, dimAlpha);
            SetAlpha(rightImage, dimAlpha);
        }
        else
        {
            ShowSpeaker(line.speaker);
        }
    }

    // 마지막 줄까지 다 넘기면 다음 화면(진짜 시작)을 켠다. 끝까지 넘겼을 때만 불린다(중간에 끊기면 안 불림).
    private void OnTalkFinished()
    {
        if (realStartCanvas != null) realStartCanvas.SetActive(true);
    }

    // 말하는 쪽 자리에 그 캐릭터 그림을 세우고(처음이면 여기서 나타난다) 또렷하게, 반대쪽은 흐리게.
    // 반대쪽이 아직 한 번도 말하지 않았으면 비어 있는 채로 둔다.
    private void ShowSpeaker(CafeSpeaker speaker)
    {
        bool left = IsLeft(speaker);
        SetSprite(left ? leftImage : rightImage, PortraitOf(speaker));

        SetAlpha(leftImage, left ? 1f : dimAlpha);
        SetAlpha(rightImage, left ? dimAlpha : 1f);
    }

    // ───────────────────────── 이벤트 ─────────────────────────

    /// <summary>
    /// 이벤트(On Next에 넣은 함수)가 끝났다고 알린다. 다음 줄이 나온다.
    /// 그 함수 안에서 바로 불러도 되고, 그 함수가 시작한 코루틴 끝에서 나중에 불러도 된다.
    /// 이벤트를 기다리는 중이 아니면 아무 일도 하지 않는다.
    /// </summary>
    public void ContinueDialog() => _holding = false;

    /// <summary>지금 이벤트가 ContinueDialog를 기다리는 중인지.</summary>
    public bool IsWaitingForEvent => _holding;

    // On Next에 연결된 함수가 있는 줄이면, 넘긴 뒤 그 함수를 부르고 ContinueDialog를 기다린다
    IEnumerator IDialogEvents<CafeLine>.AfterLine(CafeLine line, int index) =>
        DialogSystem.HasCalls(line.onNext) ? Hold(line.onNext) : null;

    private IEnumerator Hold(UnityEvent onNext)
    {
        // 함수 안에서 곧바로 ContinueDialog를 불러도 놓치지 않게, 부르기 전에 먼저 기다리는 상태로 둔다
        _holding = true;

        bool hide = hideTalkDuringEvent && CanHideTalk();
        bool leftShown = IsShown(leftImage), rightShown = IsShown(rightImage);
        if (hide) ShowTalk(false, false, false);

        // 이벤트 함수에서 에러가 나도 대화가 영원히 멈추지 않게, 에러를 띄우고 다음 줄로 넘어간다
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

        if (hide && dialog.IsPlaying) ShowTalk(true, leftShown, rightShown);
    }

    // 대화창과 양쪽 캐릭터 그림을 함께 켜고 끈다. 그림은 숨기기 전에 나와 있던 쪽만 다시 켠다
    private void ShowTalk(bool talk, bool left, bool right)
    {
        talkUIObject.SetActive(talk);
        if (leftImage != null) leftImage.gameObject.SetActive(left);
        if (rightImage != null) rightImage.gameObject.SetActive(right);
    }

    private static bool IsShown(Image image) => image != null && image.gameObject.activeSelf;

    // 대화창을 끄면 이 오브젝트도 같이 꺼지는 배치(CafeDialogManager가 대화창 안에 붙어 있음)면 숨기지 않는다.
    // 꺼지는 순간 대화를 돌리던 코루틴이 같이 죽어서, ContinueDialog를 불러도 다음 줄이 영영 안 나온다.
    private bool CanHideTalk()
    {
        if (talkUIObject == null) return false;
        if (!transform.IsChildOf(talkUIObject.transform)) return true;

        Debug.LogWarning("[CafeDialogManager] CafeDialogManager가 Talk UI Object 안에 붙어 있어 이벤트 중에 대화창을 숨기지 않았다. " +
                         "숨기고 싶으면 CafeDialogManager를 대화창 바깥 오브젝트로 옮길 것.", this);
        return false;
    }

    void IDialogView<CafeLine>.Close()
    {
        // 이벤트를 기다리던 중에 대화가 끊겼으면 기다림도 푼다
        _holding = false;

        if (talkUI != null) talkUI.text = "";
        if (talkUIObject != null) talkUIObject.SetActive(false);
        talkIndex = 0;
    }

    /// <summary>표에서 그 캐릭터 그림을 찾는다. 없으면 null.</summary>
    private Sprite PortraitOf(CafeSpeaker speaker)
    {
        if (portraits == null) return null;

        foreach (CafePortrait pair in portraits)
            if (pair.speaker == speaker) return pair.portrait;

        return null;
    }

    /// <summary>그림을 갈아끼운다. 그림이 없으면 그쪽 자리를 숨긴다.</summary>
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

    // ───────────────────────── 예전 데이터 옮기기 ─────────────────────────

    /// <summary>
    /// 예전 talkText0/1을 새 talks 칸으로 옮긴다. 컴포넌트 ⋮ 메뉴에서 한 번 누르고 씬을 저장한다.
    /// 예전 대사에는 누가 말하는지가 없어서 전부 호우로 들어간다. 유카리 줄은 옮긴 뒤 바꿔 준다.
    /// </summary>
    [ContextMenu("예전 대사를 새 칸으로 옮기기")]
    private void MigrateOldTalks()
    {
        if (talks != null && talks.Length > 0)
        {
            Debug.LogWarning("[CafeDialogManager] 새 칸(talks)에 이미 대사가 있어 옮기지 않았다. 다시 옮기려면 talks를 비우고 누른다.", this);
            return;
        }

        talks = new[] { Convert(talkText0), Convert(talkText1) };

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log("[CafeDialogManager] 예전 대사를 옮겼다. 유카리 줄의 Speaker를 Yukari로 바꾸고 씬을 저장할 것.", this);
    }

    private static CafeTalk Convert(string[] texts)
    {
        texts = texts ?? new string[0];
        CafeLine[] lines = new CafeLine[texts.Length];

        for (int i = 0; i < texts.Length; i++)
            lines[i] = new CafeLine { speaker = CafeSpeaker.Hou, text = texts[i] };

        return new CafeTalk { lines = lines };
    }
}