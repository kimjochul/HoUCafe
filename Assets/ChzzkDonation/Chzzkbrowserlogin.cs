using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 게임 안에서 치지직 로그인을 끝까지 진행해 Access Token을 받아 온다. Unity를 모르는 순수 C#이다.
///
///   1. 이 컴퓨터 안에서만 열리는 작은 수신기를 127.0.0.1의 빈 포트에 연다.
///   2. 브라우저로 로그인 서버의 /login?port=..&nonce=.. 을 연다.
///   3. 방송인이 치지직에서 로그인·동의하면, 로그인 서버가 코드를 토큰으로 바꿔
///      http://127.0.0.1:포트/callback#token=..&nonce=.. 로 브라우저를 돌려보낸다.
///   4. 이 수신기가 준 페이지의 스크립트가 # 뒤를 읽어 같은 주소로 보내 주면 토큰을 돌려준다.
///
/// 안전장치
///   - 127.0.0.1에만 열어 다른 컴퓨터는 접근할 수 없다.
///   - 이번 로그인에서 만든 난수(nonce)가 맞아야 받는다. 다른 사이트가 가짜 토큰을 밀어 넣을 수 없다.
///   - Origin이 우리 페이지인 요청만 받는다.
///   - 토큰은 주소 # 뒤에만 실려 와 서버 로그에 남지 않고, 페이지가 읽자마자 주소창에서 지운다.
///   - 토큰을 받으면 수신기를 바로 닫는다. 로그에 쓰지 않는다.
/// </summary>
public static class ChzzkBrowserLogin
{
    private const int MaxHeaderBytes = 16 * 1024;
    private const int MaxBodyBytes = 16 * 1024;
    private static readonly TimeSpan RequestReadTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// 로그인을 진행하고 Access Token을 돌려준다. 실패하면 사람이 읽을 메시지를 담은 예외를 던진다.
    /// openBrowser는 바로(첫 await 전에) 불린다. Unity에서는 메인 스레드에서 이 메서드를 부르면 된다.
    /// </summary>
    public static async Task<string> LoginAsync(string loginServerUrl, Action<string> openBrowser,
                                                TimeSpan timeout, CancellationToken cancel)
    {
        Uri server = ParseServerUrl(loginServerUrl);
        string nonce = NewNonce();

        TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            string origin = "http://127.0.0.1:" + port;

            var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (CancellationTokenSource life = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (life.Token.Register(() => listener.Stop()))   // 기다리던 Accept를 깨운다
            {
                life.CancelAfter(timeout);

                string loginUrl = new Uri(server, "login").AbsoluteUri +
                                  "?port=" + port + "&nonce=" + Uri.EscapeDataString(nonce);
                openBrowser(loginUrl);

                Task acceptLoop = AcceptLoopAsync(listener, origin, nonce, result, life.Token);

                await Task.WhenAny(result.Task, acceptLoop).ConfigureAwait(false);

                // 결과가 먼저다. 토큰을 받으면 받기 루프도 곧바로 끝나므로, 둘 중 어느 쪽이 먼저 깼든 결과부터 본다.
                if (result.Task.IsCompleted) return await result.Task.ConfigureAwait(false);

                if (cancel.IsCancellationRequested) throw new OperationCanceledException(cancel);
                if (life.IsCancellationRequested)
                    throw new TimeoutException("로그인이 시간 안에 끝나지 않았습니다. 다시 시도해 주세요.");
                throw new InvalidOperationException("로그인 수신기가 멈췄습니다. 다시 시도해 주세요.");
            }
        }
        finally
        {
            listener.Stop();
        }
    }

    // ───────────────────────── 수신기 ─────────────────────────

    private static async Task AcceptLoopAsync(TcpListener listener, string origin, string nonce,
                                              TaskCompletionSource<string> result, CancellationToken life)
    {
        while (!life.IsCancellationRequested && !result.Task.IsCompleted)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch (Exception) when (life.IsCancellationRequested || result.Task.IsCompleted)
            {
                return;   // 시간 초과·취소·완료로 수신기를 닫았다
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { return; }

            // 브라우저는 연결을 여러 개 미리 열어 둔다. 하나씩 기다리면 놀고 있는 연결에 막히므로 따로 처리한다.
            _ = HandleClientAsync(client, origin, nonce, result);
        }
    }

