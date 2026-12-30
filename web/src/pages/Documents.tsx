import { BookOpenCheck, FilePlus2, FileText, PenLine, Search, Trash2, Upload } from 'lucide-react';
import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { call, readFile, useApi, type Doc, type DocDetail, type FileView, type Person, type Version } from '../api';
import { Back } from '../Shell';
import { Stamp } from '../Stamp';
import { Dialog, Field, Head, Loaded, NumberInput, submit, useAction, useManages, useMe, useWords } from '../ui';

export function Files({ files, onDelete }: { files: FileView[]; onDelete?: (f: FileView) => void }) {
  const w = useWords();
  return files.length === 0 ? null : <ul className="files">{files.map((f) => <li key={f.id}><a href={`/api/files/${f.id}`} target="_blank" rel="noreferrer">{f.type.startsWith('image/') ? <img src={`/api/files/${f.id}`} alt="" loading="lazy" /> : <FileText />}<span><b>{f.name}</b><small>{w.t('file.size', { n: Math.max(1, Math.round(f.size / 1024)) })}, {f.by}</small></span></a>{onDelete && <button className="btn quiet square" aria-label={`${w.t('common.remove')}: ${f.name}`} onClick={() => onDelete(f)}><Trash2 /></button>}</li>)}</ul>;
}
export function PeoplePick({ legend, hint, people, value, onChange }: { legend: string; hint?: string; people: Person[]; value: string[]; onChange: (v: string[]) => void }) {
  return <fieldset><legend>{legend}</legend>{hint && <small>{hint}</small>}<div className="pick">{people.map((p) => <label key={p.id} className="tick"><input type="checkbox" checked={value.includes(p.id)} onChange={(e) => onChange(e.target.checked ? [...value, p.id] : value.filter((v) => v !== p.id))} /><span>{p.name}<small>{p.jobTitle}</small></span></label>)}</div></fieldset>;
}

