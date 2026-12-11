import { useEffect, useState } from 'react';
import { mutate, type AttendanceRow, type Batch } from '../api';
import { todayIso, useLive } from '../hooks';
import { useT } from '../i18n';
import { LangButton, useApp } from '../App';
import { refreshArea } from '../sync';

export default function AttendancePage() {
  const { t } = useT();
  const { toast } = useApp();
  const { data: batches } = useLive<Batch[]>('/api/batches', 'batches');
  const active = (batches ?? []).filter((b) => b.isActive);
  const [batchId, setBatchId] = useState<number | null>(null);
  const [date, setDate] = useState(todayIso());
  const id = batchId ?? active[0]?.id ?? null;

  const { data: rows } = useLive<AttendanceRow[]>(id ? `/api/attendance?batchId=${id}&date=${date}` : null, 'attendance', 'students');
  const [marks, setMarks] = useState<Record<number, boolean>>({});

  useEffect(() => {
    const m: Record<number, boolean> = {};
    (rows ?? []).forEach((r) => { if (r.present !== null) m[r.id] = r.present; });
    setMarks(m);
  }, [rows]);

  const list = rows ?? [];
  const p = list.filter((r) => marks[r.id] === true).length;
  const a = list.filter((r) => marks[r.id] === false).length;

  const save = async () => {
    const payload = { date, marks: Object.entries(marks).map(([studentId, present]) => ({ studentId: Number(studentId), present })) };
    const res = await mutate('POST', '/api/attendance', payload);
    refreshArea('attendance');
    toast(res === 'queued' ? t('waiting', { n: 1 }) : '✓');
  };

  return (
    <>
      <div className="topbar">
        <h1>{t('attendance')}</h1>
        <LangButton />
      </div>
      <label className="field"><input type="date" value={date} max={todayIso()} onChange={(e) => setDate(e.target.value)} /></label>

      <div className="pills">
        {active.map((b) => (
          <button key={b.id} className={`pill ${id === b.id ? 'on' : ''}`} onClick={() => setBatchId(b.id)}>
            {b.startTime.slice(0, 5)} · {b.name}
          </button>
        ))}
      </div>

      {id && (
        <div className="card row">
          <div className="grow small">{p} {t('present')} · {a} {t('absent')} · {list.length - p - a} {t('notMarked')}</div>
          <button className="btn outline" onClick={() => setMarks(Object.fromEntries(list.map((r) => [r.id, true])))}>{t('allPresent')}</button>
        </div>
      )}

      <div className="list">
        {list.map((r) => (
          <div key={r.id} className="card row" style={{ padding: '8px 8px 8px 14px' }}>
            <div className="grow">
              <div className="title">{r.name}</div>
              <div className="small">{t('monthDays', { p: r.monthPresent, t: r.monthTotal })}</div>
            </div>
            <button className={`pa ${marks[r.id] === true ? 'p' : ''}`} aria-label={t('present')} onClick={() => setMarks({ ...marks, [r.id]: true })}>{t('p')}</button>
            <button className={`pa ${marks[r.id] === false ? 'a' : ''}`} aria-label={t('absent')} onClick={() => setMarks({ ...marks, [r.id]: false })}>{t('a')}</button>
          </div>
        ))}
        {id && rows && list.length === 0 && <div className="empty">{t('noStudentsInBatch')}</div>}
      </div>

      {list.length > 0 && <button className="btn block" onClick={save}>{t('saveAttendance')}</button>}
    </>
  );
}
