import { expect, test, type Browser, type Page } from '@playwright/test';

const word = 'quality-desk-demo';
async function as(browser: Browser, who: string, lang = 'en', width = 1300) {
  const context = await browser.newContext({ viewport: { width, height: 900 } });
  await context.addInitScript((l) => localStorage.setItem('lang', l), lang);
  const page = await context.newPage();
  page.on('pageerror', (e) => { throw e; });
  await page.request.post('/api/auth/login', { data: { email: `${who}.demo`, password: word } });
  await page.goto('/desk');
  return page;
}
const day = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString().slice(0, 10);
const noScroll = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);

test('a document is written, signed by somebody else, and read', async ({ browser }) => {
  const writer = await as(browser, 'member@meghna');
  await writer.getByRole('link', { name: 'Documents' }).click();
  await writer.getByRole('button', { name: 'New document' }).click();
  await writer.getByLabel('Code').fill('wi-90');
  await writer.getByLabel('Title').fill('Cleaning the glue station');
  await writer.getByRole('checkbox', { name: /Imran Kabir/ }).check();
  await writer.getByRole('button', { name: 'Save' }).click();
  await expect(writer.getByRole('heading', { level: 1 })).toHaveText('Cleaning the glue station');
  await writer.getByLabel('Text', { exact: true }).fill('1. Warm water only.\n\n2. Never a blade.');
  await writer.getByRole('checkbox', { name: /Rafiq Chowdhury/ }).check();
  await writer.getByRole('button', { name: 'Send for signing' }).click();
  await expect(writer.getByText('Waiting for Rafiq Chowdhury')).toBeVisible();

  const lead = await as(browser, 'quality@meghna');
  await lead.getByRole('link', { name: /Cleaning the glue station/ }).click();
  await lead.getByLabel('Your password').fill('something-else');
  await lead.getByRole('button', { name: 'Sign', exact: true }).click();
  await expect(lead.getByText('The current password is wrong.')).toBeVisible();
  await lead.getByLabel('Your password').fill(word);
  await lead.getByRole('button', { name: 'Sign', exact: true }).click();
  await expect(lead.locator('.sheet .stamp')).toContainText('In force');

  const reader = await as(browser, 'stores@meghna');
  await reader.getByRole('link', { name: /Cleaning the glue station/ }).click();
  await reader.getByRole('button', { name: 'Read and understood' }).click();
  await expect(reader.getByText('Please read this document')).toHaveCount(0);
  await expect(reader.locator('.sheet .stamp')).toContainText('In force');
  await lead.reload();
  await expect(lead.getByText('1 of 1 have read it')).toBeVisible();
});

test('an issue goes through its steps, and none can be skipped', async ({ browser }) => {
  const lead = await as(browser, 'quality@meghna');
  await lead.getByRole('button', { name: 'Report an issue' }).click();
  await lead.getByLabel('What is wrong?').fill('Handles come off');
  await lead.getByRole('radio', { name: /Major/ }).check();
  await lead.getByRole('button', { name: 'Report', exact: true }).click();
  await expect(lead.getByRole('heading', { level: 1 })).toContainText('Handles come off');
  await lead.getByRole('button', { name: 'Contained' }).click();
  await expect(lead.getByText('First say who solves it.')).toBeVisible();
  await lead.getByLabel('Who solves it').selectOption({ label: 'Rafiq Chowdhury' });
  await lead.getByLabel('What was done at once').fill('Lot stopped');
  await lead.getByRole('button', { name: 'Contained' }).click();
  await lead.getByLabel('Why? (1)').fill('The glue is dry');
  await lead.getByRole('button', { name: 'The cause is known' }).click();
  await expect(lead.getByText('Ask why at least 2 times and name the root cause.')).toBeVisible();
  await lead.getByLabel('Why? (2)').fill('The pot stays open over lunch');
  await lead.getByLabel('Root cause').fill('No lid');
  await lead.getByRole('button', { name: 'The cause is known' }).click();
  await lead.getByLabel('New action').fill('Buy a lid');
  await lead.getByLabel('Until').fill(day(3));
  await lead.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(lead.getByText('Buy a lid')).toBeVisible();
  await lead.getByRole('button', { name: 'Start the actions' }).click();
  await expect(lead.getByLabel('Check the result on')).toBeVisible();
  await lead.getByRole('button', { name: 'Done', exact: true }).click();
  await lead.getByLabel('What was done', { exact: true }).fill('It is on the pot');
  await lead.getByRole('button', { name: 'Done', exact: true }).click();
  await expect(lead.getByText('It is on the pot')).toBeVisible();
  await lead.getByLabel('Check the result on').fill(day(30));
  await lead.getByRole('button', { name: 'All done, check later' }).click();
  await expect(lead.getByText('A quality manager who did not solve it checks the result.')).toBeVisible();

  const owner = await as(browser, 'owner@meghna');
  await owner.goto(lead.url());
  await owner.getByLabel('What did you see?').fill('Looks fine');
  await owner.getByRole('button', { name: 'It helped, close it' }).click();
  await expect(owner.getByText(/The result can be checked from/)).toBeVisible();
  await owner.getByRole('button', { name: 'It came back' }).click();
  await expect(owner.getByText('Came back: 1×.')).toBeVisible();
});

