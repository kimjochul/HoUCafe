using System;
using System.Net.Sockets;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 스트리머 모드 화면.
///
///   카페에 처음 들어오면 "치지직과 연결할까요?"를 묻는다(그동안 게임은 멈춘다)
///   [연결]          → 상태 패널이 열리고 브라우저에 치지직 로그인이 뜬다
///                     → 로그인·동의를 마치면 저절로 연동돼 "채팅 수신 대기 중"이 된다
///                     그 뒤로 F2가 상태 패널을 열고 닫는다. 실패했으면 F2로 다시 연결한다
///   [안 함]         → 그냥 넘어간다. F2도 아무 일도 하지 않는다
///   [연동 해제]     → 채팅 수신을 끈다. 로그인 대기 중이면 그것도 멈춘다
///   [닫기]          → 패널만 닫는다. 연동은 그대로 둔다
///
/// 로그인은 로그인 서버(Server~/chzzk-login-worker.js)를 거친다. 받은 토큰은 화면 어디에도 넣지 않고
/// 곧바로 ChzzkChatClient에 넘긴다. 이 스크립트는 토큰을 들고 있지 않는다.
/// 시청자 닉네임과 채팅은 시청자가 정한 글자라 서식 태그(rich text)를 끈 칸에만 쓴다.
/// </summary>
public class ChzzkStreamerModeUI : MonoBehaviour
{
    [SerializeField] private ChzzkChatClient client;

    [Header("로그인 서버")]
    [Tooltip("로그인 서버 주소. 예: https://chzzk-login.내계정.workers.dev  (끝에 /callback은 붙이지 않는다)")]
    [SerializeField] private string loginServerUrl = "";

    [Tooltip("브라우저에서 로그인을 기다리는 최대 시간(초).")]
    [SerializeField] private float loginTimeoutSeconds = 300f;

    [Header("처음 묻기")]
    [Tooltip("카페에 처음 들어오면 띄우는 \"치지직과 연결할까요?\" 패널. 꺼 둔다.")]
    [SerializeField] private GameObject askPanel;
    [SerializeField] private Button askYesButton;
    [SerializeField] private Button askNoButton;

    [Header("버튼")]
    [Tooltip("예전 [스트리머 모드] 버튼. 지금은 F2가 대신한다. 비워 둬도 된다.")]
    [SerializeField] private Button openButton;

    [Tooltip("패널 안의 [연동 해제] 버튼.")]
    [SerializeField] private Button disconnectButton;

    [Tooltip("패널 안의 [닫기] 버튼. 패널만 닫고 연동은 그대로 둔다. 비워 두면 안 쓴다.")]
    [SerializeField] private Button closeButton;

    [Header("화면")]
    [Tooltip("상태 글자와 버튼이 들어 있는 패널.")]
    [SerializeField] private GameObject panel;

    [Tooltip("연결 상태. 비워 두면 안 쓴다.")]
    [SerializeField] private TMP_Text statusText;

    [Tooltip("마지막 채팅. 비워 두면 안 쓴다.")]
    [FormerlySerializedAs("lastDonationText")]
    [SerializeField] private TMP_Text lastChatText;

    [Tooltip("채팅을 이 글자 수까지만 보여 준다.")]
    [SerializeField] private int maxMessageLength = 60;

    private CancellationTokenSource _login;   // 진행 중인 로그인. 없으면 null
    private bool _streamerMode;               // [연결]을 골랐다. 그 뒤로 F2가 상태 패널을 연다
    private InputAction _statusKey;           // F2
    private float _scaleBeforeAsk = 1f;

    private bool LoggingIn => _login != null;
    private bool Running => client != null && client.IsRunning;

    // ───────────────────────── 수명 ─────────────────────────

    private void Awake()
    {
        // 시청자가 보낸 닉네임·메시지에 <size=999> 같은 태그가 있어도 그대로 글자로 보이게 한다
        if (lastChatText != null) lastChatText.richText = false;

        if (openButton != null) openButton.onClick.AddListener(OnStreamerModeClicked);
        if (disconnectButton != null) disconnectButton.onClick.AddListener(OnDisconnectClicked);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);
        if (askYesButton != null) askYesButton.onClick.AddListener(() => Answer(true));
        if (askNoButton != null) askNoButton.onClick.AddListener(() => Answer(false));

