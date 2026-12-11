import { useState } from 'react';
import { ApiError, mutate, type Fee, type RemindersToday } from '../api';
import { newId, todayIso, useLive } from '../hooks';
import { dictionaries, rupees, translate, useT } from '../i18n';
import { Icon } from '../Icon';
import { LangButton, useApp } from '../App';
import { refreshArea } from '../sync';

const TUITION_NAME = (import.meta.env.VITE_TUITION_NAME as string | undefined) ?? 'Sangeeta Tuition';

export default function Fees() {
  const { t, month } = useT();
  const { data: monthFees } = useLive<Fee[]>('/api/fees', 'fees');
  const { data: pending } = useLive<Fee[]>('/api/fees?pendingOnly=true', 'fees', 'students');
  const { data: rem } = useLive<RemindersToday>('/api/reminders/today', 'reminders');
  const [paying, setPaying] = useState<Fee | null>(null);
  const [pausing, setPausing] = useState<Fee | null>(null);

  const collected = (monthFees ?? []).reduce((a, f) => a + f.paidAmount, 0);
  const paidCount = (monthFees ?? []).filter((f) => f.status === 'Paid').length;
  const due = (pending ?? []).reduce((a, f) => a + f.amount - f.paidAmount, 0);
  const dueStudents = new Set((pending ?? []).map((f) => f.studentId)).size;

  const resume = async (f: Fee) => {
    await mutate('POST', `/api/fees/${f.id}/resume`);
    refreshArea('fees');
  };

  return (
    <>
      <div className="topbar">
        <h1>{t('fees')}</h1>
        <LangButton />
      </div>

      <div className="stats">
        <div className="stat warn">
          <div className="small" style={{ color: 'inherit' }}>{t('pending')}</div>
          <div className="v">{rupees(due)}</div>
          <div className="small" style={{ color: 'inherit' }}>{t('studentsCount', { n: dueStudents })}</div>
        </div>
        <div className="stat good">
          <div className="small" style={{ color: 'inherit' }}>{t('collected')}</div>
          <div className="v">{rupees(collected)}</div>
          <div className="small" style={{ color: 'inherit' }}>{t('studentsCount', { n: paidCount })}</div>
        </div>
      </div>

      {rem && (
        <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
          <div className="row">
            <Icon name="whatsapp" size={20} color="#15803D" />
            <div className="grow title">{t('queueTitle')}</div>
            <span className={rem.smsPhoneOnline ? 'badge-ok' : 'badge-warn'}>
              {t('smsPhone')}: {rem.smsPhoneOnline ? t('online') : t('offline')}
            </span>
          </div>
          <div className="row" style={{ gap: 4 }}>
            {Array.from({ length: rem.dailyLimit }, (_, i) => (
              <div key={i} style={{ flex: 1, height: 6, borderRadius: 3, background: i < rem.sent.length ? '#16A34A' : '#E3E7E4' }} />
            ))}
          </div>
          <div className="small">{t('queueRule', { limit: rem.dailyLimit, start: rem.startHour, end: rem.endHour })}</div>
          {rem.sent.map((m) => (
            <div key={m.id} className="row" style={{ fontSize: 13, justifyContent: 'space-between' }}>
              <span>{m.parentName || m.parentPhone}</span>
              <span className="small">
                {m.wantWhatsApp && <ChannelMark label={t('sentWa')} status={m.whatsAppStatus} />}
                {m.wantSms && <ChannelMark label={t('sentSms')} status={m.smsStatus} />}
                {' · '}{new Date(m.createdAt).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit' })}
              </span>
            </div>
          ))}
        </div>
      )}

      <h2 className="h2">{t('pendingFees')}</h2>
      <div className="list">
        {(pending ?? []).map((f) => {
          const left = f.amount - f.paidAmount;
          const paused = f.remindersOff || !!f.pausedUntil;
          return (
            <div key={f.id} className="card" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              <div className="row">
                <div className="grow">
                  <div className="title" style={{ fontSize: 14 }}>{f.studentName}</div>
                  <div className="small">
                    {month(f.month)} · {rupees(left)}{f.status === 'Partial' ? ` (${t('partial')})` : ''}
                  </div>
                  {f.remindersOff && <span className="paused">{t('stopped')}</span>}
                  {!f.remindersOff && f.pausedUntil && (
                    <span className="paused" title={f.pauseReason ?? ''}>
                      {t('pausedUntil', { date: shortDate(f.pausedUntil) })}
                      {f.pausedBy === 'Auto' ? ` · ${t('pausedAuto')}` : f.pausedByName ? ` · ${f.pausedByName}` : ''}
                    </span>
                  )}
                </div>
                <a className="btn soft icon-btn" aria-label="WhatsApp" target="_blank" rel="noreferrer"
                  href={waLink(f, dictionaries[f.messageLanguage].months[f.month - 1])}>
                  <Icon name="whatsapp" size={20} />
                </a>
              </div>
              {f.pauseReason && f.pausedBy === 'Auto' && <div className="small">“{f.pauseReason}”</div>}
              <div className="row">
                {paused
                  ? <button className="btn ghost grow" onClick={() => resume(f)}>{t('resume')}</button>
                  : <button className="btn ghost grow" onClick={() => setPausing(f)}>{t('pause')}</button>}
                <button className="btn grow" onClick={() => setPaying(f)}>{t('markPaid')}</button>
              </div>
            </div>
          );
        })}
        {pending && pending.length === 0 && <div className="empty" style={{ color: 'var(--ok)' }}>{t('allPaid')}</div>}
      </div>

      {paying && <PaySheet fee={paying} onClose={() => setPaying(null)} />}
      {pausing && <PauseSheet fee={pausing} onClose={() => setPausing(null)} />}
    </>
  );
}

function ChannelMark({ label, status }: { label: string; status: 'Queued' | 'Sent' | 'Failed' }) {
  const mark = status === 'Sent' ? '✓' : status === 'Failed' ? '✕' : '…';
  return <span style={{ color: status === 'Failed' ? 'var(--warn)' : status === 'Sent' ? 'var(--ok)' : undefined, marginLeft: 6 }}>{mark} {label}</span>;
}

function shortDate(iso: string) {
  const [, m, d] = iso.split('-').map(Number);
  return `${d}/${m}`;
}

/** Manual one-tap message, in the parent's language (free fallback if automatic sending fails). */
function waLink(f: Fee, monthName: string) {
  const lang = f.messageLanguage;
  const text = translate(lang, 'waText', {
    parent: f.parentName, student: f.studentName,
    month: monthName, amount: rupees(f.amount - f.paidAmount), tuition: TUITION_NAME,
  });
  return `https://wa.me/91${f.parentPhone}?text=${encodeURIComponent(text)}`;
}

function PaySheet({ fee, onClose }: { fee: Fee; onClose: () => void }) {
  const { t } = useT();
  const { toast } = useApp();
  const [amount, setAmount] = useState(fee.amount - fee.paidAmount);
  const [mode, setMode] = useState<'Cash' | 'Upi'>('Cash');
  const [receipt, setReceipt] = useState(true);
  const [clientId] = useState(newId); // same id if the offline queue replays it → no double payment

  const save = async () => {
    try {
      await mutate('POST', `/api/fees/${fee.id}/payments`, { amount, mode, paidOn: todayIso(), clientId, sendReceipt: receipt });
      refreshArea('fees');
      onClose();
    } catch (e) {
      toast(e instanceof ApiError ? e.message : String(e));
    }
  };

  return (
    <div className="sheet-back" onClick={onClose}>
      <div className="sheet" onClick={(e) => e.stopPropagation()}>
        <h3>{fee.studentName}</h3>
        <label className="field">{t('amount')}
          <input inputMode="numeric" value={amount || ''} onChange={(e) => setAmount(Number(e.target.value.replace(/\D/g, '')))} />
        </label>
        <div className="pills">
          <button className={`pill ${mode === 'Cash' ? 'on' : ''}`} onClick={() => setMode('Cash')}>{t('cash')}</button>
          <button className={`pill ${mode === 'Upi' ? 'on' : ''}`} onClick={() => setMode('Upi')}>{t('upi')}</button>
        </div>
        <label className="row" style={{ fontSize: 14 }}>
          <input type="checkbox" checked={receipt} onChange={(e) => setReceipt(e.target.checked)} style={{ width: 20, height: 20 }} />
          {t('sendReceipt')}
        </label>
        <div className="row">
          <button className="btn ghost grow" onClick={onClose}>{t('cancel')}</button>
          <button className="btn grow" disabled={!amount} onClick={save}>{t('save')}</button>
        </div>
      </div>
    </div>
  );
}

function PauseSheet({ fee, onClose }: { fee: Fee; onClose: () => void }) {
  const { t } = useT();
  const [mode, setMode] = useState<'nextMonth' | 'date' | 'stop'>('nextMonth');
  const [until, setUntil] = useState('');
  const [note, setNote] = useState('');

  const save = async () => {
    await mutate('POST', `/api/fees/${fee.id}/pause`, { mode, until: mode === 'date' ? until : null, note: note || null });
    refreshArea('fees');
    onClose();
  };

  return (
    <div className="sheet-back" onClick={onClose}>
      <div className="sheet" onClick={(e) => e.stopPropagation()}>
        <h3>{t('pauseTitle')} · {fee.studentName}</h3>
        <div className="list">
          {(['nextMonth', 'date', 'stop'] as const).map((m) => (
            <button key={m} className={`pill ${mode === m ? 'on' : ''}`} style={{ height: 44 }} onClick={() => setMode(m)}>
              {t(m === 'nextMonth' ? 'pauseNextMonth' : m === 'date' ? 'pauseDate' : 'pauseStop')}
            </button>
          ))}
        </div>
        {mode === 'date' && (
          <label className="field">{t('pauseDate')}<input type="date" min={todayIso()} value={until} onChange={(e) => setUntil(e.target.value)} /></label>
        )}
        <label className="field">{t('note')}<input value={note} onChange={(e) => setNote(e.target.value)} /></label>
        <div className="row">
          <button className="btn ghost grow" onClick={onClose}>{t('cancel')}</button>
          <button className="btn grow" disabled={mode === 'date' && !until} onClick={save}>{t('save')}</button>
        </div>
      </div>
    </div>
  );
}
