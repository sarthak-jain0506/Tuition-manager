import { createContext, useContext } from 'react';

export type Lang = 'hi' | 'en';

const hi = {
  appName: 'ट्यूशन डेस्क',
  greet: 'नमस्ते',
  langSwitch: 'EN',
  home: 'होम', students: 'छात्र', fees: 'फीस', attendance: 'हाज़िरी', settings: 'सेटिंग',
  collected: 'जमा हुई फीस', pending: 'बाकी', paid: 'जमा', partial: 'आधी जमा', studentsCount: '{n} छात्र',
  paidCount: '{n} ने दी', pendingLine: '{amount} बाकी · {n}',
  waReminders: 'रिमाइंडर', remindersToday: 'आज {sent} में से {limit} भेजे', auto: 'ऑटो',
  addPayment: 'फीस जमा करें', addStudent: 'नया छात्र', todayBatches: 'आज के बैच',
  notifications: 'सूचनाएँ', undo: 'वापस लें', markRead: 'ठीक है', noNotifications: 'कोई नई सूचना नहीं',
  search: 'नाम या अभिभावक से खोजें', all: 'सभी', dueMonths: '{n} महीने बाकी',
  name: 'नाम', className: 'कक्षा', subject: 'विषय', batch: 'बैच', parentName: 'अभिभावक का नाम',
  parentPhone: 'अभिभावक का मोबाइल', monthlyFee: 'मासिक फीस', channel: 'मैसेज कैसे भेजें',
  channelBoth: 'व्हाट्सऐप + SMS', channelWhatsApp: 'सिर्फ़ व्हाट्सऐप', channelSms: 'सिर्फ़ SMS',
  messageLanguage: 'मैसेज की भाषा', save: 'सेव करें', cancel: 'रद्द करें', edit: 'बदलें', none: 'कोई नहीं',
  queueTitle: 'आज के रिमाइंडर', queueRule: 'रोज़ {limit} तक · {start}–{end} बजे', smsPhone: 'SMS फ़ोन',
  online: 'ऑनलाइन', offline: 'ऑफ़लाइन', pendingFees: 'बाकी फीस', markPaid: 'जमा हुई', pause: 'रोकें', resume: 'फिर शुरू',
  pausedUntil: '⏸ {date} तक रुका', stopped: '⏸ रिमाइंडर बंद', pausedAuto: 'जवाब से अपने-आप',
  allPaid: 'इस महीने की सारी फीस जमा हो गई',
  amount: 'रकम', mode: 'तरीका', cash: 'नकद', upi: 'UPI', sendReceipt: 'अभिभावक को रसीद भेजें',
  pauseTitle: 'रिमाइंडर रोकें', pauseNextMonth: 'अगले महीने तक', pauseDate: 'तारीख चुनें', pauseStop: 'इस छात्र के लिए बंद करें',
  note: 'नोट (वैकल्पिक)',
  allPresent: 'सभी उपस्थित', present: 'उपस्थित', absent: 'अनुपस्थित', notMarked: 'बाकी', p: 'उ', a: 'अ',
  saveAttendance: 'हाज़िरी सेव करें', monthDays: 'इस महीने: {p}/{t} दिन', noStudentsInBatch: 'इस बैच में कोई छात्र नहीं',
  whatsapp: 'व्हाट्सऐप', connected: 'जुड़ा है', notConnected: 'जुड़ा नहीं', scanQr: 'मम्मी के फ़ोन में व्हाट्सऐप › लिंक्ड डिवाइस › QR स्कैन करें',
  pausePhrases: 'ये शब्द आने पर रिमाइंडर रुकेंगे', add: 'जोड़ें', language: 'भाषा', logout: 'लॉग आउट',
  login: 'लॉग इन', phone: 'मोबाइल नंबर', password: 'पासवर्ड', loginFailed: 'नंबर या पासवर्ड गलत है',
  synced: 'सिंक है', syncing: 'जुड़ रहा है…', waiting: 'ऑफ़लाइन · {n} बदलाव बाकी', conflict: 'किसी और ने बदला है, दोबारा खोलें',
  sentWa: 'व्हाट्सऐप', sentSms: 'SMS', failed: 'नहीं गया', queuedAt: 'कतार में',
  months: ['जनवरी', 'फ़रवरी', 'मार्च', 'अप्रैल', 'मई', 'जून', 'जुलाई', 'अगस्त', 'सितंबर', 'अक्टूबर', 'नवंबर', 'दिसंबर'],
  waText: 'नमस्ते {parent} जी, {student} की {month} की फीस {amount} बाकी है। कृपया सुविधा अनुसार जमा करें। — {tuition}',
};

