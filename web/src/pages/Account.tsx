import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { call, useApi, type Me, type Role } from '../api';
import type { Key } from '../messages';
import { Preferences } from '../Preferences';
import { Mark } from '../Shell';
import { HangTag } from '../Tag';
import { Field, Head, Loaded, submit, useAction, useWords } from '../ui';

const demo: [Key, string][] = [['role.owner', 'owner@rupsha.demo'], ['role.manager', 'manager@rupsha.demo'], ['role.technician', 'technician@rupsha.demo'], ['role.reporter', 'reporter@rupsha.demo'], ['demo.other', 'owner@fjell.demo'], ['role.platform', 'service@assetcare.demo']];

function Entry({ children, foot }: { children: React.ReactNode; foot?: React.ReactNode }) {
  const w = useWords();
  return <main className="login">
    <section className="entry"><div className="between"><Link className="brand" to="/"><Mark /><b>{w.t('app.name')}</b></Link><div className="actions tight"><Preferences /></div></div><div className="entry-body">{children}</div>{foot ?? <span />}</section>
    <section className="story" aria-hidden="true"><div className="rail">{(['CMP-01', 'FIL-02', 'CMP-02', 'CHL-01'] as const).map((c) => <HangTag key={c} code={c} state={c === 'CMP-02' ? 'down' : 'running'} large />)}</div><div><h2>{w.t('login.title')}</h2><p>{w.t('login.lead')}</p></div></section>
  </main>;
}

export function Login({ onDone, demo: isDemo }: { onDone: (me: Me) => void; demo: boolean }) {
  const w = useWords();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const { busy, run, note } = useAction();
  const enter = (mail: string, word: string) => run(async () => onDone(await call<Me>('POST', '/auth/login', { email: mail, password: word })));
  return <Entry foot={isDemo && <p className="soft">{w.t('land.invented')}</p>}>
    <h1>{w.t('login.heading')}</h1>
    <form onSubmit={submit(() => enter(email, password))}>
      <Field label={w.t('user.email')}><input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} /></Field>
      <Field label={w.t('user.password')}><input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
      <button className="btn main" disabled={busy}>{w.t('login.submit')}</button>{note}
    </form>
    <p className="soft">{w.t('login.new')} <Link to="/signup">{w.t('signup.submit')}</Link></p>
    {isDemo && <><p className="or">{w.t('login.demo')}</p><div className="choices">{demo.map(([key, mail]) => <button key={mail} className="btn" disabled={busy} onClick={() => enter(mail, 'asset-care-demo')}>{w.t(key)}</button>)}</div></>}
  </Entry>;
}

const zones = (() => { try { return Intl.supportedValuesOf('timeZone'); } catch { return ['UTC']; } })();
export function CompanyFields<T extends { currency: string; timeZone: string }>({ value, onChange, currencies }: { value: T; onChange: (v: T) => void; currencies: string[] }) {
  const w = useWords();
  return <div className="pair">
    <Field label={w.t('company.currency')}><select value={value.currency} onChange={(e) => onChange({ ...value, currency: e.target.value })}>{currencies.map((c) => <option key={c}>{c}</option>)}</select></Field>
    <Field label={w.t('company.zone')}><select value={value.timeZone} onChange={(e) => onChange({ ...value, timeZone: e.target.value })}>{[...new Set([value.timeZone, ...zones])].map((z) => <option key={z}>{z}</option>)}</select></Field>
  </div>;
}

export function SignUp({ onDone, currencies }: { onDone: (me: Me) => void; currencies: string[] }) {
  const w = useWords();
  const here = Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
  const [form, setForm] = useState({ company: '', name: '', email: '', password: '', currency: here === 'Asia/Dhaka' ? 'BDT' : 'EUR', timeZone: here });
  const { busy, run, note } = useAction();
  const text = (key: 'company' | 'name' | 'email' | 'password') => ({ required: true, value: form[key], onChange: (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value }) });
  return <Entry>
    <div><h1>{w.t('signup.heading')}</h1><p className="soft">{w.t('signup.lead')}</p></div>
    <form onSubmit={submit(() => run(async () => onDone(await call<Me>('POST', '/signup', form))))}>
      <Field label={w.t('company.name')}><input autoComplete="organization" {...text('company')} /></Field>
      <CompanyFields value={form} onChange={setForm} currencies={currencies} />
      <Field label={w.t('user.yourName')}><input autoComplete="name" {...text('name')} /></Field>
      <Field label={w.t('user.email')}><input type="email" autoComplete="username" {...text('email')} /></Field>
      <Field label={w.t('user.password')} hint={w.t('user.passwordHint')}><input type="password" autoComplete="new-password" minLength={10} {...text('password')} /></Field>
      <button className="btn main" disabled={busy}>{w.t('signup.submit')}</button>{note}
    </form>
    <p className="soft">{w.t('signup.have')} <Link to="/login">{w.t('login.submit')}</Link></p>
  </Entry>;
}

export function InvitePage({ onDone }: { onDone: (me: Me) => void }) {
  const w = useWords();
  const go = useNavigate();
  const { secret } = useParams();
  const invite = useApi<{ company: string; email: string; role: Role }>(`/invites/${secret}`);
  const [name, setName] = useState('');
  const [password, setPassword] = useState('');
  const { busy, run, note } = useAction();
  return <Entry><Loaded from={invite}>{(i) => <>
    <div><h1>{w.t('invite.heading', { company: i.company })}</h1><p className="soft">{w.t('invite.lead', { email: i.email, role: w.t(`role.${i.role}`) })}</p></div>
    <form onSubmit={submit(() => run(async () => { onDone(await call<Me>('POST', `/invites/${secret}`, { name, password })); void go('/start'); }))}>
      <Field label={w.t('user.yourName')}><input autoComplete="name" required value={name} onChange={(e) => setName(e.target.value)} /></Field>
      <Field label={w.t('user.password')} hint={w.t('user.passwordHint')}><input type="password" autoComplete="new-password" minLength={10} required value={password} onChange={(e) => setPassword(e.target.value)} /></Field>
      <button className="btn main" disabled={busy}>{w.t('invite.submit')}</button>{note}
    </form></>}</Loaded></Entry>;
}

export function Password() {
  const w = useWords();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const { busy, run, note } = useAction();
  return <><Head title={w.t('nav.password')} lead={w.t('password.lead')} />
    <form className="card narrow" onSubmit={submit(() => run(async () => { await call('POST', '/auth/password', { current, next }); setCurrent(''); setNext(''); return w.t('common.saved'); }))}>
      <Field label={w.t('password.current')}><input type="password" autoComplete="current-password" required value={current} onChange={(e) => setCurrent(e.target.value)} /></Field>
      <Field label={w.t('password.next')} hint={w.t('user.passwordHint')}><input type="password" autoComplete="new-password" minLength={10} required value={next} onChange={(e) => setNext(e.target.value)} /></Field>
      <button className="btn main" disabled={busy}>{w.t('common.save')}</button>{note}
    </form></>;
}
