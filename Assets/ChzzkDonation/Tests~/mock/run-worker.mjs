// Runs the Cloudflare Worker file unchanged under Node (fetch/Request/Response/crypto.subtle are built in).
import http from 'node:http';
import worker from '../../Server~/chzzk-login-worker.js';
const env = {
  CHZZK_CLIENT_ID: 'test-client',
  CHZZK_CLIENT_SECRET: process.env.SECRET ?? 'test-secret',
  STATE_KEY: process.env.STATE_KEY ?? 'k'.repeat(40),
  CHZZK_AUTH_URL: 'http://localhost:3000/account-interlock',
  CHZZK_TOKEN_URL: 'http://localhost:3000/auth/v1/token',
};
http.createServer(async (req, res) => {
  const r = await worker.fetch(new Request(`http://localhost:8787${req.url}`, { method: req.method }), env);
  console.log('[worker]', req.method, req.url.split('?')[0], '->', r.status);   // path only: never log codes or tokens
  res.writeHead(r.status, Object.fromEntries(r.headers));
  res.end(Buffer.from(await r.arrayBuffer()));
}).listen(8787, () => console.log('[worker] on 8787'));
