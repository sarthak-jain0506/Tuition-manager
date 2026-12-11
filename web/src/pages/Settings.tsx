import { useContext, useState } from 'react';
import { del, post, put, setToken, type Batch } from '../api';
import { useLive } from '../hooks';
import { LangContext, useT } from '../i18n';
import { useApp } from '../App';
import { refreshArea, stopSync } from '../sync';

interface Channels { whatsapp: { connected: boolean; qr?: string | null; error?: string }; smsPhoneOnline: boolean }

export default function SettingsPage() {
  const { t } = useT();
  const { me } = useApp();
  const { lang, setLang } = useContext(LangContext);
  const isAdmin = me.role === 'Admin';

  const logout = async () => {
    await stopSync();
    setToken(null);
    window.dispatchEvent(new Event('td:logout'));
  };

  return (
    <>
      <div className="topbar"><h1>{t('settings')}</h1></div>

      <div className="card row">
        <div className="grow title">{t('language')}</div>
        <div className="pills">
          <button className={`pill ${lang === 'hi' ? 'on' : ''}`} onClick={() => setLang('hi')}>हिंदी</button>
          <button className={`pill ${lang === 'en' ? 'on' : ''}`} onClick={() => setLang('en')}>English</button>
        </div>
      </div>

      {isAdmin && <ChannelStatus />}
      {isAdmin && <Batches />}
      {isAdmin && <Phrases />}

      <button className="btn ghost block" onClick={logout}>{t('logout')} ({me.name})</button>
    </>
  );
}

function ChannelStatus() {
  const { t } = useT();
  const { data, reload } = useLive<Channels>('/api/settings/channels', 'reminders');
  if (!data) return null;
  return (
    <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
      <div className="row">
        <div className="grow title">{t('whatsapp')}</div>
        <span className={data.whatsapp.connected ? 'badge-ok' : 'badge-warn'}>
          {data.whatsapp.connected ? t('connected') : t('notConnected')}
        </span>
      </div>
      {!data.whatsapp.connected && data.whatsapp.qr && (
        <>
          <img className="qr" src={data.whatsapp.qr} alt="WhatsApp QR code" />
          <div className="small">{t('scanQr')}</div>
          <button className="btn ghost" onClick={() => void reload()}>↻</button>
        </>
      )}
      <div className="row">
        <div className="grow title">{t('smsPhone')}</div>
        <span className={data.smsPhoneOnline ? 'badge-ok' : 'badge-warn'}>{data.smsPhoneOnline ? t('online') : t('offline')}</span>
      </div>
    </div>
  );
}

function Batches() {
  const { t } = useT();
  const { data } = useLive<Batch[]>('/api/batches', 'batches');
  const [name, setName] = useState('');
  const [time, setTime] = useState('16:00');

  const add = async () => {
    if (!name.trim()) return;
    await post('/api/batches', { id: 0, name, startTime: time + ':00', isActive: true, version: 0 });
    setName('');
    refreshArea('batches');
  };
  const toggle = async (b: Batch) => {
    await put(`/api/batches/${b.id}`, { ...b, isActive: !b.isActive });
    refreshArea('batches');
  };

  return (
    <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
      <div className="title">{t('batch')}</div>
      {(data ?? []).map((b) => (
        <div key={b.id} className="row" style={{ opacity: b.isActive ? 1 : 0.5 }}>
          <span style={{ width: 52, fontWeight: 600 }}>{b.startTime.slice(0, 5)}</span>
          <span className="grow">{b.name}</span>
          <button className="btn ghost" onClick={() => toggle(b)}>{b.isActive ? '✓' : '—'}</button>
        </div>
      ))}
      <div className="row">
        <label className="field"><input type="time" aria-label="Time" value={time} onChange={(e) => setTime(e.target.value)} /></label>
        <label className="field grow"><input aria-label={t('batch')} value={name} onChange={(e) => setName(e.target.value)} placeholder="Class 8 · Science" /></label>
        <button className="btn" onClick={add}>{t('add')}</button>
      </div>
    </div>
  );
}

function Phrases() {
  const { t } = useT();
  const { data } = useLive<{ id: number; phrase: string }[]>('/api/settings/phrases', 'settings');
  const [text, setText] = useState('');

  const add = async () => {
    if (text.trim().length < 2) return;
    await post('/api/settings/phrases', { phrase: text });
    setText('');
    refreshArea('settings');
  };
  const remove = async (id: number) => {
    await del(`/api/settings/phrases/${id}`);
    refreshArea('settings');
  };

  return (
    <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
      <div className="title">{t('pausePhrases')}</div>
      <div className="pills">
        {(data ?? []).map((p) => (
          <span key={p.id} className="chip">{p.phrase}<button aria-label={`Remove ${p.phrase}`} onClick={() => remove(p.id)}>×</button></span>
        ))}
      </div>
      <div className="row">
        <label className="field grow"><input aria-label={t('add')} value={text} onChange={(e) => setText(e.target.value)} placeholder="agle hafte" /></label>
        <button className="btn" onClick={add}>{t('add')}</button>
      </div>
    </div>
  );
}
