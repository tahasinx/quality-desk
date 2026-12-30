import { Check, Copy, KeyRound, Trash2, UserPlus } from 'lucide-react';
import { useState } from 'react';
import { NavLink, useParams } from 'react-router';
import { call, useApi, type ApiKey, type Company, type Invite, type Plan, type Role, type UserRow } from '../api';
import { Dialog, Field, Head, Loaded, MoneyInput, submit, useAction, useMe, useWords } from '../ui';
import { CompanyFields } from './Account';

const roles: Role[] = ['owner', 'manager', 'technician', 'reporter'];
const tabs = ['people', 'plan', 'company', 'keys'] as const;

/** Shown once: only a hash of it is kept on the server. */
function Secret({ title, text, value, onClose }: { title: string; text: string; value: string; onClose: () => void }) {
  const w = useWords();
  const [copied, setCopied] = useState(false);
  return <Dialog title={title} onClose={onClose}><p className="soft">{text}</p><div className="secret"><input readOnly aria-label={title} value={value} onFocus={(e) => e.target.select()} /><button className="btn main" onClick={() => void navigator.clipboard.writeText(value).then(() => setCopied(true))}>{copied ? <Check /> : <Copy />}{w.t(copied ? 'common.copied' : 'common.copy')}</button></div><button className="btn" onClick={onClose}>{w.t('common.close')}</button></Dialog>;
}

function EditUser({ user, onClose }: { user: UserRow; onClose: () => void }) {
  const w = useWords();
  const [form, setForm] = useState({ name: user.name, role: user.role, hourlyRate: user.hourlyRate as number | null, active: user.active });
  const { busy, run, note } = useAction();
  return <Dialog title={user.email} onClose={onClose}><form onSubmit={submit(() => run(async () => { await call('PUT', `/users/${user.id}`, { ...form, hourlyRate: form.hourlyRate ?? 0 }); onClose(); }))}>
    <Field label={w.t('user.name')}><input required maxLength={80} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></Field>
    <div className="pair"><Field label={w.t('user.role')}><select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as Role })}>{roles.map((r) => <option key={r} value={r}>{w.t(`role.${r}`)}</option>)}</select></Field><Field label={w.t('user.rate')} hint={w.t('user.rateHint')}><MoneyInput value={form.hourlyRate} onChange={(hourlyRate) => setForm({ ...form, hourlyRate })} /></Field></div>
    <label className="tick"><input type="checkbox" checked={form.active} onChange={(e) => setForm({ ...form, active: e.target.checked })} />{w.t('user.active')}</label>
    <div className="actions"><button className="btn main" disabled={busy}>{w.t('common.save')}</button><button type="button" className="btn" onClick={onClose}>{w.t('common.cancel')}</button></div>{note}</form></Dialog>;
}

function People() {
  const w = useWords();
  const users = useApi<UserRow[]>('/users');
  const invites = useApi<Invite[]>('/invites');
  const [editing, setEditing] = useState<UserRow | null>(null);
  const [form, setForm] = useState({ email: '', role: 'technician' as Role });
  const [link, setLink] = useState('');
  const { busy, run, note } = useAction();
  return <><section className="card"><h2>{w.t('invite.title')}</h2><p className="soft">{w.t('invite.text')}</p>
      <form className="inline" onSubmit={submit(() => run(async () => { const made = await call<{ secret: string }>('POST', '/invites', form); setLink(`${location.origin}/invite/${made.secret}`); setForm({ ...form, email: '' }); }))}>
        <Field label={w.t('user.email')}><input type="email" required value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} /></Field><Field label={w.t('user.role')} hint={w.t(`role.${form.role}Hint` as 'role.ownerHint')}><select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as Role })}>{roles.map((r) => <option key={r} value={r}>{w.t(`role.${r}`)}</option>)}</select></Field>
        <button className="btn main" disabled={busy}><UserPlus />{w.t('invite.make')}</button>{note}</form>
      {invites.data && invites.data.length > 0 && <ul className="rows">{invites.data.map((i) => <li key={i.id}><div><b>{i.email}</b><small>{w.t('invite.open', { role: w.t(`role.${i.role}`), day: w.day(i.endsAt) })}</small></div><button className="btn quiet square" aria-label={`${w.t('common.remove')}: ${i.email}`} onClick={() => run(async () => { await call('DELETE', `/invites/${i.id}`); })}><Trash2 /></button></li>)}</ul>}</section>
    <section className="card flush"><Loaded from={users}>{(rows) => <div className="scroll"><table className="cards"><thead><tr><th>{w.t('user.name')}</th><th>{w.t('user.role')}</th><th className="num">{w.t('user.rate')}</th><th /></tr></thead><tbody>{rows.map((u) => <tr key={u.id} className={u.active ? '' : 'faded'}><td className="main-cell"><b>{u.name}</b><small>{u.email}</small></td><td>{u.active ? w.t(`role.${u.role}`) : w.t('user.blocked')}</td><td className="num">{u.hourlyRate ? w.money(u.hourlyRate) : '–'}</td><td className="end"><button className="btn" onClick={() => setEditing(u)}>{w.t('common.edit')}</button></td></tr>)}</tbody></table></div>}</Loaded></section>
    {editing && <EditUser user={editing} onClose={() => setEditing(null)} />}{link && <Secret title={w.t('invite.ready')} text={w.t('invite.readyText')} value={link} onClose={() => setLink('')} />}</>;
}

