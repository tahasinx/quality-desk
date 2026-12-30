import { readdirSync, readFileSync } from 'node:fs';
import { expect, test } from 'vitest';
import { messages, translate } from './messages';

const holes = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();
const read = (dir: string, end: RegExp): string => readdirSync(dir, { withFileTypes: true }).map((f) => {
  const path = `${dir}/${f.name}`;
  return f.isDirectory() ? (/^(bin|obj|wwwroot)$/.test(f.name) ? '' : read(path, end)) : end.test(path) ? readFileSync(path, 'utf8') : '';
}).join('\n');

test('both languages fill in the same values', () => {
  for (const [key, [en, bn]] of Object.entries(messages)) expect(holes(bn), key).toEqual(holes(en));
});

test('Bangla sentences are written in Bangla', () => {
  for (const [key, [, bn]] of Object.entries(messages)) if (key !== 'common.language') expect(bn, key).toMatch(/[\u0980-\u09ff]/);
});

test('every rule the server can break, and everything it notes, has a sentence', () => {
  const source = read('../src', /\.cs$/);
  const codes = new Set([...source.matchAll(/"([a-z][a-zA-Z]*\.[a-zA-Z]+)"/g)].map((m) => m[1]!));
  const areas = new Set(['audit', 'certificate', 'company', 'document', 'file', 'instrument', 'issue', 'key', 'login', 'person', 'plan', 'text', 'user']);
  const internal = ['issue.number', 'audit.number', 'key.secret'];
  const known = [...codes].filter((c) => areas.has(c.split('.')[0]!) && !internal.includes(c));
  expect(known.length).toBeGreaterThan(90);
  for (const code of known) expect(`error.${code}` in messages || `note.${code}` in messages, code).toBe(true);
  for (const what of source.matchAll(/(?:Find<\w+>\([^"\n]*|NotFoundException\()"([a-z]+)"/g)) expect(messages).toHaveProperty([`error.notFound.${what[1]}`]);
});

test('no sentence is left over', () => {
  const pages = read('src', /\.tsx?$/).replace(/export const messages[\s\S]*?as const satisfies/, '');
  const unused = Object.keys(messages).filter((key) => !/^(error|note|role|version|severity|source|step|stage|forward|disposition|verdict|task|area|set|plan)\./.test(key) && !pages.includes(`'${key}'`));
  expect(unused).toEqual([]);
});

test('values are put in place', () => {
  expect(translate('en', 'error.issue.actionsOpen', { 0: 3 })).toBe('Actions still open: 3');
});
