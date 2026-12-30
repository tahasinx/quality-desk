import { Ban, CircleCheck, CircleX, Clock, FilePlus2, Gauge, Plus, ShieldCheck, Trash2, TriangleAlert, Upload } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { call, readFile, useApi, type Certificate, type Due, type FileInput, type Instrument, type InstrumentDetail, type Point } from '../api';
import { Back } from '../Shell';
import { Dialog, Field, Head, Loaded, NumberInput, submit, Tag, useAction, useManages, useWords } from '../ui';
import { Files } from './Documents';

function State({ i }: { i: Instrument }) {
  const w = useWords();
  if (i.state === 'retired') return <Tag tone="plain" icon={Ban}>{w.t('instrument.retired')}</Tag>;
  if (i.state === 'blocked') return <Tag tone="bad" icon={Ban}>{w.t('instrument.blocked')}</Tag>;
  return i.due === 'overdue' ? <Tag tone="bad" icon={CircleX}>{w.t(i.dueOn ? 'instrument.overdue' : 'instrument.never')}</Tag> : i.due === 'soon' ? <Tag tone="warn" icon={Clock}>{w.t('instrument.soon')}</Tag> : <Tag tone="good" icon={CircleCheck}>{w.t('instrument.fine')}</Tag>;
}

function InstrumentForm({ i, onClose }: { i?: Instrument; onClose: () => void }) {
  const w = useWords();
  const go = useNavigate();
  const [form, setForm] = useState({ code: i?.code ?? '', name: i?.name ?? '', place: i?.place ?? '', unit: i?.unit ?? '', tolerance: (i?.tolerance ?? null) as number | null, everyMonths: (i?.everyMonths ?? 12) as number | null, state: i?.state ?? 'inUse' });
  const { busy, run, note } = useAction();
  return <Dialog title={w.t(i ? 'instrument.edit' : 'instrument.new')} onClose={onClose}><form onSubmit={submit(() => run(async () => { const id = await call<string>(i ? 'PUT' : 'POST', i ? `/instruments/${i.id}` : '/instruments', form); onClose(); if (!i) void go(`/instruments/${id}`); }))}>
    <div className="pair"><Field label={w.t('doc.code')}><input required autoFocus={!i} disabled={!!i} maxLength={40} className="upper" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} /></Field><Field label={w.t('user.name')}><input required maxLength={120} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></Field></div>
    <Field label={w.t('instrument.place')}><input maxLength={80} value={form.place} onChange={(e) => setForm({ ...form, place: e.target.value })} /></Field>
    <div className="pair"><Field label={w.t('instrument.unit')}><input maxLength={10} value={form.unit} onChange={(e) => setForm({ ...form, unit: e.target.value })} /></Field><Field label={w.t('instrument.tolerance')} hint={w.t('instrument.toleranceHint')}><NumberInput required value={form.tolerance} onChange={(tolerance) => setForm({ ...form, tolerance })} /></Field><Field label={w.t('instrument.every')}><NumberInput required step={1} min={1} max={120} value={form.everyMonths} onChange={(everyMonths) => setForm({ ...form, everyMonths })} /></Field></div>
    {i && <Field label={w.t('instrument.state')}><select value={form.state} onChange={(e) => setForm({ ...form, state: e.target.value as Instrument['state'] })}><option value="inUse">{w.t('instrument.inUse')}</option><option value="blocked">{w.t('instrument.blocked')}</option><option value="retired">{w.t('instrument.retired')}</option></select></Field>}
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

export function Instruments() {
  const w = useWords();
  const lead = useManages();
  const list = useApi<Instrument[]>('/instruments');
  const [adding, setAdding] = useState(false);
  return <><Head title={w.t('nav.instruments')} lead={w.t('instrument.lead')}>{lead && <button className="btn main" onClick={() => setAdding(true)}><Plus />{w.t('instrument.new')}</button>}</Head>
    <Loaded from={list}>{(rows) => rows.length === 0 ? <p className="card empty"><Gauge />{w.t('instrument.none')}</p> : <section className="card flush"><div className="scroll"><table className="cards"><thead><tr><th>{w.t('instrument.one')}</th><th>{w.t('instrument.place')}</th><th className="num">{w.t('instrument.tolerance')}</th><th>{w.t('instrument.next')}</th><th /></tr></thead><tbody>{rows.map((i) => <tr key={i.id} className={i.state === 'retired' ? 'faded' : ''}><td className="main-cell"><Link to={`/instruments/${i.id}`}><b>{i.name}</b></Link><small>{i.code}</small></td><td>{i.place}</td><td className="num">± {w.exact(i.tolerance)} {i.unit}</td><td>{i.dueOn ? w.fullDay(i.dueOn) : '–'}</td><td className="end"><State i={i} /></td></tr>)}</tbody></table></div></section>}</Loaded>{adding && <InstrumentForm onClose={() => setAdding(false)} />}</>;
}

