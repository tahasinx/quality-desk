import '@fontsource/barlow/latin-400.css';
import '@fontsource/barlow/latin-500.css';
import '@fontsource/barlow/latin-600.css';
import '@fontsource/barlow/latin-700.css';
import '@fontsource/barlow/latin-ext-400.css';
import '@fontsource/barlow/latin-ext-600.css';
import '@fontsource-variable/anek-bangla';
import './app.css';
import { StrictMode, useContext, useEffect, useMemo, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router';
import { ApiError, call, type Me, type Role, type Status } from './api';
import type { Lang } from './messages';
import { InvitePage, Login, Password, SignUp } from './pages/Account';
import { ActivityPage } from './pages/Activity';
import { AssetPage, Labels } from './pages/Asset';
import { Equipment } from './pages/Equipment';
import { Faults } from './pages/Faults';
import { Job } from './pages/Job';
import { Jobs } from './pages/Jobs';
import { LabelPage } from './pages/Label';
import { Landing } from './pages/Landing';
import { OverviewPage } from './pages/Overview';
import { PartPage, Parts } from './pages/Parts';
import { Platform } from './pages/Platform';
import { Reports } from './pages/Reports';
import { Schedules } from './pages/Schedules';
import { Settings } from './pages/Settings';
import { WorkList } from './pages/Work';
import { recall, remember } from './Preferences';
import { Shell } from './Shell';
import { AppContext, words } from './ui';

const home = (me: Me) => ({ owner: '/overview', manager: '/overview', technician: '/jobs', reporter: '/faults', platform: '/platform' })[me.role];

function Guard({ roles }: { roles: Role[] }) {
  const { me } = useContext(AppContext);
  return me && roles.includes(me.role) ? <Outlet /> : <Navigate to={me ? home(me) : '/login'} replace />;
}

function App() {
  const [lang, change] = useState<Lang>(() => (recall('lang') ?? (navigator.language.startsWith('bn') ? 'bn' : 'en')) === 'bn' ? 'bn' : 'en');
  const [me, keep] = useState<Me | null>();
  const [status, setStatus] = useState<Status>({ demo: false, currencies: ['EUR'] });
  // Remembered on the device, so that the app still opens when there is no network.
  const setMe = (m: Me | null) => { remember('me', JSON.stringify(m)); keep(m); };
  const w = useMemo(() => words(lang, me?.company), [lang, me]);
  const setLang = (l: Lang) => { remember('lang', l); change(l); };
  useEffect(() => { document.documentElement.lang = lang; document.title = w.t('app.name'); }, [lang, w]);
  useEffect(() => {
    call<Me | null>('GET', '/auth/me').then(setMe, (e: ApiError) => {
      if (e.code !== 'network') return setMe(null);
      try { keep(JSON.parse(recall('me') ?? 'null') as Me | null); } catch { keep(null); }
    });
    call<Status>('GET', '/status').then(setStatus, () => undefined);
    const out = () => setMe(null);
    window.addEventListener('signed-out', out);
    return () => window.removeEventListener('signed-out', out);
  }, []);
  if (me === undefined) return null;
  const signOut = () => { void call('POST', '/auth/logout').catch(() => undefined).finally(() => setMe(null)); };
  return <AppContext value={{ w, me, setLang }}>
    <Routes>
      <Route index element={<Landing />} />
      <Route path="login" element={me ? <Navigate to={home(me)} replace /> : <Login onDone={setMe} demo={status.demo} />} />
      <Route path="signup" element={me ? <Navigate to={home(me)} replace /> : <SignUp onDone={setMe} currencies={status.currencies} />} />
      <Route path="invite/:secret" element={<InvitePage onDone={setMe} />} />
      <Route path="l/:token" element={<LabelPage />} />
      <Route path="start" element={<Navigate to={me ? home(me) : '/login'} replace />} />
      <Route element={me ? <Shell signOut={signOut} /> : <Navigate to="/login" replace />}>
        <Route path="password" element={<Password />} />
        <Route element={<Guard roles={['owner', 'manager', 'technician', 'reporter']} />}><Route path="faults" element={<Faults />} /></Route>
        <Route element={<Guard roles={['owner', 'manager', 'technician']} />}>
          <Route path="overview" element={<OverviewPage />} />
          <Route path="jobs" element={<Jobs />} />
          <Route path="jobs/:id" element={<Job />} />
          <Route path="equipment" element={<Equipment />} />
          <Route path="equipment/:id" element={<AssetPage />} />
          <Route path="work" element={<WorkList />} />
          <Route path="schedules" element={<Schedules />} />
          <Route path="parts" element={<Parts />} />
          <Route path="parts/:id" element={<PartPage />} />
        </Route>
        <Route element={<Guard roles={['owner', 'manager']} />}>
          <Route path="labels" element={<Labels />} />
          <Route path="reports" element={<Reports />} />
          <Route path="activity" element={<ActivityPage />} />
        </Route>
        <Route element={<Guard roles={['owner']} />}><Route path="settings/:tab?" element={<Settings onCompany={(company) => me && setMe({ ...me, company })} currencies={status.currencies} />} /></Route>
        <Route element={<Guard roles={['platform']} />}><Route path="platform" element={<Platform />} /></Route>
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  </AppContext>;
}

const theme = recall('theme');
if (theme === 'light' || theme === 'dark') document.documentElement.dataset.theme = theme;
createRoot(document.getElementById('root')!).render(<StrictMode><BrowserRouter><App /></BrowserRouter></StrictMode>);
if ('serviceWorker' in navigator && import.meta.env.PROD) void navigator.serviceWorker.register('/sw.js').catch(() => undefined);
