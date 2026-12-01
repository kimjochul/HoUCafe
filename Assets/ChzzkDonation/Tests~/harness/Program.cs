using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

// Runs the real Chzzk scripts (core connection + Unity wrapper with stubbed Unity) against the mock server.
class Program
{
    const string Api = "http://localhost:3000";
    static readonly ThreadLocal<bool> InUpdate = new ThreadLocal<bool>();
    static int failures;

    public static void CheckPublic(bool ok, string what) => Check(ok, what);

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what);
        if (!ok) failures++;
    }

    static async Task<int> Main(string[] args)
    {
        string only = args.Length > 0 ? args[0] : "all";

        if (only == "all" || only == "unit") Unit();
        if (only == "all" || only == "happy") await Happy();
        if (only == "all" || only == "errors") await Errors();
        if (only == "ping") await Ping();
        if (only == "all" || only == "wrapper") await Wrapper();
        if (only == "all" || only == "router") Router();
        if (only == "all" || only == "login") await LoginTests.Run();
        if (only == "badsecret") await LoginTests.BadSecret();

        Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
        return failures == 0 ? 0 : 1;
    }

    // ───────── unit: URL, amount, rules ─────────
    static void Unit()
    {
        Console.WriteLine("== unit");
        var u = ChzzkDonationConnection.BuildSocketUri("https://ssio08.nchat.naver.com:443?auth=TOKEN");
        Check(u.ToString() == "wss://ssio08.nchat.naver.com/socket.io/?auth=TOKEN&EIO=3&transport=websocket" && u.Port == 443,
              "session URL → wss, port 443, keeps auth");
        Check(ChzzkDonationConnection.BuildSocketUri("https://h:8443?auth=a").Port == 8443, "non-default port kept");
        Check(ChzzkDonationConnection.BuildSocketUri("https://ssio08.nchat.naver.com?auth=A&x=1").ToString()
              == "wss://ssio08.nchat.naver.com/socket.io/?auth=A&x=1&EIO=3&transport=websocket", "no port, keeps every query param");
        Check(ChzzkDonationConnection.BuildSocketUri("http://localhost:3001?auth=a").ToString()
              == "ws://localhost:3001/socket.io/?auth=a&EIO=3&transport=websocket", "http → ws");
        Check(ChzzkDonationConnection.BuildSocketUri("https://h:443/?auth=a&EIO=3").Query.Split("EIO").Length == 2, "does not duplicate EIO");
        bool threw = false;
        try { ChzzkDonationConnection.BuildSocketUri("https://h/ns?auth=a"); } catch (InvalidOperationException) { threw = true; }
        Check(threw, "URL with namespace path rejected");

        long v;
        Check(ChzzkDonationConnection.TryReadAmount(new JValue(1000), out v) && v == 1000, "payAmount number");
        Check(ChzzkDonationConnection.TryReadAmount(new JValue("2000"), out v) && v == 2000, "payAmount string");
        Check(ChzzkDonationConnection.TryReadAmount(new JValue(3000.0), out v) && v == 3000, "payAmount 3000.0");
        Check(!ChzzkDonationConnection.TryReadAmount(new JValue(1000.5), out v), "payAmount 1000.5 rejected");
        Check(!ChzzkDonationConnection.TryReadAmount(new JValue("1,000"), out v), "payAmount '1,000' rejected");
        Check(!ChzzkDonationConnection.TryReadAmount(new JValue("-5"), out v), "payAmount '-5' rejected");
        Check(!ChzzkDonationConnection.TryReadAmount(null, out v), "payAmount missing rejected");

        var R = (Func<long, ChzzkDonationEffectRouter.Effect>)ChzzkDonationEffectRouter.Resolve;
        Check(R(1000) == ChzzkDonationEffectRouter.Effect.ScreenCover, "1000 → cover");
        Check(R(2000) == ChzzkDonationEffectRouter.Effect.Roulette, "2000 → roulette");
        Check(R(3000) == ChzzkDonationEffectRouter.Effect.Material, "3000 → material");
        Check(R(5000) == ChzzkDonationEffectRouter.Effect.Currency && R(99999) == ChzzkDonationEffectRouter.Effect.Currency, "≥5000 → currency");
        Check(new long[] { 0, 999, 1001, 1500, 2500, 4000, 4999 }.All(a => R(a) == ChzzkDonationEffectRouter.Effect.None), "others → none");
    }

    // ───────── happy path against mock ─────────
    static async Task Happy()
    {
        Console.WriteLine("== happy path (good-token)");
        var states = new List<ChzzkConnectionState>();
        var donations = new List<ChzzkDonation>();
        var c = new ChzzkDonationConnection(Api);
        c.StateChanged += (s, m) => { lock (states) states.Add(s); Console.WriteLine($"    state {s}: {m}"); };
        c.DonationReceived += d => { lock (donations) donations.Add(d); Console.WriteLine($"    DONATION {d.DonatorNickname} {(d.HasValidAmount ? d.PayAmount.ToString() : "invalid")} {d.DonationType}"); };
        c.Warning += m => Console.WriteLine("    warn " + m);

        await c.ConnectAsync("good-token", CancellationToken.None);
        var expected = new[] { ChzzkConnectionState.CreatingSession, ChzzkConnectionState.SessionCreated, ChzzkConnectionState.WebSocketOpen,
                               ChzzkConnectionState.SocketIoConnected, ChzzkConnectionState.SessionKeyReceived, ChzzkConnectionState.Subscribing,
                               ChzzkConnectionState.SubscribeAccepted, ChzzkConnectionState.Listening };
        Check(states.SequenceEqual(expected), "every connection stage reported in order, ends Listening");

        await Task.Delay(1200);
        Check(donations.Count == 7, $"7 donations received, CHAT ignored (got {donations.Count})");
        Check(donations.Select(d => d.HasValidAmount ? d.PayAmount : -1).SequenceEqual(new long[] { 1000, 2000, 3000, 5500, 1500, -1, 2000 }),
              "amounts parsed: number, string, invalid flagged, object-form payload");
        Check(donations[0].DonatorNickname == "시청자<b>1</b>" && donations[0].Raw["eventSentAt"] != null, "Korean nickname + undocumented field kept in Raw");
        Check(donations[6].DonatorChannelId == "anonymous" && donations[6].DonatorNickname == "", "anonymous donation");

        await c.DisconnectAsync();
        var info = await c.Closed;
        Check(info.Reason == ChzzkCloseReason.UserRequested && c.State == ChzzkConnectionState.Disconnected, "user disconnect → Disconnected");
    }

    // ───────── errors ─────────
    static async Task Errors()
    {
        Console.WriteLine("== errors");
        foreach (var (token, status) in new[] { ("bad-token", 401), ("forbidden-token", 403), ("noscope-token", 500) })
        {
            var c = new ChzzkDonationConnection(Api);
            string last = null;
            c.StateChanged += (s, m) => last = $"{s}: {m}";
            try { await c.ConnectAsync(token, CancellationToken.None); Check(false, token + " should fail"); }
            catch (ChzzkApiException e)
            {
                Check(e.StatusCode == status && !e.Message.Contains(token), $"{token} → {status}, token not in message: {e.Message}");
                Check(last != null && last.StartsWith("Failed"), "  state ends Failed: " + last);
            }
        }

        // subscribe never confirmed → stays SubscribeAccepted with a warning, does not drop
        var n = new ChzzkDonationConnection(Api);
        string warn = null;
        n.Warning += m => warn = m;
        await n.ConnectAsync("nosub-token", CancellationToken.None);
        Check(n.State == ChzzkConnectionState.SubscribeAccepted && warn != null, "no SYSTEM/subscribed → SubscribeAccepted + warning");
        await n.DisconnectAsync();

        // revoked
        var r = new ChzzkDonationConnection(Api);
        await r.ConnectAsync("revoke-token", CancellationToken.None);
        var info = await r.Closed.WaitAsync(TimeSpan.FromSeconds(5));
        Check(info.Reason == ChzzkCloseReason.Revoked && !info.Retryable, "SYSTEM/revoked → closed, not retryable: " + info.Message);

        // reused session URL → server auth fail (44"auth fail")
        var http = new System.Net.Http.HttpClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "good-token");
        var url = (string)JObject.Parse(await http.GetStringAsync(Api + "/open/v1/sessions/auth"))["content"]["url"];
        var ws1 = new System.Net.WebSockets.ClientWebSocket();
        await ws1.ConnectAsync(ChzzkDonationConnection.BuildSocketUri(url), CancellationToken.None);
        await Task.Delay(300);
        var ws2 = new System.Net.WebSockets.ClientWebSocket();
        await ws2.ConnectAsync(ChzzkDonationConnection.BuildSocketUri(url), CancellationToken.None);
        var buf = new byte[1024]; var got = new List<string>();
        for (int i = 0; i < 2; i++) { var res = await ws2.ReceiveAsync(buf, CancellationToken.None); got.Add(System.Text.Encoding.UTF8.GetString(buf, 0, res.Count)); }
        Console.WriteLine("    reused URL packets: " + string.Join(" | ", got));
        Check(got.Any(p => p.StartsWith("44")), "reused session URL is refused with Socket.IO ERROR (44) — client maps it to a clear message");
        ws1.Abort(); ws2.Abort();
    }

    // ───────── ping (run with PING_INTERVAL=1000 PING_TIMEOUT=1000) ─────────
    static async Task Ping()
    {
        Console.WriteLine("== ping keeps connection alive past interval+timeout");
        var c = new ChzzkDonationConnection(Api);
        await c.ConnectAsync("good-token", CancellationToken.None);
        await Task.Delay(6000);
        Check(!c.Closed.IsCompleted && c.State == ChzzkConnectionState.Listening, "still Listening after 6s with 1s/1s heartbeat");
        await c.DisconnectAsync();
    }

    // ───────── effect router + roulette (stub coroutines run synchronously) ─────────
    static void Set(object o, string field, object v) =>
        o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, v);

    static void Router()
    {
        Console.WriteLine("== router");
        var router = new ChzzkDonationEffectRouter();
        var cover = new UnityEngine.GameObject { name = "cover" };
        var roulette = new ChzzkDonationRoulette();
        var slotHit = 0;
        var slot = new ChzzkDonationRoulette.Slot { label = "A" };
        slot.onSelected.AddListener(() => slotHit++);
        Set(roulette, "slots", new[] { slot });
        Set(router, "screenCover", cover);
        Set(router, "roulette", roulette);
        int material = 0, currency = 0;
        var me = (UnityEngine.Events.UnityEvent<int>)typeof(ChzzkDonationEffectRouter).GetField("onGrantMaterial", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(router);
        var ce = (UnityEngine.Events.UnityEvent<int>)typeof(ChzzkDonationEffectRouter).GetField("onGrantCurrency", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(router);
        me.Fired += n => material += n; ce.Fired += n => currency += n;

        router.SimulateDonation(1000);
        Check(!cover.activeSelf, "1000: cover turned on then off (see stub log)");
        router.SimulateDonation(2000); router.SimulateDonation(2000);
        Check(slotHit == 2, "2000 x2: roulette ran twice, one after another");
        router.SimulateDonation(3000);
        Check(material == 5, "3000: material +5");
        router.SimulateDonation(5000); router.SimulateDonation(70000);
        Check(currency == 200, "5000 / 70000: currency +100 each");
        router.SimulateDonation(1500);
        Check(material == 5 && currency == 200 && slotHit == 2, "1500: nothing");

        var invalid = new ChzzkDonation { HasValidAmount = false };
        typeof(ChzzkDonationEffectRouter).GetMethod("HandleDonation", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(router, new object[] { invalid });
        Check(material == 5 && currency == 200 && slotHit == 2, "unreadable amount: nothing");
    }

    // ───────── Unity wrapper: main-thread pump, reconnect, revoke, stale events ─────────
    static async Task Wrapper()
    {
        Console.WriteLine("== wrapper");
        ChzzkDonationClient.ApiBaseForTests = Api;
        var update = typeof(ChzzkDonationClient).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        int mainThread = Environment.CurrentManagedThreadId;

        async Task Pump(ChzzkDonationClient client, int ms)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end) { InUpdate.Value = true; update.Invoke(client, null); InUpdate.Value = false; await Task.Delay(20); }
        }

        // drop → reconnect with a new session → donation arrives
        {
            var client = new ChzzkDonationClient();
            var states = new List<ChzzkConnectionState>(); int donations = 0; bool offThread = false;
            client.StateChanged += (s, m) => { states.Add(s); if (!InUpdate.Value) offThread = true; };
            client.DonationReceived += d => donations++;
            client.Connect("drop-token");
            await Pump(client, 5000);
            Console.WriteLine("    states: " + string.Join(",", states));
            Check(states.Contains(ChzzkConnectionState.Reconnecting), "server drop → Reconnecting");
            Check(states.Count(s => s == ChzzkConnectionState.Listening) == 2 && donations == 1, "reconnected with a new session and received donation");
            Check(!offThread, "events delivered only from inside Update (main thread)");
            client.Disconnect();
            await Pump(client, 300);
            Check(!client.IsRunning && client.State == ChzzkConnectionState.Disconnected, "Disconnect → not running, Disconnected");
            var tokenField = typeof(ChzzkDonationClient).GetField("_accessToken", BindingFlags.NonPublic | BindingFlags.Instance);
            Check(tokenField.GetValue(client) == null, "token cleared from memory after Disconnect");
        }

        // revoked → no reconnect, stops, token cleared
        {
            var client = new ChzzkDonationClient();
            var states = new List<ChzzkConnectionState>();
            client.StateChanged += (s, m) => states.Add(s);
            client.Connect("revoke-token");
            await Pump(client, 2500);
            Console.WriteLine("    states: " + string.Join(",", states.Distinct()));
            Check(!states.Contains(ChzzkConnectionState.Reconnecting) && client.State == ChzzkConnectionState.Failed && !client.IsRunning,
                  "revoked → Failed, no reconnect, not running");
        }

        // bad token → Failed, no reconnect
        {
            var client = new ChzzkDonationClient();
            var states = new List<ChzzkConnectionState>();
            client.StateChanged += (s, m) => states.Add(s);
            client.Connect("bad-token");
            await Pump(client, 1500);
            Check(client.State == ChzzkConnectionState.Failed && !states.Contains(ChzzkConnectionState.Reconnecting) && !client.IsRunning,
                  "401 → Failed, no retry: " + client.LastMessage);
        }

        // disconnect then immediately connect: stale "Disconnected" from the old run must not overwrite the new run
        {
            var client = new ChzzkDonationClient();
            client.Connect("good-token");
            await Pump(client, 800);
            client.Disconnect();
            client.Connect("good-token");
            await Pump(client, 1500);
            Check(client.State == ChzzkConnectionState.Listening && client.IsRunning, "quick reconnect ends Listening (stale events dropped): " + client.State);
            client.Disconnect();
            await Pump(client, 300);
        }

        // empty token
        {
            var client = new ChzzkDonationClient();
            client.Connect("   ");
            Check(client.State == ChzzkConnectionState.Failed && !client.IsRunning, "empty token rejected without network");
        }
    }
}