    private static async Task HandleClientAsync(TcpClient client, string origin, string nonce,
                                                TaskCompletionSource<string> result)
    {
        using (client)
        {
            try
            {
                NetworkStream stream = client.GetStream();

                Task<Request> read = ReadRequestAsync(stream);
                if (await Task.WhenAny(read, Task.Delay(RequestReadTimeout)).ConfigureAwait(false) != read)
                    return;   // 놀고 있는 연결. using이 닫는다

                Request request = await read.ConfigureAwait(false);
                if (request == null) return;

                if (request.Method == "GET" && request.Path == "/callback")
                {
                    await WriteAsync(stream, 200, "text/html; charset=utf-8", CallbackPage).ConfigureAwait(false);
                    return;
                }

                if (request.Method == "POST" && request.Path == "/token")
                {
                    // 우리 페이지에서 온 요청인지, 이번 로그인의 난수가 맞는지
                    if (!string.Equals(request.Header("origin"), origin, StringComparison.Ordinal) ||
                        !FixedTimeEquals(request.Form("nonce"), nonce))
                    {
                        await WriteAsync(stream, 403, "text/plain; charset=utf-8", "forbidden").ConfigureAwait(false);
                        return;
                    }

                    string token = request.Form("token");
                    string error = request.Form("error");

                    await WriteAsync(stream, 200, "text/plain; charset=utf-8", "ok").ConfigureAwait(false);

                    if (!string.IsNullOrEmpty(token)) result.TrySetResult(token);
                    else result.TrySetException(new InvalidOperationException(
                        string.IsNullOrEmpty(error) ? "로그인 결과를 받지 못했습니다." : Limit(error, 200)));
                    return;
                }

                await WriteAsync(stream, 404, "text/plain; charset=utf-8", "not found").ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 연결 하나의 문제는 버린다. 로그인 자체는 다른 연결로 계속된다
            }
        }
    }

    // ───────────────────────── HTTP 아주 작은 부분 ─────────────────────────

    private sealed class Request
    {
        public string Method;
        public string Path;
        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Fields = new Dictionary<string, string>(StringComparer.Ordinal);

        public string Header(string name) => Headers.TryGetValue(name, out string v) ? v : null;
        public string Form(string name) => Fields.TryGetValue(name, out string v) ? v : null;
    }

    private static async Task<Request> ReadRequestAsync(NetworkStream stream)
    {
        // 머리(빈 줄까지)를 읽는다
        MemoryStream buffer = new MemoryStream();
        byte[] chunk = new byte[2048];
        int headerEnd = -1;

        while (headerEnd < 0)
        {
            int n = await stream.ReadAsync(chunk, 0, chunk.Length).ConfigureAwait(false);
            if (n <= 0) return null;

            buffer.Write(chunk, 0, n);
            if (buffer.Length > MaxHeaderBytes + MaxBodyBytes) return null;

            headerEnd = IndexOf(buffer.GetBuffer(), (int)buffer.Length, HeaderTerminator);
            if (headerEnd < 0 && buffer.Length > MaxHeaderBytes) return null;
        }

        byte[] all = buffer.GetBuffer();
        string head = Encoding.ASCII.GetString(all, 0, headerEnd);
        string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);

        string[] first = lines[0].Split(' ');
        if (first.Length < 2) return null;

