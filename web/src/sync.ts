import { useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { flushOutbox, getToken } from './api';

// One live connection per phone. When anyone changes something, the server sends "changed"
// and every screen that shows that area loads fresh data.

export type SyncState = 'connected' | 'connecting' | 'offline';

const BASE = (import.meta.env.VITE_API_URL as string | undefined) ?? '';
let connection: signalR.HubConnection | null = null;
let state: SyncState = 'offline';
const stateListeners = new Set<(s: SyncState) => void>();
const versions: Record<string, number> = {};
const versionListeners = new Set<() => void>();
const notifyListeners = new Set<(n: { kind: string; title: string; body: string }) => void>();

function setState(s: SyncState) {
  state = s;
  stateListeners.forEach((l) => l(s));
}

function bump(area: string) {
  versions[area] = (versions[area] ?? 0) + 1;
  versionListeners.forEach((l) => l());
}

export async function startSync() {
  if (connection || !getToken()) return;
  connection = new signalR.HubConnectionBuilder()
    .withUrl(`${BASE}/hubs/sync`, { accessTokenFactory: () => getToken() ?? '' })
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (c) => Math.min(30000, 1000 + c.previousRetryCount * 3000) })
    .build();

  connection.on('changed', (e: { area: string }) => bump(e.area));
  connection.on('notify', (n: { kind: string; title: string; body: string }) => notifyListeners.forEach((l) => l(n)));
  connection.onreconnecting(() => setState('connecting'));
  connection.onreconnected(() => {
    setState('connected');
    void flushOutbox();
    Object.keys(versions).forEach(bump); // we may have missed changes: reload everything
  });
  connection.onclose(() => setState('offline'));

  const tryStart = async () => {
    setState('connecting');
    try {
      await connection!.start();
      setState('connected');
      void flushOutbox();
    } catch {
      setState('offline');
      setTimeout(tryStart, 10000);
    }
  };
  await tryStart();
}

export async function stopSync() {
  await connection?.stop();
  connection = null;
  setState('offline');
}

export function useSyncState() {
  const [s, setS] = useState(state);
  useEffect(() => {
    stateListeners.add(setS);
    return () => { stateListeners.delete(setS); };
  }, []);
  return s;
}

/** Returns a number that changes whenever one of these areas changes on any phone. Put it in useEffect deps. */
export function useLiveVersion(...areas: string[]) {
  const key = () => areas.map((a) => versions[a] ?? 0).join('.');
  const [v, setV] = useState(key);
  useEffect(() => {
    const l = () => setV(key());
    versionListeners.add(l);
    return () => { versionListeners.delete(l); };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [areas.join(',')]);
  return v;
}

export function onServerNotify(l: (n: { kind: string; title: string; body: string }) => void) {
  notifyListeners.add(l);
  return () => { notifyListeners.delete(l); };
}

/** Local changes (made on this phone) refresh screens immediately too. */
export const refreshArea = bump;
