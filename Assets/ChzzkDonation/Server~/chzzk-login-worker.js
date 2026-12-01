// ═══════════════════════════════════════════════════════════════════════════
//  치지직 로그인 서버 (Cloudflare Workers 한 파일)
//
//  하는 일은 딱 하나: 치지직이 준 인증 코드를 Client Secret으로 Access Token으로 바꿔 게임에 돌려준다.
//  Secret은 여기(Cloudflare의 비밀 변수)에만 있고, 게임에는 들어가지 않는다.
//  아무것도 저장하지 않는다. 토큰도, 코드도, 로그에 남기지 않는다.
//
//  흐름
//    1. 게임이 브라우저로 연다     GET /login?port=<게임이 연 포트>&nonce=<게임이 만든 난수>
//    2. 여기서 치지직으로 보낸다   302 → https://chzzk.naver.com/account-interlock?clientId&redirectUri=<여기>/callback&state=<서명된 port·nonce>
//    3. 방송인이 로그인·동의하면   GET /callback?code&state  (치지직이 보냄)
//    4. state 서명을 확인하고 코드를 토큰으로 바꾼다  POST https://openapi.chzzk.naver.com/auth/v1/token
//    5. 게임으로 돌려보낸다       302 → http://127.0.0.1:<port>/callback#token=...&nonce=...
//       토큰은 # 뒤(fragment)에 둔다. fragment는 서버로 전송되지 않고, 게임의 로컬 페이지가 읽어서 바로 지운다.
//
//  설정 (Cloudflare 대시보드 → Worker → Settings → Variables and Secrets)
//    CHZZK_CLIENT_ID      일반 변수  치지직 애플리케이션 Client ID
//    CHZZK_CLIENT_SECRET  Secret     치지직 애플리케이션 Client Secret
//    STATE_KEY            Secret     아무 긴 난수 문자열(32자 이상). state 위조를 막는 서명 키
//  치지직 애플리케이션의 "로그인 리디렉션 URL"에는 https://<이 Worker 주소>/callback 을 넣는다.
// ═══════════════════════════════════════════════════════════════════════════

const STATE_MAX_AGE_MS = 10 * 60 * 1000;   // 로그인 시작부터 동의까지 10분 안에
const NONCE_PATTERN = /^[A-Za-z0-9_-]{16,64}$/;

// 테스트에서만 바꾼다. 비워 두면 공식 주소.
const DEFAULT_AUTH_URL = "https://chzzk.naver.com/account-interlock";
const DEFAULT_TOKEN_URL = "https://openapi.chzzk.naver.com/auth/v1/token";

export default {
  async fetch(request, env) {
    const url = new URL(request.url);

    try {
      if (request.method !== "GET") return text(405, "Method Not Allowed");

      switch (url.pathname) {
        case "/login": return await login(url, env);
        case "/callback": return await callback(url, env);
        case "/": return text(200, "chzzk login server: ok");
        default: return text(404, "Not Found");
      }
    } catch (e) {
      // 예외 메시지에 비밀이 섞일 일은 없지만, 응답에는 일반 문구만 낸다
      return text(500, "server error");
    }
  },
};

// ───────────────────────── 1~2. 시작 ─────────────────────────

async function login(url, env) {
  const config = checkConfig(env);
  if (config) return text(500, config);

  const port = Number(url.searchParams.get("port"));
  const nonce = url.searchParams.get("nonce") || "";

  if (!Number.isInteger(port) || port < 1024 || port > 65535) return text(400, "bad port");
  if (!NONCE_PATTERN.test(nonce)) return text(400, "bad nonce");

  const state = await signState(env.STATE_KEY, { p: port, n: nonce, t: Date.now() });

  const target = new URL(env.CHZZK_AUTH_URL || DEFAULT_AUTH_URL);
  target.searchParams.set("clientId", env.CHZZK_CLIENT_ID);
  target.searchParams.set("redirectUri", `${url.origin}/callback`);
  target.searchParams.set("state", state);

  return redirect(target.toString());
}

// ───────────────────────── 3~5. 돌아옴 ─────────────────────────

