import { BadgeCheck, BookOpenCheck, CircleCheck, ClipboardCheck, Eye, Gauge, Hammer, PenLine, RefreshCw, ShieldCheck, Wrench, type LucideIcon } from 'lucide-react';
import { Link } from 'react-router';
import { useApi, type Overview, type TaskKind } from '../api';
import { Figure, Head, Loaded, useWords } from '../ui';

const icons: Record<TaskKind, LucideIcon> = { approve: BadgeCheck, read: BookOpenCheck, act: Hammer, solve: Wrench, check: Eye, audit: ClipboardCheck, review: RefreshCw, write: PenLine, calibrate: Gauge, certificate: ShieldCheck };

/** Round steps for the axis, so its labels stay easy to read. */
export const steps = (max: number) => { const step = max <= 4 ? 1 : max <= 10 ? 2 : 5 * Math.ceil(max / 25); return Array.from({ length: Math.ceil(max / step) + 1 }, (_, i) => i * step); };

export function Desk() {
  const w = useWords();
  const page = useApi<Overview>('/overview');
  return <Loaded from={page}>{(o) => {
    const axis = steps(Math.max(2, ...o.months.flatMap((m) => [m.opened, m.closed])));
    const top = axis[axis.length - 1]!;
    return <><Head title={o.tasks.length ? w.t('desk.title', { n: o.tasks.length }) : w.t('desk.clear')} lead={w.fullDay(o.today)} />
      <div className="desk"><section>{o.tasks.length === 0 ? <p className="card empty"><CircleCheck />{w.t('desk.nothing')}</p> : <ol className="tasks">{o.tasks.map((t, i) => { const Icon = icons[t.kind]; return <li key={i}><Link to={t.path} className={t.overdue ? 'late' : ''}><Icon /><span><b>{w.t(`task.${t.kind}`)}</b><span>{t.subject}</span><small>{t.detail}</small></span>{t.dueOn && <time>{t.overdue ? w.t('desk.late', { day: w.day(t.dueOn) }) : w.day(t.dueOn)}</time>}</Link></li>; })}</ol>}</section>
        <aside><dl className="facts-grid">
          <Figure label={w.t('desk.documents')} value={w.n(o.documents)} more={o.documentsOverdue ? w.t('desk.reviewLate', { n: o.documentsOverdue }) : w.t('desk.reviewFine')} />
          <Figure label={w.t('desk.read')} value={o.readShare === null ? '–' : w.percent(o.readShare)} more={w.t('desk.readHint')} />
          <Figure label={w.t('desk.issues')} value={w.n(o.openIssues)} more={w.t('desk.issuesLate', { n: o.overdueIssues })} tone={o.overdueIssues ? 'bad' : undefined} />
          <Figure label={w.t('desk.days')} value={o.daysToClose === null ? '–' : w.t('desk.nDays', { n: Math.round(o.daysToClose) })} more={w.t('desk.year')} />
          <Figure label={w.t('desk.audits')} value={o.auditScore === null ? '–' : w.percent(o.auditScore)} more={w.t('desk.auditsHint')} />
          <Figure label={w.t('desk.cost')} value={w.round(o.costThisYear)} more={w.t('desk.year')} /></dl></aside></div>
      <div className="halves"><section className="card"><h2>{w.t('desk.chart')}</h2><figure><div className="chart"><div className="axis" aria-hidden="true">{axis.map((a) => <span key={a}>{w.n(a)}</span>)}</div><div className="cols" style={{ '--ticks': axis.length - 1 } as React.CSSProperties}>{o.months.map((m) => <button key={m.month} aria-label={w.t('desk.month', { month: w.month(m.month), a: m.opened, b: m.closed })}><i style={{ height: `${(m.opened / top) * 100}%` }} /><i className="second" style={{ height: `${(m.closed / top) * 100}%` }} /><span className="tip" aria-hidden="true"><b>{w.month(m.month)}</b><span>{w.t('desk.opened')}<b>{w.n(m.opened)}</b></span><span>{w.t('desk.closed')}<b>{w.n(m.closed)}</b></span></span></button>)}</div><div className="ends" aria-hidden="true">{o.months.map((m) => <span key={m.month}>{w.month(m.month)}</span>)}</div></div><figcaption><i className="key" />{w.t('desk.opened')}<i className="key second" />{w.t('desk.closed')}</figcaption></figure></section>
        <section className="card"><h2>{w.t('desk.causes')}</h2>{o.causes.length === 0 ? <p className="soft">{w.t('desk.noCauses')}</p> : <ul className="bars">{o.causes.map((c) => <li key={c.cause}><span>{c.cause}</span><span className="track"><i style={{ width: `${(c.issues / o.causes[0]!.issues) * 100}%` }} /></span><b>{w.n(c.issues)}</b><small>{c.cost > 0 && w.round(c.cost)}</small></li>)}</ul>}</section></div></>;
  }}</Loaded>;
}
