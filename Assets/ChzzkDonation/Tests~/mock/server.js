// Mock of the CHZZK Open API session flow, built on the real socket.io 2.4.1 server (Engine.IO 3).
// Reproduces documented/reported behaviour: double-encoded SYSTEM/DONATION data, numeric payAmount,
// single-use session URL (auth consumed), sessionKey only via query, 400 when socket not connected.
const http = require('http');
const express = require('express');
const crypto = require('crypto');

const API_PORT = 3000, IO_PORT = 3001;
const PING_INTERVAL = +(process.env.PING_INTERVAL || 25000);
const PING_TIMEOUT = +(process.env.PING_TIMEOUT || 60000);
const log = (...a) => console.log('[mock]', ...a);

const tokens = { 'good-token': 'good', 'revoke-token': 'revoke', 'drop-token': 'drop', 'nosub-token': 'nosub' };
const pendingAuth = new Map();   // auth -> token  (single use)
const sessions = new Map();      // sessionKey -> {socket, token}
let dropCount = 0;

// ───────── REST ─────────
const app = express();
app.use(express.json({ strict: false }));
const bearer = req => (req.headers.authorization || '').replace(/^Bearer /, '');
const fail = (res, status, message) => res.status(status).json({ code: status, message });

app.get('/open/v1/sessions/auth', (req, res) => {
  const t = bearer(req);
  log('GET /sessions/auth auth-header-type=', (req.headers.authorization || '').split(' ')[0]);
  if (t === 'noscope-token') return fail(res, 500, 'INTERNAL_SERVER_ERROR');
  if (t === 'forbidden-token') return fail(res, 403, 'FORBIDDEN');
  if (!tokens[t]) return fail(res, 401, 'INVALID_TOKEN');
  const auth = crypto.randomBytes(8).toString('hex');
  pendingAuth.set(auth, t);
  setTimeout(() => pendingAuth.delete(auth), 30000);
  res.json({ code: 200, message: null, content: { url: `http://localhost:${IO_PORT}?auth=${auth}` } });
});

app.post('/open/v1/sessions/events/subscribe/donation', (req, res) => {
  const t = bearer(req);
  const key = req.query.sessionKey;
  log('POST subscribe/donation query.sessionKey?', !!key, 'body=', JSON.stringify(req.body), 'ctype=', req.headers['content-type']);
  if (!tokens[t]) return fail(res, 401, 'INVALID_TOKEN');
  if (!key) return fail(res, 400, 'Invalid value entered');
  const s = sessions.get(key);
  if (!s || !s.socket.connected) return fail(res, 400, 'socket not connected');
  res.json({ code: 200, message: null, content: null });
  if (s.token === 'nosub-token') return;   // never confirms
  setTimeout(() => runScenario(s), 100);
});

function sys(socket, type, data) { socket.emit('SYSTEM', JSON.stringify({ type, data })); }
function donate(socket, body, asObject) { socket.emit('DONATION', asObject ? body : JSON.stringify(body)); }

function runScenario(s) {
  const { socket, token } = s;
  sys(socket, 'subscribed', { eventType: 'DONATION', channelId: 'ch1' });
  const base = { donationType: 'CHAT', channelId: 'ch1', donatorChannelId: 'v1', donatorNickname: '시청자<b>1</b>', donationText: 'hi', emojis: {}, eventSentAt: '2026-07-26T03:14:28.690447802' };
  if (tokens[token] === 'good') {
    let i = 0;
    const seq = [
      () => donate(socket, { ...base, payAmount: 1000 }),
      () => donate(socket, { ...base, payAmount: '2000' }),
      () => donate(socket, { ...base, payAmount: 3000 }),
      () => donate(socket, { ...base, payAmount: 5500, donationType: 'VIDEO' }),
      () => donate(socket, { ...base, payAmount: 1500 }),
      () => donate(socket, { ...base, payAmount: 'abc' }),
      () => donate(socket, { ...base, payAmount: 2000, donatorChannelId: 'anonymous', donatorNickname: '' }, true),
      () => socket.emit('CHAT', JSON.stringify({ content: 'ignored' })),
    ];
    const tick = () => { if (i < seq.length && socket.connected) { seq[i++](); setTimeout(tick, 50); } };
    tick();
  } else if (tokens[token] === 'revoke') {
    setTimeout(() => sys(socket, 'revoked', { eventType: 'DONATION', channelId: 'ch1' }), 200);
  } else if (tokens[token] === 'drop') {
    if (dropCount++ === 0) setTimeout(() => { log('server dropping socket'); socket.disconnect(true); }, 300);
    else donate(socket, { ...base, payAmount: 1000 });
  }
}

