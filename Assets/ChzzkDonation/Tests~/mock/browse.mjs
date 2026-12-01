// Opens a URL in real Chromium (like Application.OpenURL), follows all redirects, waits for the game page result.
import { chromium } from 'playwright-core';
const url = process.argv[2];
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined, headless: true });
const page = await browser.newPage();
await page.goto(url);
try {
  await page.waitForFunction(() => { const t = document.getElementById('t'); return t && !t.textContent.includes('보내는 중'); }, null, { timeout: 15000 });
} catch {}
console.log('[browser] final URL:', page.url());
console.log('[browser] page:', await page.evaluate(() => document.body ? document.body.innerText.replace(/\s+/g, ' ') : ''));
await browser.close();