        if (panel != null) panel.SetActive(false);
        if (askPanel != null) askPanel.SetActive(false);

        _statusKey = new InputAction("ChzzkStatus", InputActionType.Button, "<Keyboard>/f2");
        _statusKey.performed += _ => { if (_streamerMode) OnStreamerModeClicked(); };
    }

    // 카페 씬은 한 번만 열린다(보스 씬은 위에 겹쳐 열려서 여기 Start가 다시 돌지 않는다)
    private void Start()
    {
        if (Running) _streamerMode = true;   // 앞에서 이미 연결해 둔 채로 들어왔다
        else Ask();
    }

    private void OnDestroy() => _statusKey?.Dispose();

    // ───────────────────────── 처음 묻기 ─────────────────────────

    private void Ask()
    {
        if (askPanel == null) return;

        askPanel.SetActive(true);
        _scaleBeforeAsk = Time.timeScale;
        Time.timeScale = 0f;   // 고르는 동안 하루가 흐르지 않게
    }

    private void Answer(bool connect)
    {
        askPanel.SetActive(false);
        Time.timeScale = _scaleBeforeAsk;

        if (!connect) return;

        _streamerMode = true;
        OnStreamerModeClicked();
    }

    private void OnEnable()
    {
        // 카페 씬에 다시 들어오면 씬의 ChzzkChatClient는 스스로 지워진다. 앞 씬부터 살아 있는 쪽을 쓴다
        if (ChzzkChatClient.Instance != null) client = ChzzkChatClient.Instance;

        if (client == null)
        {
            Debug.LogError("[ChzzkStreamerModeUI] client가 비어 있다.", this);
            return;
        }

        client.StateChanged += HandleStateChanged;
        client.ChatReceived += HandleChat;
        client.Warning += HandleWarning;

        HandleStateChanged(client.State, client.LastMessage);
        _statusKey?.Enable();
    }

    private void OnDisable()
    {
        _statusKey?.Disable();
        CancelLogin();

        if (client == null) return;

        client.StateChanged -= HandleStateChanged;
        client.ChatReceived -= HandleChat;
        client.Warning -= HandleWarning;
    }

    // ───────────────────────── 버튼 ─────────────────────────

    /// <summary>
    /// 패널을 연다. 연동 중도 로그인 중도 아니면 로그인→연동을 시작한다.
    /// 이미 연동 중이거나 로그인을 기다리는 중에 패널이 열려 있으면 패널을 닫는다.
    /// </summary>
    private void OnStreamerModeClicked()
    {
        bool open = panel == null || panel.activeSelf;

        if (open && (Running || LoggingIn))
        {
            ClosePanel();
            return;
        }

        if (panel != null) panel.SetActive(true);

        if (!Running && !LoggingIn) LoginAndConnect();
    }

    private void OnDisconnectClicked()
    {
        CancelLogin();
        if (client != null) client.Disconnect();

        SetStatus("연결 해제됨");
        RefreshButtons();
    }

    // 패널만 닫는다. 연동은 그대로, 기다리던 로그인은 멈춘다.
    private void ClosePanel()
    {
        CancelLogin();
        if (panel != null) panel.SetActive(false);
        RefreshButtons();
    }

    // ───────────────────────── 로그인 → 연동 ─────────────────────────

    /// <summary>
    /// 브라우저로 치지직 로그인을 띄우고, 토큰을 받으면 바로 연동한다.
    /// 토큰은 지역 변수로만 거쳐 ChzzkChatClient로 간다.
    /// </summary>
    private async void LoginAndConnect()
    {
        if (client == null) return;

        if (string.IsNullOrWhiteSpace(loginServerUrl))
        {
            SetStatus("로그인 서버 주소가 설정되지 않았습니다.");
            return;
        }

        CancellationTokenSource login = new CancellationTokenSource();
        _login = login;
        RefreshButtons();
        SetStatus("브라우저에서 치지직 로그인과 동의를 마쳐 주세요…");

        try
        {
            // 브라우저는 이 줄에서 바로 열린다(메인 스레드). 기다리는 동안 게임은 그대로 돈다.
            string token = await ChzzkBrowserLogin.LoginAsync(
                loginServerUrl, Application.OpenURL, TimeSpan.FromSeconds(loginTimeoutSeconds), login.Token);

            // 기다리는 사이 취소됐거나 이 화면이 사라졌으면 버린다
            if (login.IsCancellationRequested || this == null) return;

            client.Connect(token);
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (!login.IsCancellationRequested && this != null)
                SetStatus("로그인 실패\n" + Describe(e) + "\nF2를 눌러 다시 연결해 주세요.");
        }
        finally
        {
            if (_login == login) _login = null;
            login.Dispose();
            if (this != null) RefreshButtons();
        }
    }

    private void CancelLogin()
    {
        CancellationTokenSource login = _login;
        _login = null;
        login?.Cancel();
    }

    private static string Describe(Exception e)
    {
        switch (e)
        {
            case TimeoutException _:
            case InvalidOperationException _:
                return e.Message;
            case SocketException _:
                return "로그인 결과를 받을 준비를 하지 못했습니다(포트 열기 실패). 보안 프로그램을 확인해 주세요.";
            default:
                return "알 수 없는 오류: " + e.GetType().Name;
        }
    }

    // [연동 해제]는 연동 중이거나 로그인을 기다리는 중에만 누를 수 있다
    private void RefreshButtons()
    {
        if (disconnectButton != null) disconnectButton.interactable = Running || LoggingIn;
    }

    // ───────────────────────── 표시 ─────────────────────────

    private void HandleStateChanged(ChzzkConnectionState state, string message)
    {
        RefreshButtons();

        string label = Label(state);
        string text = string.IsNullOrEmpty(message) || message == label ? label : $"{label}\n{message}";

        // 끝났으면 다시 하는 방법을 알려 준다
        if (state == ChzzkConnectionState.Failed && !Running)
            text += "\nF2를 눌러 다시 연결해 주세요.";

        SetStatus(text);
    }

    private void HandleWarning(string message) => SetStatus($"{Label(client.State)}\n⚠ {message}");

    private void SetStatus(string text)
    {
        if (statusText != null) statusText.text = text;
    }

    private void HandleChat(ChzzkChat chat)
    {
        if (lastChatText == null) return;

        string who = string.IsNullOrEmpty(chat.Nickname) ? "익명" : chat.Nickname;
        string text = chat.Content ?? string.Empty;
        if (text.Length > maxMessageLength) text = text.Substring(0, maxMessageLength) + "…";

        lastChatText.text = $"{who}: {text}";
    }

    private static string Label(ChzzkConnectionState state)
    {
        switch (state)
        {
            case ChzzkConnectionState.Idle:               return "연결 안 됨";
            case ChzzkConnectionState.CreatingSession:    return "세션 생성 중…";
            case ChzzkConnectionState.SessionCreated:     return "세션 생성 완료";
            case ChzzkConnectionState.WebSocketOpen:      return "소켓 연결 중…";
            case ChzzkConnectionState.SocketIoConnected:  return "소켓 연결 완료";
            case ChzzkConnectionState.SessionKeyReceived: return "세션 확인 완료";
            case ChzzkConnectionState.Subscribing:        return "채팅 구독 요청 중…";
            case ChzzkConnectionState.SubscribeAccepted:  return "채팅 구독 요청 완료";
            case ChzzkConnectionState.Listening:          return "채팅 수신 대기 중";
            case ChzzkConnectionState.Reconnecting:       return "다시 연결 중…";
            case ChzzkConnectionState.Disconnected:       return "연결 해제됨";
            case ChzzkConnectionState.Failed:             return "연결 실패";
            default:                                      return state.ToString();
        }
    }
}