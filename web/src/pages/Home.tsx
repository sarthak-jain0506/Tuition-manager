import { mutate, post, type Dashboard, type NotificationItem } from '../api';
import { useLive } from '../hooks';
import { rupees, useT } from '../i18n';
import { Icon } from '../Icon';
import { LangButton, SyncBadge, useApp } from '../App';
import { refreshArea } from '../sync';

export default function Home() {
  const { t, month } = useT();
  const { me, go } = useApp();
  const { data: d } = useLive<Dashboard>('/api/dashboard', 'fees', 'students', 'reminders', 'notifications', 'batches');
  const { data: notes } = useLive<NotificationItem[]>('/api/notifications', 'notifications', 'fees');

  const unread = (notes ?? []).filter((n) => !n.read).slice(0, 5);
  const total = d ? d.collected + d.pending : 0;

  const markRead = async (n: NotificationItem) => {
    await mutate('POST', `/api/notifications/${n.id}/read`);
    refreshArea('notifications');
  };
  const undoPause = async (n: NotificationItem) => {
    if (n.feeRecordId) await post(`/api/fees/${n.feeRecordId}/resume`);
    await markRead(n);
  };

  return (
    <>
      <div className="topbar">
        <div className="grow">
          <div className="sub">{t('greet')}, {me.name}</div>
          <h1>{t('appName')}</h1>
        </div>
        <LangButton />
      </div>
      <SyncBadge />

      {d && (
        <div className="hero">
          <div className="row sub" style={{ color: '#fff', opacity: .9, justifyContent: 'space-between' }}>
            <span>{month(d.month)} {d.year}</span><span>{t('studentsCount', { n: d.activeStudents })}</span>
          </div>
          <div>
            <div style={{ fontSize: 13, opacity: .85 }}>{t('collected')}</div>
            <div className="big">{rupees(d.collected)}</div>
          </div>
          <div className="bar"><div style={{ width: `${total ? Math.round((d.collected / total) * 100) : 0}%` }} /></div>
          <div className="row" style={{ justifyContent: 'space-between', fontSize: 13 }}>
            <span>{t('paidCount', { n: d.paidCount })}</span>
            <strong>{t('pendingLine', { amount: rupees(d.pending), n: d.pendingCount })}</strong>
          </div>
        </div>
      )}

      {d && (
        <button className="card row" style={{ textAlign: 'left', cursor: 'pointer' }} onClick={() => go('fees')}>
          <Icon name="whatsapp" color="#15803D" />
          <div className="grow">
            <div className="title">{t('waReminders')}</div>
            <div className="small">{t('remindersToday', { sent: d.remindersSentToday, limit: d.dailyLimit })}</div>
          </div>
          <span className="badge-ok">{t('auto')}</span>
        </button>
      )}

      <div className="quick">
        <button onClick={() => go('fees')}><Icon name="rupee" color="#0F766E" /><br />{t('addPayment')}</button>
        <button onClick={() => go('attendance')}><Icon name="calendar" color="#0F766E" /><br />{t('attendance')}</button>
        <button onClick={() => go('students')}><Icon name="plus" color="#0F766E" /><br />{t('addStudent')}</button>
      </div>

      {unread.length > 0 && (
        <>
          <h2 className="h2">{t('notifications')}</h2>
          <div className="list">
            {unread.map((n) => (
              <div key={n.id} className="card">
                <div className="title">{n.title}</div>
                <div className="small" style={{ margin: '2px 0 8px' }}>{n.body}</div>
                <div className="row">
                  {n.kind === 'AutoPaused' && n.feeRecordId && (
                    <button className="btn outline" onClick={() => undoPause(n)}>{t('undo')}</button>
                  )}
                  <button className="btn ghost" onClick={() => markRead(n)}>{t('markRead')}</button>
                </div>
              </div>
            ))}
          </div>
        </>
      )}

      {d && d.batches.length > 0 && (
        <>
          <h2 className="h2">{t('todayBatches')}</h2>
          <div className="list">
            {d.batches.map((b) => (
              <div key={b.id} className="card row">
                <div style={{ width: 64, fontSize: 13, fontWeight: 600, color: 'var(--accent)' }}>{b.startTime.slice(0, 5)}</div>
                <div className="grow">
                  <div className="title" style={{ fontSize: 14 }}>{b.name}</div>
                  <div className="small">{t('studentsCount', { n: b.count })}</div>
                </div>
              </div>
            ))}
          </div>
        </>
      )}
    </>
  );
}