export const size = (w: ReturnType<typeof useWords>, bytes: number) => (bytes >= 1024 ** 3 ? `${w.n(bytes / 1024 ** 3)} GB` : `${w.n(bytes / 1024 ** 2)} MB`);
function PlanTab() {
  const w = useWords();
  const page = useApi<Plan>('/plan');
  const { busy, run, note } = useAction();
  return <Loaded from={page}>{(p) => {
    const now = p.plans.find((x) => x.name === p.now)!;
    const use: [string, number, number | null, (n: number) => string][] = [[w.t('nav.equipment'), p.assets, now.assets, w.n], [w.t('set.people'), p.users, now.users, w.n], [w.t('plan.files'), p.fileBytes, now.fileBytes, (n) => size(w, n)]];
    return <><section className="card"><h2>{p.trialDaysLeft !== null ? w.t('plan.trial', { n: p.trialDaysLeft }) : w.t('plan.current', { plan: w.t(`plan.${p.plan}`) })}</h2>{p.trialDaysLeft !== null && <p className="soft">{w.t('plan.trialText', { plan: w.t(`plan.${p.plan}`) })}</p>}
        <ul className="bars wide-bars">{use.map(([name, n, most, say]) => <li key={name}><span>{name}</span><span className="track"><i style={{ width: `${most ? Math.min(100, (n / most) * 100) : 4}%` }} /></span><b>{most ? w.t('plan.of', { n: say(n), most: say(most) }) : w.t('plan.noLimit', { n: say(n) })}</b></li>)}</ul></section>
      <div className="plans">{p.plans.map((x) => <section key={x.name} className={`card ${x.name === p.plan ? 'chosen' : ''}`}><h2>{w.t(`plan.${x.name}`)}</h2><ul><li><Check />{x.assets ? w.t('plan.assets', { n: x.assets }) : w.t('plan.assetsAll')}</li><li><Check />{x.users ? w.t('plan.users', { n: x.users }) : w.t('plan.usersAll')}</li><li><Check />{w.t('plan.space', { size: size(w, x.fileBytes) })}</li>{x.api && <li><Check />{w.t('plan.api')}</li>}</ul>
        {x.name === p.plan ? <b className="soft">{w.t('plan.yours')}</b> : p.askedFor === x.name ? <b className="soft">{w.t('plan.asked')}</b> : <button className="btn" disabled={busy} onClick={() => run(() => call('POST', '/plan', { plan: x.name }).then(() => undefined))}>{w.t('plan.ask')}</button>}</section>)}</div>
      <p className="soft">{w.t('plan.how')}</p>{note}</>;
  }}</Loaded>;
}

function CompanyTab({ onCompany, currencies }: { onCompany: (c: Company) => void; currencies: string[] }) {
  const w = useWords();
  const [form, setForm] = useState(useMe().company!);
  const { busy, run, note } = useAction();
  return <form className="card narrow" onSubmit={submit(() => run(async () => { onCompany(await call<Company>('PUT', '/company', form)); return w.t('common.saved'); }))}><Field label={w.t('company.name')}><input required maxLength={100} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} /></Field><CompanyFields value={form} onChange={setForm} currencies={currencies} /><p className="soft">{w.t('company.note')}</p><button className="btn main" disabled={busy}>{w.t('common.save')}</button>{note}</form>;
}

function Keys() {
  const w = useWords();
  const list = useApi<ApiKey[]>('/keys');
  const [name, setName] = useState('');
  const [secret, setSecret] = useState('');
  const { busy, run, note } = useAction();
  return <><section className="card"><h2>{w.t('key.title')}</h2><p className="soft">{w.t('key.text')}</p><pre className="code">{`curl ${location.origin}/api/v1/assets \\\n  -H "Authorization: Bearer ac_…"\n\ncurl ${location.origin}/api/v1/assets/CMP-01/meter \\\n  -H "Authorization: Bearer ac_…" \\\n  -H "Content-Type: application/json" -d '{"value": 40210}'`}</pre>
      <form className="inline" onSubmit={submit(() => run(async () => { setSecret((await call<{ secret: string }>('POST', '/keys', { name })).secret); setName(''); }))}><Field label={w.t('key.name')} hint={w.t('key.nameHint')}><input required maxLength={80} value={name} onChange={(e) => setName(e.target.value)} /></Field><button className="btn main" disabled={busy}><KeyRound />{w.t('key.make')}</button>{note}</form></section>
    <Loaded from={list}>{(rows) => rows.length === 0 ? <></> : <section className="card"><ul className="rows">{rows.map((k) => <li key={k.id} className={k.revoked ? 'faded' : ''}><div><b>{k.name}</b><small>{k.prefix}… {k.revoked ? w.t('key.revoked') : k.lastUsedAt ? w.t('key.used', { time: w.moment(k.lastUsedAt) }) : w.t('key.unused')}</small></div>{!k.revoked && <button className="btn danger" disabled={busy} onClick={() => run(async () => { await call('POST', `/keys/${k.id}/revoke`); })}>{w.t('key.revoke')}</button>}</li>)}</ul></section>}</Loaded>
    {secret && <Secret title={w.t('key.ready')} text={w.t('key.readyText')} value={secret} onClose={() => setSecret('')} />}</>;
}

export function Settings({ onCompany, currencies }: { onCompany: (c: Company) => void; currencies: string[] }) {
  const w = useWords();
  const wanted = useParams().tab;
  const tab = tabs.find((t) => t === wanted) ?? 'people';
  return <><Head title={w.t('nav.settings')} /><nav className="tabs links" aria-label={w.t('nav.settings')}>{tabs.map((t) => <NavLink key={t} to={`/settings/${t}`} className={t === tab ? 'on' : ''}>{w.t(`set.${t}`)}</NavLink>)}</nav>
    {tab === 'people' ? <People /> : tab === 'plan' ? <PlanTab /> : tab === 'company' ? <CompanyTab onCompany={onCompany} currencies={currencies} /> : <Keys />}</>;
}
