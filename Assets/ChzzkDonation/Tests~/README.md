# 검증 도구 (Unity는 이 폴더를 가져오지 않는다)

| 파일 | 내용 |
|---|---|
| `mock/server.js` | 가짜 치지직. 세션·구독 API, 실제 socket.io 2.4.1(Engine.IO 3) 소켓, OAuth(account-interlock, /auth/v1/token) |
| `mock/run-worker.mjs` | `../../Server~/chzzk-login-worker.js`를 고치지 않고 Node에서 그대로 돌린다(포트 8787) |
| `mock/browse.mjs` | 진짜 Chromium으로 로그인 주소를 연다(Application.OpenURL 대신) |
| `harness/` | 상위 폴더의 실제 스크립트를 Unity 대역(`stubs/UnityStubs.cs`)과 컴파일해 위 서버들에 붙인다 |

## 실행 (Node 18+, .NET 8 SDK)
```
cd mock
npm install
npx playwright install chromium         # 또는 CHROME_PATH=<크롬 실행 파일> 지정
node server.js                          # 창 1
node run-worker.mjs                     # 창 2
cd ../harness
dotnet run -- all                       # 82개, 끝에 ALL PASSED
```

- **하트비트**: `PING_INTERVAL=1000 PING_TIMEOUT=1000 node server.js`로 띄운 뒤 `dotnet run -- ping`.
- **잘못된 Secret**: `SECRET=wrong node run-worker.mjs`로 띄운 뒤 `dotnet run -- badsecret`.
- **재연결 검사(drop-token)**: 서버를 새로 띄운 직후 한 번만 정확하다. 서버가 첫 연결만 끊기 때문이다.
- **Cloudflare 실제 런타임**: `npm i wrangler`, `wrangler.toml`(`main = "chzzk-login-worker.js"`), `.dev.vars`를 준비한다. `.dev.vars`에는 `run-worker.mjs`의 env와 같은 값을 넣는다. 그다음 `wrangler dev --port 8787`을 `run-worker.mjs` 대신 띄우고 `dotnet run -- login`.
