export type HandoffsLocale = "fa" | "en";

export type HandoffsStrings = {
  title: string;
  loading: string;
  loadError: string;
  retry: string;
  refresh: string;
  empty: string;
  directReplyNotice: string;
  contactLabel: string;
  reasonLabel: string;
  latestMessageLabel: string;
  handedOffLabel: string;
  replyLabel: string;
  replyPlaceholder: string;
  send: string;
  sending: string;
  resume: string;
  resuming: string;
  replySent: string;
  replyFailed: string;
  resumed: string;
  genericError: string;
  channels: {
    dm: string;
    comment: string;
    other: string;
  };
};

const en: HandoffsStrings = {
  title: "Handoffs",
  loading: "Loading handoffs…",
  loadError: "We couldn’t load handoffs.",
  retry: "Try again",
  refresh: "Refresh",
  empty: "There are no open handoffs right now.",
  directReplyNotice: "Your reply is sent directly to this contact through Instagram without AI.",
  contactLabel: "Contact",
  reasonLabel: "Why this was handed off",
  latestMessageLabel: "Latest message from the contact",
  handedOffLabel: "Handed off",
  replyLabel: "Reply directly",
  replyPlaceholder: "Write your reply to the contact…",
  send: "Send reply",
  sending: "Sending…",
  resume: "Resume assistant",
  resuming: "Resuming…",
  replySent: "Your reply was sent to the contact.",
  replyFailed: "The reply was not confirmed. Your text is still here so you can try again.",
  resumed: "The assistant will handle this conversation again.",
  genericError: "Handoffs could not complete that request. Please try again.",
  channels: {
    dm: "Instagram DM",
    comment: "Public comment",
    other: "Conversation"
  }
};

const fa: HandoffsStrings = {
  title: "ارجاع‌ها",
  loading: "در حال بارگذاری ارجاع‌ها…",
  loadError: "ارجاع‌ها بارگذاری نشدند.",
  retry: "تلاش دوباره",
  refresh: "تازه‌سازی",
  empty: "در حال حاضر ارجاع باز وجود ندارد.",
  directReplyNotice: "پاسخ شما بدون هوش مصنوعی مستقیماً برای همین مخاطب از طریق اینستاگرام ارسال می‌شود.",
  contactLabel: "مخاطب",
  reasonLabel: "دلیل ارجاع",
  latestMessageLabel: "آخرین پیام مخاطب",
  handedOffLabel: "زمان ارجاع",
  replyLabel: "پاسخ مستقیم",
  replyPlaceholder: "پاسخ خود را برای مخاطب بنویسید…",
  send: "ارسال پاسخ",
  sending: "در حال ارسال…",
  resume: "بازگرداندن به دستیار",
  resuming: "در حال بازگرداندن…",
  replySent: "پاسخ شما برای مخاطب ارسال شد.",
  replyFailed: "ارسال پاسخ تأیید نشد. متن شما باقی مانده تا دوباره تلاش کنید.",
  resumed: "دستیار دوباره این گفتگو را مدیریت می‌کند.",
  genericError: "انجام این درخواست ممکن نشد. دوباره تلاش کنید.",
  channels: {
    dm: "دایرکت اینستاگرام",
    comment: "کامنت عمومی",
    other: "گفتگو"
  }
};

export function readHandoffsLocale(): HandoffsLocale {
  const language = typeof navigator !== "undefined"
    ? navigator.language
    : typeof document !== "undefined"
      ? document.documentElement.lang
      : "en";
  return language.toLowerCase().startsWith("fa") ? "fa" : "en";
}

export function getHandoffsStrings(locale: HandoffsLocale) {
  return locale === "fa" ? fa : en;
}
