using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// 대화를 "보여 주는" 쪽. 게임마다 화면 생김새가 달라서 이것만 각자 만든다.
/// 대사 한 줄의 형식(T)도 게임마다 다르다. 진행은 DialogSystem이 맡는다.
/// </summary>
public interface IDialogView<T>
{
    /// <summary>대화가 시작될 때 한 번. 첫 줄을 보여 주기 전에 화면을 열고 준비한다.</summary>
    void Open(IReadOnlyList<T> lines);

    /// <summary>index번째 줄을 보여 준다.</summary>
    void Show(T line, int index);

    /// <summary>대화가 끝나거나 중단될 때 한 번. 화면을 닫는다.</summary>
    void Close();
}

/// <summary>
/// 대사 중간에 이벤트(서명, 선택지 등)가 있는 화면만 함께 구현한다.
/// 줄을 넘긴 직후, 다음 줄을 보여 주기 전에 불린다. 코루틴을 돌려주면 그게 끝나야 다음 줄로 간다.
/// 이벤트가 없는 줄은 null을 돌려준다.
/// </summary>
public interface IDialogEvents<T>
{
    IEnumerator AfterLine(T line, int index);
}

/// <summary>
/// 상황에 따라 건너뛸 줄이 있는 화면만 함께 구현한다. true면 그 줄은 보여 주지도, 이벤트를 부르지도 않는다.
/// </summary>
public interface IDialogSkip<T>
{
    bool Skip(T line, int index);
}

/// <summary>
/// 저절로 넘어가는 줄이 있는 화면만 함께 구현한다. 0보다 큰 값을 돌려주면 그 줄은
/// 그만큼(실제 시간, 초) 뒤에 저절로 넘어가고, 그동안 넘기기 입력은 받지 않는다. 0이면 평소대로 입력을 기다린다.
/// </summary>
public interface IDialogAuto<T>
{
    float AutoAdvance(T line, int index);
}

/// <summary>
/// 대화 진행의 공통 틀. 어느 게임의 대화든 하는 일은 같다.
///   열기 → 한 줄 보여 주기 → 넘기기를 기다리기 → … → 닫기
///
/// 무엇을 보여 줄지(대사 데이터)와 어떻게 보여 줄지(IDialogView)는 각 매니저가 가진다.
/// 이 클래스는 MonoBehaviour가 아니다. 매니저가 필드로 들고 있고 코루틴은 매니저가 돌린다.
/// 그래서 넘기는 키와 대기 시간이 매니저 인스펙터 안에 함께 보인다.
///
/// 넘기는 방법은 두 가지다.
///   advanceKeys에 고른 키를 누르거나, 바깥에서 Advance()를 부른다(버튼, 다른 스크립트).
///
/// 시간은 실제 시간으로 잰다. Time.timeScale이 0이어도 대화는 넘어간다.
/// </summary>
[Serializable]
public class DialogSystem
{
    /// <summary>넘기기에 쓸 키. 여러 개를 고를 수 있다.</summary>
    [Flags]
    public enum Keys
    {
        None = 0,
        Space = 1 << 0,
        LeftClick = 1 << 1,
        Z = 1 << 2,
        Enter = 1 << 3,
    }

    [Tooltip("다음 줄로 넘기는 키. None이면 키로는 안 넘어가고 Advance()로만 넘어간다.")]
    [SerializeField] private Keys advanceKeys = Keys.Space | Keys.LeftClick;

    [Tooltip("새 줄이 뜬 뒤 넘기기를 받기까지 최소 대기 시간(초). 대화를 연 그 입력이 바로 다음 줄을 넘기는 것을 막는다.")]
    [Min(0f)]
    [SerializeField] private float inputLockTime = 0.1f;

    /// <summary>대화가 진행 중인지. 다른 스크립트가 입력을 막을 때 본다.</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>키나 Advance()로 다음 줄로 넘길 때마다 불린다(넘기기 효과음 등). 자동으로 넘어가는 줄에서는 안 불린다.</summary>
    public event Action Advanced;

    private int _generation;        // 새로 재생하거나 멈출 때마다 1씩. 옛 코루틴은 자기 번호가 다르면 스스로 끝난다
    private bool _advanceRequested;
    private Action _closeCurrent;    // 지금 열려 있는 화면을 닫는 법. Stop에서 쓴다

    public DialogSystem() { }

    public DialogSystem(Keys keys, float lockTime)
    {
        advanceKeys = keys;
        inputLockTime = lockTime;
    }

    // ───────────────────────── 바깥에서 부르는 것 ─────────────────────────