// ───────── OAuth (account-interlock + token) ─────────
// 등록된 앱: clientId test-client / secret test-secret / 로그인 리디렉션 URL은 정확히 일치해야 한다(공식 문서 주의사항).
const APP = { clientId: 'test-client', secret: 'test-secret', redirect: process.env.REDIRECT || 'http://localhost:8787/callback' };
const codes = new Map();   // code -> {state, used}
app.get('/account-interlock', (req, res) => {
  const { clientId, redirectUri, state } = req.query;
  log('GET /account-interlock clientId=', clientId, 'redirectUri=', redirectUri, 'stateLen=', (state || '').length);
  if (clientId !== APP.clientId || redirectUri !== APP.redirect || !state) return res.status(400).send('invalid request');
  if (process.env.DENY === '1') return res.redirect(302, `${redirectUri}?state=${encodeURIComponent(state)}`);
  const code = crypto.randomBytes(12).toString('hex');
  codes.set(code, { state, used: false });
  res.redirect(302, `${redirectUri}?code=${code}&state=${encodeURIComponent(state)}`);
});
app.post('/auth/v1/token', (req, res) => {
  const b = req.body || {};
  log('POST /auth/v1/token grantType=', b.grantType, 'clientId ok=', b.clientId === APP.clientId, 'secret ok=', b.clientSecret === APP.secret);
  if (b.clientId !== APP.clientId || b.clientSecret !== APP.secret) return fail(res, 401, 'INVALID_CLIENT');
  const c = codes.get(b.code);
  if (b.grantType !== 'authorization_code' || !c || c.used || c.state !== b.state) return fail(res, 400, 'INVALID_REQUEST');
  c.used = true;
  res.json({ code: 200, message: null, content: { accessToken: 'good-token', refreshToken: 'r-token', tokenType: 'Bearer', expiresIn: '86400' } });
});

http.createServer(app).listen(API_PORT, () => log('api on', API_PORT));

// ───────── Socket.IO 2.x ─────────
const ioServer = http.createServer();
const io = require('socket.io')(ioServer, { pingInterval: PING_INTERVAL, pingTimeout: PING_TIMEOUT, transports: ['websocket'] });

io.engine.on('connection', es => {
  log('engine.io open; query EIO=', es.request._query.EIO, 'transport=', es.request._query.transport);
  es.on('packet', p => { if (p.type === 'ping') log('<- ping'); else if (p.type === 'message') log('<- message', JSON.stringify(p.data)); else log('<-', p.type); });
  es.on('close', reason => log('engine.io closed:', reason));
});

io.use((socket, next) => {
  const auth = socket.handshake.query.auth;
  const token = pendingAuth.get(auth);
  if (!token) return next(new Error('auth fail'));
  pendingAuth.delete(auth);           // single use
  socket.token = token;
  next();
});

io.on('connection', socket => {
  const sessionKey = 'sk-' + crypto.randomBytes(6).toString('hex');
  sessions.set(sessionKey, { socket, token: socket.token });
  log('socket.io connected', sessionKey);
  sys(socket, 'connected', { sessionKey });
  socket.on('disconnect', r => { log('socket.io disconnect:', r); sessions.delete(sessionKey); });
});

ioServer.listen(IO_PORT, () => log('io on', IO_PORT, 'pingInterval', PING_INTERVAL, 'pingTimeout', PING_TIMEOUT));
