// Pictures of every page, to look at: node scripts/look.mjs http://localhost:5080 /tmp/look [en|bn] [light|dark] [width]
import { chromium } from '@playwright/test';
const [base, out, lang = 'en', mode = 'light', width = '1360'] = process.argv.slice(2);
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined, args: ['--no-proxy-server'] });
const pages = { owner: ['overview', 'equipment', 'equipment/:CMP-02', 'equipment/:CMP-01', 'work', 'faults', 'schedules', 'parts', 'reports', 'activity', 'settings/people', 'settings/plan', 'settings/keys', 'labels'], technician: ['jobs', 'jobs/:'], platform: ['platform'] };
const mail = { owner: 'owner@rupsha.demo', technician: 'technician@rupsha.demo', platform: 'service@assetcare.demo' };
const options = { viewport: { width: Number(width), height: 850 }, colorScheme: mode };
const shoot = async (page, name) => { await page.waitForLoadState('networkidle'); await page.waitForTimeout(300); const over = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth); if (over > 0) console.log('too wide:', name, over); await page.screenshot({ path: `${out}/${name}-${lang}-${mode}-${width}.png`, fullPage: true }); };
for (const role of ['visitor', ...Object.keys(pages)]) {
  const context = await browser.newContext(options);
  await context.addInitScript((l) => localStorage.setItem('lang', l), lang);
  const page = await context.newPage();
  page.on('console', (m) => ['error', 'warning'].includes(m.type()) && console.log(role, m.text().slice(0, 200)));
  page.on('pageerror', (e) => console.log(role, 'ERROR', e.message));
  if (role === 'visitor') { for (const [path, name] of [['/', 'landing'], ['/login', 'login'], ['/signup', 'signup'], ['/l/demo-chl-01', 'label']]) { await page.goto(base + path); await shoot(page, name); } await context.close(); continue; }
  await page.request.post(`${base}/api/auth/login`, { data: { email: mail[role], password: 'asset-care-demo' } });
  const assets = role === 'platform' ? [] : await (await page.request.get(`${base}/api/assets`)).json();
  for (const path of pages[role]) {
    if (path === 'jobs/:') { await page.goto(`${base}/jobs`); await page.locator('.jobs a').first().click(); await page.waitForURL(/jobs\/.+/); } else await page.goto(`${base}/${path.replace(/:(.+)/, (_, c) => assets.find((a) => a.code === c).id)}`);
    await shoot(page, path.replace(/[/:]+/g, '-'));
  }
  await context.close();
}
await browser.close();
