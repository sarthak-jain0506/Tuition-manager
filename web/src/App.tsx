import { createContext, useContext, useEffect, useState } from 'react';
import { get, onOutboxChange, post, put, setToken, getToken, type Me } from './api';
import { LangContext, translate, useT, type Lang } from './i18n';
import { onServerNotify, startSync, stopSync, useSyncState } from './sync';
import Home from './pages/Home';
import Students from './pages/Students';
import Fees from './pages/Fees';
import AttendancePage from './pages/Attendance';
import SettingsPage from './pages/Settings';
import { Icon } from './Icon';

export type Tab = 'home' | 'students' | 'fees' | 'attendance' | 'settings';

export const AppContext = createContext<{ me: Me; go: (t: Tab) => void; toast: (s: string) => void }>(null!);
export const useApp = () => useContext(AppContext);

export default function App() {
  const [lang, setLangState] = useState<Lang>(() => (localStorage.getItem('td.lang') as Lang) || 'hi');
  const [me, setMe] = useState<Me | null>(null);
  const [loggedIn, setLoggedIn] = useState(!!getToken());

  const setLang = (l: Lang) => {
    setLangState(l);
    try { localStorage.setItem('td.lang', l); } catch { /* ignore */ }
    document.documentElement.lang = l;
    if (getToken()) void put('/api/me/language', { language: l }).catch(() => {});
  };

  useEffect(() => {
    const out = () => { setLoggedIn(false); setMe(null); void stopSync(); };
    window.addEventListener('td:logout', out);
    return () => window.removeEventListener('td:logout', out);
  }, []);

  useEffect(() => {
    if (!loggedIn) return;
    get<Me>('/api/me').then((m) => {
      setMe(m);
      setLangState(m.language);
      document.documentElement.lang = m.language;
    }).catch(() => { /* offline: keep going with cached language */ });
    void startSync();
  }, [loggedIn]);

  return (
    <LangContext.Provider value={{ lang, setLang }}>
      {!loggedIn ? <Login onDone={() => setLoggedIn(true)} />
        : me ? <Shell me={me} /> : <div className="empty">…</div>}
    </LangContext.Provider>
  );
}

function Shell({ me }: { me: Me }) {
  const { t } = useT();
  const [tab, setTab] = useState<Tab>('home');
  const [toastText, setToastText] = useState<string | null>(null);

  const toast = (s: string) => {
    setToastText(s);
    setTimeout(() => setToastText(null), 3500);
  };

  useEffect(() => onServerNotify((n) => toast(`${n.title}: ${n.body}`)), []);

  const tabs: { id: Tab; icon: Parameters<typeof Icon>[0]['name'] }[] = [
    { id: 'home', icon: 'home' }, { id: 'students', icon: 'users' }, { id: 'fees', icon: 'rupee' },
    { id: 'attendance', icon: 'calendar' }, { id: 'settings', icon: 'gear' },
  ];

  return (
    <AppContext.Provider value={{ me, go: setTab, toast }}>
      <div className="app">
        <main className="main">
          {tab === 'home' && <Home />}
          {tab === 'students' && <Students />}
          {tab === 'fees' && <Fees />}
          {tab === 'attendance' && <AttendancePage />}
          {tab === 'settings' && <SettingsPage />}
        </main>
        <nav className="nav">
          {tabs.map((x) => (
            <button key={x.id} className={tab === x.id ? 'on' : ''} onClick={() => setTab(x.id)}>
              <Icon name={x.icon} />{t(x.id)}
            </button>
          ))}
        </nav>
        {toastText && <div className="toast" role="status">{toastText}</div>}
      </div>
    </AppContext.Provider>
  );
}

/** Small status label: "Synced", "Connecting…" or "Offline · 2 changes waiting". */
export function SyncBadge() {
  const { t } = useT();
  const s = useSyncState();
  const [waiting, setWaiting] = useState(0);
  useEffect(() => onOutboxChange(setWaiting), []);
  if (waiting > 0) return <span className="sync off">{t('waiting', { n: waiting })}</span>;
  if (s === 'connected') return <span className="sync">● {t('synced')}</span>;
  return <span className="sync off">{s === 'connecting' ? t('syncing') : t('offline')}</span>;
}

export function LangButton() {
  const { lang, setLang } = useContext(LangContext);
  return (
    <button className="btn ghost round" aria-label="Change language" onClick={() => setLang(lang === 'hi' ? 'en' : 'hi')}>
      {translate(lang, 'langSwitch')}
    </button>
  );
}

function Login({ onDone }: { onDone: () => void }) {
  const { t } = useT();
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      const res = await post<{ token: string }>('/api/auth/login', { phone, password });
      setToken(res.token);
      onDone();
    } catch {
      setError(t('loginFailed'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="app">
      <form className="main" onSubmit={submit} style={{ justifyContent: 'center' }}>
        <div className="topbar"><h1>{t('appName')}</h1><LangButton /></div>
        <label className="field">{t('phone')}
          <input inputMode="tel" autoComplete="username" value={phone} onChange={(e) => setPhone(e.target.value)} required />
        </label>
        <label className="field">{t('password')}
          <input type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </label>
        {error && <div className="badge-warn">{error}</div>}
        <button className="btn block" disabled={busy}>{t('login')}</button>
      </form>
    </div>
  );
}
