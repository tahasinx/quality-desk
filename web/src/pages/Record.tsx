import { Link2, ShieldAlert, ShieldCheck } from 'lucide-react';
import { useState } from 'react';
import { call, useApi, type RecordCheck, type RecordPage as Page } from '../api';
import type { Key } from '../messages';
import { Head, Loaded, useAction, useWords } from '../ui';

const areas = ['', 'document', 'issue', 'audit', 'instrument', 'certificate', 'file', 'user', 'company', 'key'] as const;

function List({ area }: { area: string }) {
  const w = useWords();
  const page = useApi<Page>(`/record${area ? `?area=${area}` : ''}`);
  const [more, setMore] = useState<Page[]>([]);
  const { busy, run, note } = useAction();
  return <Loaded from={page}>{(first) => {
    const rows = [first, ...more].flatMap((p) => p.rows);
    const older = (more[more.length - 1] ?? first).older;
    return <section className="card">{rows.length === 0 ? <p className="soft">{w.t('record.none')}</p> : <ol className="ledger">{rows.map((r) => <li key={r.id}><span>{w.n(r.number)}</span><div><b>{w.t(`note.${r.action}` as Key, { subject: r.subject, ...Object.fromEntries(r.values.map((v, i) => [i, w.say(v)])) })}</b><small>{r.by}</small></div><time>{w.moment(r.at)}</time></li>)}</ol>}
      {older && <button className="btn" disabled={busy} onClick={() => run(async () => { const next = await call<Page>('GET', `/record?before=${older}${area ? `&area=${area}` : ''}`); setMore([...more, next]); })}>{w.t('record.older')}</button>}{note}</section>;
  }}</Loaded>;
}

export function RecordPage() {
  const w = useWords();
  const [area, setArea] = useState('');
  const [check, setCheck] = useState<RecordCheck | null>(null);
  const { busy, run, note } = useAction();
  return <><Head title={w.t('nav.record')} lead={w.t('record.lead')} />
    <section className={`card proof ${check ? (check.whole ? 'whole' : 'broken') : ''}`}>{check ? check.whole ? <ShieldCheck /> : <ShieldAlert /> : <Link2 />}<div role="status">{check ? <><h2>{check.whole ? w.t('record.whole', { n: check.lines }) : w.t('record.broken', { n: check.brokenAt ?? 0 })}</h2>{check.whole ? <p className="soft">{w.t('record.hash')} <code>{check.hash}</code></p> : <p className="soft">{w.t('record.brokenText')}</p>}</> : <><h2>{w.t('record.chain')}</h2><p className="soft">{w.t('record.chainText')}</p></>}</div><button className="btn" disabled={busy} onClick={() => run(async () => setCheck(await call<RecordCheck>('GET', '/record/check')))}>{w.t('record.check')}</button>{note}</section>
    <div className="filters"><select aria-label={w.t('record.area')} value={area} onChange={(e) => setArea(e.target.value)}>{areas.map((a) => <option key={a} value={a}>{w.t(a ? `area.${a}` : 'record.all')}</option>)}</select></div><List key={area} area={area} /></>;
}
