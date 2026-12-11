// Tuition Desk WhatsApp service.
// Links to Mummy's WhatsApp by QR (like WhatsApp Web), sends reminders for the API,
// and forwards parents' replies to the API so it can pause reminders.
//
// Unofficial: keep volume low (the API sends at most 5 a day) to stay safe.

import { rm } from 'node:fs/promises';
import express from 'express';
import pino from 'pino';
import QRCode from 'qrcode';
import makeWASocket, {
  DisconnectReason,
  fetchLatestBaileysVersion,
  isPnUser,
  jidNormalizedUser,
  useMultiFileAuthState,
} from '@whiskeysockets/baileys';

const PORT = Number(process.env.PORT ?? 3001);
const SECRET = process.env.WA_SECRET ?? '';
const API_WEBHOOK = process.env.API_WEBHOOK ?? 'http://localhost:8080/api/webhooks/whatsapp';
const AUTH_DIR = process.env.AUTH_DIR ?? './auth';

if (!SECRET) {
  console.error('WA_SECRET is required (same value as WhatsApp:Secret in the API).');
  process.exit(1);
}

const log = pino({ level: process.env.LOG_LEVEL ?? 'info' });

/** @type {import('@whiskeysockets/baileys').WASocket | null} */
let sock = null;
let connected = false;
let qrDataUrl = null;

async function start() {
  const { state, saveCreds } = await useMultiFileAuthState(AUTH_DIR);
  const { version } = await fetchLatestBaileysVersion().catch(() => ({ version: undefined }));

  sock = makeWASocket({
    auth: state,
    version,
    logger: log.child({ module: 'baileys' }, { level: 'warn' }),
    markOnlineOnConnect: false, // don't show Mummy as "online" all day
    syncFullHistory: false,
  });

  sock.ev.on('creds.update', saveCreds);

  sock.ev.on('connection.update', async ({ connection, lastDisconnect, qr }) => {
    if (qr) {
      qrDataUrl = await QRCode.toDataURL(qr);
      log.info('New QR code: open Settings in the app (or GET /status) and scan it from WhatsApp > Linked devices');
    }
    if (connection === 'open') {
      connected = true;
      qrDataUrl = null;
      log.info('WhatsApp connected');
    }
    if (connection === 'close') {
      connected = false;
      const code = lastDisconnect?.error?.output?.statusCode;
      if (code === DisconnectReason.loggedOut) {
        log.warn('Logged out from phone. Clearing session; scan the new QR to link again.');
        await rm(AUTH_DIR, { recursive: true, force: true });
      } else {
        log.warn({ code }, 'Connection closed, reconnecting in 5s');
      }
      setTimeout(() => start().catch((e) => log.error(e, 'Restart failed')), 5000);
    }
  });

  sock.ev.on('messages.upsert', async ({ messages, type }) => {
    if (type !== 'notify') return;
    for (const m of messages) {
      try {
        await forwardReply(m);
      } catch (e) {
        log.error(e, 'Could not forward reply');
      }
    }
  });
}

/** Sends a parent's text reply to the API. Ignores groups, status updates and our own messages. */
async function forwardReply(m) {
  if (!m.message || m.key.fromMe) return;
  const jid = m.key.remoteJid ?? '';
  if (jid.endsWith('@g.us') || jid === 'status@broadcast') return;

  const text =
    m.message.conversation ??
    m.message.extendedTextMessage?.text ??
    m.message.imageMessage?.caption ??
    '';
  if (!text.trim()) return;

  const phone = await phoneFromJid(m.key);
  if (!phone) {
    log.warn({ jid }, 'Reply from a number we could not resolve');
    return;
  }

  const res = await fetch(API_WEBHOOK, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Secret': SECRET },
    body: JSON.stringify({ from: phone, text }),
  });
  log.info({ phone, status: res.status }, 'Reply forwarded');
}

/** WhatsApp may identify people by a private "LID" instead of their number. Map it back to the phone number. */
async function phoneFromJid(key) {
  for (const candidate of [key.remoteJidAlt, key.remoteJid]) {
    if (candidate && isPnUser(candidate)) return jidNormalizedUser(candidate).split('@')[0];
  }
  try {
    const pn = await sock?.signalRepository?.lidMapping?.getPNForLID(key.remoteJid);
    if (pn) return jidNormalizedUser(pn).split('@')[0];
  } catch {
    /* fall through */
  }
  return null;
}

// ---------------- HTTP API (called only by the Tuition Desk API) ----------------

const app = express();
app.use(express.json({ limit: '64kb' }));

app.use((req, res, next) => {
  if (req.get('X-Secret') !== SECRET) return res.status(401).json({ error: 'unauthorized' });
  next();
});

app.get('/status', (_req, res) => {
  res.json({ connected, qr: connected ? null : qrDataUrl });
});

// Body: { phone: "919876543210", text: "..." }
app.post('/send', async (req, res) => {
  const { phone, text } = req.body ?? {};
  if (!/^\d{11,13}$/.test(String(phone ?? '')) || !text) {
    return res.status(400).json({ error: 'phone (with country code) and text are required' });
  }
  if (!sock || !connected) return res.status(503).json({ error: 'WhatsApp not connected' });

  try {
    const jid = `${phone}@s.whatsapp.net`;
    const [found] = (await sock.onWhatsApp(jid)) ?? [];
    if (!found?.exists) return res.status(404).json({ error: 'Number is not on WhatsApp' });

    await sock.sendPresenceUpdate('composing', found.jid);
    await new Promise((r) => setTimeout(r, 1500 + Math.random() * 2000)); // look like a person typing
    await sock.sendPresenceUpdate('paused', found.jid);

    const sent = await sock.sendMessage(found.jid, { text: String(text) });
    res.json({ ok: true, id: sent?.key?.id });
  } catch (e) {
    log.error(e, 'Send failed');
    res.status(500).json({ error: String(e?.message ?? e) });
  }
});

app.listen(PORT, () => log.info(`WhatsApp service on :${PORT}`));
start().catch((e) => {
  log.error(e, 'Failed to start WhatsApp');
  process.exit(1);
});