/** How far each point was off, drawn inside the limits it had to stay in. */
function Deviation({ points, tolerance, unit }: { points: Point[]; tolerance: number; unit: string }) {
  const w = useWords();
  return <table className="points"><thead><tr><th className="num">{w.t('calibration.reference')}</th><th className="num">{w.t('calibration.reading')}</th><th className="num">{w.t('calibration.off')}</th><th>{w.t('calibration.limits')}</th></tr></thead><tbody>{points.map((p, k) => { const off = Math.round((p.reading - p.reference) * 1e6) / 1e6, bad = Math.abs(off) > tolerance; return <tr key={k}><td className="num">{w.exact(p.reference)}</td><td className="num">{w.exact(p.reading)} {unit}</td><td className={`num ${bad ? 'bad' : ''}`}>{off > 0 && '+'}{w.exact(off)}</td><td><span className="band"><i className={bad ? 'off' : ''} style={{ left: `${50 + Math.max(-48, Math.min(48, (off / tolerance) * 32))}%` }} /></span></td></tr>; })}</tbody></table>;
}

function CalibrationForm({ i, onClose }: { i: Instrument; onClose: () => void }) {
  const w = useWords();
  const [form, setForm] = useState({ on: '', by: '', certificate: '' });
  const [points, setPoints] = useState<{ reference: number | null; reading: number | null }[]>([{ reference: null, reading: null }, { reference: null, reading: null }]);
  const [file, setFile] = useState<FileInput | null>(null);
  const { busy, run, note } = useAction();
  const full = points.filter((p): p is Point => p.reference !== null && p.reading !== null);
  const fails = full.some((p) => Math.abs(Math.round((p.reading - p.reference) * 1e6) / 1e6) > i.tolerance);
  const set = (k: number, part: Partial<Point>) => setPoints(points.map((p, j) => (j === k ? { ...p, ...part } : p)));
  return <Dialog title={w.t('calibration.new')} onClose={onClose} wide><form onSubmit={submit(() => run(async () => { await call('POST', `/instruments/${i.id}/calibrations`, { ...form, points: full, file }); onClose(); }))}>
    <div className="pair"><Field label={w.t('calibration.on')}><input type="date" required autoFocus value={form.on} onChange={(e) => setForm({ ...form, on: e.target.value })} /></Field><Field label={w.t('calibration.by')}><input required maxLength={120} value={form.by} onChange={(e) => setForm({ ...form, by: e.target.value })} /></Field><Field label={w.t('calibration.certificate')}><input maxLength={80} value={form.certificate} onChange={(e) => setForm({ ...form, certificate: e.target.value })} /></Field></div>
    <ol className="list-rows even">{points.map((p, k) => <li key={k}><Field label={`${w.t('calibration.reference')} ${w.n(k + 1)}`}><NumberInput required min={undefined} value={p.reference} onChange={(reference) => set(k, { reference: reference as number })} /></Field><Field label={`${w.t('calibration.reading')} ${w.n(k + 1)}`}><NumberInput required min={undefined} value={p.reading} onChange={(reading) => set(k, { reading: reading as number })} /></Field><button type="button" className="btn quiet square" disabled={points.length === 1} aria-label={`${w.t('common.remove')}: ${w.n(k + 1)}`} onClick={() => setPoints(points.filter((_, j) => j !== k))}><Trash2 /></button></li>)}</ol>
    <button type="button" className="link" onClick={() => setPoints([...points, { reference: null, reading: null }])}><Plus />{w.t('calibration.point')}</button>
    {fails && <p className="hint"><TriangleAlert />{w.t('calibration.willFail')}</p>}
    <label className="btn upload"><Upload />{file ? file.name : w.t('calibration.file')}<input type="file" accept="image/jpeg,image/png,image/webp,application/pdf" onChange={(e) => { const f = e.target.files?.[0]; if (f) void run(async () => { setFile(await readFile(f)); }); }} /></label>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

export function InstrumentPage() {
  const w = useWords();
  const lead = useManages();
  const { id } = useParams();
  const page = useApi<InstrumentDetail>(`/instruments/${id}`);
  const [open, setOpen] = useState<'edit' | 'calibrate' | null>(null);
  return <><Back to="/instruments">{w.t('nav.instruments')}</Back><Loaded from={page}>{({ instrument: i, calibrations }) => <><Head title={i.name} lead={<>{i.code}{i.place && `, ${i.place}`}. {w.t('instrument.rule', { tolerance: `${w.exact(i.tolerance)} ${i.unit}`, n: i.everyMonths })}</>}>{lead && <>{i.state !== 'retired' && <button className="btn main" onClick={() => setOpen('calibrate')}><Gauge />{w.t('calibration.new')}</button>}<button className="btn" onClick={() => setOpen('edit')}>{w.t('common.edit')}</button></>}</Head>
      <div className="actions"><State i={i} />{i.dueOn && i.state === 'inUse' && <span className="soft">{w.t('instrument.nextOn', { day: w.fullDay(i.dueOn) })}</span>}</div>{i.state === 'blocked' && <p className="hint"><TriangleAlert />{w.t('instrument.blockedText')}</p>}
      {calibrations.length === 0 ? <p className="card empty">{w.t('calibration.none')}</p> : calibrations.map((x) => <section key={x.id} className="card calibration"><div className="card-top"><h2>{w.fullDay(x.on)}</h2>{x.passed ? <Tag tone="good" icon={CircleCheck}>{w.t('calibration.passed')}</Tag> : <Tag tone="bad" icon={CircleX}>{w.t('calibration.failed')}</Tag>}</div><p className="soft">{x.by}{x.certificate && `, ${x.certificate}`}{x.issueId && <> <Link to={`/issues/${x.issueId}`}>{w.t('calibration.issue')}</Link></>}</p><div className="scroll"><Deviation points={x.points} tolerance={i.tolerance} unit={i.unit} /></div><Files files={x.files} /></section>)}
      {open === 'edit' && <InstrumentForm i={i} onClose={() => setOpen(null)} />}{open === 'calibrate' && <CalibrationForm i={i} onClose={() => setOpen(null)} />}</>}</Loaded></>;
}

function CertificateForm({ x, onClose }: { x?: Certificate; onClose: () => void }) {
  const w = useWords();
  const [form, setForm] = useState({ name: x?.name ?? '', holder: x?.holder ?? '', number: x?.number ?? '', issuer: x?.issuer ?? '', validUntil: x?.validUntil ?? '' });
  const [file, setFile] = useState<FileInput | null>(null);
  const { busy, run, note } = useAction();
  const text = (key: keyof typeof form, most: number) => ({ maxLength: most, value: form[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value }) });
  return <Dialog title={w.t(x ? 'certificate.edit' : 'certificate.new')} onClose={onClose}><form onSubmit={submit(() => run(async () => { await call(x ? 'PUT' : 'POST', x ? `/certificates/${x.id}` : '/certificates', { ...form, file }); onClose(); }))}>
    <Field label={w.t('certificate.name')} hint={w.t('certificate.nameHint')}><input required autoFocus {...text('name', 120)} /></Field><Field label={w.t('certificate.holder')} hint={w.t('certificate.holderHint')}><input required {...text('holder', 120)} /></Field>
    <div className="pair"><Field label={w.t('certificate.number')}><input {...text('number', 80)} /></Field><Field label={w.t('certificate.issuer')}><input {...text('issuer', 120)} /></Field></div><Field label={w.t('certificate.until')}><input type="date" required {...text('validUntil', 10)} /></Field>
    <label className="btn upload"><Upload />{file ? file.name : w.t('file.add')}<input type="file" accept="image/jpeg,image/png,image/webp,application/pdf" onChange={(e) => { const f = e.target.files?.[0]; if (f) void run(async () => { setFile(await readFile(f)); }); }} /></label>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}
