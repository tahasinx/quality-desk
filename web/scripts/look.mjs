// Pictures of every page, to look at: node scripts/look.mjs http://localhost:5080 /tmp/look [en|bn] [light|dark] [width]
import { chromium } from '@playwright/test';
const [base, out, lang = 'en', mode = 'light', width = '1360'] = process.argv.slice(2);
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || undefined, args: ['--no-proxy-server'] });
const pages = { quality: ['desk', 'documents', 'issues', 'audits', 'instruments', 'certificates', 'record'], owner: ['settings/people', 'settings/plan', 'settings/keys', 'settings/company'], platform: ['platform'] };
const mail = { owner: 'owner@meghna.demo', quality: 'quality@meghna.demo', platform: 'service@qualitydesk.demo' };
const shoot = async (page, name) => { await page.waitForLoadState('networkidle'); await page.waitForTimeout(250); const over = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth); if (over > 0) console.log('too wide:', name, over); await page.screenshot({ path: `${out}/${name.replaceAll('/', '-')}-${lang}-${mode}-${width}.png`, fullPage: true }); };
for (const role of ['visitor', ...Object.keys(pages)]) {
  const context = await browser.newContext({ viewport: { width: Number(width), height: 850 }, colorScheme: mode });
  await context.addInitScript((l) => localStorage.setItem('lang', l), lang);
  const page = await context.newPage();
  page.on('console', (m) => ['error', 'warning'].includes(m.type()) && console.log(role, m.text().slice(0, 200)));
  page.on('pageerror', (e) => console.log(role, 'ERROR', e.message));
  if (role === 'visitor') { for (const [path, name] of [['/', 'landing'], ['/login', 'login'], ['/signup', 'signup']]) { await page.goto(base + path); await shoot(page, name); } await context.close(); continue; }
  await page.request.post(`${base}/api/auth/login`, { data: { email: mail[role], password: 'quality-desk-demo' } });
  for (const path of pages[role]) {
    await page.goto(`${base}/${path}`); await shoot(page, path);
    if (['documents', 'issues', 'audits', 'instruments'].includes(path)) for (const [i, one] of (await (await page.request.get(`${base}/api/${path}`)).json()).slice(0, 7).entries()) { await page.goto(`${base}/${path}/${one.id}`); await shoot(page, `${path}-${i}`); }
  }
  await context.close();
}
await browser.close();
