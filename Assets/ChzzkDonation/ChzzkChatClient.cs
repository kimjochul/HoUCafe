using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

// ═══════════════════════════════════════════════════════════════════════════
//  치지직 채팅 수신
//
//  이 파일에는 두 층이 있다.
//    ChzzkChatConnection : 순수 C#. 치지직 API와 Socket.IO 연결 한 번을 맡는다.
//                          Unity를 모르므로 Unity 밖에서도 그대로 테스트할 수 있다.
//    ChzzkChatClient     : MonoBehaviour. 연결을 열고 닫고, 끊기면 다시 붙고,
//                          결과를 메인 스레드로 옮겨 다른 스크립트에 알린다.
//
//  게임 효과는 여기서 다루지 않는다. 채팅이 왔다는 사실(ChatReceived)만 알린다.
//  명령어(!버프 등)에 맞는 효과는 ChzzkChatCommandRouter가 맡는다.
//  애플리케이션에 '채팅 메시지 조회' 권한(Scope)이 있어야 한다. 없으면 세션 생성에서 500이 온다.
//
//  연결 순서 (치지직 공식 문서 Session 항목 기준)
//    1. GET  https://openapi.chzzk.naver.com/open/v1/sessions/auth
//            Authorization: Bearer <Access Token>  → content.url (소켓 URL)
//    2. 그 URL로 Socket.IO 연결. 서버는 Socket.IO 2.x(Engine.IO 3)다.
//         wss://<host>:<port>/socket.io/?<원래 쿼리(auth=...)>&EIO=3&transport=websocket
//    3. Engine.IO OPEN(0) → Socket.IO CONNECT(40)을 서버가 보낸다.
//       클라이언트는 40을 보내지 않는다. 보내면 서버가 auth fail로 끊는다.
//    4. 42["SYSTEM", "{\"type\":\"connected\",\"data\":{\"sessionKey\":...}}"]
//       데이터가 JSON 문자열로 한 번 더 감싸져 온다. 두 번 파싱한다.
//    5. POST https://openapi.chzzk.naver.com/open/v1/sessions/events/subscribe/chat?sessionKey=...
//            Authorization: Bearer <Access Token>   (sessionKey는 본문이 아니라 쿼리)
//    6. 42["SYSTEM", "{\"type\":\"subscribed\",\"data\":{\"eventType\":\"CHAT\",...}}"]
//    7. 42["CHAT", "{...content, profile.nickname...}"]
//    하트비트: Engine.IO 3은 클라이언트가 pingInterval마다 2(ping)를 보내고 서버가 3(pong)을 돌려준다.
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>연결이 지금 어디까지 진행됐는지. 단계마다 따로 둔다. 웹소켓이 열린 것과 치지직 연결 완료는 다르다.</summary>
public enum ChzzkConnectionState
{
    Idle,                // 연결 안 함
    CreatingSession,     // 세션 생성 HTTP 요청 중
    SessionCreated,      // HTTP 세션 생성 성공 (소켓 URL 받음)
    WebSocketOpen,       // 웹소켓 연결 성공 (아직 Socket.IO 아님)
    SocketIoConnected,   // Engine.IO OPEN + Socket.IO CONNECT(40) 받음
    SessionKeyReceived,  // SYSTEM/connected 받음, sessionKey 확보
    Subscribing,         // 채팅 구독 HTTP 요청 중
    SubscribeAccepted,   // 구독 HTTP 요청 성공 (아직 SYSTEM/subscribed 전)
    Listening,           // SYSTEM/subscribed(CHAT) 확인. 채팅 수신 대기 중
    Reconnecting,        // 끊겨서 다시 붙는 중
    Disconnected,        // 끊김 (사용자가 끊었거나 더 시도하지 않음)
    Failed,              // 실패. 메시지를 볼 것
}

/// <summary>
/// 채팅 한 건. 공식 문서의 CHAT 필드를 옮긴다.
/// userRoleCode는 문서상 최상위지만 실제로는 profile 안에 온다는 보고가 있어 둘 다 본다.
/// </summary>
public sealed class ChzzkChat
{
    public string ChannelId;
    public string SenderChannelId;
    public string Nickname;
    /// <summary>streamer, common_user, streaming_channel_manager, streaming_chat_manager</summary>
    public string UserRoleCode;
    /// <summary>채팅 내용. 시청자가 쓴 글자 그대로라 화면에 띄울 때는 서식 태그를 끈 칸에만 쓴다.</summary>
    public string Content;

    /// <summary>받은 그대로의 원본.</summary>
    public JObject Raw;
}

/// <summary>치지직 Open API가 2xx가 아닌 응답을 돌려줬다.</summary>
public sealed class ChzzkApiException : Exception
{
    public readonly int StatusCode;
    public readonly string ApiMessage;

    public ChzzkApiException(int statusCode, string apiMessage, string userMessage)
        : base(userMessage)
    {
        StatusCode = statusCode;
        ApiMessage = apiMessage;
    }

    /// <summary>같은 토큰으로 다시 시도해 봐야 소용없는 오류인지. 토큰·권한·요청 문제.</summary>
    public bool IsPermanent => StatusCode == 400 || StatusCode == 401 || StatusCode == 403 || StatusCode == 404;
}

