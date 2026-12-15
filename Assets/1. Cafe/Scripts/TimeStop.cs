using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 타임스톱. R(또는 화면 버튼)을 누르면 손님과 하루 시간이 멈추고, 다시 누를 때까지 멈춰 있는다.
/// 플레이어와 장비는 멈추지 않는다.
///   멈출 때 스택 1개를 쓴다. 다시 흐르게 하는 건 공짜다.
///   스택은 맞는 음식을 Serves Per Stack번 서빙할 때마다 1개 쌓인다. 최대치는 없다.
///   영업 중이거나 유유코가 있을 때만 멈출 수 있다. 영업이 끝나면 저절로 풀린다(스택은 돌려주지 않는다).
///   처음엔 잠겨 있다. TimeStop.Unlock(스택)을 부르면 열린다(대화에서는 EventReward.UnlockTimeStop이 해금 창을 띄운 뒤 부른다).
///   잠겨 있는 동안은 R도 안 되고, 서빙해도 스택이 안 쌓이고, UI Root가 숨겨진다.
///   열린 뒤에도 UI Root는 멈출 손님이 있을 때(영업 중이거나 유유코가 와 있을 때)만 보인다.
///
/// 손님은 FanBase가 IsStopped를 보고 멈추고, 하루 타이머는 DayManager가 Delta를 쓴다.
/// 키는 InputAction 이벤트로 받는다(Update 없음).
/// </summary>
public class TimeStop : MonoBehaviour
{
    [Tooltip("잠겨 있는 동안 숨길 UI(아이콘, 숫자, 버튼을 묶은 부모). 비워 두면 숨기지 않는다.")]
    [SerializeField] private GameObject uiRoot;

    [Tooltip("타임스톱 키.")]
    [SerializeField] private string keyBinding = "<Keyboard>/r";

    [Tooltip("화면 버튼(선택). 누르면 R과 똑같이 멈추고 푼다. OnClick은 비워 둔다.")]
    [SerializeField] private Button button;

    [Tooltip("맞는 음식을 몇 번 서빙하면 스택 1개.")]
    [Min(1)]
    [SerializeField] private int servesPerStack = 3;

    [Tooltip("남은 스택 수(쓸 수 있는 횟수)를 숫자로만 보여 준다(선택).")]
    [SerializeField] private TMP_Text stackText;

    [Tooltip("멈춘 동안만 켜 둘 연출(선택). 화면 색 덮개 같은 것.")]
    [SerializeField] private GameObject stoppedEffect;

    /// <summary>타임스톱이 열렸는지.</summary>
    public static bool Unlocked { get; private set; }

    /// <summary>지금 멈춰 있는지.</summary>
    public static bool IsStopped { get; private set; }

    /// <summary>쓸 수 있는 스택 수.</summary>
    public static int Stacks { get; private set; }

    /// <summary>멈추거나 풀리거나 스택이 바뀔 때.</summary>
    public static event Action Changed;

    /// <summary>손님 쪽 한 프레임 시간. 멈춰 있으면 0.</summary>
    public static float Delta => IsStopped ? 0f : Time.deltaTime;

    private static int _serves;              // 다음 스택까지 쌓인 성공 서빙 수
    private static int _servesPerStack = 3;

    // Domain Reload를 꺼 두면 이전 플레이 값이 남는다. 시작할 때 비운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Unlocked = false;
        IsStopped = false;
        Stacks = 0;
        _serves = 0;
        _servesPerStack = 3;
        Changed = null;
    }

    private InputAction _key;

    private void Awake()
    {
        _servesPerStack = servesPerStack;

        // UI Root가 이 오브젝트(또는 부모)면 숨길 때 타임스톱까지 꺼져서 다시 못 연다
        if (uiRoot != null && transform.IsChildOf(uiRoot.transform))
            Debug.LogError("[TimeStop] UI Root 안에 TimeStop이 붙어 있다. 숨길 때 같이 꺼지니 TimeStop은 UI Root 밖 오브젝트에 붙일 것.", this);

        _key = new InputAction("TimeStop", InputActionType.Button, keyBinding);
        _key.performed += _ => Toggle();

        if (button != null) button.onClick.AddListener(Toggle);
    }

    private void OnEnable()
    {
        _key.Enable();
        Changed += Refresh;
        Yuyuko.CurrentChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        _key.Disable();
        Changed -= Refresh;
        Yuyuko.CurrentChanged -= Refresh;
    }

    // DayManager는 Awake에서 Instance를 잡으므로 Start에서 구독한다
    private void Start()
    {
        if (DayManager.Instance != null) DayManager.Instance.OpenChanged += OnOpenChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        _key?.Dispose();
        if (DayManager.Instance != null) DayManager.Instance.OpenChanged -= OnOpenChanged;
    }

    private void OnOpenChanged(bool open) => Refresh();

    /// <summary>타임스톱을 열고 스택을 stacks개 준다. 이미 열려 있으면 아무 일 없다. 해금 창은 EventReward가 띄운다.</summary>
    public static void Unlock(int stacks = 0)
    {
        if (Unlocked) return;
        Unlocked = true;
        Stacks += stacks;
        Changed?.Invoke();
    }

    /// <summary>멈춰 있으면 풀고, 아니면 스택 1개를 써서 멈춘다.</summary>
    public void Toggle()
    {
        if (IsStopped)
        {
            SetStopped(false);
            return;
        }

        if (!Unlocked || Stacks <= 0 || !CanStop) return;

        Stacks--;
        SetStopped(true);
    }

    // 멈출 손님이 있을 때만: 영업 중이거나 유유코가 와 있을 때
    private static bool CanStop =>
        (DayManager.Instance != null && DayManager.Instance.IsOpen) || Yuyuko.Current != null;

    /// <summary>맞는 음식을 서빙했을 때 Chair가 부른다. Serves Per Stack번마다 스택 1개.</summary>
    public static void AddCorrectServe()
    {
        if (!Unlocked) return;   // 열리기 전 서빙은 안 센다

        if (++_serves >= _servesPerStack)
        {
            _serves = 0;
            Stacks++;
        }
        Changed?.Invoke();
    }

    /// <summary>스택을 바로 1개 더한다. 테스트용(TestManager 버튼). 잠겨 있으면 같이 연다.</summary>
    public static void AddStack()
    {
        Unlocked = true;
        Stacks++;
        Changed?.Invoke();
    }

    /// <summary>멈춰 있으면 푼다. 영업이 끝날 때 DayManager가 부른다.</summary>
    public static void Release()
    {
        if (IsStopped) SetStopped(false);
    }

    private static void SetStopped(bool stopped)
    {
        IsStopped = stopped;

        // 지금 가게에 있는 손님의 애니메이션을 멈추거나 푼다. 새로 들어오는 손님은 FanBase.Awake에서 맞춘다
        foreach (FanBase fan in FindObjectsByType<FanBase>(FindObjectsSortMode.None))
            fan.SetFrozen(stopped);

        Changed?.Invoke();
    }

    private void Refresh()
    {
        if (uiRoot != null) uiRoot.SetActive(Unlocked && CanStop);   // 멈출 손님이 있을 때(영업 중, 유유코)만 보인다
        if (stackText != null) stackText.text = Stacks.ToString();
        if (stoppedEffect != null) stoppedEffect.SetActive(IsStopped);
    }
}
