#!/usr/bin/env python3
"""Build the canonical Vitreum <-> Zernio capability and interaction dataset.

The map is a read-only projection of the already pinned Vitreum integration artifacts:
the 170-operation Instagram manifest, the typed request/response projection, the
provider contract field notes, and the 35 typed webhook contracts. It never calls
Zernio, never broadens the operation manifest, and does not read deployment or test
status into the logical circuit.

Usage:
    python3 ops/verification/build_capability_circuit.py --write
    python3 ops/verification/build_capability_circuit.py   # verify generated file
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from collections import Counter, defaultdict
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / "research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json"
PROJECTION = ROOT / "research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json"
MATRIX = ROOT / "research/p1-04-4-zernio-instagram-v2/instagram_customer_capability_matrix.json"
EVENTS = ROOT / "research/p1-04-4-zernio-instagram-v2/instagram_v2_webhook_event_manifest.json"
REGISTRY = ROOT / "backend/src/Vitreum.Social/ZernioWebhookContractRegistry.cs"
OUTPUT = ROOT / "frontend/public/capability-map/data.js"

RESTRICTED_FIELD_KINDS = {
    "not_instagram": {
        "kind": "not_instagram",
        "labelFa": "در قرارداد Instagram پشتیبانی نمی‌شود",
        "noteFa": "قرارداد Zernio این فیلد یا حالت را برای Instagram محدود اعلام کرده است.",
    },
    "provider_restricted": {
        "kind": "provider_restricted",
        "labelFa": "مشروط به مجوز/نوع اتصال ارائه‌دهنده",
        "noteFa": "استفاده از این فیلد به شرایط مجوز یا نوع اتصال در سمت ارائه‌دهنده وابسته است.",
    },
    "deferred_outside_instagram_plan": {
        "kind": "outside_instagram_scope",
        "labelFa": "وابسته به اتصال یا دامنه جداگانه",
        "noteFa": "این فیلد به قابلیت یا اتصال جداگانه‌ای خارج از دامنه حساب اجتماعی Instagram وابسته است.",
    },
}

ROW_RESTRICTIONS = {
    "createMetricReport": {
        "availability": "blocked",
        "fa": "این عملیات گزارش ناهمگام Meta Ads را از یک حساب تبلیغاتی متصل‌شده اجرا می‌کند و متریک‌های حساب اجتماعی Instagram را پوشش نمی‌دهد؛ به اتصال جداگانه Meta Ads و مقدار adAccountId نیاز دارد.",
        "en": "The provider operation starts a Meta Ads async insights report (source meta-ads), requires a separately connected Meta ads account/adAccountId, and does not report connected Instagram social-account metrics.",
        "basis": "توصیف عملیات در OpenAPI و یادداشت قرارداد فیلدهای Matrix",
    },
    "deleteMessage": {
        "availability": "blocked",
        "fa": "قرارداد فعلی v2 می‌گوید Instagram برای حذف پیام پاسخ 400 platform_api_error می‌دهد. حذف گفتگو نسخه ذخیره‌شده صندوق ورودی ارائه‌دهنده را جداگانه حذف می‌کند.",
        "en": "The current v2 deleteMessage description states Instagram answers 400 platform_api_error. Delete conversation removes the provider inbox copy separately.",
        "basis": "توصیف عملیات deleteMessage در OpenAPI",
    },
    "updateMessage": {
        "availability": "blocked",
        "fa": "قرارداد فعلی v2 ویرایش پیام را فقط برای Telegram و iMessage مجاز می‌داند و برای سایر پلتفرم‌ها از جمله Instagram پاسخ 400 platform_not_supported را ثبت کرده است.",
        "en": "The current v2 updateMessage description limits editing to Telegram and iMessage and says other platforms answer 400 platform_not_supported.",
        "basis": "توصیف عملیات updateMessage در OpenAPI",
    },
    "createPostPlatformDeletion": {
        "availability": "blocked",
        "fa": "توصیف عملیات می‌گوید Instagram پاسخ HTTP 400 می‌دهد چون حذف پست منتشرشده از طریق برنامه‌ها برای Instagram مجاز نیست؛ هرچند شمارشی مشترک، instagram را هم دارد.",
        "en": "The operation description explicitly says Instagram returns HTTP 400 because Instagram does not let apps delete published posts. The shared request enum still includes instagram.",
        "basis": "توصیف عملیات createPostPlatformDeletion در OpenAPI",
    },
    "likePost": {
        "availability": "conditional",
        "fa": "ارائه‌دهنده این عملیات را به نقش‌های برنامه Meta با دسترسی Standard Access برای instagram_manage_engagement و اتصال Facebook Login محدود کرده است؛ حساب‌های عادی مشتری پاسخ PLATFORM_BETA_RESTRICTED می‌گیرند.",
        "en": "The provider limits this to Meta app roles with Standard Access instagram_manage_engagement and to Facebook Login connections. Ordinary customer accounts receive PLATFORM_BETA_RESTRICTED.",
        "basis": "قرارداد ارائه‌دهنده در Matrix قابلیت‌ها",
    },
    "unlikePost": {
        "availability": "conditional",
        "fa": "ارائه‌دهنده این عملیات را به نقش‌های برنامه Meta با دسترسی Standard Access برای instagram_manage_engagement و اتصال Facebook Login محدود کرده است؛ حساب‌های عادی مشتری پاسخ PLATFORM_BETA_RESTRICTED می‌گیرند.",
        "en": "The provider limits this to Meta app roles with Standard Access instagram_manage_engagement and to Facebook Login connections. Ordinary customer accounts receive PLATFORM_BETA_RESTRICTED.",
        "basis": "قرارداد ارائه‌دهنده در Matrix قابلیت‌ها",
    },
    "createCommentPrivateReply": {
        "availability": "conditional",
        "fa": "صلاحیت ارائه‌دهنده برای پاسخ خصوصی همچنان اعمال می‌شود؛ این عملیات به حساب Instagram متصل در همان زمینه محدود است.",
        "en": "Provider eligibility still applies to private replies; the action is bound to the workspace Instagram account.",
        "basis": "یادداشت قرارداد Matrix قابلیت‌ها",
    },
}

AREA_ORDER = [
    "account",
    "connection",
    "profile",
    "business",
    "inbox",
    "comments",
    "mentions",
    "publishing",
    "media",
    "external_posts",
    "analytics",
    "automation_primitives",
    "automations",
    "webhooks",
    "lead_forms",
    "provider_operations",
    "jobs",
]

FAMILIES = {
    "identity": {
        "labelFa": "هویت، اتصال و زمینه",
        "summaryFa": "حساب متصل، پروفایل Zernio، اتصال‌ها و موجودیت‌های تجاری/تبلیغاتی.",
        "areas": ["account", "connection", "profile", "business"],
        "color": "#6fcab9",
    },
    "engage": {
        "labelFa": "گفتگو و تعامل",
        "summaryFa": "گفتگوها، پیام‌ها، نظرات، منشن‌ها و کنش‌های پاسخ/تعامل.",
        "areas": ["inbox", "comments", "mentions"],
        "color": "#e0a15c",
    },
    "content": {
        "labelFa": "محتوا، رسانه و بینش",
        "summaryFa": "نشر، صف، رسانه، پست‌های بیرونی و متریک‌ها/پنجره‌های رصد.",
        "areas": ["publishing", "media", "external_posts", "analytics"],
        "color": "#79b8dc",
    },
    "control": {
        "labelFa": "مدیریت، رویداد و اپراتور",
        "summaryFa": "خودکارسازی سمت ارائه‌دهنده، وب‌هوک‌ها، فرم‌های سرنخ، صورتحساب و Jobها.",
        "areas": ["automation_primitives", "automations", "webhooks", "lead_forms", "provider_operations", "jobs"],
        "color": "#b5a7e8",
    },
}

AREA_INFO = {
    "account": {
        "fa": "حساب‌های متصل",
        "summaryFa": "خواندن حساب و قابلیت‌ها، سلامت و محدودیت‌های حساب، دعوت‌های همکاری، اشتراک‌گذاری صفحه و ترمیم اشتراک وب‌هوک حساب.",
        "basisFa": "گروه account در manifest عملیات Instagram",
        "interactions": ["account_status", "account_eligibility", "collaboration_handling", "connection_lifecycle"],
    },
    "connection": {
        "fa": "اتصال و راه‌اندازی اتصال",
        "summaryFa": "چرخه اتصال حساب، دامنه‌های ورود، دعوت‌نامه‌های اتصال، برنامه‌های OAuth، تنظیمات جریان اتصال و تکمیل/کد اتصال.",
        "basisFa": "گروه connection در manifest عملیات Instagram",
        "interactions": ["connection_lifecycle", "operator_connection_setup"],
    },
    "profile": {
        "fa": "پروفایل‌های Zernio",
        "summaryFa": "ساخت، خواندن، فهرست و ویرایش پروفایل‌هایی که حساب‌ها و عملیات در آن‌ها ساماندهی می‌شوند.",
        "basisFa": "گروه profile در manifest عملیات Instagram",
        "interactions": ["profile_admin", "connection_lifecycle"],
    },
    "business": {
        "fa": "موجودیت‌های تجاری و تبلیغاتی",
        "summaryFa": "کشف کسب‌وکارها، شرکای تجاری، حساب‌های تبلیغاتی قابل‌دسترس و کاربران صفحه متصل به نمونه‌های تجاری Meta.",
        "basisFa": "گروه business در manifest عملیات Instagram",
        "interactions": ["business_admin", "account_eligibility"],
    },
    "inbox": {
        "fa": "صندوق ورودی و پیام‌ها",
        "summaryFa": "فهرست/جستجوی گفتگوها و پیام‌ها، خواندن جزئیات، ارسال پیام، پاسخ‌ها، واکنش‌ها، کنترل گفتگو، نشانگر تایپ، خوانده‌شدن و پاک‌سازی داده گفتگو.",
        "basisFa": "گروه inbox در manifest عملیات Instagram",
        "interactions": ["inbox_view", "reply_dispatch", "message_controls", "message_maintenance", "inbox_search"],
    },
    "comments": {
        "fa": "نظرات و تعامل با پست",
        "summaryFa": "فهرست و مدیریت نظرات، پاسخ عمومی و خصوصی، نظرات روی پست‌های دارای نظر و لایک/لغو لایک پست.",
        "basisFa": "گروه comments در manifest عملیات Instagram",
        "interactions": ["comment_view", "comment_moderation", "post_like"],
    },
    "mentions": {
        "fa": "منشن‌ها",
        "summaryFa": "فهرست منشن‌های رسانه‌ها و نظرات، همگام‌سازی منشن‌ها و پاسخ به منشن.",
        "basisFa": "گروه mentions در manifest عملیات Instagram",
        "interactions": ["mention_handling", "reply_dispatch"],
    },
    "publishing": {
        "fa": "نشر، صف و چرخه پست",
        "summaryFa": "ساخت/اعتبارسنجی/ویرایش/حذف پست، صف و زمان‌بندی، تأیید، تلاش مجدد، بازیافت، پست‌های منقضی‌شده، تنظیمات نظر و نظرسنجی پست.",
        "basisFa": "گروه publishing در manifest عملیات Instagram",
        "interactions": ["publish_compose", "publish_recovery", "approval_flow", "queue_planning", "post_controls", "post_insights"],
    },
    "media": {
        "fa": "رسانه",
        "summaryFa": "آماده‌سازی رسانه، ساخت لینک آپلود، شروع/تکمیل آپلود، دریافت وضعیت لینک آپلود و اعتبارسنجی رسانه در برابر محدودیت‌ها.",
        "basisFa": "گروه media در manifest عملیات Instagram",
        "interactions": ["media_prepare", "media_upload"],
    },
    "external_posts": {
        "fa": "پست‌های بیرون از Zernio",
        "summaryFa": "فهرست و همگام‌سازی پست‌هایی که حساب بیرون از Zernio منتشر کرده است.",
        "basisFa": "گروه external_posts در manifest عملیات Instagram",
        "interactions": ["external_posts_sync", "post_insights"],
    },
    "analytics": {
        "fa": "تحلیل، متریک و رصد",
        "summaryFa": "متریک‌های حساب/صندوق ورودی/پست، کاتالوگ متریک، بینش‌های زنده، پنجره‌های رصد پست و گزارش ناهمگام Meta Ads.",
        "basisFa": "گروه analytics در manifest عملیات Instagram",
        "interactions": ["analytics_view", "tracking_windows", "ads_report"],
    },
    "automation_primitives": {
        "fa": "ابزارهای خودکارسازی Zernio",
        "summaryFa": "ساخت، فهرست، ویرایش، فعال/غیرفعال‌سازی، اجرای آزمایشی و مدیریت اجرای خودکارسازی‌ها، تنظیمات و ثبت‌نام مخاطبان در سمت ارائه‌دهنده.",
        "basisFa": "گروه automation_primitives در manifest عملیات Instagram",
        "interactions": ["automation_ops", "async_job_tracking"],
    },
    "automations": {
        "fa": "قالب‌های خودکارسازی",
        "summaryFa": "فهرست و خواندن قالب‌های خودکارسازی و دریافت نمونه بدنه برای اجرای آزمایشی خودکارسازی.",
        "basisFa": "گروه automations در manifest عملیات Instagram",
        "interactions": ["provider_automation_templates", "automation_ops"],
    },
    "webhooks": {
        "fa": "مدیریت وب‌هوک‌ها",
        "summaryFa": "مدیریت اشتراک‌های وب‌هوک، تحویل‌ها، اعتبارنامه‌ها، ارسال مجدد و ارسال رخداد آزمایشی؛ رویدادهای تایپ‌شده ورودی از کانال وب‌هوک Zernio می‌آیند.",
        "basisFa": "گروه webhooks در manifest عملیات Instagram",
        "interactions": ["webhook_ops", "operator_delivery_debug"],
    },
    "lead_forms": {
        "fa": "فرم‌های سرنخ",
        "summaryFa": "ساخت فرم سرنخ روی صفحه Meta یا حساب LinkedIn و ارسال سرنخ آزمایشی به فرم Meta.",
        "basisFa": "گروه lead_forms در manifest عملیات Instagram",
        "interactions": ["lead_form_ops"],
    },
    "provider_operations": {
        "fa": "مصرف، هزینه و صورتحساب ارائه‌دهنده",
        "summaryFa": "خواندن شمارنده‌های مصرف، هزینه صورت‌حساب‌شده، نمای صورتحساب و اعتبارهای ماهانه/یک‌باره در سطح تیم ارائه‌دهنده.",
        "basisFa": "گروه provider_operations در manifest عملیات Instagram",
        "interactions": ["operator_billing_usage"],
    },
    "jobs": {
        "fa": "Jobهای ناهمگام",
        "summaryFa": "خواندن وضعیت و نتیجه Jobهایی که عملیات ناهمگام دیگر با شناسه jobId برمی‌گردانند.",
        "basisFa": "گروه jobs در manifest عملیات Instagram",
        "interactions": ["async_job_tracking"],
    },
}

EFFECTS = {
    "read": {
        "labelFa": "خوانش و جستجو",
        "shortFa": "بدون تغییر وضعیت سمت ارائه‌دهنده",
        "descriptionFa": "این عملیات داده یا وضعیت را می‌خواند/جستجو می‌کند و وضعیت سمت Zernio یا Instagram را تغییر نمی‌دهد.",
        "color": "#72d5c4",
    },
    "outbound_action": {
        "labelFa": "کنش بیرونی",
        "shortFa": "ارسال پیام/پاسخ/تعامل به بیرون",
        "descriptionFa": "این عملیات یک کنش ارتباطی یا تعاملی را به سمت Instagram/Zernio ارسال می‌کند و ممکن است وضعیت قابل‌مشاهده در بیرون ایجاد کند.",
        "color": "#e0a15c",
    },
    "provider_mutation": {
        "labelFa": "تغییر وضعیت سمت ارائه‌دهنده",
        "shortFa": "ایجاد/ویرایش/حذف وضعیت در Zernio",
        "descriptionFa": "این عملیات با فراخوانی صریح، منبع یا وضعیتی را در Zernio/ارائه‌دهنده ایجاد، ویرایش یا حذف می‌کند.",
        "color": "#e4ad62",
    },
    "provider_management": {
        "labelFa": "مدیریت داخلی/اپراتوری",
        "shortFa": "مدیریت تنظیمات یا منبع سمت ارائه‌دهنده",
        "descriptionFa": "این عملیات با نقش قراردادی اپراتور ارائه‌دهنده برای مدیریت تنظیمات، خودکارسازی، وب‌هوک یا منابع داخلی Zernio تعریف شده است.",
        "color": "#b5a7e8",
    },
}

ROLES = {
    "core": {"labelFa": "هسته قرارداد", "descriptionFa": "در نقش‌بندی manifest به‌عنوان عملیات اصلی دامنه Instagram آمده است."},
    "optional": {"labelFa": "اختیاری/مشروط", "descriptionFa": "در نقش‌بندی manifest به‌عنوان عملیات اختیاری یا مشروط آمده است."},
    "provider_operator": {"labelFa": "اپراتور ارائه‌دهنده", "descriptionFa": "در نقش‌بندی manifest برای مدیریت یا دید اپراتوری Zernio تعریف شده است."},
}

INTERACTIONS = {
    "account_status": {
        "labelFa": "مشاهده وضعیت و سلامت حساب",
        "descriptionFa": "نمایش حساب‌های متصل، وضعیت پلتفرم، محدودیت‌ها و سلامت ذخیره‌شده یا زنده آن‌ها.",
        "channel": "read",
        "basisFa": "عملیات account و رویدادهای account.*",
    },
    "account_eligibility": {
        "labelFa": "ارزیابی امکان انتشار یا پیام‌رسانی",
        "descriptionFa": "استفاده از قابلیت‌ها، محدودیت‌های انتشار و مصرف روزانه برای تصمیم درباره اقدام بعدی.",
        "channel": "read",
        "basisFa": "عملیات capabilities/publishing-limits/daily-post-usage و business",
    },
    "collaboration_handling": {
        "labelFa": "رسیدگی به دعوت همکاری",
        "descriptionFa": "دیدن دعوت‌های همکاری و پاسخ پذیرش/رد آن‌ها.",
        "channel": "action",
        "basisFa": "عملیات collaboration-invites و collaborators",
    },
    "connection_lifecycle": {
        "labelFa": "اتصال، قطع یا ترمیم اتصال حساب",
        "descriptionFa": "شروع/تکمیل اتصال، ویرایش تنظیمات اتصال، قطع اتصال یا بررسی/ترمیم سلامت و اشتراک وب‌هوک حساب.",
        "channel": "action",
        "basisFa": "عملیات connection/account lifecycle",
    },
    "operator_connection_setup": {
        "labelFa": "راه‌اندازی زیرساخت اتصال",
        "descriptionFa": "مدیریت دامنه‌های اتصال، دعوت‌نامه‌ها، برنامه‌های OAuth و تنظیمات جریان اتصال میزبانی‌شده.",
        "channel": "action",
        "basisFa": "عملیات connection domains/invites/oauth-apps/settings",
    },
    "profile_admin": {
        "labelFa": "مدیریت پروفایل‌های Zernio",
        "descriptionFa": "ساخت، خواندن یا تغییر پروفایلی که زمینه اتصال و عملیات را نگه می‌دارد.",
        "channel": "action",
        "basisFa": "عملیات /profiles",
    },
    "business_admin": {
        "labelFa": "کشف یا مدیریت موجودیت تجاری/تبلیغاتی",
        "descriptionFa": "دیدن کسب‌وکارها، شرکای تجاری، حساب‌های تبلیغاتی یا کاربران صفحه و اشتراک‌گذاری صفحه.",
        "channel": "action",
        "basisFa": "عملیات business",
    },
    "inbox_view": {
        "labelFa": "نمایش گفتگوها و پیام‌ها",
        "descriptionFa": "مرور فهرست گفتگوها، جزئیات گفتگو، پیام‌ها، پیوست‌ها یا جستجوی آن‌ها.",
        "channel": "read",
        "basisFa": "عملیات خواندنی inbox و رویدادهای message/conversation/reaction/referral",
    },
    "reply_dispatch": {
        "labelFa": "ارسال پاسخ یا پیام",
        "descriptionFa": "ارسال پیام در گفتگو، پاسخ به نظر یا منشن، یا پاسخ خصوصی به نویسنده نظر.",
        "channel": "action",
        "basisFa": "عملیات send/private-reply/reply",
    },
    "message_controls": {
        "labelFa": "کنترل تعامل گفتگو",
        "descriptionFa": "ثبت واکنش، علامت‌گذاری خوانده‌شده، نشانگر تایپ یا درخواست/واگذاری/آزادسازی کنترل گفتگو.",
        "channel": "action",
        "basisFa": "عملیات reactions/reads/typing-indicators/thread-control",
    },
    "message_maintenance": {
        "labelFa": "نگهداری و پاک‌سازی داده گفتگو",
        "descriptionFa": "بایگانی/بازگشایی یا حذف گفتگو و پاک‌سازی داده ذخیره‌شده گفتگوها.",
        "channel": "action",
        "basisFa": "عملیات deleteConversation/updateConversation/purgeConversations",
    },
    "inbox_search": {
        "labelFa": "جستجو در گفتگوها و پیام‌ها",
        "descriptionFa": "جستجوی گفتگو بر اساس مخاطب یا متن پیام در بازه زمانی.",
        "channel": "read",
        "basisFa": "عملیات searchConversations/searchMessages",
    },
    "comment_view": {
        "labelFa": "مرور نظرات",
        "descriptionFa": "دیدن نظرات یک پست/آگهی یا فهرست پست‌های دارای نظر.",
        "channel": "read",
        "basisFa": "عملیات listPostComments/listCommentedPosts",
    },
    "comment_moderation": {
        "labelFa": "پاسخ یا مدیریت نظر",
        "descriptionFa": "ایجاد نظر، پاسخ عمومی، پاسخ خصوصی، ویرایش/مدیریت یا حذف نظر.",
        "channel": "action",
        "basisFa": "عملیات comments",
    },
    "post_like": {
        "labelFa": "لایک یا لغو لایک پست",
        "descriptionFa": "ثبت یا حذف لایک حساب روی پست؛ در قرارداد فعلی با محدودیت مجوز/اتصال ارائه‌دهنده همراه است.",
        "channel": "action",
        "basisFa": "عملیات likePost/unlikePost",
    },
    "media_prepare": {
        "labelFa": "آماده‌سازی و اعتبارسنجی رسانه",
        "descriptionFa": "آماده‌سازی فایل برای پلتفرم یا بررسی URL رسانه در برابر محدودیت‌ها.",
        "channel": "action",
        "basisFa": "عملیات media preparations/validations",
    },
    "media_upload": {
        "labelFa": "آپلود رسانه",
        "descriptionFa": "ساخت لینک آپلود، شروع و تکمیل آپلود و دریافت وضعیت لینک/فایل.",
        "channel": "action",
        "basisFa": "عملیات media uploads/upload-links",
    },
    "publish_compose": {
        "labelFa": "ساخت، زمان‌بندی یا ویرایش محتوا",
        "descriptionFa": "ساخت پست، اعتبارسنجی پیش از انتشار، ویرایش پست یا ساخت Job واردکردن/ویرایش گروهی.",
        "channel": "action",
        "basisFa": "عملیات publishing compose/validate/post-jobs",
    },
    "publish_recovery": {
        "labelFa": "بازیابی و پیگیری انتشار",
        "descriptionFa": "تلاش مجدد برای مقاصد ناموفق، لغو/حذف پست منتشرنشده، مخفی‌کردن پست یا حذف از یک پلتفرم (با محدودیت‌های مستند).",
        "channel": "action",
        "basisFa": "عملیات retries/deletePost/hidePost/platform-deletions",
    },
    "approval_flow": {
        "labelFa": "بررسی و تأیید محتوا",
        "descriptionFa": "پاسخ به پست در انتظار تأیید یا تنظیم گزینه نیازمند تأیید در قرارداد پست.",
        "channel": "action",
        "basisFa": "عملیات createPostReview و رویداد post.pending_approval",
    },
    "queue_planning": {
        "labelFa": "برنامه‌ریزی صف انتشار",
        "descriptionFa": "ساخت/ویرایش/حذف صف، دیدن Slot بعدی یا پیش‌نمایش Slotها.",
        "channel": "action",
        "basisFa": "عملیات queues",
    },
    "post_controls": {
        "labelFa": "کنترل وضعیت یا تنظیمات پست",
        "descriptionFa": "خواندن پست و نظرسنجی، تغییر تنظیمات نظر، بازیافت یا حذف/لغو پست.",
        "channel": "action",
        "basisFa": "عملیات posts/comment-settings/recycling/poll",
    },
    "post_insights": {
        "labelFa": "مشاهده عملکرد پست",
        "descriptionFa": "خواندن پست‌ها و متریک‌ها/نظرسنجی/پنجره‌های رصد یا پست‌های بیرونی برای تحلیل عملکرد.",
        "channel": "read",
        "basisFa": "عملیات posts/external-posts/analytics",
    },
    "analytics_view": {
        "labelFa": "نمایش متریک‌ها و بینش‌ها",
        "descriptionFa": "خواندن متریک‌های حساب/صندوق/پست، کاتالوگ متریک یا بینش‌های زنده.",
        "channel": "read",
        "basisFa": "عملیات analytics و رویداد analytics.synced",
    },
    "tracking_windows": {
        "labelFa": "مدیریت پنجره‌های رصد پست",
        "descriptionFa": "ساخت، خواندن یا لغو پنجره رصد برای دنبال‌کردن متریک‌های یک پست در زمان.",
        "channel": "action",
        "basisFa": "عملیات post-windows و رویداد post.tracking_completed",
    },
    "ads_report": {
        "labelFa": "گزارش ناهمگام Meta Ads",
        "descriptionFa": "شروع گزارش Meta Ads از حساب تبلیغاتی جداگانه؛ متریک‌های حساب اجتماعی Instagram را پوشش نمی‌دهد.",
        "channel": "action",
        "basisFa": "عملیات createMetricReport با محدودیت مستند",
    },
    "mention_handling": {
        "labelFa": "مرور، همگام‌سازی و پاسخ منشن",
        "descriptionFa": "دیدن منشن‌ها، همگام‌سازی منشن‌ها یا پاسخ روی رسانه/نظر یا با شناسه رسانه و نظر.",
        "channel": "action",
        "basisFa": "عملیات mentions و رویداد mention.received",
    },
    "external_posts_sync": {
        "labelFa": "مشاهده و همگام‌سازی پست‌های بیرونی",
        "descriptionFa": "فهرست پست‌هایی که بیرون از Zernio منتشر شده‌اند یا شروع همگام‌سازی آن‌ها.",
        "channel": "action",
        "basisFa": "عملیات external_posts و رویدادهای post.external.*",
    },
    "webhook_ops": {
        "labelFa": "مدیریت اشتراک‌های وب‌هوک",
        "descriptionFa": "ساخت/خواندن/ویرایش/حذف وب‌هوک‌ها، دریافت تحویل‌ها، اعتبارنامه‌ها، ارسال مجدد یا رخداد آزمایشی.",
        "channel": "action",
        "basisFa": "عملیات webhooks و کانال رویداد ورودی",
    },
    "operator_delivery_debug": {
        "labelFa": "عیب‌یابی تحویل رویداد",
        "descriptionFa": "بررسی تحویل‌های تیم/وب‌هوک و ارسال مجدد یک تحویل یا رخداد آزمایشی.",
        "channel": "action",
        "basisFa": "عملیات webhook-deliveries/redeliveries/tests",
    },
    "automation_ops": {
        "labelFa": "مدیریت خودکارسازی در سمت Zernio",
        "descriptionFa": "ساخت/فعال‌سازی/توقف/اجرای خودکارسازی، تنظیمات، ثبت‌نام یا حذف مخاطب و مالکیت خودکارسازی؛ انتخاب استفاده از این قابلیت یک تصمیم باز محصول است.",
        "channel": "action",
        "basisFa": "عملیات automation_primitives",
    },
    "provider_automation_templates": {
        "labelFa": "مشاهده قالب‌های خودکارسازی ارائه‌دهنده",
        "descriptionFa": "خواندن قالب‌ها و نمونه اجرای آزمایشی برای ساخت/ارزیابی خودکارسازی سمت Zernio.",
        "channel": "read",
        "basisFa": "عملیات automations",
    },
    "operator_billing_usage": {
        "labelFa": "گزارش مصرف و هزینه ارائه‌دهنده",
        "descriptionFa": "خواندن مصرف، هزینه، صورتحساب یا اعتبارهای تیم در سمت Zernio (دید اپراتوری/مدیریتی).",
        "channel": "read",
        "basisFa": "عملیات provider_operations",
    },
    "async_job_tracking": {
        "labelFa": "پیگیری Job ناهمگام",
        "descriptionFa": "دریافت jobId از عملیات ناهمگام و خواندن وضعیت/نتیجه آن از /jobs/{jobId}.",
        "channel": "read",
        "basisFa": "عملیات با costClass=job یا خروجی Job و عملیات getJob",
    },
    "lead_form_ops": {
        "labelFa": "مدیریت فرم سرنخ",
        "descriptionFa": "ساخت فرم سرنخ روی صفحه Meta/حساب LinkedIn یا ارسال سرنخ آزمایشی؛ ارتباط مستقیم با دامنه اجتماعی Instagram در قرارداد مستند نشده است.",
        "channel": "action",
        "basisFa": "عملیات lead_forms",
    },
    "event_observation": {
        "labelFa": "دریافت و واکنش به رویداد ورودی",
        "descriptionFa": "مصرف رویداد تایپ‌شده وب‌هوک برای به‌روزرسانی وضعیت یا آغاز بررسی/تعامل در Vitreum؛ رویداد به‌خودی‌خود فرمان اجرای عملیات نیست.",
        "channel": "event",
        "basisFa": "قراردادهای ۳۵ رویداد تایپ‌شده در Registry وب‌هوک",
    },
}

AREA_INTERACTIONS_DEFAULT = {
    "account": ["account_status", "connection_lifecycle"],
    "connection": ["connection_lifecycle", "operator_connection_setup"],
    "profile": ["profile_admin"],
    "business": ["business_admin"],
    "inbox": ["inbox_view"],
    "comments": ["comment_view"],
    "mentions": ["mention_handling"],
    "publishing": ["publish_compose"],
    "media": ["media_prepare"],
    "external_posts": ["external_posts_sync"],
    "analytics": ["analytics_view"],
    "automation_primitives": ["automation_ops"],
    "automations": ["provider_automation_templates"],
    "webhooks": ["webhook_ops"],
    "lead_forms": ["lead_form_ops"],
    "provider_operations": ["operator_billing_usage"],
    "jobs": ["async_job_tracking"],
}

EVENT_AREA_OVERRIDES = {
    "post.external.created": "external_posts",
    "post.external.updated": "external_posts",
    "post.external.deleted": "external_posts",
    "post.tracking_completed": "analytics",
    "reaction.received": "inbox",
    "referral.received": "inbox",
    "conversation.started": "inbox",
    "conversation.control_changed": "inbox",
    "message.received": "inbox",
    "message.sent": "inbox",
    "message.edited": "inbox",
    "message.deleted": "inbox",
    "message.read": "inbox",
    "comment.received": "comments",
    "mention.received": "mentions",
    "analytics.synced": "analytics",
}

EVENT_FA = {
    "account.connected": "اتصال حساب (یا اتصال مجدد)",
    "account.disconnected": "قطع اتصال حساب",
    "account.restricted": "محدودشدن حساب از انتشار",
    "account.recovered": "بازگشت امکان انتشار حساب",
    "account.permissions_changed": "تغییر مجوزهای حساب",
    "account.ads.initial_sync_completed": "تکمیل همگام‌سازی اولیه داده‌های تبلیغاتی حساب",
    "account.ads.sync_failed": "شکست همگام‌سازی داده‌های تبلیغاتی حساب",
    "account.ads.sync_recovered": "بازیابی همگام‌سازی داده‌های تبلیغاتی حساب",
    "analytics.synced": "همگام‌سازی تحلیل و متریک‌ها",
    "comment.received": "دریافت نظر جدید",
    "conversation.control_changed": "تغییر مالک کنترل گفتگو",
    "conversation.started": "شروع گفتگو",
    "mention.received": "دریافت منشن",
    "message.deleted": "حذف پیام",
    "message.edited": "ویرایش پیام",
    "message.read": "خوانده‌شدن پیام",
    "message.received": "دریافت پیام",
    "message.sent": "ارسال پیام",
    "post.authenticity_changed": "تغییر وضعیت اصالت پست",
    "post.cancelled": "لغو پست",
    "post.external.created": "ایجاد پست بیرون از Zernio",
    "post.external.deleted": "حذف پست بیرون از Zernio",
    "post.external.updated": "به‌روزرسانی پست بیرون از Zernio",
    "post.failed": "شکست انتشار پست",
    "post.partial": "انتشار جزئی پست",
    "post.pending_approval": "قرارگرفتن پست در انتظار تأیید",
    "post.platform.deleted": "حذف پست در یک پلتفرم",
    "post.platform.failed": "شکست انتشار پست در یک پلتفرم",
    "post.platform.published": "انتشار پست در یک پلتفرم",
    "post.published": "انتشار پست",
    "post.recycled": "بازیافت/بازنشر پست",
    "post.scheduled": "زمان‌بندی پست",
    "post.tracking_completed": "تکمیل پنجره رصد پست",
    "reaction.received": "دریافت یا حذف واکنش",
    "referral.received": "دریافت ارجاع",
}

EVENT_NOTE_FA = {
    "message.received": "در Registry فقط وقتی رویداد تاریخی نباشد، جهت پیام incoming باشد و standby نباشد به‌عنوان دریافت قابل‌اقدام علامت می‌خورد.",
    "message.sent": "رویداد چرخه‌عمر پیام ارسالی؛ حامل شناسه گفتگو و پیام است.",
    "message.edited": "رویداد چرخه‌عمر ویرایش پیام؛ متن ویرایش‌شده و زمان را منتقل می‌کند.",
    "message.deleted": "رویداد چرخه‌عمر حذف پیام.",
    "message.read": "رویداد وضعیت خوانده‌شدن پیام.",
    "reaction.received": "کنش واکنش باید added یا removed باشد؛ مقدار حذف‌شده با پرچم true نگاشت می‌شود.",
    "post.tracking_completed": "رویداد تکمیل رصد پست؛ شناسه پست و پلتفرم را منتقل می‌کند.",
    "analytics.synced": "زمان همگام‌سازی و تعداد پست‌های به‌روزشده را منتقل می‌کند.",
    "comment.received": "شامل شناسه نظر، شناسه پست پلتفرم، نویسنده، متن، زمان و نشانه مالک‌بودن حساب است.",
    "mention.received": "شامل شناسه منشن، رسانه، نظر، authorUrn، محتوا و زمان انتشار است.",
    "referral.received": "شامل گفتگو، فرستنده، مقدار ref و source است.",
}

CONCEPTS = [
    {
        "id": "instagramAccount",
        "labelFa": "هویت حساب Instagram",
        "definitionFa": "مرجع یک حساب Instagram متصل در Zernio و زمینه‌ای که بیشتر عملیات، رویدادها و فیلترها به آن مقید می‌شوند.",
        "sourceFa": "پاسخ عملیات حساب/اتصال و رویدادهای account.*",
        "directionFa": "Zernio → Vitreum (خواندن/رویداد) و Vitreum → Zernio (انتخاب زمینه حساب در فرمان)",
        "identifiers": ["accountId", "platformUserId", "username", "platform", "profileId"],
        "contracts": ["InstagramProviderAccount", "InstagramProviderAccountCapabilities", "account.* webhook contracts"],
        "consumerFa": "نمایش و انتخاب حساب، همه عملیات مقید به accountId/profileId، رویدادها و تحلیل‌ها",
        "constraintsFa": "شناسه حساب، مرز زمینه و مالکیت داده را مشخص می‌کند؛ عملیات و رویدادها بدون زمینه حساب متصل قابل تفسیر نیستند. درگاه‌ها تنها حساب‌های متصل به زمینه جاری را می‌پذیرند.",
        "tags": ["account"],
    },
    {
        "id": "zernioProfile",
        "labelFa": "پروفایل Zernio",
        "definitionFa": "ظرف سازمان‌دهی حساب‌ها، اتصال‌ها، صف‌ها و عملیات در Zernio.",
        "sourceFa": "عملیات /profiles و ارجاع profileId در حساب‌ها/عملیات",
        "directionFa": "Zernio → Vitreum و Vitreum → Zernio",
        "identifiers": ["profileId", "externalId (در فیلتر/عملیات مرتبط)"],
        "contracts": ["InstagramProviderProfile", "Profile request/response models"],
        "consumerFa": "اتصال حساب، صف‌بندی، محدوده فیلترها و گزارش‌ها",
        "constraintsFa": "profileId دامنه برخی فیلترها و منابع (صف، حساب، وب‌هوک/مصرف) را تعیین می‌کند؛ در برخی عملیات از حساب متصل مشتق می‌شود.",
        "tags": ["profile"],
    },
    {
        "id": "connection",
        "labelFa": "اتصال و زیرساخت ورود",
        "definitionFa": "وضعیت و تنظیمات اتصال حساب شامل شناسه اتصال، دامنه‌های ورود، دعوت‌نامه‌ها، برنامه‌های OAuth و تنظیمات جریان میزبانی‌شده.",
        "sourceFa": "عملیات /connections و رویدادهای account.connected/disconnected",
        "directionFa": "عمدتاً Vitreum/Zernio مدیریت → Zernio؛ نتیجه اتصال به‌صورت داده/رویداد برمی‌گردد",
        "identifiers": ["connectionId", "domainId", "inviteId", "appId"],
        "contracts": ["Connection models", "connection domains/invites/oauth-apps/settings models"],
        "consumerFa": "راه‌اندازی اتصال، ترمیم اتصال و مدیریت تنظیمات ورود",
        "constraintsFa": "اعتبارنامه‌ها و تنظیمات حساس اتصال نباید در سطح عمومی نمایش داده شوند؛ حذف OAuth app می‌تواند حساب‌های متصل با آن را جدا کند.",
        "tags": ["connection"],
    },
    {
        "id": "conversation",
        "labelFa": "گفتگو",
        "definitionFa": "رشته پیام‌ها میان حساب متصل و یک مخاطب که با شناسه Zernio و شناسه پلتفرم نمایش داده می‌شود.",
        "sourceFa": "عملیات inbox (list/get/search conversations) و رویدادهای conversation.*/message.*",
        "directionFa": "Zernio → Vitreum (خواندن/رویداد) و ارجاع گفتگو در فرمان‌های ارسال/کنترل",
        "identifiers": ["conversationId", "platformConversationId", "accountId", "participantId", "participantUsername"],
        "contracts": ["InstagramProviderConversation", "Conversation response models", "conversation.* webhook payloads"],
        "consumerFa": "نمایش صندوق ورودی، ارسال پاسخ، واکنش/کنترل گفتگو و جستجو",
        "constraintsFa": "conversationId می‌تواند شناسه Zernio یا platformConversationId منطبق با یک گفتگوی همان حساب باشد؛ فیلتر folder=requests در قرارداد فعلی فقط برای Facebook Page است و برای Instagram پاسخ platform_limitation دارد.",
        "tags": ["conversation"],
    },
    {
        "id": "message",
        "labelFa": "پیام",
        "definitionFa": "یک پیام مشخص در گفتگو شامل جهت، فرستنده، متن/پیوست، واکنش‌ها و وضعیت چرخه‌عمر.",
        "sourceFa": "رویدادهای message.*، عملیات listConversationMessages/searchMessages و نتیجه sendMessage",
        "directionFa": "هر دو جهت: ورودی از وب‌هوک/خواندن و خروجی از ارسال Vitreum → Zernio",
        "identifiers": ["messageId / platformMessageId", "conversationId", "sender.id"],
        "contracts": ["InstagramProviderSentMessage", "Message response models", "message.* webhook payloads"],
        "consumerFa": "نمایش متن گفتگو، پاسخ‌دادن، واکنش، علامت خوانده‌شدن و جستجو",
        "constraintsFa": "در قرارداد فعلی v2 حذف پیام برای Instagram پاسخ 400 platform_api_error دارد و ویرایش پیام فقط Telegram/iMessage را پوشش می‌دهد؛ این دو عملیات در محدودیت‌های خود ثبت شده‌اند.",
        "tags": ["message"],
    },
    {
        "id": "post",
        "labelFa": "پست",
        "definitionFa": "یک محتوای منتشرشده یا زمان‌بندی‌شده در Zernio؛ شناسه داخلی Zernio با شناسه پلتفرم و شناسه خارجی متفاوت است.",
        "sourceFa": "عملیات publishing/external_posts/posts و رویدادهای post.*",
        "directionFa": "Vitreum → Zernio (ساخت/ویرایش/زمان‌بندی/کنترل) و Zernio/پلتفرم → Vitreum (خواندن/رویداد)",
        "identifiers": ["postId (Zernio)", "platformPostId", "externalId", "platforms[].accountId"],
        "contracts": ["InstagramProviderPost", "InstagramProviderCreatePostRequest", "post.* webhook payloads"],
        "consumerFa": "ساخت و مدیریت محتوا، صف/زمان‌بندی، نمایش وضعیت انتشار، تحلیل عملکرد و پاسخ به نظر",
        "constraintsFa": "postId شناسه Zernio است و نباید با platformPostId اشتباه شود؛ حذف پست فقط برای پست منتشرنشده آمده و حذف پلتفرمی Instagram با محدودیت HTTP 400 مستند شده است؛ فیلدهای mediaItems مبتنی بر Drive به اتصال جداگانه نیاز دارند.",
        "tags": ["post"],
    },
    {
        "id": "comment",
        "labelFa": "نظر",
        "definitionFa": "نظر ثبت‌شده روی پست یا آگهی که با شناسه ترکیبی قرارداد و شناسه پست پلتفرم ارجاع می‌شود.",
        "sourceFa": "عملیات comments و رویداد comment.received",
        "directionFa": "Zernio/Instagram → Vitreum (خواندن/رویداد) و Vitreum → Zernio (پاسخ/مدیریت)",
        "identifiers": ["commentId (قرارداد: {accountId}:{platformPostId}:{platformCommentId})", "postId/platformPostId", "author.id"],
        "contracts": ["Comment models", "WebhookPayloadComment", "comment reply request models"],
        "consumerFa": "نمایش نظرات، پاسخ عمومی/خصوصی، ویرایش/مدیریت/حذف و تحلیل نظرات",
        "constraintsFa": "شناسه نظر در مسیر از سه بخش تشکیل می‌شود که بخش میانی platformPostId است نه postId داخلی Zernio؛ پاسخ خصوصی به صلاحیت ارائه‌دهنده مشروط است؛ برخی انواع دکمه/فیلد در قرارداد Instagram پشتیبانی نمی‌شوند.",
        "tags": ["comment"],
    },
    {
        "id": "mention",
        "labelFa": "منشن",
        "definitionFa": "اشاره به حساب در یک رسانه، شرح یا نظر که با شناسه منشن و ارجاع رسانه/نظر نگهداری می‌شود.",
        "sourceFa": "عملیات mentions و رویداد mention.received",
        "directionFa": "Zernio/پلتفرم → Vitreum (خواندن/همگام‌سازی/رویداد) و Vitreum → Zernio (پاسخ)",
        "identifiers": ["mentionId", "mediaId", "commentId", "authorUrn"],
        "contracts": ["Mention models", "WebhookPayloadMention", "mention reply request models"],
        "consumerFa": "مرور و همگام‌سازی منشن‌ها و پاسخ روی رسانه/نظر یا با شناسه رسانه و نظر",
        "constraintsFa": "دو مسیر پاسخ منشن وجود دارد (بر اساس mentionId یا mediaId+commentId)؛ عملیات همگام‌سازی منشن به‌صورت Job ناهمگام تعریف شده است.",
        "tags": ["mention"],
    },
    {
        "id": "media",
        "labelFa": "رسانه",
        "definitionFa": "فایل یا URL رسانه‌ای که برای انتشار آماده، اعتبارسنجی یا آپلود می‌شود.",
        "sourceFa": "عملیات media و فیلد mediaItems در قراردادهای پست",
        "directionFa": "Vitreum → Zernio/ذخیره‌ساز (آپلود/آماده‌سازی) و Zernio → Vitreum (لینک/شناسه آپلود)",
        "identifiers": ["uploadId", "uploadLinkId", "mediaItems[].url", "mediaItems[].fileId"],
        "contracts": ["Media upload/preparation/validation models", "InstagramProviderCreatePostRequest mediaItems"],
        "consumerFa": "ساخت محتوای تصویری/ویدئویی، آماده‌سازی و اعتبارسنجی پیش از انتشار",
        "constraintsFa": "جریان مستقیم آپلود با createMediaUpload شروع، با completeMediaUpload تأیید و سپس URL عمومی در mediaItems استفاده می‌شود؛ fileId به سرویس Drive متصل جداگانه وابسته است و برای Instagram در دامنه مستقیم قرار ندارد.",
        "tags": ["media"],
    },
    {
        "id": "webhookEvent",
        "labelFa": "رویداد وب‌هوک",
        "definitionFa": "پیام ورودی امضاشده از Zernio که پس از اعتبارسنجی به یک قرارداد تایپ‌شده از ۳۵ رویداد شناخته‌شده نگاشت می‌شود.",
        "sourceFa": "تحویل وب‌هوک Zernio به مسیر ورودی Vitreum",
        "directionFa": "Zernio → Vitreum (ورودی رویداد؛ نه فرمان عملیات)",
        "identifiers": ["event type", "payload schema", "delivery/event identifiers in contract"],
        "contracts": ["ZernioWebhookContractRegistry.Events (35 typed mappings)", "WebhookPayload* schemas"],
        "consumerFa": "به‌روزرسانی وضعیت یا آغاز بررسی/تعامل در Vitreum؛ رویدادهای پشتیبانی‌نشده/قرنطینه‌ای جزء قابلیت‌های این نقشه نیستند.",
        "constraintsFa": "فقط رویدادهای دارای نگاشت تایپ‌شده در قرارداد جاری در نقشه آمده‌اند؛ رویداد message.received فقط در شرایط non-historical، direction=incoming و غیر standby قابل‌اقدام است. رویدادها به‌تنهایی مجوز اجرای عملیات نوشتنی نیستند.",
        "tags": ["webhook"],
    },
    {
        "id": "job",
        "labelFa": "Job ناهمگام",
        "definitionFa": "نتیجه عملیاتی که به‌جای پاسخ کامل، یک Job قابل‌پیگیری برمی‌گرداند.",
        "sourceFa": "خروجی عملیات‌های Jobدار و عملیات getJob",
        "directionFa": "Zernio → Vitreum (خواندن وضعیت/نتیجه با jobId)",
        "identifiers": ["jobId", "status/result fields in InstagramProviderJob contract"],
        "contracts": ["InstagramProviderJob", "job-producing operation response models"],
        "consumerFa": "پیگیری وضعیت عملیات‌های طولانی مثل همگام‌سازی، گزارش، حذف حساب، رسانه یا Jobهای پست",
        "constraintsFa": "نتیجه نهایی با شناسه jobId از /jobs/{jobId} خوانده می‌شود؛ این نقشه قرارداد Job را نشان می‌دهد و رفتار polling/اعلان محصول را انتخاب نمی‌کند.",
        "tags": ["job"],
    },
]

DECISIONS = [
    {
        "id": "D-01",
        "priority": "P0",
        "titleFa": "دامنه کنش‌های خروجی گفتگو: چه چیزی انسان‌محور، خودکار یا خارج از محصول باشد؟",
        "questionFa": "کدام عملیات inbox (sendMessage، پاسخ‌ها، واکنش، نشانگر تایپ، خوانده‌شدن و کنترل گفتگو) باید از Vitreum آغاز شوند، کدام‌ها فقط با تأیید صریح کاربر اجرا شوند و کدام‌ها اصلاً در محصول ارائه نشوند؟",
        "whyFa": "قرارداد ۱۸ عملیات inbox و چند مسیر پاسخ در comments/mentions را نشان می‌دهد، از جمله write/ارسال و کنترل وضعیت گفتگو؛ نقشه فقط امکان قراردادی را نشان می‌دهد و نه مالک تصمیم یا تأیید را.",
        "areas": ["inbox", "comments", "mentions"],
        "operationIds": ["sendMessage", "createCommentReply", "createCommentPrivateReply", "createMentionReply", "createMediaMentionReply", "createTypingIndicator", "createThreadControlChange"],
    },
    {
        "id": "D-02",
        "priority": "P0",
        "titleFa": "مالکیت خودکارسازی: ابزارهای خودکارسازی Zernio یا هماهنگ‌سازی Vitreum؟",
        "questionFa": "آیا Vitreum باید خودکارسازی‌های سمت Zernio (ساخت/فعال‌سازی/اجرا/ثبت‌نام مخاطب) را به‌عنوان بخشی از محصول مدیریت کند یا این حوزه خارج از محصول باشد و هماهنگ‌سازی در Vitreum انجام شود؟",
        "whyFa": "۲۳ عملیات automation_primitives/automations وضعیت سمت ارائه‌دهنده ایجاد می‌کنند؛ استفاده هم‌زمان از این وضعیت و منطق Vitreum می‌تواند دو مالک برای یک جریان ایجاد کند.",
        "areas": ["automation_primitives", "automations", "inbox"],
        "operationIds": ["createAutomation", "activateAutomation", "startAutomationRun", "createAutomationEnrollment", "listAutomationRuns"],
    },
    {
        "id": "D-03",
        "priority": "P0",
        "titleFa": "دامنه چرخه نشر: صف، زمان‌بندی، تأیید، بازیافت و بازیابی",
        "questionFa": "کدام حالت‌های چرخه پست (پیش‌نویس، زمان‌بندی، صف، انتظار تأیید، بازیافت، تلاش مجدد و حذف/مخفی‌سازی) باید در محصول قابل‌کنترل باشند و چه کسی مجاز به تغییر آن‌هاست؟",
        "whyFa": "قرارداد ۲۴ عملیات publishing چندین مسیر مستقل ویرایش وضعیت و صف دارد؛ ترتیب کار محصول از قرارداد قابل استخراج نیست.",
        "areas": ["publishing", "media"],
        "operationIds": ["createPost", "createQueue", "createPostReview", "createPostRetry", "updatePostRecycling", "hidePost", "createPostJob"],
    },
    {
        "id": "D-04",
        "priority": "P0",
        "titleFa": "مرجع داده و تازگی: خواندن زنده، داده ذخیره‌شده Zernio یا رویداد؟",
        "questionFa": "برای هر دامنه (سلامت حساب، گفتگو، نظر/منشن، وضعیت پست و متریک‌ها) کدام منبع مرجع نمایش و تصمیم است: خواندن زنده، وضعیت ذخیره‌شده Zernio، یا آخرین رویداد وب‌هوک؟",
        "whyFa": "کنار هم قرارگرفتن عملیات live/read/list و ۳۵ رویداد تایپ‌شده نشان می‌دهد چند مسیر برای دانستن یک واقعیت وجود دارد؛ قرارداد تعیین نمی‌کند کدام در محصول حاکم باشد.",
        "areas": ["account", "inbox", "publishing", "analytics", "external_posts"],
        "operationIds": ["getAccountHealth", "createAccountHealthCheck", "listConversations", "getInsightsMetrics", "listExternalPosts", "syncMentions"],
    },
    {
        "id": "D-05",
        "priority": "P1",
        "titleFa": "نمایش و رفتار قابلیت‌های محدودشده ارائه‌دهنده",
        "questionFa": "قابلیت‌هایی که قرارداد برای Instagram محدود کرده است (لایک/لغو لایک، حذف پست پلتفرمی، حذف/ویرایش پیام، پاسخ خصوصی مشروط و گزارش Meta Ads) چگونه باید در محصول دیده شوند: پنهان، غیرفعال با توضیح، یا فقط در ابزار اپراتور؟",
        "whyFa": "شش عملیات و چند فیلد محدودیت مستند دارند و بدون انتخاب سیاست محصول، خطر وعده قابلیت غیرقابل‌استفاده یا بن‌بست کاربر وجود دارد.",
        "areas": ["comments", "inbox", "publishing", "analytics"],
        "operationIds": ["likePost", "unlikePost", "createPostPlatformDeletion", "deleteMessage", "updateMessage", "createMetricReport", "createCommentPrivateReply"],
    },
    {
        "id": "D-06",
        "priority": "P1",
        "titleFa": "مرز محصول و اپراتور در اتصال و زیرساخت",
        "questionFa": "کدام بخش‌های connection (دامنه‌ها، دعوت‌نامه‌ها، OAuth appها، تنظیمات جریان میزبانی‌شده، ترمیم اشتراک وب‌هوک) باید بخشی از تجربه مالک/کاربر باشد و کدام‌ها فقط ابزار اپراتور؟",
        "whyFa": "گروه connection و برخی عملیات account/webhooks نقش اپراتوری یا زیرساختی دارند و نمایش آن‌ها به کاربر عادی یک انتخاب محصول است.",
        "areas": ["connection", "account", "webhooks", "profile"],
        "operationIds": ["createConnection", "createConnectionDomain", "createOAuthApp", "createConnectionInvite", "createWebhookSubscriptionRepair"],
    },
    {
        "id": "D-07",
        "priority": "P1",
        "titleFa": "دامنه تحلیل و مدیریت پنجره‌های رصد",
        "questionFa": "کدام متریک‌ها، بینش‌های زنده و پنجره‌های رصد در محصول دیده شوند و ایجاد/لغو پنجره رصد یک اقدام کاربر است یا فرایند خودکار؟",
        "whyFa": "قرارداد analytics سه مسیر متفاوت (متریک‌های ذخیره‌شده، بینش زنده، پنجره رصد و گزارش Meta Ads) دارد؛ سیاست محصول تعیین نکرده کدام برای کاربر هدف است.",
        "areas": ["analytics", "publishing"],
        "operationIds": ["getAccountMetrics", "getInsightsMetrics", "getPostMetrics", "createPostWindow", "deletePostWindow", "getMetricsCatalog"],
    },
    {
        "id": "D-08",
        "priority": "P1",
        "titleFa": "تجربه همگام‌سازی و Jobهای ناهمگام",
        "questionFa": "برای عملیات Jobدار (همگام‌سازی منشن/پست بیرونی، آماده‌سازی و آپلود رسانه، Jobهای پست و گزارش) چه کسی شروع‌کننده است و کاربر چگونه باید وضعیت، نتیجه یا شکست را ببیند و ادامه دهد؟",
        "whyFa": "عملیات Jobدار پاسخ فوری کامل ندارند و به getJob وابسته‌اند؛ رفتار محصول برای شروع، انتظار، شکست و تلاش مجدد در قرارداد تعیین نشده است.",
        "areas": ["mentions", "external_posts", "media", "publishing", "analytics", "jobs"],
        "operationIds": ["syncMentions", "createExternalPostsSync", "createMediaPreparation", "createMediaUpload", "completeMediaUpload", "createPostJob", "getJob"],
    },
    {
        "id": "D-09",
        "priority": "P1",
        "titleFa": "سیاست پاسخ به نظر و منشن و پیوند با گفتگو/مخاطب",
        "questionFa": "پاسخ به نظر/منشن در چه مواردی عمومی است، چه زمانی به پیام خصوصی/گفتگو تبدیل می‌شود و هویت نویسنده چگونه به مخاطب/گفتگو مرتبط می‌شود؟",
        "whyFa": "چند مسیر پاسخ جدا (عمومی، خصوصی، مبتنی بر mentionId یا mediaId+commentId) و رویداد comment.received/mention.received وجود دارد، اما قاعده محصولی انتخاب نشده است.",
        "areas": ["comments", "mentions", "inbox"],
        "operationIds": ["createCommentReply", "createCommentPrivateReply", "createMentionReply", "createMediaMentionReply", "listPostComments", "listMentions"],
    },
    {
        "id": "D-10",
        "priority": "P1",
        "titleFa": "زمینه چندحسابی و انتخاب حساب/پروفایل فعال",
        "questionFa": "کاربر چگونه حساب یا پروفایل فعال را انتخاب می‌کند و عملیات فهرستی/جستجوی چندحسابی (حساب‌ها، گفتگوها، متریک‌ها، پست‌ها) در چه محدوده‌ای نمایش داده شوند؟",
        "whyFa": "بسیاری از مسیرها accountId/profileId دارند و برخی عملیات فهرستی در سطح تیم/پروفایل‌اند؛ قاعده تجربه کاربری و مرز نمایش داده انتخاب نشده است.",
        "areas": ["account", "profile", "inbox", "analytics", "publishing"],
        "operationIds": ["listAccounts", "listProfiles", "listConversations", "getAccountMetrics", "listPosts"],
    },
    {
        "id": "D-11",
        "priority": "P2",
        "titleFa": "هویت مخاطب و جستجو",
        "questionFa": "مخاطب در گفتگوها و نظرات با کدام شناسه‌ها (participantId، username، author id/authorUrn) به یک هویت واحد در Vitreum نگاشت شود و جستجوی گفتگو/پیام چه دامنه‌ای داشته باشد؟",
        "whyFa": "قرارداد شناسه‌های پلتفرمی متفاوت در گفتگو، نظر و منشن دارد اما قاعده یکسان‌سازی و جستجوی محصول را تعیین نمی‌کند.",
        "areas": ["inbox", "comments", "mentions"],
        "operationIds": ["listConversations", "searchConversations", "searchMessages", "listAccountMentions", "getAccountRelationship"],
    },
    {
        "id": "D-12",
        "priority": "P2",
        "titleFa": "نمایش قابلیت‌های تجاری، تبلیغاتی و فرم سرنخ",
        "questionFa": "موجودیت‌های business و lead_forms چه نسبتی با محصول Instagram دارند: بخشی از تجربه کاربر، ابزار مدیریتی، یا خارج از محصول؟",
        "whyFa": "این گروه‌ها در دامنه قراردادی manifest هستند اما مستقیماً متریک/محتوای اجتماعی Instagram نیستند؛ جایگاه محصولی آن‌ها باز است.",
        "areas": ["business", "lead_forms"],
        "operationIds": ["listBusinessPartners", "createBusinessPartner", "listConnectionAdAccounts", "createAccountLeadForm", "createLeadFormTestLead"],
    },
    {
        "id": "D-13",
        "priority": "P2",
        "titleFa": "ابزارهای اپراتوری وب‌هوک و صورتحساب",
        "questionFa": "آیا ابزارهای تحویل/ارسال مجدد/تست وب‌هوک و گزارش‌های مصرف/هزینه/صورتحساب باید فقط در رابط اپراتور بمانند یا بخشی از قابلیت مدیریتی محصول شوند؟",
        "whyFa": "چهار عملیات provider_operations و ده عملیات webhooks عمدتاً نقش provider_operator دارند و برخی داده‌های حساس/عملیاتی را لمس می‌کنند.",
        "areas": ["webhooks", "provider_operations"],
        "operationIds": ["listTeamWebhookDeliveries", "createWebhookRedelivery", "createWebhookTest", "getUsage", "getUsageSpend", "getBilling", "getBillingCredits"],
    },
    {
        "id": "D-14",
        "priority": "P2",
        "titleFa": "قابلیت‌های اختیاری: همکاری، صدا و پست‌های بیرونی",
        "questionFa": "عملیات اختیاری (دعوت/پاسخ همکاری، کاتالوگ و جزئیات صدا، همگام‌سازی پست بیرونی و حذف گفتگو) تا چه حد باید در نسخه اول محصول حضور داشته باشند؟",
        "whyFa": "این عملیات در manifest با نقش optional آمده‌اند و انتخاب محصولی درباره نمایش یا اولویت آن‌ها وجود ندارد.",
        "areas": ["account", "publishing", "external_posts", "inbox", "comments"],
        "operationIds": ["listCollaborationInvites", "createCollaborationInviteResponse", "listSounds", "getSound", "listExternalPosts", "deleteConversation"],
    },
]


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def schema_summary(schema: Any) -> str:
    if not isinstance(schema, dict) or not schema:
        return "—"
    parts: list[str] = []
    typ = schema.get("type")
    if isinstance(typ, list):
        typ = "|".join(str(x) for x in typ)
    if typ:
        parts.append(str(typ))
    if schema.get("format"):
        parts.append(f"format={schema['format']}")
    if isinstance(schema.get("enum"), list):
        values = [str(v) for v in schema["enum"]]
        shown = ", ".join(values[:8])
        if len(values) > 8:
            shown += f", … ({len(values)})"
        parts.append(f"enum=[{shown}]")
    for key in ("minLength", "maxLength", "minItems", "maxItems", "minimum", "maximum", "default"):
        if key in schema and schema[key] is not None:
            parts.append(f"{key}={schema[key]}")
    if schema.get("pattern"):
        parts.append(f"pattern={schema['pattern']}")
    return " · ".join(parts) if parts else "—"


def compact_schema(schema: Any) -> dict[str, Any]:
    if not isinstance(schema, dict):
        return {}
    keys = ("type", "format", "minLength", "maxLength", "minItems", "maxItems", "minimum", "maximum", "default", "pattern")
    out: dict[str, Any] = {}
    for key in keys:
        value = schema.get(key)
        if value is not None:
            out[key] = value
    if isinstance(schema.get("enum"), list):
        out["enum"] = schema["enum"][:16]
        if len(schema["enum"]) > 16:
            out["enumTotal"] = len(schema["enum"])
    if isinstance(schema.get("required"), list):
        out["required"] = schema["required"][:12]
    return out


def truncate(value: Any, limit: int = 260) -> str | None:
    if not isinstance(value, str):
        return None
    text = " ".join(value.split())
    if not text:
        return None
    return text if len(text) <= limit else text[: limit - 1] + "…"


def field_root(field: str) -> tuple[str, str]:
    """Return (prefix, root) for a contract field path."""
    for prefix in ("path.", "query.", "header."):
        if field.startswith(prefix):
            rest = field[len(prefix):]
            root = re.split(r"[.\[]", rest, maxsplit=1)[0]
            return prefix[:-1], root
    root = re.split(r"[.\[]", field, maxsplit=1)[0]
    return "body", root


def clean_body_name(name: str) -> bool:
    return bool(re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", name))


def classify_effect(op: dict[str, Any]) -> str:
    method = op["method"].upper()
    if method == "GET":
        return "read"
    if op["costClass"] == "send":
        return "outbound_action"
    if op["runtimeRole"] == "provider_operator":
        return "provider_management"
    return "provider_mutation"


def is_async(op: dict[str, Any], projection_op: dict[str, Any] | None) -> bool:
    if op["costClass"] == "job":
        return True
    path = op["path"].lower()
    response_type = (projection_op or {}).get("responseType") or ""
    item_type = (projection_op or {}).get("itemType") or ""
    if "/jobs" in path or "post-jobs" in path:
        return True
    if "Job" in response_type or "Job" in item_type:
        return True
    return False


def path_param_names(path: str) -> list[str]:
    return re.findall(r"\{([^}]+)\}", path)


def direct_path_relatives(path: str, all_paths: set[str]) -> tuple[list[str], list[str]]:
    """Return direct parent/child path patterns by segment prefix, with static routes grouped."""
    segs = [s for s in path.split("/") if s]
    # A concrete path may include a trailing static action under a resource; compare by
    # resource segment patterns, not by semantic operation names.
    parents: list[str] = []
    base = "/" + "/".join(segs)
    # Root collection / resource chains, removing trailing static action or placeholder segments.
    if len(segs) >= 2:
        for cut in range(len(segs) - 1, 0, -1):
            if cut == 1:
                candidate_segs = segs[:1]
            else:
                candidate_segs = segs[:cut]
            # A parent must end at a resource resource/param boundary, not at an action suffix.
            candidate = "/" + "/".join(candidate_segs)
            if candidate in all_paths and candidate != base:
                # Prefer resource parent ending with param or collection root.
                parents.append(candidate)
                break
    children: list[str] = []
    for other in all_paths:
        if other == path:
            continue
        osegs = [s for s in other.split("/") if s]
        if len(osegs) <= len(segs):
            continue
        # Could be a child if first len(segs) segments equal; require the extension to
        # begin at a resource boundary (placeholder or known subresource of this resource).
        if osegs[: len(segs)] == segs:
            children.append(other)
    return sorted(set(parents)), sorted(set(children))


def operation_interactions(op: dict[str, Any], effect: str, event_ids: list[str]) -> list[str]:
    op_id = op["operationId"]
    area = op["area"]
    result: list[str] = []

    def add(*ids: str) -> None:
        for item in ids:
            if item not in result:
                result.append(item)

    if area == "account":
        if op_id in {"listAccountHealth", "getAccountHealth", "createAccountHealthCheck", "listAccounts", "getAccount"}:
            add("account_status")
        if op_id in {"getAccountCapabilities", "getAccountDailyPostUsage", "getPublishingLimits"}:
            add("account_eligibility")
        if "Collaboration" in op_id or "collaborator" in op_id.lower():
            add("collaboration_handling")
        if op_id in {"deleteAccount", "updateAccount", "createAccountHealthCheck"} or "WebhookSubscription" in op_id:
            add("connection_lifecycle")
        if op_id == "listAccountPosts" or op_id == "listAccountStories":
            add("post_insights")
        if op_id in {"getHashtag", "listSounds", "getSound"}:
            add("post_controls")
        if op_id in {"getProfileLookup", "getAccountRelationship"}:
            add("inbox_view")
        if op_id in {"getMessagingProfile", "updateMessagingProfile"}:
            add("message_controls")
    elif area == "connection":
        if op_id in {"createConnection", "getConnection", "completeConnection", "createConnectionCode"}:
            add("connection_lifecycle")
        if op_id.startswith(("listConnectionDomain", "createConnectionDomain", "deleteConnectionDomain", "getConnectionDomain", "updateConnectionDomain", "createConnectionDomainCheck", "listConnectionInvite", "createConnectionInvite", "deleteConnectionInvite", "getConnectionInvite", "listOAuthApps", "createOAuthApp", "deleteOAuthApp", "getOAuthApp", "updateOAuthApp", "createOAuthAppCheck", "getConnectionSettings", "updateConnectionSettings")):
            add("operator_connection_setup")
    elif area == "profile":
        add("profile_admin", "connection_lifecycle")
    elif area == "business":
        add("business_admin")
        if op_id.startswith("listConnectionAdAccounts"):
            add("account_eligibility")
    elif area == "inbox":
        if op_id in {"listConversations", "getConversation", "listConversationMessages", "getMessageAttachment", "listConversationReads"} or effect == "read":
            add("inbox_view")
        if op_id in {"searchConversations", "searchMessages"}:
            add("inbox_search")
        if op_id in {"sendMessage"}:
            add("reply_dispatch")
        if op_id in {"createMessageReaction", "deleteMessageReaction", "createConversationRead", "createThreadControlChange", "createTypingIndicator"}:
            add("message_controls")
        if op_id in {"deleteConversation", "updateConversation", "purgeConversations", "updateWorkspaceInboxSync"}:
            add("message_maintenance")
        if op_id in {"deleteMessage", "updateMessage"}:
            add("reply_dispatch", "message_controls")
        if op_id in {"listConversations", "getConversation"}:
            add("inbox_search")
    elif area == "comments":
        if op_id in {"listPostComments", "listCommentedPosts"}:
            add("comment_view")
        if op_id in {"createComment", "deleteComment", "updateComment", "createCommentReply", "createCommentPrivateReply"}:
            add("comment_moderation")
        if op_id == "createCommentPrivateReply":
            add("reply_dispatch")
        if op_id in {"likePost", "unlikePost"}:
            add("post_like")
    elif area == "mentions":
        if op_id == "listMentions":
            add("mention_handling")
        elif op_id == "syncMentions":
            add("mention_handling", "async_job_tracking")
        else:
            add("mention_handling", "reply_dispatch")
    elif area == "publishing":
        if op_id in {"listPosts", "getPost", "getPostPoll"}:
            add("post_controls", "post_insights")
        if op_id in {"createPost", "validatePost", "updatePost", "createPostJob", "validatePostJob"}:
            add("publish_compose")
        if op_id in {"deletePost", "createPostPlatformDeletion", "createPostRetry", "hidePost"}:
            add("publish_recovery")
        if op_id in {"createPostReview"}:
            add("approval_flow")
        if op_id.startswith(("createQueue", "deleteQueue", "deleteQueues", "getNextQueueSlot", "getQueue", "listQueueSlots", "listQueues", "updateQueue")):
            add("queue_planning")
        if op_id in {"updatePostCommentSettings", "updatePostRecycling", "deletePostRecycling"}:
            add("post_controls")
        if op_id in {"createPostPlatformDeletion"}:
            add("publish_recovery")
    elif area == "media":
        if op_id in {"validateMedia", "createMediaPreparation"}:
            add("media_prepare")
        if op_id in {"createMediaUploadLink", "getMediaUploadLink", "createMediaUpload", "completeMediaUpload"}:
            add("media_upload")
        if op_id == "createMediaPreparation":
            add("media_upload")
    elif area == "external_posts":
        add("external_posts_sync")
        if op_id == "listExternalPosts":
            add("post_insights")
        if op_id == "createExternalPostsSync":
            add("async_job_tracking")
    elif area == "analytics":
        if op_id in {"getAccountMetrics", "getMetricsCatalog", "getInboxMetrics", "getInsightsMetrics", "getPostMetrics"}:
            add("analytics_view")
        if op_id in {"listPostWindows", "createPostWindow", "deletePostWindow", "getPostWindow"}:
            add("tracking_windows")
            if op_id in {"listPostWindows", "getPostWindow"}:
                add("analytics_view")
        if op_id == "createMetricReport":
            add("ads_report", "async_job_tracking")
        if op_id == "getInsightsMetrics":
            add("post_insights")
    elif area == "automation_primitives":
        add("automation_ops")
        if op_id in {"startAutomationRun", "startAutomationManualRun", "createAutomationDryRun", "listAutomationRuns", "getAutomationRun", "listAutomationRunEvents"}:
            add("async_job_tracking")
        if op_id.startswith("duplicateAutomation") or op_id.startswith("createAutomationDryRun"):
            add("provider_automation_templates")
    elif area == "automations":
        add("provider_automation_templates", "automation_ops")
    elif area == "webhooks":
        add("webhook_ops")
        if op_id in {"listTeamWebhookDeliveries", "listWebhookDeliveries", "createWebhookRedelivery", "createWebhookTest", "getWebhookCredentials"}:
            add("operator_delivery_debug")
    elif area == "lead_forms":
        add("lead_form_ops")
    elif area == "provider_operations":
        add("operator_billing_usage")
    elif area == "jobs":
        add("async_job_tracking")

    if not result:
        add(*AREA_INTERACTIONS_DEFAULT.get(area, ["event_observation" if event_ids else "account_status"]))
    if effect == "outbound_action" and area not in {"comments", "mentions", "inbox"}:
        add("reply_dispatch")
    return result


def build_inputs(
    op: dict[str, Any],
    matrix_row: dict[str, Any] | None,
    projection_op: dict[str, Any] | None,
    projection_fields: list[dict[str, Any]],
) -> dict[str, Any]:
    matrix_fields = (matrix_row or {}).get("payload") or []
    path_params = path_param_names(op["path"])
    entries: dict[tuple[str, str], dict[str, Any]] = {}
    nested_by_root: dict[str, list[dict[str, Any]]] = defaultdict(list)
    restricted_fields: list[dict[str, Any]] = []

    def merge_entry(kind: str, root: str, item: dict[str, Any], nested_name: str | None = None) -> None:
        field_name = item.get("field", "")
        status = item.get("status")
        restricted = status in RESTRICTED_FIELD_KINDS if status else False
        schema = item.get("schema") if isinstance(item.get("schema"), dict) else {}
        desc = truncate(item.get("providerDescription"))
        note_reason = truncate(item.get("reason"))
        restriction = RESTRICTED_FIELD_KINDS.get(status) if restricted else None
        record = entries.get((kind, root))
        if record is None:
            record = {
                "name": root,
                "kind": kind,
                "required": True if kind == "path" else None,
                "type": schema.get("type") if isinstance(schema.get("type"), str) else None,
                "schema": compact_schema(schema),
                "schemaSummary": schema_summary(schema),
                "descriptionEn": desc,
                "restricted": False,
                "restrictionKind": None,
                "nestedCount": 0,
            }
            entries[(kind, root)] = record
        else:
            if record["type"] is None and isinstance(schema.get("type"), str):
                record["type"] = schema["type"]
            if not record["descriptionEn"] and desc:
                record["descriptionEn"] = desc
            if record["schemaSummary"] == "—" and schema_summary(schema) != "—":
                record["schemaSummary"] = schema_summary(schema)
            if record["schema"] == {} and compact_schema(schema):
                record["schema"] = compact_schema(schema)
        if restricted:
            if nested_name is None:
                record["restricted"] = True
                record["restrictionKind"] = restriction["kind"]
            else:
                record["nestedRestrictedCount"] = record.get("nestedRestrictedCount", 0) + 1
            restricted_fields.append(
                {
                    "field": field_name,
                    "root": root,
                    "kind": restriction["kind"],
                    "labelFa": restriction["labelFa"],
                    "noteFa": restriction["noteFa"],
                    "descriptionEn": desc,
                }
            )
        if nested_name:
            nested_by_root[root].append(
                {
                    "path": nested_name,
                    "type": (schema.get("type") if isinstance(schema.get("type"), str) else None),
                    "schemaSummary": schema_summary(schema),
                    "restricted": restricted,
                    "restrictionKind": restriction["kind"] if restriction else None,
                    "descriptionEn": desc,
                }
            )

    for item in matrix_fields:
        field_name = item.get("field")
        if not isinstance(field_name, str) or not field_name:
            continue
        kind, root = field_root(field_name)
        if kind == "body" and not clean_body_name(root):
            continue
        if kind in {"path", "query"} and not root:
            continue
        # Body fields prefixed path./query./header. stay in those kinds; nested paths go to details.
        nested_name: str | None = None
        if kind in {"path", "query", "header"}:
            rest = field_name[len(kind) + 1:]
            if "." in rest or "[" in rest:
                nested_name = rest[len(root):].lstrip(".")
                if kind != "path":
                    nested_name = rest
        else:
            rest = field_name[len(root):]
            if rest:
                nested_name = rest.lstrip(".[")
        merge_entry(kind, root, item, nested_name if nested_name else None)

    # Ensure placeholders are always present as path inputs.
    for param in path_params:
        if ("path", param) not in entries:
            entries[("path", param)] = {
                "name": param,
                "kind": "path",
                "required": True,
                "type": "string",
                "schema": {},
                "schemaSummary": "path parameter",
                "descriptionEn": None,
                "restricted": False,
                "restrictionKind": None,
                "nestedCount": 0,
            }

    # Merge typed projection request fields for request bodies.
    request_type = (projection_op or {}).get("requestBodyType")
    if request_type:
        req_fields = [f for f in projection_fields if f.get("vitreumType") == request_type]
        for f in req_fields:
            name = f.get("jsonField")
            if not isinstance(name, str) or not clean_body_name(name):
                continue
            key = ("body", name)
            if key in entries:
                entries[key]["required"] = bool(f.get("required"))
                entries[key]["type"] = f.get("csharpType") or entries[key]["type"]
                entries[key]["schemaRef"] = f.get("sourceSchema")
            else:
                entries[key] = {
                    "name": name,
                    "kind": "body",
                    "required": bool(f.get("required")),
                    "type": f.get("csharpType") or "provider-model",
                    "schema": {},
                    "schemaSummary": f.get("csharpType") or "contract field",
                    "descriptionEn": None,
                    "restricted": False,
                    "restrictionKind": None,
                    "nestedCount": 0,
                    "schemaRef": f.get("sourceSchema"),
                }

    # Add a typed marker for body if the operation has a request body model but field list is empty.
    if request_type and not any(k[0] == "body" for k in entries):
        entries[("body", "requestBody")] = {
            "name": "requestBody",
            "kind": "body",
            "required": True,
            "type": request_type,
            "schema": {},
            "schemaSummary": request_type,
            "descriptionEn": "این عملیات بدنه درخواست تایپ‌شده دارد؛ جزئیات فیلدهای سطح بالا در پوشش پروجکشن فعلی فهرست نشده است.",
            "restricted": False,
            "restrictionKind": None,
            "nestedCount": 0,
            "schemaRef": f"#/operations/{op['operationId']}/request",
        }

    # Keep only top-level body fields, plus path/query/header fields.
    inputs: list[dict[str, Any]] = []
    for (kind, name), record in sorted(
        entries.items(),
        key=lambda kv: ({"path": 0, "query": 1, "header": 2, "body": 3}[kv[0][0]], kv[0][1]),
    ):
        nested = nested_by_root.get(name, [])
        record["nestedCount"] = len(nested)
        if nested:
            record["nested"] = nested[:80]
            if len(nested) > 80:
                record["nestedTruncated"] = len(nested) - 80
        inputs.append(record)

    # Deduplicate restriction fields by field name, cap kept in data (full count retained).
    unique_restricted: list[dict[str, Any]] = []
    seen_restricted: set[str] = set()
    for item in restricted_fields:
        if item["field"] in seen_restricted:
            continue
        seen_restricted.add(item["field"])
        unique_restricted.append(item)
    restriction_summary = {
        "count": len(unique_restricted),
        "fields": unique_restricted[:16],
        "truncated": max(0, len(unique_restricted) - 16),
    }

    return {
        "requestType": request_type,
        "pathParams": path_params,
        "fields": inputs,
        "restrictedFieldSummary": restriction_summary,
    }


def build_outputs(
    op: dict[str, Any],
    projection_op: dict[str, Any] | None,
    projection_fields: list[dict[str, Any]],
) -> dict[str, Any]:
    response_type = (projection_op or {}).get("responseType")
    item_type = (projection_op or {}).get("itemType")

    def fields_for(type_name: str | None) -> tuple[list[dict[str, Any]], str | None]:
        if not type_name:
            return [], None
        seen: set[tuple[str, str]] = set()
        out: list[dict[str, Any]] = []
        schema_ref = None
        for f in projection_fields:
            if f.get("vitreumType") != type_name:
                continue
            name = f.get("jsonField")
            ctype = f.get("csharpType")
            key = (str(name), str(ctype))
            if key in seen:
                continue
            seen.add(key)
            source = f.get("sourceSchema")
            if schema_ref is None and isinstance(source, str):
                schema_ref = source
            out.append(
                {
                    "name": name,
                    "type": ctype,
                    "required": bool(f.get("required")),
                }
            )
        return sorted(out, key=lambda x: str(x["name"])), schema_ref

    response_fields, response_ref = fields_for(response_type)
    item_fields, item_ref = fields_for(item_type)
    return {
        "responseType": response_type,
        "itemType": item_type,
        "responseSchemaRef": response_ref or f"#/operations/{op['operationId']}/response",
        "itemSchemaRef": item_ref,
        "responseFields": response_fields,
        "itemFields": item_fields if item_type != response_type else [],
    }


def build_event_dataset(events_doc: dict[str, Any], registry_events: set[str]) -> list[dict[str, Any]]:
    typed = [e for e in events_doc.get("events", []) if e.get("classification") == "typed"]
    typed_ids = {e["event"] for e in typed}
    if typed_ids != registry_events:
        missing = sorted(registry_events - typed_ids)
        extra = sorted(typed_ids - registry_events)
        raise SystemExit(f"Typed event mismatch between registry and event manifest: missing={missing} extra={extra}")
    if len(typed) != 35:
        raise SystemExit(f"Expected 35 typed webhook events, found {len(typed)}")
    out: list[dict[str, Any]] = []
    for item in sorted(typed, key=lambda e: e["event"]):
        event_id = item["event"]
        default_area = "publishing" if item.get("area") == "post" else item.get("area")
        area = EVENT_AREA_OVERRIDES.get(event_id, default_area)
        if area not in AREA_INFO:
            raise SystemExit(f"Unmapped event area {area!r} for {event_id}")
        out.append(
            {
                "id": event_id,
                "manifestArea": item.get("area"),
                "area": area,
                "labelFa": EVENT_FA.get(event_id, event_id),
                "summaryEn": item.get("providerSummary"),
                "payloadSchema": item.get("providerPayload"),
                "noteFa": EVENT_NOTE_FA.get(event_id),
                "basisFa": "قرارداد تایپ‌شده Registry وب‌هوک و manifest رویداد پین‌شده",
                "interactionIds": ["event_observation"] + [
                    iid for iid in AREA_INTERACTIONS_DEFAULT.get(area, []) if INTERACTIONS[iid]["channel"] == "read"
                ],
            }
        )
    return out


def concept_tags_for_operation(op: dict[str, Any], inputs: dict[str, Any], outputs: dict[str, Any], effect: str) -> list[str]:
    area = op["area"]
    op_id = op["operationId"]
    path = op["path"]
    all_names = {f["name"] for f in inputs["fields"]}
    tags: list[str] = []

    def add(tag: str) -> None:
        if tag not in tags:
            tags.append(tag)

    if area in {"account", "connection", "profile", "business"} or "accountId" in path_param_names(path) or "accountId" in all_names or "profileId" in path_param_names(path):
        add("account")
    if area == "connection" or "connectionId" in path or "domainId" in path or "inviteId" in path or "appId" in path:
        add("connection")
    if area == "profile" or "profileId" in path or "profileId" in all_names or "/profiles" in path:
        add("profile")
    if area == "inbox" or "conversationId" in path or "conversationId" in all_names or "/conversations" in path or "/messages" in path:
        add("conversation")
    if area == "inbox" and (op_id in {"sendMessage", "listConversationMessages", "searchMessages", "createMessageReaction", "deleteMessageReaction", "createConversationRead", "deleteMessage", "updateMessage", "getMessageAttachment"} or "messageId" in path or "messageId" in all_names):
        add("message")
    if area in {"publishing", "external_posts"} or "postId" in path or "postId" in all_names or "/posts" in path:
        add("post")
    if (area == "comments" and op_id not in {"likePost", "unlikePost"}) or "commentId" in path or "commentId" in all_names or "/comments" in path:
        add("comment")
    if area == "mentions" or "mentionId" in path or "mentionId" in all_names or "/mentions" in path:
        add("mention")
    if area == "media" or "/media/" in path or any(f["name"].startswith("media") for f in inputs["fields"]):
        add("media")
    if area == "webhooks" or "webhook" in path.lower() or "Webhook" in op_id:
        add("webhook")
    if inputs.get("requestType") and "Webhook" in (inputs.get("requestType") or ""):
        add("webhook")
    if area == "jobs" or is_async(op, None):
        add("job")
    if not tags:
        add("account")
    alias = {"account": "instagramAccount", "profile": "zernioProfile", "webhook": "webhookEvent"}
    return [alias.get(tag, tag) for tag in tags]


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="write frontend/public/capability-map/data.js")
    args = parser.parse_args()

    manifest = json.loads(MANIFEST.read_text("utf-8"))
    projection = json.loads(PROJECTION.read_text("utf-8"))
    matrix = json.loads(MATRIX.read_text("utf-8"))
    events_doc = json.loads(EVENTS.read_text("utf-8"))
    registry_text = REGISTRY.read_text("utf-8")

    manifest_ops = manifest["operations"]
    if len(manifest_ops) != 170:
        raise SystemExit(f"Canonical manifest changed: expected 170 operations, found {len(manifest_ops)}")
    if len({op["operationId"] for op in manifest_ops}) != 170:
        raise SystemExit("Manifest operationIds are not unique")
    manifest_ids = {op["operationId"] for op in manifest_ops}
    matrix_rows = {row["operationId"]: row for row in matrix["operations"]}
    missing_matrix = sorted(manifest_ids - set(matrix_rows))
    if missing_matrix:
        raise SystemExit(f"Manifest operations missing from capability matrix: {missing_matrix}")
    projection_ops = {row["operationId"]: row for row in projection["operations"]}
    missing_projection = sorted(manifest_ids - set(projection_ops))
    if missing_projection:
        raise SystemExit(f"Manifest operations missing from typed projection: {missing_projection}")
    projection_fields = projection["fields"]

    events_block = registry_text.split("Events { get; } =", 1)[1].split("QuarantineContracts", 1)[0]
    registry_events = set(re.findall(r'\["([^"]+)"\]\s*=', events_block))
    events = build_event_dataset(events_doc, registry_events)
    events_by_area: dict[str, list[str]] = defaultdict(list)
    for event in events:
        events_by_area[event["area"]].append(event["id"])

    area_counts = Counter(op["area"] for op in manifest_ops)
    unknown_areas = sorted(set(area_counts) - set(AREA_INFO))
    if unknown_areas:
        raise SystemExit(f"Areas missing descriptive metadata: {unknown_areas}")
    for area in AREA_ORDER:
        if area_counts.get(area, 0) == 0:
            raise SystemExit(f"Canonical area {area!r} has no operations")
    if set(area_counts) != set(AREA_ORDER):
        raise SystemExit(f"Area order mismatch: {sorted(set(area_counts) ^ set(AREA_ORDER))}")

    all_paths = {op["path"] for op in manifest_ops}
    op_by_path: dict[str, list[dict[str, Any]]] = defaultdict(list)
    for op in manifest_ops:
        op_by_path[op["path"]].append(op)

    async_job_ops: set[str] = set()
    for op in manifest_ops:
        if is_async(op, projection_ops.get(op["operationId"])):
            async_job_ops.add(op["operationId"])

    operations: list[dict[str, Any]] = []
    for raw in sorted(manifest_ops, key=lambda x: (AREA_ORDER.index(x["area"]), x["operationId"])):
        op_id = raw["operationId"]
        proj_op = projection_ops.get(op_id)
        matrix_row = matrix_rows.get(op_id)
        effect = classify_effect(raw)
        inputs = build_inputs(raw, matrix_row, proj_op, projection_fields)
        outputs = build_outputs(raw, proj_op, projection_fields)
        area = raw["area"]
        event_ids = events_by_area.get(area, [])

        if raw.get("runtimeRole") == "provider_operator":
            invocation = "operator"
            invocationFa = "فراخوانی صریح با نقش قراردادی اپراتور ارائه‌دهنده"
        else:
            invocation = "explicit"
            invocationFa = "فراخوانی صریح از سوی Vitreum (با نقش قرارداد: %s)" % ROLES.get(raw["runtimeRole"], {}).get("labelFa", raw["runtimeRole"])

        purposeFa = (
            f"عملیات قراردادی «{AREA_INFO[area]['fa']}» که {EFFECTS[effect]['shortFa']} را انجام می‌دهد. "
            f"این عملیات صریحاً فراخوانی می‌شود و داده تایپ‌شده را از قرارداد Zernio می‌گیرد یا برمی‌گرداند."
        )
        if raw.get("summary"):
            purposeFa += f" خلاصه قرارداد ارائه‌دهنده: {raw['summary']}."

        restrictions: list[dict[str, Any]] = []
        row_restriction = ROW_RESTRICTIONS.get(op_id)
        availability = row_restriction.get("availability", "available") if row_restriction else "available"
        if row_restriction:
            restrictions.append(row_restriction)
        if inputs["restrictedFieldSummary"]["count"]:
            restrictions.append(
                {
                    "fa": "برخی فیلدها یا حالت‌های ورودی در قرارداد Instagram محدود یا خارج از دامنه مستقیم هستند؛ فهرست آن‌ها در بخش ورودی‌ها آمده است.",
                    "en": None,
                    "basis": "یادداشت‌های قرارداد فیلدها در Matrix قابلیت‌ها",
                    "fieldCount": inputs["restrictedFieldSummary"]["count"],
                }
            )

        interactions = operation_interactions(raw, effect, event_ids)
        if availability == "blocked":
            interactions = []
        tags = concept_tags_for_operation(raw, inputs, outputs, effect)
        # Add job/async concept tags reliably from actual operation metadata.
        if op_id in async_job_ops and "job" not in tags:
            tags.append("job")
        if area == "webhooks" and "webhookEvent" not in tags:
            tags.append("webhookEvent")

        open_questions: list[str] = []
        method = raw["method"].upper()
        if method != "GET":
            open_questions.append("مرجع وضعیت پس از این تغییر چیست: پاسخ همان عملیات، خواندن بعدی، یا رویداد وب‌هوک؟")
        if raw.get("idempotency") in {"required", "header"} or "idempotency-key" in json.dumps(inputs, ensure_ascii=False):
            open_questions.append("برای جلوگیری از تکرار کنش، چه مرز و طول‌عمری برای شناسه Idempotency در تجربه محصول لازم است؟")
        if op_id in async_job_ops:
            open_questions.append("نتیجه Job چگونه به کاربر نمایش داده شود و در صورت شکست/تأخیر چه مسیر بازیابی وجود داشته باشد؟")
        if raw.get("runtimeRole") == "provider_operator":
            open_questions.append("این قابلیت مدیریتی برای اپراتور است یا باید بخشی از تجربه محصول/مالک باشد؟")
        if effect == "outbound_action":
            open_questions.append("آیا این کنش باید فقط با اقدام صریح انسانی اجرا شود یا می‌تواند بخشی از یک جریان خودکار باشد؟")
        if event_ids:
            open_questions.append("کدام رویدادهای همین گروه باید وضعیت قابل‌نمایش را تغییر دهند و کدام فقط ثبت/پردازش شوند؟")
        if not open_questions:
            open_questions.append("این داده خواندنی در کدام سطح محصول نمایش داده شود و تازگی آن چگونه به کاربر گفته شود؟")

        operations.append(
            {
                "id": op_id,
                "operationId": op_id,
                "method": method,
                "path": raw["path"],
                "area": area,
                "summaryEn": raw.get("summary"),
                "purposeFa": purposeFa,
                "costClass": raw.get("costClass"),
                "idempotency": raw.get("idempotency"),
                "pagination": raw.get("pagination"),
                "runtimeRole": raw.get("runtimeRole"),
                "runtimeRoleFa": ROLES.get(raw.get("runtimeRole"), {}).get("labelFa", raw.get("runtimeRole")),
                "runtimeRoleDescriptionFa": ROLES.get(raw.get("runtimeRole"), {}).get("descriptionFa"),
                "effect": effect,
                "effectFa": EFFECTS[effect]["labelFa"],
                "effectDescriptionFa": EFFECTS[effect]["descriptionFa"],
                "invocation": invocation,
                "invocationFa": invocationFa,
                "async": op_id in async_job_ops,
                "availability": availability,
                "inputs": inputs,
                "outputs": outputs,
                "restrictions": restrictions,
                "interactions": interactions,
                "concepts": tags,
                "events": event_ids,
                "openQuestions": open_questions,
                "related": [],
            }
        )

    op_index = {op["operationId"]: op for op in operations}

    # Build documented related-operation relations.
    for op in operations:
        related: list[dict[str, Any]] = []
        seen: set[tuple[str, str]] = set()

        def add_related(target_id: str, rel_type: str, direction: str, labelFa: str, basisFa: str) -> None:
            if target_id == op["operationId"] or target_id not in op_index:
                return
            key = (target_id, rel_type)
            if key in seen:
                return
            seen.add(key)
            related.append(
                {
                    "operationId": target_id,
                    "type": rel_type,
                    "direction": direction,
                    "labelFa": labelFa,
                    "basisFa": basisFa,
                }
            )

        # 1. Explicit async job contract relation.
        if op["operationId"] in async_job_ops and op["operationId"] != "getJob":
            add_related(
                "getJob",
                "job",
                "out",
                "پیگیری Job با jobId",
                "قرارداد عملیات Jobدار و مسیر /jobs/{jobId}؛ خواندن وضعیت/نتیجه از عملیات getJob",
            )
        if op["operationId"] == "getJob":
            for other in sorted(async_job_ops - {"getJob"}):
                if other in op_index:
                    add_related(
                        other,
                        "job",
                        "in",
                        "عملیات تولیدکننده Job",
                        "پاسخ تایپ‌شده این عملیات Job/jobId ارائه می‌کند و پیگیری آن با /jobs/{jobId} انجام می‌شود",
                    )

        # 2. Documented direct media upload continuation.
        if op["operationId"] == "createMediaUpload":
            add_related(
                "completeMediaUpload",
                "upload_flow",
                "out",
                "تکمیل آپلود با uploadId",
                "مسیر /media/uploads/{uploadId}/complete و توضیح قرارداد جریان آپلود مستقیم",
            )
        if op["operationId"] == "completeMediaUpload":
            add_related(
                "createMediaUpload",
                "upload_flow",
                "in",
                "آپلود آغازشده با createMediaUpload",
                "مسیر /media/uploads و قرارداد تکمیل آپلود با uploadId",
            )
            for target in ("createPost", "validatePost"):
                add_related(
                    target,
                    "media_contract",
                    "out",
                    "استفاده از URL رسانه در mediaItems",
                    "توضیح قرارداد جریان رسانه: URL عمومی پس از تکمیل آپلود در mediaItems پست استفاده می‌شود",
                )
        if op["operationId"] in {"createPost", "validatePost"}:
            add_related(
                "completeMediaUpload",
                "media_contract",
                "in",
                "تأیید آپلود رسانه برای mediaItems",
                "فیلد mediaItems[].url در قرارداد پست و توضیح جریان تکمیل آپلود",
            )
        if op["operationId"] == "createMediaUploadLink":
            add_related(
                "getMediaUploadLink",
                "upload_link",
                "out",
                "بررسی وضعیت لینک آپلود",
                "مسیر /media/upload-links/{uploadLinkId} و شناسه uploadLinkId",
            )
        if op["operationId"] == "getMediaUploadLink":
            add_related(
                "createMediaUploadLink",
                "upload_link",
                "in",
                "لینک آپلود ساخته‌شده",
                "مسیر /media/upload-links و شناسه uploadLinkId",
            )

        # 3. Direct parent/child provider resource paths.
        parents, children = direct_path_relatives(op["path"], all_paths)
        for parent_path in parents:
            for target in sorted(op_by_path[parent_path], key=lambda x: x["operationId"]):
                add_related(
                    target["operationId"],
                    "path_parent",
                    "both",
                    "منبع والد در مسیر قرارداد",
                    f"الگوی مسیر OpenAPI: {op['path']} زیرمنبع {parent_path} است",
                )
        for child_path in children:
            for target in sorted(op_by_path[child_path], key=lambda x: x["operationId"]):
                add_related(
                    target["operationId"],
                    "path_child",
                    "both",
                    "زیرمنبع در مسیر قرارداد",
                    f"الگوی مسیر OpenAPI: {child_path} زیرمنبع {op['path']} است",
                )
                if len(related) >= 9:
                    break

        # 4. Shared non-account resource identifier in body/query vs another operation's path.
        shared_ids = {
            "conversationId", "messageId", "postId", "commentId", "mentionId", "uploadId",
            "uploadLinkId", "windowId", "queueId", "webhookId", "deliveryId", "automationId",
            "templateId", "domainId", "inviteId", "appId", "formId", "soundId", "contactId",
        }
        input_names = {f["name"] for f in op["inputs"]["fields"]}
        body_ids = (input_names & shared_ids) | (set(path_param_names(op["path"])) & shared_ids)
        for ident in sorted(body_ids):
            candidates: list[dict[str, Any]] = []
            for target in operations:
                if target["operationId"] == op["operationId"]:
                    continue
                if target["area"] != op["area"] and target["area"] not in {op["area"], "media", "jobs"}:
                    continue
                if ident in path_param_names(target["path"]):
                    candidates.append(target)
                elif ident in {f["name"] for f in target["inputs"]["fields"]} and ident in path_param_names(target["path"]):
                    candidates.append(target)
            for target in sorted(candidates, key=lambda x: x["operationId"])[:4]:
                add_related(
                    target["operationId"],
                    "shared_identifier",
                    "both",
                    f"هم‌بستگی با شناسه {ident}",
                    f"شناسه {ident} در ورودی/مسیر این عملیات و در مسیر {target['path']} قرارداد آمده است",
                )

        # 5. Same collection path siblings (e.g. /comments/{id}/replies and /private-replies) only when no direct link.
        if len(related) < 2:
            siblings = [
                target for target in operations
                if target["operationId"] != op["operationId"]
                and target["area"] == op["area"]
                and target["path"].rsplit("/", 1)[0] == op["path"].rsplit("/", 1)[0]
            ]
            for target in sorted(siblings, key=lambda x: x["operationId"])[:3]:
                add_related(
                    target["operationId"],
                    "path_sibling",
                    "both",
                    "هم‌خانواده مسیر قرارداد",
                    f"الگوی مسیر OpenAPI در یک والد مشترک قرار دارد: {op['path']} و {target['path']}",
                )

        op["related"] = related[:12]

    # Sort events per area and attach operation ids for navigation in UI.
    for area, ids in events_by_area.items():
        events_by_area[area] = sorted(ids)

    # Verify invariants.
    if len({op["operationId"] for op in operations}) != 170:
        raise SystemExit("Generated operation dataset does not contain exactly 170 unique operations")
    if set(op_index) != manifest_ids:
        raise SystemExit("Generated operations differ from canonical manifest")
    for op in operations:
        for rel in op["related"]:
            if rel["operationId"] not in op_index:
                raise SystemExit(f"Unknown related operation {rel['operationId']} from {op['operationId']}")
        for iid in op["interactions"]:
            if iid not in INTERACTIONS:
                raise SystemExit(f"Unknown interaction {iid} on {op['operationId']}")
        for tag in op["concepts"]:
            if tag not in {c["id"] for c in CONCEPTS}:
                raise SystemExit(f"Unknown concept tag {tag} on {op['operationId']}")
    for concept in CONCEPTS:
        concept["operationIds"] = [op["operationId"] for op in operations if concept["id"] in op["concepts"]]
    for decision in DECISIONS:
        for oid in decision["operationIds"]:
            if oid not in op_index:
                raise SystemExit(f"Decision {decision['id']} references unknown operation {oid}")
        for aid in decision["areas"]:
            if aid not in AREA_INFO:
                raise SystemExit(f"Decision {decision['id']} references unknown area {aid}")
    for area, meta in AREA_INFO.items():
        for iid in meta["interactions"]:
            if iid not in INTERACTIONS:
                raise SystemExit(f"Area {area} references unknown interaction {iid}")

    areas_payload = {}
    for area in AREA_ORDER:
        ops = [op for op in operations if op["area"] == area]
        family = next(key for key, fam in FAMILIES.items() if area in fam["areas"])
        areas_payload[area] = {
            "id": area,
            "labelFa": AREA_INFO[area]["fa"],
            "summaryFa": AREA_INFO[area]["summaryFa"],
            "basisFa": AREA_INFO[area]["basisFa"],
            "family": family,
            "operationCount": len(ops),
            "operationIds": [op["operationId"] for op in ops],
            "interactionIds": AREA_INFO[area]["interactions"],
            "eventIds": sorted(events_by_area.get(area, [])),
            "roleCounts": dict(sorted(Counter(op["runtimeRole"] for op in ops).items())),
            "effectCounts": dict(sorted(Counter(op["effect"] for op in ops).items())),
        }

    events_by_id = {e["id"]: e for e in events}
    families_payload = {}
    for key, fam in FAMILIES.items():
        areas = fam["areas"]
        families_payload[key] = {
            "id": key,
            "labelFa": fam["labelFa"],
            "summaryFa": fam["summaryFa"],
            "color": fam["color"],
            "areas": areas,
            "operationCount": sum(area_counts[a] for a in areas),
            "eventCount": len({e for a in areas for e in events_by_area.get(a, [])}),
        }

    payload = {
        "meta": {
            "titleFa": "نقشه مدار قابلیت‌ها و تعامل‌های Vitreum × Zernio",
            "scopeFa": "دامنه قراردادی Instagram در manifest پین‌شده Zernio؛ بدون فراخوانی زنده ارائه‌دهنده.",
            "operationCount": len(operations),
            "areaCount": len(AREA_ORDER),
            "typedEventCount": len(events),
            "eventCount": len(events),
            "familyCount": len(FAMILIES),
            "excludedOperationCount": len(manifest.get("excludedOperations") or []),
            "openapi": manifest.get("openapi"),
            "sourceHashes": {
                "manifest": sha256_file(MANIFEST),
                "projection": sha256_file(PROJECTION),
                "matrix": sha256_file(MATRIX),
                "webhookEvents": sha256_file(EVENTS),
                "webhookRegistry": sha256_file(REGISTRY),
            },
            "sources": [
                "research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json",
                "research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json",
                "research/p1-04-4-zernio-instagram-v2/instagram_customer_capability_matrix.json",
                "research/p1-04-4-zernio-instagram-v2/instagram_v2_webhook_event_manifest.json",
                "backend/src/Vitreum.Social/ZernioWebhookContractRegistry.cs",
            ],
        },
        "families": families_payload,
        "areas": areas_payload,
        "areaOrder": AREA_ORDER,
        "effects": EFFECTS,
        "roles": ROLES,
        "interactions": INTERACTIONS,
        "events": events,
        "eventsById": events_by_id,
        "concepts": CONCEPTS,
        "decisions": DECISIONS,
        "operations": operations,
        "operationById": {op["operationId"]: op for op in operations},
        "operationOrder": [op["operationId"] for op in operations],
    }

    # Fix the typo-safe reference used for metadata count.
    payload["meta"]["areaCount"] = len(AREA_ORDER)

    serialized = json.dumps(payload, ensure_ascii=False, separators=(",", ":"), sort_keys=False)
    output_text = (
        "/* Generated by ops/verification/build_capability_circuit.py from pinned Vitreum Zernio contracts. */\n"
        "window.VITREUM_CAPABILITY_MAP = "
        + serialized
        + ";\n"
    )
    if args.write:
        OUTPUT.parent.mkdir(parents=True, exist_ok=True)
        OUTPUT.write_text(output_text, "utf-8")
        print(
            f"Wrote {OUTPUT.relative_to(ROOT)}: {len(operations)} operations, "
            f"{len(areas_payload)} areas, {len(events)} typed events, {OUTPUT.stat().st_size} bytes"
        )
        return 0
    if not OUTPUT.exists():
        print(f"{OUTPUT.relative_to(ROOT)} does not exist; run with --write")
        return 1
    existing = OUTPUT.read_text("utf-8")
    if existing != output_text:
        print(f"{OUTPUT.relative_to(ROOT)} is out of date; run with --write")
        return 1
    print(f"{OUTPUT.relative_to(ROOT)} is up to date")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
