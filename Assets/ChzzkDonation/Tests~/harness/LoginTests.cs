using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// 자동 로그인 검증: 실제 Worker 코드(Node에서 실행) + 가짜 치지직 OAuth + 진짜 Chromium.
static class LoginTests
{
    const string Worker = "http://localhost:8787";
    static readonly string MockDir = System.IO.Path.GetFullPath("../mock");
    static void Check(bool ok, string what) => Program.CheckPublic(ok, what);

    static Process Browse(string url)
    {
        var psi = new ProcessStartInfo("node", $"browse.mjs \"{url}\"") { WorkingDirectory = MockDir, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        var p = Process.Start(psi);
        p.OutputDataReceived += (s, e) => { if (e.Data != null) Console.WriteLine("    " + e.Data); };
        p.ErrorDataReceived += (s, e) => { if (e.Data != null) Console.WriteLine("    [browser err] " + e.Data); };
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        return p;
    }

    public static async Task Run()
    {
        Console.WriteLine("== login: real browser end-to-end");
        Process browser = null;
        string token = await ChzzkBrowserLogin.LoginAsync(Worker, url => browser = Browse(url), TimeSpan.FromSeconds(40), CancellationToken.None);
        browser?.WaitForExit(20000);
        Check(token == "good-token", "browser login → worker exchanged code → game received token");

        var c = new ChzzkDonationConnection("http://localhost:3000");
        int donations = 0; c.DonationReceived += d => Interlocked.Increment(ref donations);
        await c.ConnectAsync(token, CancellationToken.None);
        await Task.Delay(800);
        Check(c.State == ChzzkConnectionState.Listening && donations > 0, $"token from login connects and receives donations ({donations})");
        await c.DisconnectAsync();

        await UiFlow();
        await ListenerAttacks();
        await WorkerChecks();
        await TimeoutAndCancel();
    }

    // [스트리머 모드] → 브라우저 → 토큰 칸 채워짐 → [연동] → 수신 대기
    static async Task UiFlow()
    {
        Console.WriteLine("== login: UI flow (StreamerModeButton → token filled → Connect)");
        ChzzkDonationClient.ApiBaseForTests = "http://localhost:3000";
        var client = new ChzzkDonationClient();
        var ui = new ChzzkStreamerModeUI();
        var open = new UnityEngine.UI.Button(); var connect = new UnityEngine.UI.Button(); var disconnect = new UnityEngine.UI.Button();
        var input = new TMPro.TMP_InputField(); var status = new TMPro.TMP_Text(); var panel = new UnityEngine.GameObject { name = "panel" };
        void Set(string f, object v) => typeof(ChzzkStreamerModeUI).GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ui, v);
        Set("client", client); Set("loginServerUrl", Worker); Set("openButton", open); Set("panel", panel);
        Set("tokenInput", input); Set("connectButton", connect); Set("disconnectButton", disconnect); Set("statusText", status);
        Invoke(ui, "Awake"); Invoke(ui, "OnEnable");

        Process browser = null;
        UnityEngine.Application.OpenUrlHook = url => browser = Browse(url);
        open.onClick.Invoke();
        Check(panel.activeSelf && status.text.Contains("브라우저"), "button opens panel and starts login: " + status.text.Replace("\n", " / "));
        Check(!connect.interactable, "Connect disabled while waiting for login");

        var until = DateTime.UtcNow.AddSeconds(30);
        while (string.IsNullOrEmpty(input.text) && DateTime.UtcNow < until) await Task.Delay(100);
        browser?.WaitForExit(20000);
        await Task.Delay(100);
        Check(input.text == "good-token" && input.contentType == TMPro.TMP_InputField.ContentType.Password, "token input filled automatically (masked)");
        Check(connect.interactable && status.text.Contains("[연동]"), "Connect enabled, status asks to press it: " + status.text);

        connect.onClick.Invoke();
        Check(input.text == "", "input cleared right after Connect");
        var update = typeof(ChzzkDonationClient).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        until = DateTime.UtcNow.AddSeconds(5);
        while (client.State != ChzzkConnectionState.Listening && DateTime.UtcNow < until) { update.Invoke(client, null); await Task.Delay(20); }
        Check(client.State == ChzzkConnectionState.Listening && status.text.StartsWith("후원 수신 대기 중"), "UI shows 후원 수신 대기 중");
        disconnect.onClick.Invoke();
        for (int i = 0; i < 10; i++) { update.Invoke(client, null); await Task.Delay(20); }
        Check(!client.IsRunning, "Disconnect stops it");
        UnityEngine.Application.OpenUrlHook = null;
    }

