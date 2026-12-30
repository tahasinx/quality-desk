import { ArrowRight, Camera, Check, CircleCheck, Lock, Plus, Search, Upload, X } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { call, readFile, useApi, type Action, type Disposition, type FileInput, type Issue, type IssueDetail, type IssueStatus, type Person, type Severity, type Source } from '../api';
import { Back } from '../Shell';
import { Dialog, Field, Head, Loaded, MoneyInput, NumberInput, submit, useAction, useManages, useMe, useWords } from '../ui';
import { Files } from './Documents';

const steps: IssueStatus[] = ['open', 'contained', 'analysed', 'acting', 'checking', 'closed'];
const severities: Severity[] = ['minor', 'major', 'critical'];
const sources: Source[] = ['internal', 'customer', 'supplier', 'audit', 'calibration'];
const dispositions: Disposition[] = ['undecided', 'useAsIs', 'rework', 'scrap', 'return'];

export function ReportIssue({ onClose }: { onClose: () => void }) {
  const w = useWords();
  const go = useNavigate();
  const [form, setForm] = useState({ title: '', description: '', source: 'internal' as Source, severity: 'minor' as Severity, product: '', quantity: null as number | null, partner: '' });
  const [photo, setPhoto] = useState<FileInput | null>(null);
  const { busy, run, note } = useAction();
  return <Dialog title={w.t('issue.new')} onClose={onClose} wide><form onSubmit={submit(() => run(async () => { const id = await call<string>('POST', '/issues', { ...form, quantity: form.quantity ?? 0, photo }); onClose(); void go(`/issues/${id}`); }))}>
    <Field label={w.t('issue.title')} hint={w.t('issue.titleHint')}><input required autoFocus maxLength={160} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} /></Field>
    <Field label={w.t('issue.description')}><textarea rows={3} maxLength={4000} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></Field>
    <div className="pair"><Field label={w.t('issue.product')}><input maxLength={120} value={form.product} onChange={(e) => setForm({ ...form, product: e.target.value })} /></Field><Field label={w.t('issue.quantity')}><NumberInput value={form.quantity} onChange={(quantity) => setForm({ ...form, quantity })} /></Field></div>
    <div className="pair"><Field label={w.t('issue.source')}><select value={form.source} onChange={(e) => setForm({ ...form, source: e.target.value as Source })}>{sources.map((s) => <option key={s} value={s}>{w.t(`source.${s}`)}</option>)}</select></Field>{(form.source === 'customer' || form.source === 'supplier') && <Field label={w.t(`source.${form.source}`)}><input maxLength={120} value={form.partner} onChange={(e) => setForm({ ...form, partner: e.target.value })} /></Field>}</div>
    <fieldset><legend>{w.t('issue.severity')}</legend><div className="choice-row">{severities.map((s) => <label key={s} className="option"><input type="radio" name="severity" checked={form.severity === s} onChange={() => setForm({ ...form, severity: s })} /><span><b>{w.t(`severity.${s}`)}</b><small>{w.t(`severity.${s}Hint`)}</small></span></label>)}</div></fieldset>
    <label className="btn upload"><Camera />{photo ? photo.name : w.t('issue.photo')}<input type="file" accept="image/jpeg,image/png,image/webp" onChange={(e) => { const f = e.target.files?.[0]; if (f) void run(async () => { setPhoto(await readFile(f)); }); }} /></label>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('issue.report')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