    /// <summary>
    /// 대사를 처음부터 끝까지 보여 준다. 부르는 쪽이 StartCoroutine 하거나 yield return 한다.
    /// onComplete는 끝까지 넘겼을 때만 불린다. Stop이나 새 재생으로 끊기면 불리지 않는다.
    /// 대사가 비어 있으면 화면을 열지 않고 바로 끝난다(onComplete는 불린다).
    /// </summary>
    public IEnumerator Play<T>(IReadOnlyList<T> lines, IDialogView<T> view, Action onComplete = null)
    {
        if (lines == null || lines.Count == 0 || view == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        // 앞의 대화가 남아 있으면 끊는다
        Stop();

        int generation = ++_generation;
        IsPlaying = true;
        _closeCurrent = view.Close;

        view.Open(lines);

        for (int i = 0; i < lines.Count; i++)
        {
            if (view is IDialogSkip<T> skipper && skipper.Skip(lines[i], i)) continue;

            view.Show(lines[i], i);

            float auto = view is IDialogAuto<T> timer ? timer.AutoAdvance(lines[i], i) : 0f;
            yield return auto > 0f ? WaitRealtime(auto, generation) : WaitForAdvance(generation);
            if (generation != _generation) yield break;   // 그 사이 Stop되거나 다른 대화가 시작됐다

            // 이 줄 뒤에 이벤트가 있으면 끝날 때까지 기다린다. 그동안 넘기기 입력은 받지 않는다.
            IEnumerator lineEvent = view is IDialogEvents<T> events ? events.AfterLine(lines[i], i) : null;
            if (lineEvent != null)
            {
                yield return lineEvent;
                if (generation != _generation) yield break;
            }
        }

        Finish();
        onComplete?.Invoke();
    }

    /// <summary>다음 줄로 넘긴다. 버튼 OnClick이나 다른 스크립트에서 부른다.</summary>
    public void Advance()
    {
        if (IsPlaying) _advanceRequested = true;
    }

    /// <summary>진행 중인 대화를 바로 끊고 화면을 닫는다. onComplete는 불리지 않는다.</summary>
    public void Stop()
    {
        if (!IsPlaying) return;

        _generation++;
        Finish();
    }

    /// <summary>
    /// On Next에 실제로 부를 함수가 있는지. 인스펙터에서 +만 누르고 비워 둔 칸(오브젝트나 함수가 None)은 세지 않는다.
    /// 빈 칸만 있는 줄을 "이벤트 있음"으로 보면 ContinueDialog를 불러 줄 함수가 없어 대화가 영영 멈춘다.
    /// </summary>
    public static bool HasCalls(UnityEventBase onNext)
    {
        if (onNext == null) return false;

        for (int i = 0; i < onNext.GetPersistentEventCount(); i++)
            if (onNext.GetPersistentTarget(i) != null && !string.IsNullOrEmpty(onNext.GetPersistentMethodName(i)))
                return true;
        return false;
    }

    /// <summary>On Next에 걸린 함수 이름들(경고용). 예: DayEventManager.YukariLeave</summary>
    public static string DescribeCalls(UnityEventBase onNext)
    {
        var names = new List<string>();
        for (int i = 0; i < onNext.GetPersistentEventCount(); i++)
        {
            UnityEngine.Object target = onNext.GetPersistentTarget(i);
            if (target != null) names.Add($"{target.GetType().Name}.{onNext.GetPersistentMethodName(i)}");
        }
        return string.Join(", ", names);
    }

    /// <summary>넘기기 입력이 들어올 때까지 기다린다. 대화 밖에서 "아무 키나 누르세요"에 쓸 수 있다.</summary>
    public IEnumerator WaitForInput() => WaitForAdvance(_generation, ignoreStop: true);

    // ───────────────────────── 안 ─────────────────────────

    private IEnumerator WaitForAdvance(int generation, bool ignoreStop = false)
    {
        _advanceRequested = false;

        // 이 줄을 띄운 그 입력이 그대로 넘기기로 읽히지 않게 최소 한 프레임, 그리고 inputLockTime만큼 흘린다
        float unlockAt = Time.unscaledTime + inputLockTime;
        do yield return null;
        while (Time.unscaledTime < unlockAt && (ignoreStop || generation == _generation));

        _advanceRequested = false;

        while (ignoreStop || generation == _generation)
        {
            if (_advanceRequested || KeyPressed())
            {
                _advanceRequested = false;
                Advanced?.Invoke();
                yield break;
            }

            yield return null;
        }
    }

    /// <summary>seconds(실제 시간)만큼 기다린다. 그 사이 Stop되면 바로 끝난다. 입력은 보지 않는다.</summary>
    private IEnumerator WaitRealtime(float seconds, int generation)
    {
        float until = Time.unscaledTime + seconds;
        while (Time.unscaledTime < until && generation == _generation) yield return null;
    }

    private void Finish()
    {
        IsPlaying = false;
        _advanceRequested = false;

        Action close = _closeCurrent;
        _closeCurrent = null;
        close?.Invoke();
    }

    private bool KeyPressed()
    {
        if (advanceKeys == Keys.None) return false;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if ((advanceKeys & Keys.Space) != 0 && keyboard.spaceKey.wasPressedThisFrame) return true;
            if ((advanceKeys & Keys.Z) != 0 && keyboard.zKey.wasPressedThisFrame) return true;
            if ((advanceKeys & Keys.Enter) != 0 &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
        }

        Mouse mouse = Mouse.current;
        if ((advanceKeys & Keys.LeftClick) != 0 && mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

        return false;
    }
}