const tones: Record<Due, 'good' | 'warn' | 'bad'> = { fine: 'good', soon: 'warn', overdue: 'bad' };
export function Certificates() {
  const w = useWords();
  const lead = useManages();
  const list = useApi<Certificate[]>('/certificates');
  const [open, setOpen] = useState<Certificate | 'new' | null>(null);
  return <><Head title={w.t('nav.certificates')} lead={w.t('certificate.lead')}>{lead && <button className="btn main" onClick={() => setOpen('new')}><FilePlus2 />{w.t('certificate.new')}</button>}</Head>
    <Loaded from={list}>{(rows) => rows.length === 0 ? <p className="card empty"><ShieldCheck />{w.t('certificate.none')}</p> : <ul className="papers certificates">{rows.map((x) => <li key={x.id} className={x.due}><small>{x.issuer || w.t('certificate.one')}{x.number && `, ${x.number}`}</small><h2>{x.name}</h2><p>{x.holder}</p><div className="between"><Tag tone={tones[x.due]} icon={x.due === 'fine' ? CircleCheck : x.due === 'soon' ? Clock : CircleX}>{w.t(x.due === 'overdue' ? 'certificate.ended' : 'certificate.valid', { day: w.fullDay(x.validUntil) })}</Tag>{lead && <button className="btn" onClick={() => setOpen(x)}>{w.t('certificate.renew')}</button>}</div><Files files={x.files} /></li>)}</ul>}</Loaded>{open && <CertificateForm x={open === 'new' ? undefined : open} onClose={() => setOpen(null)} />}</>;
}