function IssueList({ closed, find, severity }: { closed: boolean; find: string; severity: string }) {
  const w = useWords();
  const list = useApi<Issue[]>(`/issues?closed=${closed}`);
  const words = find.trim().toLowerCase().split(/\s+/);
  return <Loaded from={list}>{(all) => {
    const rows = all.filter((i) => (!severity || i.severity === severity) && words.every((x) => `#${i.number} ${i.title} ${i.product} ${i.partner} ${i.owner ?? ''}`.toLowerCase().includes(x)));
    return rows.length === 0 ? <p className="card empty"><CircleCheck />{w.t(all.length ? 'issue.noMatch' : closed ? 'issue.noneClosed' : 'issue.none')}</p> : <ul className="cases">{rows.map((i) => <li key={i.id}><Link to={`/issues/${i.id}`}><span className="case-no">#{i.number}</span><span className="case-what"><b>{i.title}</b><small>{[i.product, w.t(`source.${i.source}`), i.partner].filter(Boolean).join(', ')}</small></span>
      <span className={`weight ${i.severity}`}>{w.t(`severity.${i.severity}`)}</span><span className="case-step"><span className="dots" aria-hidden="true">{steps.map((s, k) => <i key={s} className={k <= steps.indexOf(i.status) ? 'on' : ''} />)}</span><small>{w.t(`step.${i.status}`)}</small></span>
      <span className="case-who"><b className={i.owner ? '' : 'bad'}>{i.owner ?? w.t('issue.nobody')}</b><small className={i.overdue ? 'bad' : ''}>{i.closedAt ? w.t('issue.closedOn', { day: w.day(i.closedAt) }) : i.overdue ? w.t('desk.late', { day: w.day(i.dueOn) }) : w.t('issue.dueOn', { day: w.day(i.dueOn) })}</small></span></Link></li>)}</ul>;
  }}</Loaded>;
}
export function Issues() {
  const w = useWords();
  const [closed, setClosed] = useState(false);
  const [find, setFind] = useState('');
  const [severity, setSeverity] = useState('');
  return <><Head title={w.t('nav.issues')} lead={w.t('issue.lead')} />
    <div className="filters"><div className="tabs"><button aria-pressed={!closed} onClick={() => setClosed(false)}>{w.t('issue.openOnes')}</button><button aria-pressed={closed} onClick={() => setClosed(true)}>{w.t('step.closed')}</button></div><label className="find"><Search /><input type="search" value={find} placeholder={w.t('issue.find')} aria-label={w.t('issue.find')} onChange={(e) => setFind(e.target.value)} /></label><select aria-label={w.t('issue.severity')} value={severity} onChange={(e) => setSeverity(e.target.value)}><option value="">{w.t('issue.anySeverity')}</option>{severities.map((s) => <option key={s} value={s}>{w.t(`severity.${s}`)}</option>)}</select></div>
    <IssueList key={String(closed)} closed={closed} find={find} severity={severity} /></>;
}

