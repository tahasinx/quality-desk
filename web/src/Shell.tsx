import { ArrowLeft, Building2, ClipboardCheck, FileText, Gauge, House, KeyRound, LayoutList, LogOut, Menu, Plus, ScrollText, Settings2, ShieldCheck, TriangleAlert, type LucideIcon } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router';
import { useApi, type Overview, type Role } from './api';
import type { Key } from './messages';
import { ReportIssue } from './pages/Issues';
import { Preferences } from './Preferences';
import { useMe, useWords } from './ui';

export const Mark = () => <img className="mark" src="/icon.svg" alt="" width={34} height={34} />;
const everyone: Role[] = ['owner', 'quality', 'member', 'auditor'];
const links: { to: string; label: Key; icon: LucideIcon; roles: Role[] }[] = [
  { to: '/desk', label: 'nav.desk', icon: LayoutList, roles: everyone }, { to: '/documents', label: 'nav.documents', icon: FileText, roles: everyone }, { to: '/issues', label: 'nav.issues', icon: TriangleAlert, roles: everyone }, { to: '/audits', label: 'nav.audits', icon: ClipboardCheck, roles: everyone },
  { to: '/instruments', label: 'nav.instruments', icon: Gauge, roles: everyone }, { to: '/certificates', label: 'nav.certificates', icon: ShieldCheck, roles: everyone }, { to: '/record', label: 'nav.record', icon: ScrollText, roles: ['owner', 'quality', 'auditor'] }, { to: '/settings', label: 'nav.settings', icon: Settings2, roles: ['owner'] }, { to: '/platform', label: 'nav.companies', icon: Building2, roles: ['platform'] },
];

export function Shell({ signOut }: { signOut: () => void }) {
  const w = useWords();
  const me = useMe();
  const { pathname } = useLocation();
  const overview = useApi<Overview>(me.company && me.role !== 'auditor' ? '/overview' : null);
  const [open, setOpen] = useState(false);
  const [reporting, setReporting] = useState(false);
  useEffect(() => { setOpen(false); window.scrollTo(0, 0); }, [pathname]);
  const waiting = overview.data?.tasks.length ?? 0;
  return <div className="shell" data-open={open}><a className="skip" href="#main">{w.t('nav.skip')}</a><button className="scrim" tabIndex={-1} aria-label={w.t('nav.close')} onClick={() => setOpen(false)} />
    <aside className="side"><Link className="brand" to="/start"><Mark /><span><b>{me.company?.name ?? w.t('app.name')}</b>{me.company && <small>{w.t('app.name')}</small>}</span></Link>
      {me.company && me.role !== 'auditor' && <button className="btn main" onClick={() => setReporting(true)}><Plus />{w.t('issue.new')}</button>}
      <nav aria-label={w.t('nav.menu')}>{links.filter((l) => l.roles.includes(me.role)).map((l) => <NavLink key={l.to} to={l.to}><l.icon />{w.t(l.label)}{l.to === '/desk' && waiting > 0 && <span className="n">{w.n(waiting)}</span>}</NavLink>)}</nav>
      <div className="who"><b>{me.name}</b><small>{w.t(`role.${me.role}`)}</small><span className="who-links">{me.company && <Link to="/password"><KeyRound />{w.t('nav.password')}</Link>}<Link to="/"><House />{w.t('nav.site')}</Link><button onClick={signOut}><LogOut />{w.t('nav.signOut')}</button></span></div></aside>
    <div className="page"><header className="top"><button className="btn quiet square only-small" aria-label={w.t('nav.open')} aria-expanded={open} onClick={() => setOpen(true)}><Menu /></button><span className="gap" /><Preferences /></header><main id="main"><Outlet /></main></div>
    {reporting && <ReportIssue onClose={() => setReporting(false)} />}</div>;
}
export const Back = ({ to, children }: { to: string; children: React.ReactNode }) => <Link className="back" to={to}><ArrowLeft />{children}</Link>;