/// <summary>연결이 끝난 이유.</summary>
public enum ChzzkCloseReason
{
    UserRequested,  // 우리가 끊었다
    ServerClosed,   // 서버가 웹소켓 또는 Socket.IO를 닫았다
    PingTimeout,    // pong이 안 온다
    Revoked,        // SYSTEM/revoked. 권한이 회수됐다
    Error,          // 그 밖의 오류
}

public readonly struct ChzzkCloseInfo
{
    public readonly ChzzkCloseReason Reason;
    public readonly string Message;

    public ChzzkCloseInfo(ChzzkCloseReason reason, string message)
    {
        Reason = reason;
        Message = message;
    }

    /// <summary>새 세션을 만들어 다시 붙어 볼 만한 끊김인지.</summary>
    public bool Retryable =>
        Reason == ChzzkCloseReason.ServerClosed ||
        Reason == ChzzkCloseReason.PingTimeout ||
        Reason == ChzzkCloseReason.Error;
}

// ═══════════════════════════════════════════════════════════════════════════
//  연결 한 번
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// 세션 생성부터 채팅 수신까지 연결 한 번을 맡는다. 끊기면 그걸로 끝이고, 다시 붙으려면 새로 만든다.
/// (치지직 예제도 reconnection: false. 세션 URL은 한 번 쓰면 다시 못 쓴다는 보고가 있다.)
///
/// 이벤트는 백그라운드 스레드에서 올라온다. Unity에서는 ChzzkChatClient가 메인 스레드로 옮긴다.
/// Access Token은 로그나 예외 메시지에 넣지 않는다.
/// </summary>
public sealed class ChzzkChatConnection : IDisposable
{
    public const string DefaultApiBase = "https://openapi.chzzk.naver.com";

    // 각 단계를 기다리는 최대 시간
    private static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(10);

    /// <summary>상태가 바뀌었다. 두 번째 값은 사람이 읽을 설명.</summary>
    public event Action<ChzzkConnectionState, string> StateChanged;

    /// <summary>채팅이 왔다.</summary>
    public event Action<ChzzkChat> ChatReceived;

    /// <summary>경고. 연결은 계속되지만 알려 둘 일(구독 확인이 늦음 등).</summary>
    public event Action<string> Warning;

    public ChzzkConnectionState State { get; private set; } = ChzzkConnectionState.Idle;

    /// <summary>연결이 끝나면 완료된다. ConnectAsync가 성공한 뒤에만 의미가 있다.</summary>
    public Task<ChzzkCloseInfo> Closed => _closed.Task;

    private readonly string _apiBase;
    private readonly HttpClient _http;
    private readonly ClientWebSocket _socket = new ClientWebSocket();
    private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
    private readonly CancellationTokenSource _life = new CancellationTokenSource();

    private readonly TaskCompletionSource<bool> _engineOpen = NewSignal<bool>();
    private readonly TaskCompletionSource<bool> _socketIoConnected = NewSignal<bool>();
    private readonly TaskCompletionSource<string> _sessionKey = NewSignal<string>();
    private readonly TaskCompletionSource<bool> _subscribed = NewSignal<bool>();
    private readonly TaskCompletionSource<ChzzkCloseInfo> _closed = NewSignal<ChzzkCloseInfo>();

    private string _accessToken;
    private int _pingIntervalMs = 25000;
    private int _pingTimeoutMs = 60000;
    private long _lastPingSentTicks;
    private volatile bool _pongPending;
    private int _closing;

    public ChzzkChatConnection(string apiBase = DefaultApiBase, HttpMessageHandler handler = null)
    {
        _apiBase = string.IsNullOrEmpty(apiBase) ? DefaultApiBase : apiBase.TrimEnd('/');
        _http = handler != null ? new HttpClient(handler) : new HttpClient();
        _http.Timeout = HttpTimeout;
    }

    private static TaskCompletionSource<T> NewSignal<T>() =>
        new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

    // ───────────────────────── 연결 ─────────────────────────

