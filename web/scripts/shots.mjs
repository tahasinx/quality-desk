// Takes the landing page's pictures from the running app: node scripts/shots.mjs http://localhost:5080 (needs ImageMagick)
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { chromium } from '@playwright/test';
const base = process.argv[2];
mkdirSync('public/shots', { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined, args: ['--no-proxy-server'] });
for (const lang of ['en', 'bn']) for (const mode of ['light', 'dark']) {
  const context = await browser.newContext({ viewport: { width: 1360, height: 850 }, colorScheme: mode, deviceScaleFactor: 1.5 });
  await context.addInitScript((l) => localStorage.setItem('lang', l), lang);
  const page = await context.newPage();
  await page.request.post(`${base}/api/auth/login`, { data: { email: 'quality@meghna.demo', password: 'quality-desk-demo' } });
  const paper = (await (await page.request.get(`${base}/api/documents`)).json()).find((d) => d.code === 'SOP-11');
  for (const [name, path] of [['desk', 'desk'], ['document', `documents/${paper.id}`]]) {
    await page.goto(`${base}/${path}`);
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(400);
    await page.screenshot({ path: '/tmp/shot.png' });
    execFileSync('convert', ['/tmp/shot.png', '-quality', '82', `public/shots/${name}-${lang}-${mode}.webp`]);
  }
  await context.close();
}
await browser.close();
