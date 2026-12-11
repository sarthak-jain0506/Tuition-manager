import { useState } from 'react';
import { ApiError, post, put, type Batch, type Channel, type Student, type StudentRow } from '../api';
import { initials, todayIso, useLive } from '../hooks';
import { rupees, useT } from '../i18n';
import { Icon } from '../Icon';
import { LangButton, useApp } from '../App';
import { refreshArea } from '../sync';

const empty: Student = {
  id: 0, name: '', className: '', subject: '', batchId: null, parentName: '', parentPhone: '', monthlyFee: 0,
  joinedOn: todayIso(), isActive: true, channel: 'Both', messageLanguage: 'hi', remindersOff: false, version: 0,
};

export default function Students() {
  const { t } = useT();
  const { me } = useApp();
  const { data } = useLive<StudentRow[]>('/api/students', 'students', 'fees');
  const { data: batches } = useLive<Batch[]>('/api/batches', 'batches');
  const [q, setQ] = useState('');
  const [filter, setFilter] = useState<'all' | 'pending' | number>('all');
  const [editing, setEditing] = useState<Student | null>(null);

  const rows = (data ?? [])
    .filter((r) => r.student.isActive)
    .filter((r) => filter === 'all' || (filter === 'pending' ? r.dueAmount > 0 : r.student.batchId === filter))
    .filter((r) => !q || `${r.student.name} ${r.student.parentName} ${r.student.parentPhone}`.toLowerCase().includes(q.toLowerCase()));

  const isAdmin = me.role === 'Admin';

  return (
    <>
      <div className="topbar">
        <h1>{t('students')} <span className="sub">{rows.length}</span></h1>
        <LangButton />
        {isAdmin && (
          <button className="btn round icon-btn" aria-label={t('addStudent')} onClick={() => setEditing({ ...empty })}>
            <Icon name="plus" size={20} />
          </button>
        )}
      </div>

      <label className="search">
        <Icon name="search" size={18} color="#5B6663" />
        <input placeholder={t('search')} aria-label={t('search')} value={q} onChange={(e) => setQ(e.target.value)} />
      </label>

      <div className="pills">
        <button className={`pill ${filter === 'all' ? 'on' : ''}`} onClick={() => setFilter('all')}>{t('all')}</button>
        <button className={`pill ${filter === 'pending' ? 'on' : ''}`} onClick={() => setFilter('pending')}>{t('pending')}</button>
        {(batches ?? []).filter((b) => b.isActive).map((b) => (
          <button key={b.id} className={`pill ${filter === b.id ? 'on' : ''}`} onClick={() => setFilter(b.id)}>{b.name}</button>
        ))}
      </div>

      <div className="list">
        {rows.map(({ student: s, dueAmount, dueMonths }) => (
          <button key={s.id} className="card row" style={{ textAlign: 'left', cursor: isAdmin ? 'pointer' : 'default' }}
            onClick={() => isAdmin && setEditing(s)}>
            <div className="avatar">{initials(s.name)}</div>
            <div className="grow">
              <div className="title">{s.name}</div>
              <div className="small">{[s.className && `${t('className')} ${s.className}`, s.subject, s.parentName].filter(Boolean).join(' · ')}</div>
            </div>
            <div style={{ textAlign: 'right' }}>
              <div style={{ fontSize: 14, fontWeight: 600 }}>{rupees(s.monthlyFee)}</div>
              {dueAmount > 0
                ? <div className="badge-warn">{dueMonths > 1 ? t('dueMonths', { n: dueMonths }) : t('pending')}</div>
                : <div className="badge-ok">{t('paid')}</div>}
            </div>
          </button>
        ))}
      </div>

      {editing && <StudentSheet student={editing} batches={batches ?? []} onClose={() => setEditing(null)} />}
    </>
  );
}

function StudentSheet({ student, batches, onClose }: { student: Student; batches: Batch[]; onClose: () => void }) {
  const { t } = useT();
  const { toast } = useApp();
  const [s, setS] = useState(student);
  const [busy, setBusy] = useState(false);
  const set = <K extends keyof Student>(k: K, v: Student[K]) => setS((x) => ({ ...x, [k]: v }));

  const save = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      if (s.id) await put(`/api/students/${s.id}`, s);
      else await post('/api/students', s);
      refreshArea('students');
      onClose();
    } catch (err) {
      toast(err instanceof ApiError && err.status === 409 ? t('conflict') : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="sheet-back" onClick={onClose}>
      <form className="sheet" onClick={(e) => e.stopPropagation()} onSubmit={save}>
        <h3>{s.id ? t('edit') : t('addStudent')}</h3>
        <label className="field">{t('name')}<input value={s.name} onChange={(e) => set('name', e.target.value)} required /></label>
        <div className="stats">
          <label className="field">{t('className')}<input value={s.className} onChange={(e) => set('className', e.target.value)} /></label>
          <label className="field">{t('subject')}<input value={s.subject} onChange={(e) => set('subject', e.target.value)} /></label>
        </div>
        <label className="field">{t('batch')}
          <select value={s.batchId ?? ''} onChange={(e) => set('batchId', e.target.value ? Number(e.target.value) : null)}>
            <option value="">{t('none')}</option>
            {batches.map((b) => <option key={b.id} value={b.id}>{b.startTime.slice(0, 5)} · {b.name}</option>)}
          </select>
        </label>
        <label className="field">{t('parentName')}<input value={s.parentName} onChange={(e) => set('parentName', e.target.value)} /></label>
        <label className="field">{t('parentPhone')}
          <input inputMode="tel" value={s.parentPhone} onChange={(e) => set('parentPhone', e.target.value)} pattern="[0-9+\- ]{10,16}" required />
        </label>
        <label className="field">{t('monthlyFee')}
          <input inputMode="numeric" value={s.monthlyFee || ''} onChange={(e) => set('monthlyFee', Number(e.target.value.replace(/\D/g, '')))} required />
        </label>
        <label className="field">{t('channel')}
          <select value={s.channel} onChange={(e) => set('channel', e.target.value as Channel)}>
            <option value="Both">{t('channelBoth')}</option>
            <option value="WhatsApp">{t('channelWhatsApp')}</option>
            <option value="Sms">{t('channelSms')}</option>
          </select>
        </label>
        <label className="field">{t('messageLanguage')}
          <select value={s.messageLanguage} onChange={(e) => set('messageLanguage', e.target.value as 'hi' | 'en')}>
            <option value="hi">हिंदी</option>
            <option value="en">English</option>
          </select>
        </label>
        <div className="row">
          <button type="button" className="btn ghost grow" onClick={onClose}>{t('cancel')}</button>
          <button className="btn grow" disabled={busy}>{t('save')}</button>
        </div>
      </form>
    </div>
  );
}
