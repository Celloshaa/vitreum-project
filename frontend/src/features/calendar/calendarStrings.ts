export type CalendarLocale = "fa" | "en";

export type CalendarStrings = {
  title: string;
  loading: string;
  statusError: string;
  retry: string;
  refresh: string;
  ready: string;
  disconnected: string;
  disconnectedHelp: string;
  reconnect: string;
  setupFailed: string;
  setupHelp: string;
  retrySetup: string;
  recovery: string;
  recoveryHelp: string;
  provisioningHelp: string;
  recoverLabel: string;
  recoverSubmit: string;
  calendarId: string;
  eventsTitle: string;
  eventsHelp: string;
  eventsLoading: string;
  eventLoadError: string;
  noEvents: string;
  createTitle: string;
  titleLabel: string;
  startLabel: string;
  endLabel: string;
  timeZoneLabel: string;
  noteLabel: string;
  reminderLabel: string;
  clearRemindersLabel: string;
  createSubmit: string;
  creating: string;
  manage: string;
  rescheduleTitle: string;
  newStart: string;
  newEnd: string;
  saveTimes: string;
  noteUpdate: string;
  updateNote: string;
  reminderUpdate: string;
  setReminder: string;
  clearReminders: string;
  cancelEvent: string;
  remindersDefault: string;
  noReminders: string;
  minutesBefore: string;
  actionSucceeded: string;
  genericError: string;
  missingFields: string;
  invalidReminder: string;
  outcomes: {
    awaiting_input: string;
    awaiting_authorization: string;
    conflict: string;
    ambiguous: string;
    failed: string;
  };
};

const en: CalendarStrings = {
  title: "Calendar",
  loading: "Loading your Calendar…",
  statusError: "We couldn’t load your Calendar.",
  retry: "Try again",
  refresh: "Refresh",
  ready: "Calendar is ready",
  disconnected: "Connect Google Calendar",
  disconnectedHelp: "Reconnect with Google to use your app-created Vitreum calendar. Sign-in requests only the limited calendar.app.created permission.",
  reconnect: "Reconnect with Google",
  setupFailed: "Calendar setup needs attention",
  setupHelp: "Enable the Vitreum calendar and its notifications in Google Calendar, then check setup again. Phone notification delivery still depends on your Google and device settings.",
  retrySetup: "Check setup again",
  recovery: "Recover your app-created calendar",
  recoveryHelp: "Open Google Calendar settings, find the secondary calendar created by Vitreum, copy its calendar ID, and enter it here. We verify that exact ID instead of searching by name.",
  provisioningHelp: "Calendar setup is still being confirmed. Check the status again or recover the exact calendar ID if you already have it.",
  recoverLabel: "Google Calendar ID",
  recoverSubmit: "Recover calendar",
  calendarId: "App-created calendar ID",
  eventsTitle: "Live events",
  eventsHelp: "Events are read live from your app-created Google Calendar. Vitreum does not keep an event mirror.",
  eventsLoading: "Loading calendar events…",
  eventLoadError: "We couldn’t load calendar events.",
  noEvents: "No events in this calendar.",
  createTitle: "Create event",
  titleLabel: "Title",
  startLabel: "Start",
  endLabel: "End",
  timeZoneLabel: "Time zone",
  noteLabel: "Note",
  reminderLabel: "Reminder minutes before start (blank for Google default)",
  clearRemindersLabel: "Clear reminders",
  createSubmit: "Create event",
  creating: "Creating…",
  manage: "Manage event",
  rescheduleTitle: "Reschedule",
  newStart: "New start",
  newEnd: "New end",
  saveTimes: "Save new time",
  noteUpdate: "Update note",
  updateNote: "Save note",
  reminderUpdate: "Event reminder",
  setReminder: "Set reminder",
  clearReminders: "Clear reminders",
  cancelEvent: "Cancel event",
  remindersDefault: "Google Calendar default",
  noReminders: "No reminders",
  minutesBefore: "{minutes} minutes before",
  actionSucceeded: "Calendar updated.",
  genericError: "Calendar could not complete that request. Please try again.",
  missingFields: "Missing: {fields}",
  invalidReminder: "Enter a whole number of minutes or leave the reminder blank.",
  outcomes: {
    awaiting_input: "Enter the missing calendar details and try again.",
    awaiting_authorization: "Reconnect your Google account to use Calendar.",
    conflict: "The calendar event changed in Google Calendar. Review it before trying again.",
    ambiguous: "The calendar action could not be confirmed. Review Google Calendar before retrying.",
    failed: "Calendar is unavailable right now. Please try again later."
  }
};