    /// <summary>
    /// 세션 생성 → 소켓 연결 → sessionKey → 채팅 구독 → subscribed 확인까지 진행한다.
    /// 중간에 실패하면 예외를 던지고 연결을 정리한다. 성공하면 Closed가 끝날 때까지 채팅을 받는다.
    /// </summary>
    public async Task ConnectAsync(string accessToken, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new ArgumentException("Access Token이 비어 있습니다.");

        _accessToken = accessToken.Trim();

        using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancel, _life.Token))
        {
            CancellationToken ct = linked.Token;

            try
            {
                // 1. HTTP 세션 생성
                SetState(ChzzkConnectionState.CreatingSession, "세션 생성 요청 중");
                string sessionUrl = await CreateSessionAsync(ct).ConfigureAwait(false);
                SetState(ChzzkConnectionState.SessionCreated, "세션 생성 성공");

                // 2. 웹소켓 연결
                Uri socketUri = BuildSocketUri(sessionUrl);
                using (CancellationTokenSource step = Step(ct))
                    await _socket.ConnectAsync(socketUri, step.Token).ConfigureAwait(false);
                SetState(ChzzkConnectionState.WebSocketOpen, "웹소켓 연결 성공");

                _ = ReceiveLoopAsync();

                // 3. Engine.IO OPEN, Socket.IO CONNECT
                await WaitAsync(_engineOpen.Task, "Engine.IO 핸드셰이크", ct).ConfigureAwait(false);
                _ = PingLoopAsync();
                await WaitAsync(_socketIoConnected.Task, "Socket.IO 연결", ct).ConfigureAwait(false);
                SetState(ChzzkConnectionState.SocketIoConnected, "Socket.IO 연결 성공");

                // 4. SYSTEM/connected
                string sessionKey = await WaitAsync(_sessionKey.Task, "SYSTEM/connected(sessionKey)", ct).ConfigureAwait(false);
                SetState(ChzzkConnectionState.SessionKeyReceived, "sessionKey 확보");

                // 5. 채팅 구독 요청
                SetState(ChzzkConnectionState.Subscribing, "채팅 구독 요청 중");
                await SubscribeChatAsync(sessionKey, ct).ConfigureAwait(false);
                SetState(ChzzkConnectionState.SubscribeAccepted, "구독 요청 성공. SYSTEM/subscribed 확인 대기");

                // 6. SYSTEM/subscribed(CHAT)
                //    요청은 받아들여졌으니 확인이 늦어도 끊지는 않는다. 상태만 SubscribeAccepted로 남고 경고를 띄운다.
                Task done = await Task.WhenAny(_subscribed.Task, _closed.Task, Task.Delay(StepTimeout, ct)).ConfigureAwait(false);
                if (done == _subscribed.Task)
                    SetState(ChzzkConnectionState.Listening, "채팅 수신 대기 중");
                else if (done == _closed.Task)
                    throw new InvalidOperationException(_closed.Task.Result.Message);
                else
                {
                    ct.ThrowIfCancellationRequested();   // 기다리는 중에 사용자가 끊었다
                    RaiseWarning("구독 요청은 성공했지만 SYSTEM/subscribed 확인이 오지 않았습니다. 채팅이 들어오는지 확인해 주세요.");
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                await CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.UserRequested, "연결을 해제했습니다."), sendDisconnect: true)
                    .ConfigureAwait(false);
                throw;
            }
            catch (Exception e)
            {
                await CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.Error, Describe(e)), sendDisconnect: true).ConfigureAwait(false);
                throw;
            }
        }
    }

    /// <summary>예외를 사람이 읽을 문장으로. 토큰은 어떤 메시지에도 들어가지 않는다.</summary>
    public static string Describe(Exception e)
    {
        switch (e)
        {
            case ChzzkApiException api: return api.Message;
            case TimeoutException timeout: return timeout.Message;
            case InvalidOperationException invalid: return invalid.Message;
            case ArgumentException argument: return argument.Message;
            case HttpRequestException _: return "치지직 서버에 연결할 수 없습니다. 인터넷 연결을 확인해 주세요.";
            case WebSocketException _: return "소켓 서버에 연결할 수 없습니다. 인터넷 연결이나 방화벽을 확인해 주세요.";
            case OperationCanceledException _: return "시간 초과로 연결을 중단했습니다.";
            default: return "연결 실패: " + e.GetType().Name;
        }
    }

    /// <summary>사용자가 끊는다. Socket.IO 끊기(41)를 보내고 웹소켓을 닫는다. 토큰을 지운다.</summary>
    public Task DisconnectAsync() =>
        CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.UserRequested, "연결을 해제했습니다."), sendDisconnect: true);

    public void Dispose()
    {
        _ = DisconnectAsync();
    }

    // ───────────────────────── HTTP ─────────────────────────

    private async Task<string> CreateSessionAsync(CancellationToken ct)
    {
        JToken content = await SendApiAsync(HttpMethod.Get, "/open/v1/sessions/auth", ct).ConfigureAwait(false);

        string url = content?.Type == JTokenType.Object ? (string)content["url"] : null;
        if (string.IsNullOrEmpty(url))
            throw new InvalidOperationException("세션 생성 응답에 소켓 URL(content.url)이 없습니다.");

        return url;
    }

    private Task SubscribeChatAsync(string sessionKey, CancellationToken ct) =>
        SendApiAsync(HttpMethod.Post,
                     "/open/v1/sessions/events/subscribe/chat?sessionKey=" + Uri.EscapeDataString(sessionKey),
                     ct);

    /// <summary>
    /// 공식 응답 형식 { code, message, content }에서 content를 돌려준다.
    /// 2xx가 아니면 ChzzkApiException. 토큰은 메시지에 넣지 않는다.
    /// </summary>
    private async Task<JToken> SendApiAsync(HttpMethod method, string pathAndQuery, CancellationToken ct)
    {
        using (HttpRequestMessage request = new HttpRequestMessage(method, _apiBase + pathAndQuery))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            // 공식 문서: Access Token 인증 요청은 Content-Type: application/json.
            // 본문이 없는 POST도 헤더는 맞춰 둔다. sessionKey는 본문이 아니라 쿼리에 있다.
            if (method == HttpMethod.Post)
            {
                request.Content = new StringContent(string.Empty);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, ct).ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new TimeoutException("치지직 API 응답이 없습니다(시간 초과).");
            }

            using (response)
            {
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                JObject json = TryParseObject(body);
                int status = (int)response.StatusCode;

                if (!response.IsSuccessStatusCode)
                {
                    string apiMessage = json != null ? (string)json["message"] : null;
                    throw new ChzzkApiException(status, apiMessage, DescribeHttpError(status, apiMessage, pathAndQuery));
                }

                return json?["content"];
            }
        }
    }

    private static string DescribeHttpError(int status, string apiMessage, string path)
    {
        bool subscribe = path.Contains("/subscribe/");
        string what = subscribe ? "채팅 구독" : "세션 생성";
        string detail = string.IsNullOrEmpty(apiMessage) ? "" : $" ({apiMessage})";

        switch (status)
        {
            case 400:
                return subscribe
                    ? $"{what} 실패: 잘못된 요청이거나 소켓 연결이 확인되지 않았습니다{detail}."
                    : $"{what} 실패: 잘못된 요청입니다{detail}.";
            case 401:
                return $"{what} 실패: Access Token이 없거나, 틀렸거나, 만료됐습니다(유효기간 1일). 새 토큰을 넣어 주세요{detail}.";
            case 403:
                return $"{what} 실패: 이 토큰에 권한이 없습니다. 애플리케이션에 '채팅 메시지 조회' 권한이 있고 방송인이 동의했는지 확인해 주세요{detail}.";
            case 404:
                return $"{what} 실패: API 경로를 찾을 수 없습니다{detail}.";
            case 429:
                return $"{what} 실패: 요청이 너무 많습니다. 잠시 후 다시 시도해 주세요{detail}.";
            default:
                if (status >= 500)
                    return $"{what} 실패: 치지직 서버 오류({status}). 토큰에 '채팅 메시지 조회' 권한이 없을 때도 500이 옵니다. 권한을 추가했다면 다시 로그인해 동의를 새로 받아 주세요{detail}.";
                return $"{what} 실패: HTTP {status}{detail}.";
        }
    }

    // ───────────────────────── 소켓 URL ─────────────────────────

    /// <summary>
    /// 치지직이 준 세션 URL을 Engine.IO 3 웹소켓 주소로 바꾼다.
    ///   https://ssio08.nchat.naver.com:443?auth=TOKEN
    ///   → wss://ssio08.nchat.naver.com/socket.io/?auth=TOKEN&EIO=3&transport=websocket  (443은 wss 기본 포트)
    /// 원래 쿼리(auth 등)는 그대로 두고 없는 것만 덧붙인다. 포트도 그대로 둔다.
    /// URL의 경로는 Socket.IO에서 네임스페이스라 엔진 경로로 쓰지 않는다. 치지직 URL은 경로가 없다.
    /// </summary>
    public static Uri BuildSocketUri(string sessionUrl)
    {
        if (!Uri.TryCreate(sessionUrl, UriKind.Absolute, out Uri source))
            throw new InvalidOperationException("치지직이 준 소켓 URL을 읽을 수 없습니다.");

        string scheme;
        switch (source.Scheme)
        {
            case "https": case "wss": scheme = "wss"; break;
            case "http": case "ws": scheme = "ws"; break;
            default: throw new InvalidOperationException($"지원하지 않는 소켓 URL 형식입니다({source.Scheme}).");
        }

        if (source.AbsolutePath != "/" && source.AbsolutePath != "")
            throw new InvalidOperationException("소켓 URL에 경로(네임스페이스)가 있습니다. 이 클라이언트는 기본 네임스페이스만 지원합니다.");

        string query = source.Query.TrimStart('?');
        if (!HasQueryKey(query, "EIO")) query = Append(query, "EIO=3");
        if (!HasQueryKey(query, "transport")) query = Append(query, "transport=websocket");

        // 포트는 그대로 간다. https의 기본 포트(443)는 wss의 기본 포트와 같아서 ":443"은 주소에서 생략돼도 같은 곳이다.
        UriBuilder builder = new UriBuilder(source)
        {
            Scheme = scheme,
            Path = "/socket.io/",
            Query = query,
        };

        return builder.Uri;
    }

    private static bool HasQueryKey(string query, string key)
    {
        foreach (string part in query.Split('&'))
        {
            int eq = part.IndexOf('=');
            string name = eq >= 0 ? part.Substring(0, eq) : part;
            if (string.Equals(name, key, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static string Append(string query, string pair) =>
        string.IsNullOrEmpty(query) ? pair : query + "&" + pair;

    // ───────────────────────── 받기 ─────────────────────────

    private async Task ReceiveLoopAsync()
    {
        byte[] buffer = new byte[8192];
        StringBuilder text = new StringBuilder();
        ChzzkCloseInfo end = new ChzzkCloseInfo(ChzzkCloseReason.ServerClosed, "서버가 연결을 닫았습니다.");

        try
        {
            while (_socket.State == WebSocketState.Open && !_life.IsCancellationRequested)
            {
                WebSocketReceiveResult result =
                    await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), _life.Token).ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    end = new ChzzkCloseInfo(ChzzkCloseReason.ServerClosed,
                        $"서버가 웹소켓을 닫았습니다({result.CloseStatus}).");
                    break;
                }

                // 치지직은 텍스트 프레임만 쓴다. 바이너리(첨부)는 지원하지 않는다.
                if (result.MessageType == WebSocketMessageType.Binary)
                {
                    if (result.EndOfMessage) RaiseWarning("바이너리 메시지를 받아 무시했습니다.");
                    continue;
                }

                text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                if (!result.EndOfMessage) continue;

                string packet = text.ToString();
                text.Clear();

                ChzzkCloseInfo? stop = await HandleEnginePacketAsync(packet).ConfigureAwait(false);
                if (stop.HasValue)
                {
                    end = stop.Value;
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            end = new ChzzkCloseInfo(ChzzkCloseReason.UserRequested, "연결을 해제했습니다.");
        }
        catch (Exception e)
        {
            end = new ChzzkCloseInfo(ChzzkCloseReason.Error, "소켓 오류: " + e.GetType().Name);
        }

        await CloseAsync(end, sendDisconnect: false).ConfigureAwait(false);
    }

    /// <summary>Engine.IO 3 패킷 하나. 끝내야 하면 이유를 돌려준다.</summary>
    private async Task<ChzzkCloseInfo?> HandleEnginePacketAsync(string packet)
    {
        if (string.IsNullOrEmpty(packet)) return null;

        switch (packet[0])
        {
            case '0': // OPEN {sid, upgrades, pingInterval, pingTimeout}
            {
                JObject open = TryParseObject(packet.Substring(1));
                if (open != null)
                {
                    _pingIntervalMs = Math.Max(1000, (int?)open["pingInterval"] ?? _pingIntervalMs);
                    _pingTimeoutMs = Math.Max(1000, (int?)open["pingTimeout"] ?? _pingTimeoutMs);
                }
                _engineOpen.TrySetResult(true);
                return null;
            }

            case '1': // CLOSE
                return new ChzzkCloseInfo(ChzzkCloseReason.ServerClosed, "서버가 Engine.IO 연결을 닫았습니다.");

            case '2': // PING. Engine.IO 3에서는 서버가 보내지 않지만 오면 답한다.
                await SendRawAsync("3" + packet.Substring(1)).ConfigureAwait(false);
                return null;

            case '3': // PONG
                _pongPending = false;
                return null;

            case '4': // MESSAGE → Socket.IO
                return HandleSocketIoPacket(packet.Substring(1));

            default:  // 5 UPGRADE, 6 NOOP 등. 웹소켓 직결에서는 쓰지 않는다.
                return null;
        }
    }

    /// <summary>Socket.IO 2 패킷. type[/namespace,][ackId][json]</summary>
    private ChzzkCloseInfo? HandleSocketIoPacket(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return null;

        char type = payload[0];
        string rest = payload.Substring(1);

        // 네임스페이스 "/xxx," 가 붙어 오면 떼어 낸다. 기본 네임스페이스 것만 처리한다.
        if (rest.StartsWith("/"))
        {
            int comma = rest.IndexOf(',');
            string ns = comma >= 0 ? rest.Substring(0, comma) : rest;
            if (ns != "/") return null;
            rest = comma >= 0 ? rest.Substring(comma + 1) : string.Empty;
        }

        switch (type)
        {
            case '0': // CONNECT
                _socketIoConnected.TrySetResult(true);
                return null;

            case '1': // DISCONNECT
                return new ChzzkCloseInfo(ChzzkCloseReason.ServerClosed, "서버가 Socket.IO 연결을 끊었습니다.");

            case '4': // ERROR (예: "auth fail" — 세션 URL이 만료됐거나 이미 쓴 URL)
                return new ChzzkCloseInfo(ChzzkCloseReason.Error,
                    "Socket.IO 연결 거부: " + rest.Trim('"') + " (세션 URL이 만료됐을 수 있습니다)");

            case '2': // EVENT
            {
                // 응답 요청 번호(ack id)가 붙어 오면 건너뛴다. 치지직은 쓰지 않는다.
                int i = 0;
                while (i < rest.Length && char.IsDigit(rest[i])) i++;
                HandleEvent(rest.Substring(i));
                return null;
            }

            default: // ACK, BINARY 등. 치지직은 쓰지 않는다.
                return null;
        }
    }

    /// <summary>["이름", 데이터]. 데이터는 JSON 문자열로 한 번 더 감싸져 온다. 객체로 오는 경우도 받아 준다.</summary>
    private void HandleEvent(string json)
    {
        JArray array;
        try { array = JArray.Parse(json); }
        catch { RaiseWarning("이벤트를 읽지 못했습니다."); return; }

        if (array.Count == 0) return;

        string name = (string)array[0];
        JObject data = array.Count > 1 ? Unwrap(array[1]) : null;

        switch (name)
        {
            case "SYSTEM":
                HandleSystem(data);
                break;

            case "CHAT":
                if (data != null) ChatReceived?.Invoke(ParseChat(data));
                break;

            // DONATION, SUBSCRIPTION은 구독하지 않으므로 오지 않는다. 와도 무시한다.
        }
    }

    private void HandleSystem(JObject data)
    {
        if (data == null) return;

        string type = (string)data["type"];
        JObject body = data["data"] as JObject;
        string eventType = body != null ? (string)body["eventType"] : null;

        switch (type)
        {
            case "connected":
            {
                string key = body != null ? (string)body["sessionKey"] : null;
                if (string.IsNullOrEmpty(key)) RaiseWarning("SYSTEM/connected에 sessionKey가 없습니다.");
                else _sessionKey.TrySetResult(key);
                break;
            }

            case "subscribed":
                if (eventType == "CHAT") _subscribed.TrySetResult(true);
                break;

            case "unsubscribed":
                if (eventType == "CHAT")
                {
                    RaiseWarning("채팅 구독이 취소됐습니다(SYSTEM/unsubscribed).");
                    _ = CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.ServerClosed, "채팅 구독이 취소됐습니다."), sendDisconnect: true);
                }
                break;

            case "revoked":
                // 방송인이 동의를 철회했거나 권한(스코프)이 바뀌었다. 같은 토큰으로는 다시 붙지 않는다.
                _ = CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.Revoked,
                    $"권한이 회수됐습니다(SYSTEM/revoked{(eventType != null ? ", " + eventType : "")}). 새 토큰이 필요합니다."),
                    sendDisconnect: true);
                break;
        }
    }

    /// <summary>CHAT 데이터를 읽는다.</summary>
    public static ChzzkChat ParseChat(JObject data)
    {
        JObject profile = data["profile"] as JObject;

        return new ChzzkChat
        {
            ChannelId = (string)data["channelId"],
            SenderChannelId = (string)data["senderChannelId"],
            Nickname = profile != null ? (string)profile["nickname"] : null,
            UserRoleCode = (string)data["userRoleCode"] ?? (profile != null ? (string)profile["userRoleCode"] : null),
            Content = (string)data["content"],
            Raw = data,
        };
    }

    private static JObject Unwrap(JToken token)
    {
        if (token == null) return null;
        if (token.Type == JTokenType.Object) return (JObject)token;
        if (token.Type == JTokenType.String) return TryParseObject((string)token);
        return null;
    }

    private static JObject TryParseObject(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JToken.Parse(json) as JObject; }
        catch { return null; }
    }

    // ───────────────────────── 보내기 ─────────────────────────

    /// <summary>
    /// Engine.IO 3 하트비트. 클라이언트가 pingInterval마다 2를 보내고 서버가 3을 돌려준다.
    /// pong 없이 pingTimeout이 지나면 끊긴 것으로 본다.
    /// </summary>
    private async Task PingLoopAsync()
    {
        try
        {
            while (!_life.IsCancellationRequested && _socket.State == WebSocketState.Open)
            {
                await Task.Delay(_pingIntervalMs, _life.Token).ConfigureAwait(false);

                if (_pongPending)
                {
                    double waited = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastPingSentTicks)).TotalMilliseconds;
                    if (waited > _pingTimeoutMs)
                    {
                        await CloseAsync(new ChzzkCloseInfo(ChzzkCloseReason.PingTimeout, "서버 응답(pong)이 없어 연결이 끊긴 것으로 봅니다."),
                                         sendDisconnect: false).ConfigureAwait(false);
                        return;
                    }
                    continue; // 아직 기다리는 중. 겹쳐 보내지 않는다.
                }

                Interlocked.Exchange(ref _lastPingSentTicks, DateTime.UtcNow.Ticks);
                _pongPending = true;
                await SendRawAsync("2").ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { /* 받는 쪽 루프가 끊김을 처리한다 */ }
    }

    private async Task SendRawAsync(string text)
    {
        if (_socket.State != WebSocketState.Open) return;

        byte[] bytes = Encoding.UTF8.GetBytes(text);
        await _sendLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_socket.State == WebSocketState.Open)
                await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None)
                             .ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    // ───────────────────────── 정리 ─────────────────────────

    /// <summary>한 번만 돈다. 상태를 정하고, 소켓을 닫고, 토큰을 지우고, Closed를 끝낸다.</summary>
    private async Task CloseAsync(ChzzkCloseInfo info, bool sendDisconnect)
    {
        if (Interlocked.Exchange(ref _closing, 1) == 1) return;

        // 순서: Socket.IO 끊기(41) → 웹소켓 닫기 프레임 → 받기·핑 루프 멈춤
        try
        {
            if (sendDisconnect && _socket.State == WebSocketState.Open)
                await SendRawAsync("41").ConfigureAwait(false);
        }
        catch { /* 이미 끊겼다 */ }

        try
        {
            if (_socket.State == WebSocketState.Open || _socket.State == WebSocketState.CloseReceived)
            {
                using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", timeout.Token).ConfigureAwait(false);
            }
        }
        catch { /* 닫다가 실패해도 버린다 */ }

        _life.Cancel();

        _socket.Dispose();
        _http.Dispose();
        _accessToken = null;

        // 아직 기다리는 단계가 있으면 깨운다
        _engineOpen.TrySetCanceled();
        _socketIoConnected.TrySetCanceled();
        _sessionKey.TrySetCanceled();
        _subscribed.TrySetCanceled();

        SetState(info.Reason == ChzzkCloseReason.UserRequested ? ChzzkConnectionState.Disconnected : ChzzkConnectionState.Failed,
                 info.Message);
        _closed.TrySetResult(info);
    }

    // ───────────────────────── 도우미 ─────────────────────────

    private CancellationTokenSource Step(CancellationToken ct)
    {
        CancellationTokenSource step = CancellationTokenSource.CreateLinkedTokenSource(ct);
        step.CancelAfter(StepTimeout);
        return step;
    }

    /// <summary>단계 하나를 기다린다. 시간이 넘거나 연결이 먼저 끝나면 이유를 담아 실패한다.</summary>
    private async Task<T> WaitAsync<T>(Task<T> signal, string stepName, CancellationToken ct)
    {
        Task timeout = Task.Delay(StepTimeout, ct);
        Task done = await Task.WhenAny(signal, _closed.Task, timeout).ConfigureAwait(false);

        if (done == signal && signal.Status == TaskStatus.RanToCompletion) return signal.Result;
        if (_closed.Task.IsCompleted) throw new InvalidOperationException(_closed.Task.Result.Message);
        ct.ThrowIfCancellationRequested();
        throw new TimeoutException($"{stepName}을(를) 기다리다 시간이 초과됐습니다.");
    }

    private void SetState(ChzzkConnectionState state, string message)
    {
        State = state;
        StateChanged?.Invoke(state, message);
    }

    private void RaiseWarning(string message) => Warning?.Invoke(message);
}