type Dict = typeof hi;

const en: Dict = {
  appName: 'Tuition Desk',
  greet: 'Hello',
  langSwitch: 'हिंदी',
  home: 'Home', students: 'Students', fees: 'Fees', attendance: 'Attendance', settings: 'Settings',
  collected: 'Collected', pending: 'Pending', paid: 'Paid', partial: 'Partly paid', studentsCount: '{n} students',
  paidCount: '{n} paid', pendingLine: '{amount} pending · {n}',
  waReminders: 'Reminders', remindersToday: '{sent} of {limit} sent today', auto: 'Auto',
  addPayment: 'Add payment', addStudent: 'Add student', todayBatches: "Today's batches",
  notifications: 'Notifications', undo: 'Undo', markRead: 'OK', noNotifications: 'No new notifications',
  search: 'Search by name or parent', all: 'All', dueMonths: '{n} months due',
  name: 'Name', className: 'Class', subject: 'Subject', batch: 'Batch', parentName: "Parent's name",
  parentPhone: "Parent's mobile", monthlyFee: 'Monthly fee', channel: 'Send messages by',
  channelBoth: 'WhatsApp + SMS', channelWhatsApp: 'WhatsApp only', channelSms: 'SMS only',
  messageLanguage: 'Message language', save: 'Save', cancel: 'Cancel', edit: 'Edit', none: 'None',
  queueTitle: "Today's reminders", queueRule: 'Up to {limit} a day · {start}:00–{end}:00', smsPhone: 'SMS phone',
  online: 'Online', offline: 'Offline', pendingFees: 'Pending fees', markPaid: 'Mark paid', pause: 'Pause', resume: 'Resume',
  pausedUntil: '⏸ Paused till {date}', stopped: '⏸ Reminders off', pausedAuto: 'from reply',
  allPaid: 'All fees collected this month',
  amount: 'Amount', mode: 'Mode', cash: 'Cash', upi: 'UPI', sendReceipt: 'Send receipt to parent',
  pauseTitle: 'Pause reminders', pauseNextMonth: 'Until next month', pauseDate: 'Until a date', pauseStop: 'Stop for this student',
  note: 'Note (optional)',
  allPresent: 'All present', present: 'present', absent: 'absent', notMarked: 'not marked', p: 'P', a: 'A',
  saveAttendance: 'Save attendance', monthDays: 'This month: {p}/{t} days', noStudentsInBatch: 'No students in this batch',
  whatsapp: 'WhatsApp', connected: 'Connected', notConnected: 'Not connected', scanQr: "On Mummy's phone: WhatsApp › Linked devices › scan this QR",
  pausePhrases: 'Replies with these words pause reminders', add: 'Add', language: 'Language', logout: 'Log out',
  login: 'Log in', phone: 'Mobile number', password: 'Password', loginFailed: 'Wrong number or password',
  synced: 'Synced', syncing: 'Connecting…', waiting: 'Offline · {n} changes waiting', conflict: 'Someone else changed this; reopen it',
  sentWa: 'WhatsApp', sentSms: 'SMS', failed: 'failed', queuedAt: 'queued',
  months: ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'],
  waText: 'Hello {parent}, the fee of {amount} for {student} ({month}) is pending. Please pay when convenient. — {tuition}',
};

export const dictionaries: Record<Lang, Dict> = { hi, en };

type StringKey = { [K in keyof Dict]: Dict[K] extends string ? K : never }[keyof Dict];

export function translate(lang: Lang, key: StringKey, vars?: Record<string, string | number>): string {
  let s = dictionaries[lang][key] as string;
  if (vars) for (const [k, v] of Object.entries(vars)) s = s.split(`{${k}}`).join(String(v));
  return s;
}

export const LangContext = createContext<{ lang: Lang; setLang: (l: Lang) => void }>({ lang: 'hi', setLang: () => {} });

export function useT() {
  const { lang } = useContext(LangContext);
  const t = (key: StringKey, vars?: Record<string, string | number>) => translate(lang, key, vars);
  const month = (m: number) => dictionaries[lang].months[m - 1];
  return { t, lang, month };
}

export const rupees = (n: number) => '₹' + Math.round(n).toLocaleString('en-IN');