async function callback(url, env) {
  const config = checkConfig(env);
  if (config) return text(500, config);

  const code = url.searchParams.get("code");
  const state = url.searchParams.get("state") || "";

  const payload = await verifyState(env.STATE_KEY, state);
  if (!payload) return text(400, "로그인 요청이 만료됐거나 올바르지 않습니다. 게임에서 다시 시도해 주세요.");

  const back = (fields) => redirect(gameUrl(payload.p, { ...fields, nonce: payload.n }));

  if (!code) return back({ error: "치지직 동의가 취소됐습니다." });

  let response, body;
  try {
    response = await fetch(env.CHZZK_TOKEN_URL || DEFAULT_TOKEN_URL, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        grantType: "authorization_code",
        clientId: env.CHZZK_CLIENT_ID,
        clientSecret: env.CHZZK_CLIENT_SECRET,
        code,
        state,
      }),
    });
    body = await response.json().catch(() => null);
  } catch (e) {
    return back({ error: "치지직 토큰 서버에 연결하지 못했습니다." });
  }

  // 공통 응답 형식 { code, message, content: {...} }. 감싸지 않고 올 수도 있어 둘 다 본다.
  const content = body && typeof body.content === "object" && body.content ? body.content : body;
  const token = content && content.accessToken;

  if (!response.ok || typeof token !== "string" || token.length === 0) {
    const reason = body && typeof body.message === "string" ? body.message : `HTTP ${response.status}`;
    return back({ error: `토큰 발급 실패 (${reason})` });
  }

  // Refresh Token은 게임에 넘기지 않는다. 갱신에도 Secret이 필요해 게임에서는 쓸 수 없고, 들고 있으면 위험만 늘어난다.
  return back({ token });
}

function gameUrl(port, fields) {
  const hash = new URLSearchParams(fields).toString();
  return `http://127.0.0.1:${port}/callback#${hash}`;
}

// ───────────────────────── state 서명 ─────────────────────────
// state = base64url(JSON) + "." + base64url(HMAC-SHA256)
// 서버에 저장하지 않고도, 돌아온 state가 우리가 만든 것이며 10분 안이라는 것을 확인한다.

async function signState(key, payload) {
  const body = b64url(new TextEncoder().encode(JSON.stringify(payload)));
  return `${body}.${await hmac(key, body)}`;
}

async function verifyState(key, state) {
  const dot = state.indexOf(".");
  if (dot <= 0) return null;

  const body = state.slice(0, dot);
  const sig = state.slice(dot + 1);
  if (!timingSafeEqual(sig, await hmac(key, body))) return null;

  let payload;
  try { payload = JSON.parse(new TextDecoder().decode(fromB64url(body))); } catch { return null; }

  if (!Number.isInteger(payload.p) || payload.p < 1024 || payload.p > 65535) return null;
  if (!NONCE_PATTERN.test(payload.n || "")) return null;
  if (typeof payload.t !== "number" || Date.now() - payload.t > STATE_MAX_AGE_MS || payload.t > Date.now() + 60000) return null;

  return payload;
}

async function hmac(key, data) {
  const cryptoKey = await crypto.subtle.importKey(
    "raw", new TextEncoder().encode(key), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const sig = await crypto.subtle.sign("HMAC", cryptoKey, new TextEncoder().encode(data));
  return b64url(new Uint8Array(sig));
}

function timingSafeEqual(a, b) {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return diff === 0;
}

function b64url(bytes) {
  let s = "";
  for (const b of bytes) s += String.fromCharCode(b);
  return btoa(s).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

function fromB64url(s) {
  const bin = atob(s.replace(/-/g, "+").replace(/_/g, "/"));
  return Uint8Array.from(bin, (c) => c.charCodeAt(0));
}

// ───────────────────────── 응답 ─────────────────────────

function checkConfig(env) {
  if (!env.CHZZK_CLIENT_ID || !env.CHZZK_CLIENT_SECRET || !env.STATE_KEY) return "server not configured";
  if (env.STATE_KEY.length < 32) return "STATE_KEY too short";
  return null;
}

const SECURITY_HEADERS = {
  "Cache-Control": "no-store",
  "Referrer-Policy": "no-referrer",
  "X-Content-Type-Options": "nosniff",
};

function redirect(location) {
  return new Response(null, { status: 302, headers: { Location: location, ...SECURITY_HEADERS } });
}

function text(status, message) {
  return new Response(message, { status, headers: { "Content-Type": "text/plain; charset=utf-8", ...SECURITY_HEADERS } });
}