// ═══════════════════════════════════════════════════════════════════════════
//  Unity 쪽
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// 처음 켜지는 씬에 하나 둔다(맨 위 오브젝트로). 씬이 바뀌어도 사라지지 않아 한 번 연동하면 계속 받는다.
/// 다른 씬에 또 있으면 나중 것은 스스로 지운다. 씬마다의 명령어 처리기는 Instance로 찾는다.
/// 스트리머 모드 UI가 Connect / Disconnect를 부르고, 씬별 처리기(ChzzkChatCommandRouter, CafeChatOrders)가 ChatReceived를 듣는다.
///
/// 연결 결과는 백그라운드에서 오므로 Update에서 메인 스레드로 옮겨 알린다.
/// 끊었다 바로 다시 연결해도 이전 연결이 늦게 보낸 알림은 버린다(연결마다 번호를 붙인다).
///
/// Access Token은 이 오브젝트의 메모리에만 있다. PlayerPrefs나 파일에 저장하지 않고,
/// 로그에 쓰지 않으며, 연결을 해제하거나 연결이 완전히 끝나면 지운다.
/// </summary>
[DisallowMultipleComponent]
public class ChzzkChatClient : MonoBehaviour
{
    [Header("재연결")]
    [Tooltip("연결이 예기치 않게 끊기면 새 세션으로 다시 붙는다. 토큰 오류·권한 회수·사용자 해제 때는 붙지 않는다.")]
    [SerializeField] private bool autoReconnect = true;

