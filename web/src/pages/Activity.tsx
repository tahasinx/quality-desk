import { useState } from 'react';
import { call, useApi, type Activity } from '../api';
import type { Key } from '../messages';
import { Head, Loaded, useAction, useWords } from '../ui';

const areas = ['', 'asset', 'work', 'fault', 'schedule', 'part', 'user', 'company'] as const;
/** Codes among the values, such as a role or a plan, are put into words too. */
const say = (w: ReturnType<typeof useWords>, v: string) => { for (const kind of ['role', 'plan'] as const) { const key = v.charAt(0).toLowerCase() + v.slice(1); if (['owner', 'manager', 'technician', 'reporter'].includes(key) && kind === 'role') return w.t(`role.${key}` as Key); if (['free', 'team', 'business'].includes(key) && kind === 'plan') return w.t(`plan.${key}` as Key); } return v; };

function List({ area }: { area: string }) {
  const w = useWords();
  const page = useApi<Activity>(`/activity${area ? `?area=${area}` : ''}`);
  const [more, setMore] = useState<Activity[]>([]);
  const { busy, run, note } = useAction();
  return <Loaded from={page}>{(first) => {
    const rows = [first, ...more].flatMap((p) => p.rows);
    const older = (more[more.length - 1] ?? first).older;
    return <section className="card">{rows.length === 0 ? <p className="soft">{w.t('act.none')}</p> : <ol className="rows">{rows.map((r) => <li key={r.id}><div><b>{w.t(`audit.${r.action}` as Key, { subject: r.subject, ...Object.fromEntries(r.values.map((v, i) => [i, say(w, v)])) })}</b><small>{r.by}</small></div><small>{w.moment(r.at)}</small></li>)}</ol>}
      {older && <button className="btn" disabled={busy} onClick={() => run(async () => { const next = await call<Activity>('GET', `/activity?before=${older}${area ? `&area=${area}` : ''}`); setMore([...more, next]); })}>{w.t('act.older')}</button>}{note}</section>;
  }}</Loaded>;
}

export function ActivityPage() {
  const w = useWords();
  const [area, setArea] = useState('');
  return <><Head title={w.t('nav.activity')} lead={w.t('act.lead')} /><div className="filters"><select aria-label={w.t('act.area')} value={area} onChange={(e) => setArea(e.target.value)}>{areas.map((a) => <option key={a} value={a}>{w.t(a ? `area.${a}` : 'act.all')}</option>)}</select></div><List key={area} area={area} /></>;
}
