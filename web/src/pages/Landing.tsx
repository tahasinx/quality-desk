import { ArrowRight, Building2, CalendarClock, ChartNoAxesColumn, CloudOff, Languages, LayoutDashboard, Package, QrCode, ShieldCheck, Smartphone, type LucideIcon } from 'lucide-react';
import { useContext } from 'react';
import { Link } from 'react-router';
import type { Key } from '../messages';
import { Preferences } from '../Preferences';
import { Mark } from '../Shell';
import { HangTag } from '../Tag';
import { AppContext, useWords } from '../ui';

const steps: [Key, Key][] = [['land.s1', 'land.s1Text'], ['land.s2', 'land.s2Text'], ['land.s3', 'land.s3Text'], ['land.s4', 'land.s4Text']];
const parts: [LucideIcon, Key, Key][] = [[QrCode, 'land.p1', 'land.p1Text'], [CalendarClock, 'land.p2', 'land.p2Text'], [Smartphone, 'land.p3', 'land.p3Text'], [Package, 'land.p4', 'land.p4Text'], [ChartNoAxesColumn, 'land.p5', 'land.p5Text'], [Building2, 'land.p6', 'land.p6Text']];

function Shot({ name, alt }: { name: string; alt: string }) {
  const { lang } = useWords();
  return <>{(['light', 'dark'] as const).map((mode) => <img key={mode} className={`shot in-${mode}`} src={`/shots/${name}-${lang}-${mode}.webp`} alt={alt} width={1360} height={850} />)}</>;
}

export function Landing() {
  const { w, me } = useContext(AppContext);
  const enter = me ? '/start' : '/login';
  return <div className="land">
    <header className="wrap land-top"><Link className="brand" to="/"><Mark /><b>{w.t('app.name')}</b></Link><nav aria-label={w.t('land.sections')}><a href="#how">{w.t('land.how')}</a><a href="#parts">{w.t('land.parts')}</a><a href="#plans">{w.t('land.plans')}</a></nav><Preferences /><Link className="btn main" to={enter}>{w.t(me ? 'land.app' : 'login.submit')}</Link></header>
    <main>
      <div className="wrap hero"><div><h1>{w.t('land.title')}</h1><p>{w.t('land.lead')}</p><div className="actions"><Link className="btn main big" to={me ? '/start' : '/signup'}>{w.t(me ? 'land.app' : 'land.try')}<ArrowRight /></Link>{!me && <Link className="btn big" to="/login"><LayoutDashboard />{w.t('land.demo')}</Link>}</div><p className="fine">{w.t('land.fine')}</p></div>
        <div className="rail" aria-hidden="true"><HangTag code="FIL-01" large /><HangTag code="CMP-02" state="down" large /><HangTag code="CHL-01" large /></div></div>
      <div className="wrap"><Shot name="overview" alt={w.t('land.shot')} /></div>
      <section className="wrap part" id="how"><h2>{w.t('land.howTitle')}</h2><ol className="steps">{steps.map(([t, d]) => <li key={t}><h3>{w.t(t)}</h3><p>{w.t(d)}</p></li>)}</ol></section>
      <section className="wrap part" id="parts"><h2>{w.t('land.partsTitle')}</h2><div className="mods">{parts.map(([Icon, t, d]) => <div key={t}><Icon /><h3>{w.t(t)}</h3><p>{w.t(d)}</p></div>)}</div></section>
      <section className="wrap part duo"><div><h2>{w.t('land.phoneTitle')}</h2><p>{w.t('land.phoneText')}</p><ul><li><CloudOff />{w.t('land.phone1')}</li><li><Languages />{w.t('land.phone2')}</li><li><ShieldCheck />{w.t('land.phone3')}</li></ul></div><Shot name="equipment" alt={w.t('land.shot2')} /></section>
      <section className="wrap part" id="plans"><h2>{w.t('land.plansTitle')}</h2><p className="soft">{w.t('land.plansText')}</p><div className="scroll"><table><thead><tr><th /><th>{w.t('plan.free')}</th><th>{w.t('plan.team')}</th><th>{w.t('plan.business')}</th></tr></thead><tbody>
        <tr><td>{w.t('nav.equipment')}</td><td>{w.n(10)}</td><td>{w.n(100)}</td><td>{w.t('land.any')}</td></tr><tr><td>{w.t('set.people')}</td><td>{w.n(3)}</td><td>{w.n(15)}</td><td>{w.t('land.any')}</td></tr><tr><td>{w.t('plan.files')}</td><td>{w.n(50)} MB</td><td>{w.n(1)} GB</td><td>{w.n(10)} GB</td></tr><tr><td>{w.t('set.keys')}</td><td>–</td><td>–</td><td>{w.t('land.yes')}</td></tr></tbody></table></div></section>
      <div className="last"><div className="wrap"><h2>{w.t('land.last')}</h2><Link className="btn big" to={me ? '/start' : '/signup'}>{w.t(me ? 'land.app' : 'land.try')}<ArrowRight /></Link></div></div>
    </main>
    <footer className="wrap soft">{w.t('land.invented')}</footer>
  </div>;
}