    [Tooltip("연속으로 다시 붙어 볼 최대 횟수. 한 번이라도 구독까지 가면 다시 0부터 센다.")]
    [SerializeField] private int maxReconnectAttempts = 3;

    [Header("디버그")]
    [Tooltip("상태 변화를 콘솔에 남긴다. 토큰과 소켓 URL은 남기지 않는다.")]
    [SerializeField] private bool logStateChanges = true;

    /// <summary>상태가 바뀌었다. 메인 스레드에서 불린다.</summary>
    public event Action<ChzzkConnectionState, string> StateChanged;

    /// <summary>채팅이 왔다. 메인 스레드에서 불린다.</summary>
    public event Action<ChzzkChat> ChatReceived;

    /// <summary>연결은 유지되지만 알려 둘 일. 메인 스레드에서 불린다.</summary>
    public event Action<string> Warning;

    /// <summary>살아 있는 하나. 씬별 처리기가 찾는다.</summary>
    public static ChzzkChatClient Instance { get; private set; }

    public ChzzkConnectionState State { get; private set; } = ChzzkConnectionState.Idle;
    public string LastMessage { get; private set; } = "";

    /// <summary>연결을 시도 중이거나 연결돼 있는지(재연결 대기 포함). UI 버튼 상태에 쓴다.</summary>
    public bool IsRunning { get; private set; }