function DocForm({ detail, onClose }: { detail?: DocDetail; onClose: () => void }) {
  const w = useWords();
  const go = useNavigate();
  const me = useMe();
  const people = useApi<Person[]>('/people');
  const d = detail?.document;
  const [form, setForm] = useState({ code: d?.code ?? '', title: d?.title ?? '', category: d?.category ?? '', ownerId: d?.ownerId ?? me.id, reviewMonths: (detail?.reviewMonths ?? 24) as number | null, readers: detail?.readers ?? [] });
  const { busy, run, note } = useAction();
  return <Dialog title={w.t(d ? 'doc.edit' : 'doc.new')} onClose={onClose} wide><form onSubmit={submit(() => run(async () => { const id = await call<string>(d ? 'PUT' : 'POST', d ? `/documents/${d.id}` : '/documents', form); onClose(); if (!d) void go(`/documents/${id}`); }))}>
    <div className="pair"><Field label={w.t('doc.code')}><input required autoFocus={!d} disabled={!!d} maxLength={40} className="upper" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} /></Field><Field label={w.t('doc.category')}><input maxLength={60} value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value })} /></Field></div>
    <Field label={w.t('doc.title')}><input required maxLength={160} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} /></Field>
    <div className="pair"><Field label={w.t('doc.owner')}><select value={form.ownerId} onChange={(e) => setForm({ ...form, ownerId: e.target.value })}>{people.data?.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></Field><Field label={w.t('doc.review')}><NumberInput required step={1} min={1} max={120} value={form.reviewMonths} onChange={(reviewMonths) => setForm({ ...form, reviewMonths })} /></Field></div>
    <PeoplePick legend={w.t('doc.readers')} hint={w.t('doc.readersHint')} people={people.data ?? []} value={form.readers} onChange={(readers) => setForm({ ...form, readers })} />
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

export function Documents() {
  const w = useWords();
  const me = useMe();
  const list = useApi<Doc[]>('/documents');
  const [find, setFind] = useState('');
  const [adding, setAdding] = useState(false);
  const words = find.trim().toLowerCase().split(/\s+/);
  return <><Head title={w.t('nav.documents')} lead={w.t('doc.lead')}>{me.role !== 'auditor' && <button className="btn main" onClick={() => setAdding(true)}><FilePlus2 />{w.t('doc.new')}</button>}</Head>
    <label className="find"><Search /><input type="search" value={find} placeholder={w.t('doc.find')} aria-label={w.t('doc.find')} onChange={(e) => setFind(e.target.value)} /></label>
    <Loaded from={list}>{(all) => {
      const rows = all.filter((d) => words.every((x) => `${d.code} ${d.title} ${d.category} ${d.owner}`.toLowerCase().includes(x)));
      return rows.length === 0 ? <p className="card empty">{w.t(all.length ? 'doc.noMatch' : 'doc.none')}</p> : <ul className="papers">{rows.map((d) => <li key={d.id}><Link to={`/documents/${d.id}`}><small>{d.code}{d.category && `, ${d.category}`}</small><h2>{d.title}</h2><p>{d.owner}</p>
        <div className="paper-foot">{d.status ? <Stamp status={d.status} version={d.version!} on={d.effectiveOn} /> : d.coming && <Stamp status={d.coming} version="1.0" />}</div>
        {(d.toRead || d.review !== 'fine' || (d.status && d.coming)) && <p className="paper-notes">{d.toRead && <b className="bad">{w.t('doc.toRead')}</b>}{d.review !== 'fine' && <span className={d.review === 'overdue' ? 'bad' : ''}>{w.t('doc.reviewOn', { day: w.day(d.reviewOn!) })}</span>}{d.status && d.coming && <span>{w.t('doc.coming', { status: w.t(`version.${d.coming}`) })}</span>}</p>}</Link></li>)}</ul>;
    }}</Loaded>{adding && <DocForm onClose={() => setAdding(false)} />}</>;
}

function Draft({ v }: { v: Version }) {
  const w = useWords();
  const people = useApi<Person[]>('/people');
  const [form, setForm] = useState({ body: v.body, changes: v.changes, effectiveOn: v.effectiveOn ?? '' });
  const [approvers, setApprovers] = useState<string[]>(v.approvals.map((a) => a.userId));
  const { busy, run, note } = useAction();
  const save = () => call('PUT', `/versions/${v.id}`, { ...form, effectiveOn: form.effectiveOn || null });
  return <section className="card draft"><div className="card-top"><h2>{w.t('draft.title', { version: v.name })}</h2><Stamp status={v.status} version={v.name} /></div>
    {v.approvals.filter((a) => a.approved === false).map((a) => <p key={a.userId} className="hint"><b>{a.name}:</b> {a.comment}</p>)}
    <form onSubmit={submit(() => run(async () => { await save(); return w.t('common.saved'); }))}>
      <Field label={w.t('draft.body')}><textarea rows={12} maxLength={100000} value={form.body} onChange={(e) => setForm({ ...form, body: e.target.value })} /></Field>
      {v.name !== '1.0' && <Field label={w.t('draft.changes')} hint={w.t('draft.changesHint')}><textarea rows={2} maxLength={2000} value={form.changes} onChange={(e) => setForm({ ...form, changes: e.target.value })} /></Field>}
      <Files files={v.files} onDelete={(f) => run(async () => { await call('DELETE', `/files/${f.id}`); })} />
      <div className="actions"><button className="btn" disabled={busy}>{w.t('draft.save')}</button><label className="btn upload"><Upload />{w.t('file.add')}<input type="file" accept="image/jpeg,image/png,image/webp,application/pdf" disabled={busy} onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ''; if (f) void run(async () => { await call('POST', `/versions/${v.id}/files`, await readFile(f)); }); }} /></label></div>
      <hr /><PeoplePick legend={w.t('draft.approvers')} hint={w.t('draft.approversHint')} people={people.data ?? []} value={approvers} onChange={setApprovers} />
      <Field label={w.t('draft.from')} hint={w.t('draft.fromHint')}><input type="date" value={form.effectiveOn} onChange={(e) => setForm({ ...form, effectiveOn: e.target.value })} /></Field>
      <button type="button" className="btn main" disabled={busy || approvers.length === 0} onClick={() => run(async () => { await save(); await call('POST', `/versions/${v.id}/submit`, { approvers }); })}><PenLine />{w.t('draft.submit')}</button>{note}</form></section>;
}

