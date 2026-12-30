import '@fontsource-variable/source-sans-3';
import '@fontsource-variable/source-serif-4';
import '@fontsource-variable/anek-bangla';
import './app.css';
import { StrictMode, useContext, useEffect, useMemo, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router';
import { call, type Me, type Role, type Status } from './api';
import type { Lang } from './messages';
import { InvitePage, Login, Password, SignUp } from './pages/Account';
import { AuditPage, Audits } from './pages/Audits';
import { Desk } from './pages/Desk';
import { DocumentPage, Documents } from './pages/Documents';
import { Certificates, InstrumentPage, Instruments } from './pages/Instruments';
import { IssuePage, Issues } from './pages/Issues';
import { Landing } from './pages/Landing';
import { Platform } from './pages/Platform';
import { RecordPage } from './pages/Record';
import { Settings } from './pages/Settings';
import { recall, remember } from './Preferences';
import { Shell } from './Shell';
import { AppContext, words } from './ui';

const home = (me: Me) => (me.role === 'platform' ? '/platform' : '/desk');
function Guard({ roles }: { roles: Role[] }) {
  const { me } = useContext(AppContext);
  return me && roles.includes(me.role) ? <Outlet /> : <Navigate to={me ? home(me) : '/login'} replace />;
}

function App() {
  const [lang, change] = useState<Lang>(() => (recall('lang') ?? (navigator.language.startsWith('bn') ? 'bn' : 'en')) === 'bn' ? 'bn' : 'en');
  const [me, setMe] = useState<Me | null>();
  const [status, setStatus] = useState<Status>({ demo: false, currencies: ['EUR'] });
  const w = useMemo(() => words(lang, me?.company), [lang, me]);
  const setLang = (l: Lang) => { remember('lang', l); change(l); };
  useEffect(() => { document.documentElement.lang = lang; document.title = w.t('app.name'); }, [lang, w]);
  useEffect(() => {
    call<Me | null>('GET', '/auth/me').then(setMe, () => setMe(null));
    call<Status>('GET', '/status').then(setStatus, () => undefined);
    const out = () => setMe(null);
    window.addEventListener('signed-out', out);
    return () => window.removeEventListener('signed-out', out);
  }, []);
  if (me === undefined) return null;
  const signOut = () => { void call('POST', '/auth/logout').catch(() => undefined).finally(() => setMe(null)); };
  return <AppContext value={{ w, me, setLang }}><Routes>
    <Route index element={<Landing />} />
    <Route path="login" element={me ? <Navigate to={home(me)} replace /> : <Login onDone={setMe} demo={status.demo} />} />
    <Route path="signup" element={me ? <Navigate to={home(me)} replace /> : <SignUp onDone={setMe} currencies={status.currencies} />} />
    <Route path="invite/:secret" element={<InvitePage onDone={setMe} />} />
    <Route path="start" element={<Navigate to={me ? home(me) : '/login'} replace />} />
    <Route element={me ? <Shell signOut={signOut} /> : <Navigate to="/login" replace />}>
      <Route element={<Guard roles={['owner', 'quality', 'member', 'auditor']} />}>
        <Route path="desk" element={<Desk />} /><Route path="documents" element={<Documents />} /><Route path="documents/:id" element={<DocumentPage demo={status.demo} />} /><Route path="issues" element={<Issues />} /><Route path="issues/:id" element={<IssuePage />} />
        <Route path="audits" element={<Audits />} /><Route path="audits/:id" element={<AuditPage />} /><Route path="instruments" element={<Instruments />} /><Route path="instruments/:id" element={<InstrumentPage />} /><Route path="certificates" element={<Certificates />} /><Route path="password" element={<Password />} />
      </Route>
      <Route element={<Guard roles={['owner', 'quality', 'auditor']} />}><Route path="record" element={<RecordPage />} /></Route>
      <Route element={<Guard roles={['owner']} />}><Route path="settings/:tab?" element={<Settings onCompany={(company) => me && setMe({ ...me, company })} currencies={status.currencies} />} /></Route>
      <Route element={<Guard roles={['platform']} />}><Route path="platform" element={<Platform />} /></Route>
    </Route>
    <Route path="*" element={<Navigate to="/" replace />} />
  </Routes></AppContext>;
}

const theme = recall('theme');
if (theme === 'light' || theme === 'dark') document.documentElement.dataset.theme = theme;
createRoot(document.getElementById('root')!).render(<StrictMode><BrowserRouter><App /></BrowserRouter></StrictMode>);