    private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();

    private volatile string _accessToken;        // 메모리에만. 해제하거나 끝나면 null
    private int _runId;                          // 연결할 때마다 1씩. 이전 연결의 늦은 알림을 거른다
    private CancellationTokenSource _runCancel;
    private volatile ChzzkChatConnection _connection; // 지금 연결. 백그라운드에서 바뀐다

    // 테스트용 가짜 서버 주소. 게임에서는 쓰지 않는다(null이면 공식 주소).
    internal static string ApiBaseForTests;

    // ───────────────────────── 공개 ─────────────────────────

    /// <summary>토큰으로 연결을 시작한다. 이미 연결돼 있으면 먼저 끊는다.</summary>
    public void Connect(string accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            Publish(ChzzkConnectionState.Failed, "Access Token을 입력해 주세요.");
            return;
        }

        if (Application.platform == RuntimePlatform.WebGLPlayer)
        {
            Publish(ChzzkConnectionState.Failed, "WebGL 빌드는 지원하지 않습니다. 데스크톱 빌드에서 사용해 주세요.");
            return;
        }

        StopRun();

        _accessToken = accessToken.Trim();
        _runCancel = new CancellationTokenSource();
        int runId = ++_runId;
        IsRunning = true;

        CancellationToken cancel = _runCancel.Token;
        Task.Run(() => RunAsync(runId, cancel));
    }

    /// <summary>연결을 끊고 메모리의 토큰을 지운다.</summary>
    public void Disconnect()
    {
        bool wasRunning = IsRunning;
        StopRun();

        if (wasRunning) Publish(ChzzkConnectionState.Disconnected, "연결을 해제했습니다.");
    }

    // ───────────────────────── 수명 ─────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);   // 앞 씬에서 넘어온 것이 이미 있다
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        while (_mainThread.TryDequeue(out Action action))
        {
            try { action(); }
            catch (Exception e) { Debug.LogException(e, this); }
        }
    }

    // 오브젝트가 꺼지거나 게임이 끝나면 연결도 끝낸다. 토큰도 지운다.
    private void OnDisable() => StopRun();

    private void OnApplicationQuit() => StopRun();

    // ───────────────────────── 연결 돌리기 (백그라운드) ─────────────────────────

    /// <summary>
    /// 연결 한 번을 돌리고, 예기치 않게 끊기면 새 세션으로 다시 붙는다.
    /// 백그라운드에서 돈다. 알림은 전부 메인 스레드로 넘긴다.
    /// </summary>
    private async Task RunAsync(int runId, CancellationToken cancel)
    {
        int attempt = 0;

        try
        {
            while (!cancel.IsCancellationRequested)
            {
                string token = _accessToken;
                if (string.IsNullOrEmpty(token)) return;

                ChzzkChatConnection connection = new ChzzkChatConnection(ApiBaseForTests);
                connection.StateChanged += (state, message) => Post(runId, () => Publish(state, message));
                connection.ChatReceived += chat => Post(runId, () => ChatReceived?.Invoke(chat));
                connection.Warning += message => Post(runId, () => RaiseWarning(message));
                _connection = connection;

                ChzzkCloseInfo end;

                try
                {
                    await connection.ConnectAsync(token, cancel).ConfigureAwait(false);

                    // 구독까지 갔으면 재시도 횟수를 처음부터 다시 센다
                    attempt = 0;

                    end = await connection.Closed.ConfigureAwait(false);
                }
                catch (ChzzkApiException e) when (e.IsPermanent)
                {
                    return;   // 토큰·권한 문제. 같은 토큰으로 다시 해도 소용없다. 메시지는 연결 쪽에서 이미 알렸다
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    end = new ChzzkCloseInfo(ChzzkCloseReason.Error, ChzzkChatConnection.Describe(e));
                }
                finally
                {
                    if (_connection == connection) _connection = null;
                }

                if (cancel.IsCancellationRequested || !end.Retryable || !autoReconnect || attempt >= maxReconnectAttempts)
                    return;

                attempt++;
                int delaySeconds = attempt == 1 ? 2 : attempt == 2 ? 5 : 10;
                int shown = attempt;
                Post(runId, () => Publish(ChzzkConnectionState.Reconnecting,
                    $"{end.Message} {delaySeconds}초 후 다시 연결합니다 ({shown}/{maxReconnectAttempts})"));

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancel).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Post(runId, () => Publish(ChzzkConnectionState.Failed, ChzzkChatConnection.Describe(e)));
        }
        finally
        {
            // 더 붙지 않는다. 토큰을 지우고 버튼을 '연결'로 돌린다.
            Post(runId, () =>
            {
                _accessToken = null;
                IsRunning = false;
                StateChanged?.Invoke(State, LastMessage);
            });
        }
    }

    /// <summary>돌던 연결을 멈추고 토큰을 지운다. 메인 스레드에서 부른다.</summary>
    private void StopRun()
    {
        _accessToken = null;
        IsRunning = false;
        _runId++;   // 이전 연결이 늦게 보내는 알림을 버린다

        if (_runCancel != null)
        {
            _runCancel.Cancel();
            _runCancel.Dispose();
            _runCancel = null;
        }

        ChzzkChatConnection connection = _connection;
        _connection = null;
        if (connection != null) _ = connection.DisconnectAsync();
    }

    // ───────────────────────── 알림 ─────────────────────────

    /// <summary>메인 스레드로 넘긴다. 그사이 다른 연결이 시작됐으면 버린다.</summary>
    private void Post(int runId, Action action) =>
        _mainThread.Enqueue(() => { if (runId == _runId) action(); });

    private void Publish(ChzzkConnectionState state, string message)
    {
        State = state;
        LastMessage = message ?? "";

        if (logStateChanges) Debug.Log($"[Chzzk] {state}: {LastMessage}", this);
        StateChanged?.Invoke(state, LastMessage);
    }

    private void RaiseWarning(string message)
    {
        if (logStateChanges) Debug.LogWarning($"[Chzzk] {message}", this);
        Warning?.Invoke(message);
    }
}
