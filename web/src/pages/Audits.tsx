import { ClipboardList, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { call, useApi, type Audit, type AuditDetail, type Person, type Question, type Template, type Verdict } from '../api';
import { Back } from '../Shell';
import { Dialog, Field, Head, Loaded, submit, useAction, useManages, useWords } from '../ui';

const verdicts: Verdict[] = ['fine', 'observation', 'minor', 'major', 'notApplicable'];

function PlanForm({ audit, onClose }: { audit?: Audit; onClose: () => void }) {
  const w = useWords();
  const go = useNavigate();
  const people = useApi<Person[]>('/people');
  const templates = useApi<Template[]>(audit ? null : '/templates');
  const [form, setForm] = useState({ title: audit?.title ?? '', scope: audit?.scope ?? '', leadId: audit?.leadId ?? '', plannedOn: audit?.plannedOn ?? '', templateId: '' });
  const { busy, run, note } = useAction();
  const lead = form.leadId || people.data?.[0]?.id || '', template = form.templateId || templates.data?.[0]?.id || null;
  return <Dialog title={w.t(audit ? 'audit.edit' : 'audit.new')} onClose={onClose}>{!audit && templates.data?.length === 0 ? <p className="soft">{w.t('audit.needList')}</p> : <form onSubmit={submit(() => run(async () => { const id = await call<string>(audit ? 'PUT' : 'POST', audit ? `/audits/${audit.id}` : '/audits', { ...form, leadId: lead, templateId: template }); onClose(); if (!audit) void go(`/audits/${id}`); }))}>
    <Field label={w.t('audit.title')}><input required autoFocus maxLength={160} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} /></Field><Field label={w.t('audit.scope')}><textarea rows={2} maxLength={500} value={form.scope} onChange={(e) => setForm({ ...form, scope: e.target.value })} /></Field>
    {!audit && <Field label={w.t('audit.list')}><select value={template ?? ''} onChange={(e) => setForm({ ...form, templateId: e.target.value })}>{templates.data?.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}</select></Field>}
    <div className="pair"><Field label={w.t('audit.lead')}><select value={lead} onChange={(e) => setForm({ ...form, leadId: e.target.value })}>{people.data?.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></Field><Field label={w.t('audit.on')}><input type="date" required value={form.plannedOn} onChange={(e) => setForm({ ...form, plannedOn: e.target.value })} /></Field></div>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form>}</Dialog>;
}

function ListForm({ template, onClose }: { template?: Template; onClose: () => void }) {
  const w = useWords();
  const [name, setName] = useState(template?.name ?? '');
  const [rows, setRows] = useState<{ topic: string; text: string }[]>(template?.questions ?? [{ topic: '', text: '' }]);
  const { busy, run, note } = useAction();
  const set = (k: number, part: Partial<Question>) => setRows(rows.map((r, j) => (j === k ? { ...r, ...part } : r)));
  return <Dialog title={w.t(template ? 'list.edit' : 'list.new')} onClose={onClose} wide><form onSubmit={submit(() => run(async () => { await call(template ? 'PUT' : 'POST', template ? `/templates/${template.id}` : '/templates', { name, questions: rows.map(({ topic, text }) => ({ topic, text })) }); onClose(); }))}>
    <Field label={w.t('user.name')}><input required maxLength={100} value={name} onChange={(e) => setName(e.target.value)} /></Field>
    <ol className="list-rows">{rows.map((r, k) => <li key={k}><Field label={w.t('list.topic')}><input required maxLength={100} value={r.topic} onChange={(e) => set(k, { topic: e.target.value })} /></Field><Field label={w.t('list.question', { n: k + 1 })}><input required maxLength={300} value={r.text} onChange={(e) => set(k, { text: e.target.value })} /></Field><button type="button" className="btn quiet square" disabled={rows.length === 1} aria-label={`${w.t('common.remove')}: ${w.t('list.question', { n: k + 1 })}`} onClick={() => setRows(rows.filter((_, j) => j !== k))}><Trash2 /></button></li>)}</ol>
    <button type="button" className="link" onClick={() => setRows([...rows, { topic: rows[rows.length - 1]?.topic ?? '', text: '' }])}><Plus />{w.t('list.add')}</button>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

function Lists() {
  const w = useWords();
  const list = useApi<Template[]>('/templates');
  const [open, setOpen] = useState<Template | 'new' | null>(null);
  return <section className="card"><div className="card-top"><h2>{w.t('list.many')}</h2><button className="btn" onClick={() => setOpen('new')}><Plus />{w.t('list.new')}</button></div><p className="soft">{w.t('list.lead')}</p><Loaded from={list}>{(rows) => <ul className="rows">{rows.map((t) => <li key={t.id}><div><b>{t.name}</b><small>{w.t('list.count', { n: t.questions.length })}</small></div><button className="btn" onClick={() => setOpen(t)}>{w.t('common.edit')}</button></li>)}</ul>}</Loaded>{open && <ListForm template={open === 'new' ? undefined : open} onClose={() => setOpen(null)} />}</section>;
}

export function Audits() {
  const w = useWords();
  const lead = useManages();
  const list = useApi<Audit[]>('/audits');
  const [adding, setAdding] = useState(false);
  return <><Head title={w.t('nav.audits')} lead={w.t('audit.lede')}>{lead && <button className="btn main" onClick={() => setAdding(true)}><Plus />{w.t('audit.new')}</button>}</Head>
    <Loaded from={list}>{(rows) => rows.length === 0 ? <p className="card empty"><ClipboardList />{w.t('audit.none')}</p> : <ul className="cases audits">{rows.map((a) => <li key={a.id}><Link to={`/audits/${a.id}`}><span className="case-no">#{a.number}</span><span className="case-what"><b>{a.title}</b><small>{a.lead}</small></span>
      <span className="case-step">{a.doneAt ? <b className="score">{a.score === null ? '–' : w.percent(a.score)}</b> : <><span className="track"><i style={{ width: `${(a.answered / Math.max(1, a.questions)) * 100}%` }} /></span><small>{w.t('audit.answered', { n: a.answered, all: a.questions })}</small></>}</span>
      <span className="case-who">{a.doneAt ? <><b>{w.t('audit.findings', { n: a.findings })}</b><small>{w.fullDay(a.doneAt)}</small></> : <b className={a.overdue ? 'bad' : ''}>{a.overdue ? w.t('desk.late', { day: w.day(a.plannedOn) }) : w.fullDay(a.plannedOn)}</b>}</span></Link></li>)}</ul>}</Loaded>{lead && <Lists />}{adding && <PlanForm onClose={() => setAdding(false)} />}</>;
}

function QuestionRow({ audit, index, q, can, number }: { audit: string; index: number; q: Question; can: boolean; number?: number }) {
  const w = useWords();
  const [evidence, setEvidence] = useState(q.evidence);
  const [verdict, setVerdict] = useState(q.verdict);
  const { run, note } = useAction();
  const needs = (v: Verdict) => v !== 'open' && v !== 'notApplicable';
  const send = (v: Verdict, text = evidence) => { setVerdict(v); if (v !== 'open' && (!needs(v) || text.trim())) void run(async () => { await call('POST', `/audits/${audit}/answers`, { index, verdict: v, evidence: text }); }); };
  return <li className={`question ${verdict}`}><p>{q.text}</p>{can ? <><div className="verdicts" role="group" aria-label={q.text}>{verdicts.map((v) => <button key={v} type="button" className={v} aria-pressed={verdict === v} onClick={() => send(v)}>{w.t(`verdict.${v}`)}</button>)}</div><input aria-label={`${w.t('audit.evidence')}: ${q.text}`} placeholder={w.t(needs(verdict) ? 'audit.evidenceNeeded' : 'audit.evidence')} maxLength={2000} value={evidence} onChange={(e) => setEvidence(e.target.value)} onBlur={() => { if (evidence !== q.evidence || verdict !== q.verdict) send(verdict); }} />{note}</> : <p className="answer"><b className={`mark-${verdict}`}>{w.t(`verdict.${verdict}`)}</b>{q.evidence && <span>{q.evidence}</span>}{q.issueId && <Link to={`/issues/${q.issueId}`}>{w.t('audit.issue', { n: number ?? '' })}</Link>}</p>}</li>;
}

export function AuditPage() {
  const w = useWords();
  const lead = useManages();
  const { id } = useParams();
  const page = useApi<AuditDetail>(`/audits/${id}`);
  const [editing, setEditing] = useState(false);
  const [summary, setSummary] = useState('');
  const { busy, run, note } = useAction();
  return <><Back to="/audits">{w.t('nav.audits')}</Back><Loaded from={page}>{(x) => {
    const a = x.audit;
    const topics = [...new Set(x.questions.map((q) => q.topic))];
    const findings = x.questions.filter((q) => q.verdict === 'minor' || q.verdict === 'major').length;
    return <><Head title={<>#{a.number} {a.title}</>} lead={<>{w.t(a.doneAt ? 'audit.doneBy' : 'audit.by', { name: a.lead, day: w.fullDay(a.doneAt ?? a.plannedOn) })} {a.scope}</>}>{lead && !a.doneAt && <button className="btn" onClick={() => setEditing(true)}>{w.t('common.edit')}</button>}</Head>
      <div className="reader"><div className="column">{topics.map((topic) => <section key={topic} className="card"><h2>{topic}</h2><ol className="questions">{x.questions.map((q, k) => q.topic === topic && <QuestionRow key={k} audit={a.id} index={k} q={q} can={x.canAnswer} number={q.issueId ? x.issues[q.issueId] : undefined} />)}</ol></section>)}</div>
        <aside className="column"><section className="card sticky"><h2>{w.t('audit.result')}</h2><p className="big-score">{a.score === null ? '–' : w.percent(a.score)}</p><p className="soft">{w.t('audit.answered', { n: a.answered, all: a.questions })}</p><ul className="tally">{(['major', 'minor', 'observation', 'fine', 'notApplicable'] as const).map((v) => <li key={v}><span className={`mark-${v}`}>{w.t(`verdict.${v}`)}</span><b>{w.n(x.questions.filter((q) => q.verdict === v).length)}</b></li>)}</ul>
          {x.summary && <p className="text">{x.summary}</p>}
          {x.canAnswer && <form onSubmit={submit(() => run(async () => { await call('POST', `/audits/${a.id}/finish`, { summary }); }))}><Field label={w.t('audit.summary')} hint={findings ? w.t('audit.becomes', { n: findings }) : undefined}><textarea required rows={3} maxLength={4000} value={summary} onChange={(e) => setSummary(e.target.value)} /></Field><button className="btn main" disabled={busy || a.answered < a.questions}>{w.t('audit.finish')}</button>{note}</form>}</section></aside></div>
      {editing && <PlanForm audit={a} onClose={() => setEditing(false)} />}</>;
  }}</Loaded></>;
}