function ActionRow({ a, x }: { a: Action; x: IssueDetail }) {
  const w = useWords();
  const me = useMe();
  const [text, setText] = useState('');
  const [open, setOpen] = useState(false);
  const { busy, run, note } = useAction();
  const can = !a.doneAt && x.issue.status !== 'closed' && me.role !== 'auditor' && (x.canWork || a.ownerId === me.id);
  return <li className="action"><span className={`box ${a.doneAt ? 'done' : ''}`} aria-hidden="true">{a.doneAt && <Check />}</span><div><b>{a.text}</b><small>{a.owner}, <span className={a.overdue ? 'bad' : ''}>{a.doneAt ? w.t('action.doneOn', { day: w.day(a.doneAt) }) : a.overdue ? w.t('desk.late', { day: w.day(a.dueOn) }) : w.t('issue.dueOn', { day: w.day(a.dueOn) })}</span></small>{a.done && <p>{a.done}</p>}
    {open && <form onSubmit={submit(() => run(async () => { await call('POST', `/actions/${a.id}/done`, { text }); setOpen(false); }))}><Field label={w.t('action.what')}><textarea autoFocus required rows={2} maxLength={1000} value={text} onChange={(e) => setText(e.target.value)} /></Field><div className="actions"><button className="btn main" disabled={busy}>{w.t('action.done')}</button><button type="button" className="btn" onClick={() => setOpen(false)}>{w.t('common.cancel')}</button></div>{note}</form>}</div>
    {can && !open && <button className="btn" onClick={() => setOpen(true)}>{w.t('action.done')}</button>}</li>;
}
function NewAction({ id, people }: { id: string; people: Person[] }) {
  const w = useWords();
  const me = useMe();
  const empty = { text: '', ownerId: me.id, dueOn: '' };
  const [form, setForm] = useState(empty);
  const { busy, run, note } = useAction();
  return <form className="new-action" onSubmit={submit(() => run(async () => { await call('POST', `/issues/${id}/actions`, form); setForm(empty); }))}><Field label={w.t('action.new')}><input required maxLength={500} value={form.text} onChange={(e) => setForm({ ...form, text: e.target.value })} /></Field><Field label={w.t('action.who')}><select value={form.ownerId} onChange={(e) => setForm({ ...form, ownerId: e.target.value })}>{people.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></Field><Field label={w.t('action.until')}><input type="date" required value={form.dueOn} onChange={(e) => setForm({ ...form, dueOn: e.target.value })} /></Field><button className="btn" disabled={busy}><Plus />{w.t('common.add')}</button>{note}</form>;
}

function Work({ x, people }: { x: IssueDetail; people: Person[] }) {
  const w = useWords();
  const me = useMe();
  const lead = useManages();
  const i = x.issue;
  const at = steps.indexOf(i.status);
  const live = x.canWork && i.status !== 'closed';
  const [form, setForm] = useState({ title: i.title, description: x.description, severity: i.severity, product: i.product, quantity: x.quantity as number | null, partner: i.partner, ownerId: i.ownerId ?? '', dueOn: i.dueOn, containment: x.containment, disposition: x.disposition, whys: x.whys.length < 2 ? [...x.whys, '', ''].slice(0, 2) : x.whys, cause: x.cause, checkOn: x.checkOn ?? '', cost: i.cost as number | null });
  const [check, setCheck] = useState('');
  const { busy, run, note } = useAction();
  const save = () => call('PUT', `/issues/${i.id}`, { ...form, quantity: form.quantity ?? 0, cost: form.cost ?? 0, ownerId: form.ownerId || null, checkOn: form.checkOn || null });
  const forward = () => run(async () => { await save(); await call('POST', `/issues/${i.id}/forward`); });
  const next = (from: IssueStatus) => live && i.status === from && <button type="button" className="btn main" disabled={busy} onClick={forward}>{w.t(`forward.${from as 'open'}`)}<ArrowRight /></button>;
  const stage = ({ n, title, hint, children }: { n: number; title: string; hint: string; children: React.ReactNode }) => <li className={`stage ${at > n ? 'done' : at === n ? 'now' : 'later'}`}><span className="knob" aria-hidden="true">{at > n ? <Check /> : at < n ? <Lock /> : w.n(n + 1)}</span><section><h2>{title}</h2><p className="soft">{hint}</p>{children}</section></li>;
  const box = (key: 'containment' | 'cause', label: string, rows = 2) => live ? <Field label={label}><textarea rows={rows} maxLength={key === 'cause' ? 500 : 2000} value={form[key]} onChange={(e) => setForm({ ...form, [key]: e.target.value })} /></Field> : <p className="text">{x[key] || '–'}</p>;
  return <div className="reader"><form className="column" onSubmit={submit(() => run(async () => { await save(); return w.t('common.saved'); }))}>
      <ol className="stages">
        {stage({ n: 0, title: w.t('stage.contain'), hint: w.t('stage.containHint'), children: <>{box('containment', w.t('issue.containment'))}{live ? <Field label={w.t('issue.disposition')}><select value={form.disposition} onChange={(e) => setForm({ ...form, disposition: e.target.value as Disposition })}>{dispositions.map((d) => <option key={d} value={d}>{w.t(`disposition.${d}`)}</option>)}</select></Field> : <p><b>{w.t('issue.disposition')}:</b> {w.t(`disposition.${x.disposition}`)}</p>}{next('open')}</> })}
        {stage({ n: 1, title: w.t('stage.cause'), hint: w.t('stage.causeHint'), children: live ? <><ol className="whys">{form.whys.map((why, k) => <li key={k}><Field label={w.t('issue.why', { n: k + 1 })}><input maxLength={500} value={why} onChange={(e) => setForm({ ...form, whys: form.whys.map((v, j) => (j === k ? e.target.value : v)) })} /></Field>{form.whys.length > 2 && <button type="button" className="btn quiet square" aria-label={`${w.t('common.remove')}: ${w.t('issue.why', { n: k + 1 })}`} onClick={() => setForm({ ...form, whys: form.whys.filter((_, j) => j !== k) })}><X /></button>}</li>)}</ol>{form.whys.length < 7 && <button type="button" className="link" onClick={() => setForm({ ...form, whys: [...form.whys, ''] })}><Plus />{w.t('issue.moreWhy')}</button>}{box('cause', w.t('issue.cause'), 1)}{next('contained')}</> : <><ol className="whys read">{x.whys.map((why, k) => <li key={k}>{why}</li>)}</ol><p><b>{w.t('issue.cause')}:</b> {x.cause || '–'}</p></> })}
        {stage({ n: 2, title: w.t('stage.plan'), hint: w.t('stage.planHint'), children: <><p className="soft">{x.actions.length ? w.t('action.count', { n: x.actions.filter((a) => a.doneAt).length, all: x.actions.length }) : w.t('action.none')}</p>{next('analysed')}</> })}
        {stage({ n: 3, title: w.t('stage.act'), hint: w.t('stage.actHint'), children: <>{live ? <Field label={w.t('issue.checkOn')} hint={w.t('issue.checkOnHint')}><input type="date" value={form.checkOn} onChange={(e) => setForm({ ...form, checkOn: e.target.value })} /></Field> : x.checkOn && <p>{w.t('issue.checkOn')}: {w.fullDay(x.checkOn)}</p>}{next('acting')}</> })}
        {stage({ n: 4, title: w.t('stage.check'), hint: w.t('stage.checkHint'), children: <>{x.result && <p className="text">{x.result}</p>}{i.status === 'checking' && (lead && i.ownerId !== me.id ? <><Field label={w.t('issue.result')}><textarea rows={2} maxLength={2000} value={check} onChange={(e) => setCheck(e.target.value)} /></Field><div className="actions"><button type="button" className="btn main" disabled={busy || !check.trim()} onClick={() => run(async () => { await call('POST', `/issues/${i.id}/check`, { helped: true, result: check }); })}><CircleCheck />{w.t('issue.helped')}</button><button type="button" className="btn danger" disabled={busy || !check.trim()} onClick={() => run(async () => { await call('POST', `/issues/${i.id}/check`, { helped: false, result: check }); })}>{w.t('issue.notHelped')}</button></div></> : <p className="hint">{w.t('issue.otherChecks')}</p>)}</> })}
      </ol>
      {live && <section className="card"><h2>{w.t('issue.facts')}</h2><Field label={w.t('issue.title')}><input required maxLength={160} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} /></Field><Field label={w.t('issue.description')}><textarea rows={3} maxLength={4000} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} /></Field>
        <div className="pair"><Field label={w.t('issue.owner')}><select disabled={!lead} value={form.ownerId} onChange={(e) => setForm({ ...form, ownerId: e.target.value })}><option value="">{w.t('issue.nobody')}</option>{people.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></Field><Field label={w.t('issue.due')}><input type="date" required value={form.dueOn} onChange={(e) => setForm({ ...form, dueOn: e.target.value })} /></Field></div>
        <div className="pair"><Field label={w.t('issue.severity')}><select value={form.severity} onChange={(e) => setForm({ ...form, severity: e.target.value as Severity })}>{severities.map((s) => <option key={s} value={s}>{w.t(`severity.${s}`)}</option>)}</select></Field><Field label={w.t('issue.cost')}><MoneyInput value={form.cost} onChange={(cost) => setForm({ ...form, cost })} /></Field></div>
        <div className="pair"><Field label={w.t('issue.product')}><input maxLength={120} value={form.product} onChange={(e) => setForm({ ...form, product: e.target.value })} /></Field><Field label={w.t('issue.quantity')}><NumberInput value={form.quantity} onChange={(quantity) => setForm({ ...form, quantity })} /></Field><Field label={w.t('issue.partner')}><input maxLength={120} value={form.partner} onChange={(e) => setForm({ ...form, partner: e.target.value })} /></Field></div></section>}
      {live && <div className="actions save-bar"><button className="btn main" disabled={busy}>{w.t('common.save')}</button>{note}</div>}{!live && note}</form>
    <aside className="column"><section className="card"><h2>{w.t('action.many')}</h2>{x.actions.length === 0 && <p className="soft">{w.t('action.none')}</p>}<ul className="action-list">{x.actions.map((a) => <ActionRow key={a.id} a={a} x={x} />)}</ul>{live && i.status !== 'checking' && <NewAction id={i.id} people={people} />}</section>
      <section className="card"><h2>{w.t('issue.photos')}</h2>{x.files.length === 0 && <p className="soft">{w.t('issue.noPhotos')}</p>}<Files files={x.files} />{live && <label className="btn upload"><Upload />{w.t('file.add')}<input type="file" accept="image/jpeg,image/png,image/webp,application/pdf" disabled={busy} onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ''; if (f) void run(async () => { await call('POST', `/issues/${i.id}/files`, await readFile(f)); }); }} /></label>}</section>
      {!live && <section className="card"><h2>{w.t('issue.facts')}</h2><dl className="facts"><div><dt>{w.t('issue.owner')}</dt><dd>{i.owner ?? w.t('issue.nobody')}</dd></div><div><dt>{w.t('issue.due')}</dt><dd>{w.fullDay(i.dueOn)}</dd></div>{i.product && <div><dt>{w.t('issue.product')}</dt><dd>{i.product}</dd></div>}{x.quantity > 0 && <div><dt>{w.t('issue.quantity')}</dt><dd>{w.n(x.quantity)}</dd></div>}{i.cost > 0 && <div><dt>{w.t('issue.cost')}</dt><dd>{w.round(i.cost)}</dd></div>}</dl></section>}</aside></div>;
}

export function IssuePage() {
  const w = useWords();
  const { id } = useParams();
  const page = useApi<IssueDetail>(`/issues/${id}`);
  const people = useApi<Person[]>('/people');
  return <><Back to="/issues">{w.t('nav.issues')}</Back><Loaded from={page}>{(x) => <><Head title={<>#{x.issue.number} {x.issue.title}</>} lead={<>{w.t('issue.from', { source: x.issue.partner || w.t(`source.${x.issue.source}`), name: x.reportedBy, day: w.fullDay(x.issue.at) })}{x.issue.reopened > 0 && <> <b className="bad">{w.t('issue.reopened', { n: x.issue.reopened })}</b></>}</>}><span className={`weight ${x.issue.severity}`}>{w.t(`severity.${x.issue.severity}`)}</span></Head>{x.description && <p className="text">{x.description}</p>}<Work key={`${x.issue.id}${x.issue.status}`} x={x} people={people.data ?? []} /></>}</Loaded></>;
}
