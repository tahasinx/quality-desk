import { Ban, BadgeCheck, Clock } from 'lucide-react';
import { useState } from 'react';
import { call, useApi, type CompanyRow, type PlanName } from '../api';
import { Dialog, Field, Head, Loaded, submit, Tag, useAction, useWords } from '../ui';
import { size } from './Settings';

function Edit({ company, onClose }: { company: CompanyRow; onClose: () => void }) {
  const w = useWords();
  const [form, setForm] = useState({ plan: company.askedFor ?? company.plan, trialEndsOn: company.trialEndsOn ?? '', suspended: company.suspended });
  const { busy, run, note } = useAction();
  return <Dialog title={company.name} onClose={onClose}><form onSubmit={submit(() => run(async () => { await call('PUT', `/platform/companies/${company.id}`, { ...form, trialEndsOn: form.trialEndsOn || null }); onClose(); }))}>
    <div className="pair"><Field label={w.t('set.plan')}><select value={form.plan} onChange={(e) => setForm({ ...form, plan: e.target.value as PlanName })}>{(['free', 'team', 'business'] as const).map((p) => <option key={p} value={p}>{w.t(`plan.${p}`)}</option>)}</select></Field><Field label={w.t('plat.trialEnd')}><input type="date" value={form.trialEndsOn} onChange={(e) => setForm({ ...form, trialEndsOn: e.target.value })} /></Field></div>
    <label className="tick"><input type="checkbox" checked={form.suspended} onChange={(e) => setForm({ ...form, suspended: e.target.checked })} />{w.t('plat.suspend')}</label>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

export function Platform() {
  const w = useWords();
  const list = useApi<CompanyRow[]>('/platform/companies');
  const [editing, setEditing] = useState<CompanyRow | null>(null);
  const today = new Date().toISOString().slice(0, 10);
  return <><Head title={w.t('nav.companies')} lead={w.t('plat.lead')} /><section className="card flush"><Loaded from={list}>{(rows) => <div className="scroll"><table className="cards"><thead><tr><th>{w.t('company.name')}</th><th>{w.t('set.plan')}</th><th className="num">{w.t('nav.documents')}</th><th className="num">{w.t('set.people')}</th><th className="num">{w.t('plan.files')}</th><th /></tr></thead>
    <tbody>{rows.map((c) => <tr key={c.id}><td className="main-cell"><b>{c.name}</b><small>{w.t('plat.since', { day: w.fullDay(c.since) })}</small></td>
      <td>{c.suspended ? <Tag tone="bad" icon={Ban}>{w.t('plat.suspended')}</Tag> : c.askedFor ? <Tag tone="warn" icon={BadgeCheck}>{w.t('plat.asks', { plan: w.t(`plan.${c.askedFor}`) })}</Tag> : c.trialEndsOn && c.trialEndsOn >= today ? <Tag tone="plain" icon={Clock}>{w.t('plat.trial', { day: w.day(c.trialEndsOn) })}</Tag> : w.t(`plan.${c.plan}`)}</td>
      <td className="num">{w.n(c.documents)}</td><td className="num">{w.n(c.users)}</td><td className="num">{size(w, c.fileBytes)}</td><td className="end"><button className="btn" onClick={() => setEditing(c)}>{w.t('common.edit')}</button></td></tr>)}</tbody></table></div>}</Loaded></section>
    {editing && <Edit company={editing} onClose={() => setEditing(null)} />}</>;
}