        Request request = new Request { Method = first[0] };
        string target = first[1];
        int q = target.IndexOf('?');
        request.Path = q >= 0 ? target.Substring(0, q) : target;

        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0) request.Headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
        }

        // 몸통은 Content-Length만큼
        int bodyStart = headerEnd + HeaderTerminator.Length;
        int.TryParse(request.Header("content-length"), out int length);
        if (length < 0 || length > MaxBodyBytes) return null;

        while (buffer.Length - bodyStart < length)
        {
            int n = await stream.ReadAsync(chunk, 0, chunk.Length).ConfigureAwait(false);
            if (n <= 0) return null;
            buffer.Write(chunk, 0, n);
        }

        if (length > 0)
        {
            string body = Encoding.UTF8.GetString(buffer.GetBuffer(), bodyStart, length);
            foreach (string pair in body.Split('&'))
            {
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string key = Uri.UnescapeDataString((eq >= 0 ? pair.Substring(0, eq) : pair).Replace('+', ' '));
                string value = eq >= 0 ? Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' ')) : "";
                request.Fields[key] = value;
            }
        }

        return request;
    }

    private static readonly byte[] HeaderTerminator = { 13, 10, 13, 10 };

    private static int IndexOf(byte[] data, int length, byte[] pattern)
    {
        for (int i = 0; i <= length - pattern.Length; i++)
        {
            int j = 0;
            while (j < pattern.Length && data[i + j] == pattern[j]) j++;
            if (j == pattern.Length) return i;
        }
        return -1;
    }

    private static async Task WriteAsync(NetworkStream stream, int status, string contentType, string body)
    {
        byte[] content = Encoding.UTF8.GetBytes(body);
        string reason = status == 200 ? "OK" : status == 403 ? "Forbidden" : "Not Found";
        string head =
            $"HTTP/1.1 {status} {reason}\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {content.Length}\r\n" +
            "Cache-Control: no-store\r\n" +
            "Referrer-Policy: no-referrer\r\n" +
            "X-Content-Type-Options: nosniff\r\n" +
            "Connection: close\r\n\r\n";

        byte[] headBytes = Encoding.ASCII.GetBytes(head);
        await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);
        await stream.WriteAsync(content, 0, content.Length).ConfigureAwait(false);
        await stream.FlushAsync().ConfigureAwait(false);
    }

    // ───────────────────────── 도우미 ─────────────────────────

    /// <summary>로그인 서버 주소를 검사한다. 배포용은 https만. http는 이 컴퓨터(테스트)일 때만 허용한다.</summary>
    public static Uri ParseServerUrl(string loginServerUrl)
    {
        if (string.IsNullOrWhiteSpace(loginServerUrl) ||
            !Uri.TryCreate(loginServerUrl.Trim().TrimEnd('/') + "/", UriKind.Absolute, out Uri server))
            throw new InvalidOperationException("로그인 서버 주소가 설정되지 않았습니다.");

        bool local = server.IsLoopback;
        if (server.Scheme != Uri.UriSchemeHttps && !(local && server.Scheme == Uri.UriSchemeHttp))
            throw new InvalidOperationException("로그인 서버 주소는 https:// 로 시작해야 합니다.");

        return server;
    }

    private static string NewNonce()
    {
        byte[] bytes = new byte[24];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }

    private static string Limit(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

    // 브라우저에 보이는 페이지. # 뒤를 읽어 바로 주소창에서 지우고, 같은 주소의 /token으로 보낸다.
    // 서버가 보낸 오류 문구는 textContent로만 넣어 태그가 실행되지 않게 한다.
    private const string CallbackPage = @"<!doctype html>
<html lang=""ko""><head><meta charset=""utf-8""><title>치지직 연동</title>
<meta name=""viewport"" content=""width=device-width,initial-scale=1"">
<style>body{font-family:system-ui,sans-serif;background:#111;color:#eee;display:grid;place-items:center;height:100vh;margin:0}
main{text-align:center;padding:24px}h1{font-size:22px}p{color:#bbb}</style></head>
<body><main><h1 id=""t"">게임에 로그인 결과를 보내는 중…</h1><p id=""d""></p></main>
<script>
(function(){
  var h = new URLSearchParams(location.hash.slice(1));
  history.replaceState(null, '', location.pathname);
  var body = new URLSearchParams();
  body.set('nonce', h.get('nonce') || '');
  body.set('token', h.get('token') || '');
  body.set('error', h.get('error') || '');
  var t = document.getElementById('t'), d = document.getElementById('d');
  fetch('/token', {method:'POST', headers:{'Content-Type':'application/x-www-form-urlencoded'}, body: body.toString()})
    .then(function(r){
      if (r.ok && h.get('token')) { t.textContent = '로그인 완료'; d.textContent = '게임으로 돌아가면 후원 연동이 시작됩니다. 이 창은 닫아도 됩니다.'; }
      else if (r.ok) { t.textContent = '로그인 실패'; d.textContent = h.get('error') || '게임에서 다시 시도해 주세요.'; }
      else { t.textContent = '요청을 받지 않았습니다'; d.textContent = '게임에서 로그인을 다시 시작해 주세요.'; }
    })
    .catch(function(){ t.textContent = '게임에 연결하지 못했습니다'; d.textContent = '게임이 켜져 있는지 확인하고 다시 시도해 주세요.'; });
})();
</script></body></html>";
}