test('an audit turns its findings into issues', async ({ browser }) => {
  const lead = await as(browser, 'quality@meghna');
  await lead.getByRole('link', { name: 'Audits' }).click();
  await lead.getByRole('button', { name: 'New list' }).click();
  await lead.getByLabel('Name').fill('Two questions');
  await lead.getByLabel('Topic').fill('Store');
  await lead.getByLabel('Question 1', { exact: true }).fill('Is the floor dry?');
  await lead.getByRole('button', { name: 'Add a question' }).click();
  await lead.getByLabel('Question 2', { exact: true }).fill('Is every pallet labelled?');
  await lead.getByRole('button', { name: 'Save' }).click();
  await lead.getByRole('button', { name: 'Plan an audit' }).click();
  await lead.getByLabel('What is audited').fill('Store');
  await lead.getByLabel('Question list').selectOption({ label: 'Two questions' });
  await lead.getByLabel('Planned for').fill(day(1));
  await lead.getByRole('button', { name: 'Save' }).click();
  await lead.getByRole('group', { name: 'Is the floor dry?' }).getByRole('button', { name: 'Fine' }).click();
  await lead.getByRole('textbox', { name: /Is the floor dry/ }).fill('Walked all four aisles');
  await lead.getByRole('group', { name: 'Is every pallet labelled?' }).getByRole('button', { name: 'Major finding' }).click();
  await lead.getByRole('textbox', { name: /Is every pallet labelled/ }).fill('Three without a label');
  await lead.getByLabel('Summary').fill('Good, but for the labels.');
  await expect(lead.getByText('2 of 2 answered')).toBeVisible();
  await lead.getByRole('button', { name: 'Finish the audit' }).click();
  await lead.getByRole('link', { name: /Issue #/ }).click();
  await expect(lead.getByRole('heading', { level: 1 })).toContainText('Is every pallet labelled?');
});

test('a tool that fails is blocked, and the record stays whole', async ({ browser }) => {
  const lead = await as(browser, 'quality@meghna');
  await lead.getByRole('link', { name: 'Measuring tools' }).click();
  await lead.getByRole('link', { name: 'Tensile tester' }).click();
  await lead.getByRole('button', { name: 'Write down a calibration' }).click();
  await lead.getByLabel('Date').fill(day(-1));
  await lead.getByLabel('Done by').fill('Lab');
  for (const [k, v] of [['True value 1', '10'], ['Tool showed 1', '10'], ['True value 2', '100'], ['Tool showed 2', '180']] as const) await lead.getByLabel(k).fill(v);
  await expect(lead.getByText(/The tool will be blocked/)).toBeVisible();
  await lead.getByRole('button', { name: 'Save' }).click();
  await expect(lead.getByText('Do not measure with it until it passes a calibration.')).toBeVisible();
  await lead.getByRole('link', { name: 'Record' }).click();
  await expect(lead.getByText(/failed its calibration of/).first()).toBeVisible();
  await lead.getByRole('button', { name: 'Check the record' }).click();
  await expect(lead.getByText(/lines are as they were written/)).toBeVisible();
});

test('an auditor sees everything and changes nothing', async ({ browser }) => {
  const page = await as(browser, 'auditor@meghna');
  await expect(page.getByRole('button', { name: 'Report an issue' })).toHaveCount(0);
  await page.getByRole('link', { name: 'Documents' }).click();
  await expect(page.getByRole('button', { name: 'New document' })).toHaveCount(0);
  await page.getByRole('link', { name: 'Record' }).click();
  await expect(page.locator('.ledger li').first()).toBeVisible();
  expect((await page.request.post('/api/issues', { data: { title: 'x', source: 'internal', severity: 'minor', quantity: 0 } })).status()).toBe(403);
});

test('a new company signs up and invites somebody', async ({ browser }) => {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/signup');
  await page.getByLabel('Company').fill('Korpi Foods');
  await page.getByLabel('Your name').fill('Aino Korpi');
  await page.getByLabel('Email').fill('aino@korpi.example');
  await page.getByLabel('Password').fill('a long password');
  await page.getByRole('button', { name: 'Sign up' }).click();
  await expect(page.getByText('Your desk is clear')).toBeVisible();
  await page.getByRole('link', { name: 'Settings' }).click();
  await page.getByLabel('Email').fill('otto@korpi.example');
  await page.getByRole('button', { name: 'Make link' }).click();
  const link = await page.getByRole('textbox', { name: 'Invitation link' }).inputValue();
  const guest = await (await browser.newContext()).newPage();
  await guest.goto(new URL(link).pathname);
  await guest.getByLabel('Your name').fill('Otto Korpi');
  await guest.getByLabel('Password').fill('another long one');
  await guest.getByRole('button', { name: 'Create account' }).click();
  await expect(guest.getByText('Your desk is clear')).toBeVisible();
  await guest.getByRole('link', { name: 'Documents' }).click();
  await expect(guest.getByText(/Write the first document/)).toBeVisible();
});

test('Bangla, on a phone, without sideways scrolling', async ({ browser }) => {
  const page = await as(browser, 'quality@meghna', 'bn', 390);
  await expect(page.getByRole('heading', { level: 1 })).toContainText('আপনার অপেক্ষায়');
  for (const path of ['desk', 'documents', 'issues', 'audits', 'instruments', 'certificates', 'record']) {
    await page.goto(`/${path}`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await noScroll(page), path).toBe(true);
  }
  await page.getByRole('button', { name: 'মেনু খুলুন' }).click();
  await page.getByRole('link', { name: 'নথিপত্র' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('নথিপত্র');
});
