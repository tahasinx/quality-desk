import { Building2, ChartNoAxesColumn, ChevronsUpDown, ClipboardList, Cog, CalendarClock, CloudOff, History, House, KeyRound, LayoutDashboard, LogOut, Menu, Package, PanelLeft, QrCode, Settings2, Smartphone, TriangleAlert, UserRound, type LucideIcon } from 'lucide-react';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router';
import { useApi, type Overview, type Role } from './api';
import { Camera } from './Camera';
import type { Key } from './messages';
import { useOnline, useSync, useWaiting } from './offline';
import { Preferences, recall, remember } from './Preferences';
import { useMe, useWords } from './ui';

export const Mark = () => <span className="mark" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M8.5 3.5h7.2L20 8.2V20a1.3 1.3 0 0 1-1.3 1.3H5.3A1.3 1.3 0 0 1 4 20V8.2z" fill="currentColor" /><circle cx="12" cy="8" r="1.5" className="hole" /><path d="M8 15l2.8 2.8L16.3 12" className="cut" /></svg></span>;

type Item = { to: string; label: Key; icon: LucideIcon; roles: Role[]; count?: (o: Overview) => number };
const lead: Role[] = ['owner', 'manager'];
const crew: Role[] = [...lead, 'technician'];
const groups: { title: Key; items: Item[] }[] = [
  { title: 'nav.today', items: [
    { to: '/overview', label: 'nav.overview', icon: LayoutDashboard, roles: crew },
    { to: '/jobs', label: 'nav.jobs', icon: Smartphone, roles: crew, count: (o) => o.mine },
    { to: '/faults', label: 'nav.faults', icon: TriangleAlert, roles: [...crew, 'reporter'], count: (o) => o.newFaults }] },
  { title: 'nav.maintenance', items: [
    { to: '/equipment', label: 'nav.equipment', icon: Cog, roles: crew, count: (o) => o.down },
    { to: '/work', label: 'nav.work', icon: ClipboardList, roles: crew, count: (o) => o.overdue },
    { to: '/schedules', label: 'nav.schedules', icon: CalendarClock, roles: crew },
    { to: '/parts', label: 'nav.parts', icon: Package, roles: crew, count: (o) => o.lowParts }] },
  { title: 'nav.office', items: [
    { to: '/reports', label: 'nav.reports', icon: ChartNoAxesColumn, roles: lead },
    { to: '/activity', label: 'nav.activity', icon: History, roles: lead },
    { to: '/settings', label: 'nav.settings', icon: Settings2, roles: ['owner'] }] },
  { title: 'nav.service', items: [{ to: '/platform', label: 'nav.companies', icon: Building2, roles: ['platform'] }] },
];

function AccountMenu({ signOut, children }: { signOut: () => void; children: ReactNode }) {
  const w = useWords();
  const me = useMe();
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return;
    const away = (e: Event) => { if (!box.current?.contains(e.target as Node)) setOpen(false); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { setOpen(false); box.current?.querySelector('button')?.focus(); } };
    document.addEventListener('pointerdown', away); document.addEventListener('keydown', key);
    return () => { document.removeEventListener('pointerdown', away); document.removeEventListener('keydown', key); };
  }, [open]);
  return <div ref={box} className="me">
    <button className="who" aria-expanded={open} aria-label={w.t('nav.account', { name: me.name })} onClick={() => setOpen(!open)}>{children}</button>
    {open && <div className="pop"><Link to="/"><House />{w.t('nav.site')}</Link>{me.company && <Link to="/password" onClick={() => setOpen(false)}><KeyRound />{w.t('nav.password')}</Link>}<button onClick={signOut}><LogOut />{w.t('nav.signOut')}</button></div>}
  </div>;
}

export function Shell({ signOut }: { signOut: () => void }) {
  const w = useWords();
  const me = useMe();
  const go = useNavigate();
  const { pathname } = useLocation();
  const overview = useApi<Overview>(crew.includes(me.role) ? '/overview' : null);
  const [slim, setSlim] = useState(() => recall('slim') === 'true');
  const [open, setOpen] = useState(false);
  const [scanning, setScanning] = useState(false);
  const online = useOnline();
  useSync(me);
  const unsent = useWaiting(me).length;
  useEffect(() => { setOpen(false); window.scrollTo(0, 0); }, [pathname]);
  useEffect(() => {
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('keydown', key);
    return () => document.removeEventListener('keydown', key);
  }, []);
  const scanned = (code: string) => { setScanning(false); const token = /\/l\/([\w-]+)$/.exec(code)?.[1]; void go(`/l/${token ?? 'unknown'}`); };
  return <div className="shell" data-slim={slim} data-open={open}>
    <a className="skip" href="#main">{w.t('nav.skip')}</a>
    <button className="scrim" tabIndex={-1} aria-label={w.t('nav.close')} onClick={() => setOpen(false)} />
    <aside className="side">
      <Link className="brand" to="/start" aria-label={w.t('app.name')}><Mark /><span className="brand-text"><b>{me.company?.name ?? w.t('app.name')}</b>{me.company && <small>{w.t('app.name')}</small>}</span></Link>
      <nav aria-label={w.t('nav.menu')}>{groups.map((g) => ({ ...g, items: g.items.filter((i) => i.roles.includes(me.role)) })).filter((g) => g.items.length > 0).map((g) => <div key={g.title} className="group"><p>{w.t(g.title)}</p>
        {g.items.map((i) => {
          const n = i.to === '/jobs' && unsent > 0 ? unsent : overview.data && i.count ? i.count(overview.data) : 0;
          return <NavLink key={i.to} to={i.to} title={slim ? w.t(i.label) : undefined}><i.icon /><span className="label">{w.t(i.label)}</span>{n > 0 && <span className="n">{w.n(n)}</span>}</NavLink>;
        })}</div>)}</nav>
      <AccountMenu signOut={signOut}><span className="face" aria-hidden="true"><UserRound /></span><span className="label"><b>{me.name}</b><small>{w.t(`role.${me.role}`)}</small></span><ChevronsUpDown className="more" /></AccountMenu>
    </aside>
    <div className="page">
      <header className="top">
        <button className="btn quiet square only-small" aria-label={w.t('nav.open')} aria-expanded={open} onClick={() => setOpen(true)}><Menu /></button>
        <button className="btn quiet square only-wide" aria-label={w.t(slim ? 'nav.widen' : 'nav.narrow')} onClick={() => { remember('slim', String(!slim)); setSlim(!slim); }}><PanelLeft /></button>
        {me.company && <button className="btn" onClick={() => setScanning(true)}><QrCode />{w.t('nav.scan')}</button>}
        {!online && <span className="tag warn"><CloudOff />{w.t('offline.now')}</span>}
        <span className="gap" /><Preferences />
      </header>
      <main id="main"><Outlet /></main>
    </div>
    {scanning && <Camera onCode={scanned} onClose={() => setScanning(false)} />}
  </div>;
}
