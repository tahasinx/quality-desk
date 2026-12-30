import { ArrowRight, Building2, ClipboardCheck, FileText, Gauge, Languages, LayoutDashboard, Link2, PenLine, ScrollText, ShieldCheck, TriangleAlert, type LucideIcon } from 'lucide-react';
import { useContext } from 'react';
import { Link } from 'react-router';
import type { Key } from '../messages';
import { Preferences } from '../Preferences';
import { Mark } from '../Shell';
import { Stamp } from '../Stamp';
import { AppContext, useWords } from '../ui';

const steps: [Key, Key][] = [['land.s1', 'land.s1Text'], ['land.s2', 'land.s2Text'], ['land.s3', 'land.s3Text'], ['land.s4', 'land.s4Text']];
const parts: [LucideIcon, Key, Key][] = [[FileText, 'land.p1', 'land.p1Text'], [TriangleAlert, 'land.p2', 'land.p2Text'], [ClipboardCheck, 'land.p3', 'land.p3Text'], [Gauge, 'land.p4', 'land.p4Text'], [ShieldCheck, 'land.p5', 'land.p5Text'], [Building2, 'land.p6', 'land.p6Text']];

const PLANS = { documents: [20, 300], users: [5, 30], files: [50, 1, 10] } as const;

function Shot({ name, alt }: { name: string; alt: string }) {
  const { lang } = useWords();
  return <>{(['light', 'dark'] as const).map((mode) => <img key={mode} className={`shot in-${mode}`} src={`/shots/${name}-${lang}-${mode}.webp`} alt={alt} width={1360} height={850} />)}</>;
}
/** A page as it hangs on the wall, with the stamp that makes it valid. */
export function StampedPage() {
  const w = useWords();
  return <div className="pinned" aria-hidden="true"><small>WI-012</small><b>{w.t('land.paper')}</b><p>{w.t('land.paper1')}</p><p>{w.t('land.paper2')}</p><p>{w.t('land.paper3')}</p><Stamp status="effective" version="4.0" on="2026-11-02" /></div>;
}

export function Landing() {
  const { w, me } = useContext(AppContext);
  const enter = me ? '/start' : '/login';
  return <div className="land">
    <header className="wrap land-top"><Link className="brand" to="/"><Mark /><b>{w.t('app.name')}</b></Link><nav aria-label={w.t('land.sections')}><a href="#how">{w.t('land.how')}</a><a href="#parts">{w.t('land.parts')}</a><a href="#plans">{w.t('land.plans')}</a></nav><Preferences /><Link className="btn main" to={enter}>{w.t(me ? 'land.app' : 'login.submit')}</Link></header>
    <main>
      <div className="wrap hero"><div><h1>{w.t('land.title')}</h1><p>{w.t('land.lead')}</p><div className="actions"><Link className="btn main big" to={me ? '/start' : '/signup'}>{w.t(me ? 'land.app' : 'land.try')}<ArrowRight /></Link>{!me && <Link className="btn big" to="/login"><LayoutDashboard />{w.t('land.demo')}</Link>}</div><p className="fine">{w.t('land.fine')}</p></div><StampedPage /></div>
      <div className="wrap"><Shot name="desk" alt={w.t('land.shot')} /></div>
      <section className="wrap part" id="how"><h2>{w.t('land.howTitle')}</h2><ol className="steps">{steps.map(([t, d]) => <li key={t}><h3>{w.t(t)}</h3><p>{w.t(d)}</p></li>)}</ol></section>
      <section className="wrap part" id="parts"><h2>{w.t('land.partsTitle')}</h2><div className="mods">{parts.map(([Icon, t, d]) => <div key={t}><Icon /><h3>{w.t(t)}</h3><p>{w.t(d)}</p></div>)}</div></section>
      <section className="wrap part duo"><div><h2>{w.t('land.proofTitle')}</h2><p>{w.t('land.proofText')}</p><ul><li><Link2 />{w.t('land.proof1')}</li><li><PenLine />{w.t('land.proof2')}</li><li><ScrollText />{w.t('land.proof3')}</li><li><Languages />{w.t('land.proof4')}</li></ul></div><Shot name="document" alt={w.t('land.shot2')} /></section>
      <section className="wrap part" id="plans"><h2>{w.t('land.plansTitle')}</h2><p className="soft">{w.t('land.plansText')}</p><div className="scroll"><table><thead><tr><th /><th>{w.t('plan.free')}</th><th>{w.t('plan.team')}</th><th>{w.t('plan.business')}</th></tr></thead><tbody>
        <tr><td>{w.t('nav.documents')}</td><td>{w.n(PLANS.documents[0])}</td><td>{w.n(PLANS.documents[1])}</td><td>{w.t('land.any')}</td></tr><tr><td>{w.t('set.people')}</td><td>{w.n(PLANS.users[0])}</td><td>{w.n(PLANS.users[1])}</td><td>{w.t('land.any')}</td></tr><tr><td>{w.t('plan.files')}</td>{PLANS.files.map((f, i) => <td key={f}>{w.n(f)} {i ? 'GB' : 'MB'}</td>)}</tr><tr><td>{w.t('set.keys')}</td><td>–</td><td>–</td><td>{w.t('land.yes')}</td></tr></tbody></table></div></section>
      <div className="last"><div className="wrap"><h2>{w.t('land.last')}</h2><Link className="btn big" to={me ? '/start' : '/signup'}>{w.t(me ? 'land.app' : 'land.try')}<ArrowRight /></Link></div></div>
    </main>
    <footer className="wrap soft">{w.t('land.invented')}</footer>
  </div>;
}
