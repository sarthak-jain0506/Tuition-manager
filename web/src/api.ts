import { openDB, type IDBPDatabase } from 'idb';

const BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? '';
const TOKEN_KEY = 'td.token';

// ---------- token ----------
export function getToken(): string | null {
  try { return localStorage.getItem(TOKEN_KEY); } catch { return null; }
}
export function setToken(token: string | null) {
  try { token ? localStorage.setItem(TOKEN_KEY, token) : localStorage.removeItem(TOKEN_KEY); } catch { /* private mode */ }
}

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(BASE + path, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(getToken() ? { Authorization: `Bearer ${getToken()}` } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (res.status === 401) {
    setToken(null);
    window.dispatchEvent(new Event('td:logout'));
  }
  if (!res.ok) {
    let msg = res.statusText;
    try { msg = (await res.json()).message ?? msg; } catch { /* no body */ }
    throw new ApiError(res.status, msg);
  }
  if (res.status === 204) return undefined as T;
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const get = <T>(path: string) => request<T>('GET', path);
export const post = <T>(path: string, body?: unknown) => request<T>('POST', path, body);
export const put = <T>(path: string, body?: unknown) => request<T>('PUT', path, body);
export const del = (path: string) => request<void>('DELETE', path);

// ---------- offline outbox ----------
// Changes made without internet are kept on the phone and sent when it's back online.
// Every queued call is safe to repeat (payments carry a clientId; attendance and pause are upserts).

type OutboxItem = { id?: number; method: string; path: string; body?: unknown; at: number };

let dbPromise: Promise<IDBPDatabase> | null = null;
const outboxDb = () =>
  (dbPromise ??= openDB('tuition-desk', 1, {
    upgrade(db) { db.createObjectStore('outbox', { keyPath: 'id', autoIncrement: true }); },
  }));

const listeners = new Set<(n: number) => void>();
let pendingCount = 0;

async function refreshCount() {
  pendingCount = await (await outboxDb()).count('outbox');
  listeners.forEach((l) => l(pendingCount));
}

export function onOutboxChange(l: (n: number) => void) {
  listeners.add(l);
  l(pendingCount);
  return () => { listeners.delete(l); };
}

/** For changes: sends now, or queues if the phone is offline. Returns 'queued' when saved for later. */
export async function mutate(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown): Promise<'sent' | 'queued'> {
  if (navigator.onLine) {
    try {
      await request(method, path, body);
      return 'sent';
    } catch (e) {
      if (e instanceof ApiError) throw e; // the server answered: a real error, don't queue
    }
  }
  await (await outboxDb()).add('outbox', { method, path, body, at: Date.now() } satisfies OutboxItem);
  await refreshCount();
  return 'queued';
}

let flushing = false;
export async function flushOutbox() {
  if (flushing || !navigator.onLine || !getToken()) return;
  flushing = true;
  try {
    const db = await outboxDb();
    const items = (await db.getAll('outbox')) as OutboxItem[];
    for (const item of items) {
      try {
        await request(item.method, item.path, item.body);
      } catch (e) {
        if (!(e instanceof ApiError)) break;     // still offline: try later
        if (e.status === 401) break;             // logged out: keep for after login
        // Server rejected it (e.g. student removed): drop it so the queue doesn't get stuck.
      }
      await db.delete('outbox', item.id!);
    }
  } finally {
    flushing = false;
    await refreshCount();
  }
}

window.addEventListener('online', () => { void flushOutbox(); });
void refreshCount();

// ---------- types ----------
export type Channel = 'Both' | 'WhatsApp' | 'Sms';
export type FeeStatus = 'Pending' | 'Partial' | 'Paid';

export interface Me { id: number; name: string; role: 'Admin' | 'Member'; language: 'hi' | 'en' }
export interface Batch { id: number; name: string; startTime: string; isActive: boolean; version: number }
export interface Student {
  id: number; name: string; className: string; subject: string; batchId: number | null; parentName: string;
  parentPhone: string; monthlyFee: number; joinedOn: string; isActive: boolean; channel: Channel;
  messageLanguage: 'hi' | 'en'; remindersOff: boolean; version: number;
}
export interface StudentRow { student: Student; dueMonths: number; dueAmount: number }
export interface Fee {
  id: number; studentId: number; studentName: string; parentName: string; parentPhone: string; className: string;
  messageLanguage: 'hi' | 'en'; year: number; month: number; amount: number; paidAmount: number; status: FeeStatus;
  pausedUntil: string | null; pauseReason: string | null; pausedBy: 'Auto' | 'User' | null; pausedByName: string | null;
  remindersOff: boolean; remindersSent: number; lastReminderAt: string | null; version: number;
  payments: { amount: number; mode: string; paidOn: string; recordedBy: string; recordedAt: string }[];
}
export interface Dashboard {
  year: number; month: number; activeStudents: number; collected: number; pending: number; paidCount: number;
  pendingCount: number; remindersSentToday: number; dailyLimit: number; unreadNotifications: number;
  batches: { id: number; name: string; startTime: string; count: number }[];
}
export interface NotificationItem {
  id: number; kind: 'AutoPaused' | 'UnmatchedReply' | 'SendFailed' | 'Info'; title: string; body: string;
  feeRecordId: number | null; read: boolean; createdAt: string;
}
export interface RemindersToday {
  dailyLimit: number; startHour: number; endHour: number; smsPhoneOnline: boolean;
  sent: { id: number; parentName: string; parentPhone: string; wantWhatsApp: boolean; wantSms: boolean;
    whatsAppStatus: 'Queued' | 'Sent' | 'Failed'; smsStatus: 'Queued' | 'Sent' | 'Failed'; error: string | null; createdAt: string }[];
}
export interface AttendanceRow { id: number; name: string; present: boolean | null; monthPresent: number; monthTotal: number }