function Sign({ v, demo }: { v: Version; demo: boolean }) {
  const w = useWords();
  const [form, setForm] = useState({ comment: '', password: '' });
  const { busy, run, note } = useAction();
  const decide = (approve: boolean) => run(async () => { await call('POST', `/versions/${v.id}/decide`, { ...form, approve }); });
  return <section className="card sign"><h2>{w.t('sign.title', { version: v.name })}</h2><p className="soft">{w.t('sign.text')}</p><form onSubmit={submit(() => decide(true))}><Field label={w.t('sign.comment')} hint={w.t('sign.commentHint')}><textarea rows={2} maxLength={1000} value={form.comment} onChange={(e) => setForm({ ...form, comment: e.target.value })} /></Field>
    <Field label={w.t('sign.password')} hint={demo ? w.t('sign.demo', { word: 'quality-desk-demo' }) : undefined}><input type="password" autoComplete="current-password" required value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} /></Field>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('sign.approve')}</button><button type="button" className="btn danger" disabled={busy || !form.password || !form.comment.trim()} onClick={() => decide(false)}>{w.t('sign.reject')}</button></div>{note}</form></section>;
}

function Paper({ v, d }: { v: Version; d: Doc }) {
  const w = useWords();
  return <article className="sheet"><header><div><small>{d.code}</small><h2>{d.title}</h2></div><Stamp status={v.status} version={v.name} on={v.effectiveOn} /></header>
    {v.body && <div className="body">{v.body.split(/\n{2,}/).map((p, i) => <p key={i}>{p}</p>)}</div>}<Files files={v.files} />
    <footer><p>{w.t('version.by', { name: v.author, day: w.fullDay(v.startedAt) })}{v.changes && <> {w.t('version.changed', { text: v.changes })}</>}</p>
      <ul className="signatures">{v.approvals.map((a) => <li key={a.userId}>{a.approved === null ? <span className="soft">{w.t('version.waits', { name: a.name })}</span> : <><b className={a.approved ? '' : 'bad'}>{a.name}</b><small>{a.jobTitle}</small><small>{w.t(a.approved ? 'version.signed' : 'version.refused', { time: w.moment(a.at!) })}</small>{a.comment && <i>{a.comment}</i>}<code title={w.t('version.seal')}>{a.seal.slice(0, 16)}</code></>}</li>)}</ul></footer></article>;
}