const fa: CalendarStrings = {
  title: "تقویم",
  loading: "در حال بارگذاری تقویم…",
  statusError: "تقویم بارگذاری نشد.",
  retry: "تلاش دوباره",
  refresh: "تازه‌سازی",
  ready: "تقویم آماده است",
  disconnected: "اتصال Google Calendar",
  disconnectedHelp: "برای استفاده از تقویم ساخته‌شده توسط Vitreum دوباره با گوگل وارد شوید. ورود فقط مجوز محدود calendar.app.created را درخواست می‌کند.",
  reconnect: "اتصال دوباره به گوگل",
  setupFailed: "تنظیم تقویم نیاز به بررسی دارد",
  setupHelp: "تقویم Vitreum و اعلان‌های آن را در Google Calendar فعال کنید و دوباره بررسی کنید. تحویل اعلان به تلفن به تنظیمات گوگل و دستگاه شما بستگی دارد.",
  retrySetup: "بررسی دوباره تنظیمات",
  recovery: "بازیابی تقویم ساخته‌شده",
  recoveryHelp: "در تنظیمات Google Calendar تقویم ثانویه ساخته‌شده توسط Vitreum را پیدا کنید، شناسه آن را کپی کنید و اینجا وارد کنید. شناسه دقیق بررسی می‌شود و جست‌وجو بر اساس نام انجام نمی‌شود.",
  provisioningHelp: "تنظیم تقویم هنوز در حال بررسی است. وضعیت را دوباره بررسی کنید یا اگر شناسه دقیق را دارید همان را بازیابی کنید.",
  recoverLabel: "شناسه Google Calendar",
  recoverSubmit: "بازیابی تقویم",
  calendarId: "شناسه تقویم ساخته‌شده",
  eventsTitle: "رویدادهای زنده",
  eventsHelp: "رویدادها به‌صورت زنده از Google Calendar ساخته‌شده خوانده می‌شوند و کپی محلی نگهداری نمی‌شود.",
  eventsLoading: "در حال بارگذاری رویدادهای تقویم…",
  eventLoadError: "رویدادهای تقویم بارگذاری نشد.",
  noEvents: "رویدادی در این تقویم نیست.",
  createTitle: "ساخت رویداد",
  titleLabel: "عنوان",
  startLabel: "شروع",
  endLabel: "پایان",
  timeZoneLabel: "منطقه زمانی",
  noteLabel: "یادداشت",
  reminderLabel: "یادآور چند دقیقه قبل از شروع (خالی برای پیش‌فرض گوگل)",
  clearRemindersLabel: "حذف یادآورها",
  createSubmit: "ساخت رویداد",
  creating: "در حال ساخت…",
  manage: "مدیریت رویداد",
  rescheduleTitle: "تغییر زمان",
  newStart: "شروع جدید",
  newEnd: "پایان جدید",
  saveTimes: "ذخیره زمان جدید",
  noteUpdate: "به‌روزرسانی یادداشت",
  updateNote: "ذخیره یادداشت",
  reminderUpdate: "یادآور رویداد",
  setReminder: "تنظیم یادآور",
  clearReminders: "حذف یادآورها",
  cancelEvent: "لغو رویداد",
  remindersDefault: "پیش‌فرض Google Calendar",
  noReminders: "بدون یادآور",
  minutesBefore: "{minutes} دقیقه قبل",
  actionSucceeded: "تقویم به‌روزرسانی شد.",
  genericError: "تقویم نتوانست این درخواست را انجام دهد. دوباره تلاش کنید.",
  missingFields: "موارد لازم: {fields}",
  invalidReminder: "تعداد دقیقه را به‌صورت عدد صحیح وارد کنید یا یادآور را خالی بگذارید.",
  outcomes: {
    awaiting_input: "اطلاعات لازم تقویم را وارد کنید و دوباره تلاش کنید.",
    awaiting_authorization: "برای استفاده از تقویم، اتصال حساب گوگل را دوباره برقرار کنید.",
    conflict: "رویداد در Google Calendar تغییر کرده است. پیش از تلاش دوباره آن را بررسی کنید.",
    ambiguous: "نتیجه اقدام تقویم تأیید نشد. پیش از تلاش دوباره Google Calendar را بررسی کنید.",
    failed: "تقویم الان در دسترس نیست. بعداً دوباره تلاش کنید."
  }
};

export function readCalendarLocale(): CalendarLocale {
  const language = typeof navigator !== "undefined"
    ? navigator.language
    : typeof document !== "undefined"
      ? document.documentElement.lang
      : "en";
  return language.toLowerCase().startsWith("fa") ? "fa" : "en";
}

export function getCalendarStrings(locale: CalendarLocale) {
  return locale === "fa" ? fa : en;
}