    static void Invoke(object o, string m) => o.GetType().GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, null);

    // 로컬 수신기: 다른 사이트·잘못된 nonce·놀고 있는 연결
    static async Task ListenerAttacks()
    {
        Console.WriteLine("== login: local listener hardening");
        string loginUrl = null;
        var task = ChzzkBrowserLogin.LoginAsync(Worker, u => loginUrl = u, TimeSpan.FromSeconds(20), CancellationToken.None);
        var q = System.Web.HttpUtility.ParseQueryString(new Uri(loginUrl).Query);
        int port = int.Parse(q["port"]); string nonce = q["nonce"];
        string origin = $"http://127.0.0.1:{port}";
        Check(loginUrl.StartsWith(Worker + "/login?port=") && nonce.Length >= 16, "login URL carries port + nonce: " + loginUrl.Split('?')[0]);

        var idle = new TcpClient(); await idle.ConnectAsync(IPAddress.Loopback, port);   // 브라우저의 예비 연결 흉내

        var http = new HttpClient();
        async Task<int> Post(string originHeader, string body)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, origin + "/token") { Content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded") };
            if (originHeader != null) req.Headers.Add("Origin", originHeader);
            return (int)(await http.SendAsync(req)).StatusCode;
        }
        Check(await Post("https://evil.example", $"nonce={nonce}&token=evil") == 403, "other-site Origin rejected (403)");
        Check(await Post(null, $"nonce={nonce}&token=evil") == 403, "missing Origin rejected (403)");
        Check(await Post(origin, "nonce=wrong-nonce-wrong-nonce&token=evil") == 403, "wrong nonce rejected (403)");
        Check((int)(await http.GetAsync(origin + "/anything")).StatusCode == 404, "unknown path 404");
        var page = await http.GetAsync(origin + "/callback");
        Check(page.IsSuccessStatusCode && page.Headers.CacheControl.NoStore, "callback page served with no-store");
        Check(!task.IsCompleted, "still waiting after rejected attempts (idle connection did not block)");
        Check(await Post(origin, $"nonce={nonce}&token=a%2Bb+c") == 200, "valid post accepted");
        Check(await task == "a+b c", "token decoded correctly (+ and %2B)");
        idle.Dispose();

        try { await new TcpClient().ConnectAsync(IPAddress.Loopback, port); Check(false, "listener should be closed after success"); }
        catch (SocketException) { Check(true, "listener closed after token received"); }

        // 로그인 서버가 보낸 오류
        var t2 = ChzzkBrowserLogin.LoginAsync(Worker, u => loginUrl = u, TimeSpan.FromSeconds(20), CancellationToken.None);
        var q2 = System.Web.HttpUtility.ParseQueryString(new Uri(loginUrl).Query);
        var o2 = $"http://127.0.0.1:{q2["port"]}";
        var r = new HttpRequestMessage(HttpMethod.Post, o2 + "/token") { Content = new StringContent($"nonce={q2["nonce"]}&error={Uri.EscapeDataString("토큰 발급 실패 (INVALID_CLIENT)")}", Encoding.UTF8, "application/x-www-form-urlencoded") };
        r.Headers.Add("Origin", o2); await http.SendAsync(r);
        try { await t2; Check(false, "error should throw"); }
        catch (InvalidOperationException e) { Check(e.Message.Contains("INVALID_CLIENT"), "server error reaches the game: " + e.Message); }
    }

    // Worker: 입력 검증, state 위조·만료, 동의 취소, Secret 오류
    static async Task WorkerChecks()
    {
        Console.WriteLine("== login: worker checks");
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        Check((int)(await http.GetAsync(Worker + "/login?port=80&nonce=aaaaaaaaaaaaaaaaaaaa")).StatusCode == 400, "port < 1024 rejected");
        Check((int)(await http.GetAsync(Worker + "/login?port=5000&nonce=short")).StatusCode == 400, "short nonce rejected");
        Check((int)(await http.GetAsync(Worker + "/login?port=5000&nonce=bad%20nonce%3Cscript%3Eaaaaaaa")).StatusCode == 400, "nonce with odd characters rejected");

        var ok = await http.GetAsync(Worker + "/login?port=5000&nonce=aaaaaaaaaaaaaaaaaaaa");
        var loc = ok.Headers.Location.ToString();
        Check((int)ok.StatusCode == 302 && loc.Contains("clientId=test-client") && loc.Contains("redirectUri=http%3A%2F%2Flocalhost%3A8787%2Fcallback"),
              "login redirects to account-interlock with clientId + exact redirectUri, no secret");
        Check(!loc.Contains("test-secret"), "secret never leaves the worker");
        var state = System.Web.HttpUtility.ParseQueryString(new Uri(loc).Query)["state"];

        Check((int)(await http.GetAsync(Worker + "/callback?code=x&state=" + Uri.EscapeDataString(state.Substring(0, state.Length - 2) + "AA"))).StatusCode == 400, "tampered state signature rejected");
        string forged = Sign("{\"p\":5000,\"n\":\"aaaaaaaaaaaaaaaaaaaa\",\"t\":" + (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 11 * 60 * 1000) + "}", new string('k', 40));
        Check((int)(await http.GetAsync(Worker + "/callback?code=x&state=" + Uri.EscapeDataString(forged))).StatusCode == 400, "expired state (11 min) rejected");
        string wrongKey = Sign("{\"p\":5000,\"n\":\"aaaaaaaaaaaaaaaaaaaa\",\"t\":" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + "}", new string('x', 40));
        Check((int)(await http.GetAsync(Worker + "/callback?code=x&state=" + Uri.EscapeDataString(wrongKey))).StatusCode == 400, "state signed with another key rejected");

        var denied = await http.GetAsync(Worker + "/callback?state=" + Uri.EscapeDataString(state));
        var dloc = denied.Headers.Location?.ToString() ?? "";
        Check((int)denied.StatusCode == 302 && dloc.StartsWith("http://127.0.0.1:5000/callback#") && dloc.Contains("error="), "consent cancelled → back to game with error");

        var badCode = await http.GetAsync(Worker + "/callback?code=not-issued&state=" + Uri.EscapeDataString(state));
        var bloc = badCode.Headers.Location?.ToString() ?? "";
        Check(bloc.Contains("#") && bloc.Contains("error=") && !bloc.Contains("token="), "bad code → error to game, no token: " + Uri.UnescapeDataString(bloc.Split('#')[1]));
        Check(badCode.Headers.CacheControl.NoStore && badCode.Headers.GetValues("Referrer-Policy").First() == "no-referrer", "no-store + no-referrer headers");
    }

    static async Task TimeoutAndCancel()
    {
        Console.WriteLine("== login: timeout / cancel");
        var sw = Stopwatch.StartNew();
        try { await ChzzkBrowserLogin.LoginAsync(Worker, _ => { }, TimeSpan.FromSeconds(1), CancellationToken.None); Check(false, "timeout"); }
        catch (TimeoutException) { Check(sw.Elapsed < TimeSpan.FromSeconds(3), $"times out cleanly ({sw.ElapsedMilliseconds} ms)"); }

        var cts = new CancellationTokenSource();
        var t = ChzzkBrowserLogin.LoginAsync(Worker, _ => { }, TimeSpan.FromSeconds(30), cts.Token);
        cts.Cancel();
        try { await t; Check(false, "cancel"); } catch (OperationCanceledException) { Check(true, "cancel stops waiting"); }

        bool threw = false;
        try { ChzzkBrowserLogin.ParseServerUrl("http://example.com"); } catch (InvalidOperationException) { threw = true; }
        Check(threw, "plain http login server rejected (only https, or http on this machine)");
    }

    public static async Task BadSecret()
    {
        Console.WriteLine("== login: wrong Client Secret on the server, real browser");
        Process browser = null;
        try
        {
            await ChzzkBrowserLogin.LoginAsync(Worker, url => browser = Browse(url), TimeSpan.FromSeconds(40), CancellationToken.None);
            Check(false, "should fail");
        }
        catch (InvalidOperationException e) { Check(e.Message.Contains("INVALID_CLIENT"), "game shows: " + e.Message); }
        browser?.WaitForExit(20000);
    }

    static string Sign(string json, string key)
    {
        string B(byte[] b) => Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        string body = B(Encoding.UTF8.GetBytes(json));
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return body + "." + B(h.ComputeHash(Encoding.UTF8.GetBytes(body)));
    }
}