export function DocumentPage({ demo }: { demo: boolean }) {
  const w = useWords();
  const me = useMe();
  const lead = useManages();
  const { id } = useParams();
  const page = useApi<DocDetail>(`/documents/${id}`);
  const [shown, setShown] = useState<string | null>(null);
  const [open, setOpen] = useState<'edit' | 'version' | 'withdraw' | null>(null);
  const { busy, run, note } = useAction();
  return <><Back to="/documents">{w.t('nav.documents')}</Back><Loaded from={page}>{(x) => {
    const d = x.document;
    const now = x.versions.find((v) => v.status === 'effective');
    const work = x.versions.find((v) => ['draft', 'inReview', 'rejected', 'approved'].includes(v.status));
    const mine = work && me.role !== 'auditor' && (x.canEdit || work.authorId === me.id);
    const signing = work?.status === 'inReview' && work.approvals.some((a) => a.userId === me.id && a.approved === null);
    const paper = x.versions.find((v) => v.id === shown) ?? (signing ? work : now) ?? work ?? x.versions[0];
    const unread = now && x.reading.find((r) => r.userId === me.id && !r.readAt);
    return <><Head title={d.title} lead={<>{d.code}{d.category && `, ${d.category}`}. {w.t('doc.ownedBy', { name: d.owner })}{d.reviewOn && <> <span className={d.review === 'overdue' ? 'bad' : ''}>{w.t('doc.reviewOn', { day: w.fullDay(d.reviewOn) })}</span></>}</>}>
        {me.role !== 'auditor' && x.canEdit && <>{d.reviewOn && d.review !== 'fine' && <button className="btn" disabled={busy} onClick={() => run(async () => { await call('POST', `/documents/${d.id}/confirm`); })}>{w.t('doc.confirm')}</button>}{!work && <button className="btn main" onClick={() => setOpen('version')}><PenLine />{w.t('doc.change')}</button>}</>}{lead && <button className="btn" onClick={() => setOpen('edit')}>{w.t('common.edit')}</button>}</Head>{note}
      {(unread || (d.toRead && now)) && now && <section className="card read-now"><div><h2>{w.t('read.title')}</h2><p className="soft">{w.t('read.text')}</p></div><button className="btn main" disabled={busy} onClick={() => run(async () => { await call('POST', `/versions/${now.id}/read`); })}><BookOpenCheck />{w.t('read.done')}</button></section>}
      <div className="reader"><div className="column">{signing && work && <Sign v={work} demo={demo} />}{mine && work && (work.status === 'draft' || work.status === 'rejected') && <Draft key={work.id + work.status} v={work} />}{paper && !(mine && paper === work && ['draft', 'rejected'].includes(paper.status)) && <Paper v={paper} d={d} />}</div>
        <aside className="column"><section className="card"><h2>{w.t('version.many')}</h2><ul className="versions">{x.versions.map((v) => <li key={v.id}><button aria-pressed={paper?.id === v.id} onClick={() => setShown(v.id)}><b>{v.name}</b><span>{w.t(`version.${v.status}`)}<small>{v.status === 'approved' && v.effectiveOn ? w.t('version.from', { day: w.fullDay(v.effectiveOn) }) : v.effectiveOn && ['effective', 'replaced', 'withdrawn'].includes(v.status) ? `${w.fullDay(v.effectiveOn)}${v.endedOn ? ` – ${w.fullDay(v.endedOn)}` : ''}` : w.day(v.startedAt)}</small></span></button></li>)}</ul></section>
          {x.reading.length > 0 && <section className="card"><h2>{w.t('read.many')}</h2><p className="soft">{w.t('read.count', { n: x.reading.filter((r) => r.readAt).length, all: x.reading.length })}</p><ul className="rows">{x.reading.map((r) => <li key={r.userId}><span>{r.name}</span><small className={r.readAt ? 'good' : 'bad'}>{r.readAt ? w.day(r.readAt) : w.t('read.open', { day: w.day(r.askedOn) })}</small></li>)}</ul></section>}
          {lead && now && <button className="link quiet-link" onClick={() => setOpen('withdraw')}>{w.t('doc.withdraw')}</button>}</aside></div>
      {open === 'edit' && <DocForm detail={x} onClose={() => setOpen(null)} />}
      {open === 'version' && <Dialog title={w.t('doc.change')} onClose={() => setOpen(null)}><p className="soft">{w.t('change.text')}</p><div className="choice"><button className="btn main" disabled={busy} onClick={() => run(async () => { await call('POST', `/documents/${d.id}/versions`, { correction: false }); setOpen(null); })}>{w.t('change.content')}</button><button className="btn" disabled={busy} onClick={() => run(async () => { await call('POST', `/documents/${d.id}/versions`, { correction: true }); setOpen(null); })}>{w.t('change.correction')}</button></div>{note}</Dialog>}
      {open === 'withdraw' && <Dialog title={w.t('doc.withdraw')} onClose={() => setOpen(null)}><p className="soft">{w.t('doc.withdrawText')}</p><div className="actions"><button className="btn danger" disabled={busy} onClick={() => run(async () => { await call('POST', `/documents/${d.id}/withdraw`); setOpen(null); })}>{w.t('doc.withdraw')}</button><button className="btn" onClick={() => setOpen(null)}>{w.t('common.cancel')}</button></div>{note}</Dialog>}</>;
  }}</Loaded></>;
}
