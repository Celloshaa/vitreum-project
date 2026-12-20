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

MECHANISMS = {
    "received_event": {
        "labelEn": "Received Event",
        "labelFa": "Received Event — دریافت می‌شود",
        "shortFa": "رویداد دریافتی",
        "descriptionFa": "رویدادی که Zernio از طریق وب‌هوک به Vitreum تحویل می‌دهد؛ Vitreum دریافت‌کننده است، نه آغازکننده.",
        "initiatorFa": "Zernio → Vitreum",
    },
    "requestable_operation": {
        "labelEn": "Requestable Operation",
        "labelFa": "Requestable Operation — قابل درخواست",
        "shortFa": "عملیات قابل درخواست",
        "descriptionFa": "Vitreum این اطلاعات را با یک عملیات مستند از Zernio درخواست می‌کند؛ آغازکننده درخواست Vitreum است.",
        "initiatorFa": "Vitreum → Zernio",
    },
    "executable_action": {
        "labelEn": "Executable Action",
        "labelFa": "Executable Action — قابل اجرا",
        "shortFa": "کنش قابل اجرا",
        "descriptionFa": "Vitreum از طریق endpoint مستند Zernio یک کنش مشخص را اجرا می‌کند و ممکن است اثر بیرونی یا تغییر وضعیت ایجاد شود.",
        "initiatorFa": "Vitreum → Zernio → Instagram/ارائه‌دهنده",
    },
    "configuration_operation": {
        "labelEn": "Configuration Operation",
        "labelFa": "Configuration Operation — قابل تنظیم",
        "shortFa": "عملیات تنظیمات",
        "descriptionFa": "این عملیات تنظیمات، اشتراک‌ها یا وضعیت مدیریتی سمت Zernio/ارائه‌دهنده را می‌خواند یا تغییر می‌دهد؛ Vitreum فراخوان است.",
        "initiatorFa": "Vitreum → Zernio (مدیریت سمت ارائه‌دهنده)",
    },
}

EXECUTABLE_MUTATION_OPS = {
    "syncMentions",
    "createMessageReaction",
    "deleteMessageReaction",
    "createConversationRead",
    "createTypingIndicator",
    "createThreadControlChange",
    "createCollaborationInviteResponse",
    "createAccountHealthCheck",
    "createConnectionDomainCheck",
    "createOAuthAppCheck",
    "createWebhookRedelivery",
    "createWebhookTest",
    "createPostReview",
    "createPostRetry",
    "createAutomationDryRun",
    "startAutomationRun",
    "startAutomationManualRun",
}

INTERACTION_PROFILES = {
    "reply_dispatch": {
        "contextFa": [
            {
                "labelFa": "زمینه پست یا گفتگو",
                "detailFa": "متن کپشن، توضیح یا محتوای رسانه پست و رشته همان نظر/گفتگو. برای پاسخ ساده مانند تأیید یا تشکر همیشه لازم نیست؛ برای پرسش واقعی درباره محتوای پست یا پیگیری رشته لازم می‌شود.",
                "appliesWhenFa": "پاسخ به محتوای پست، رسانه، نظرات قبلی یا ادامه گفتگو وابسته باشد.",
            },
            {
                "labelFa": "دانش کسب‌وکار یا پاسخ‌های موردتأیید",
                "detailFa": "اطلاعاتی مانند قیمت، ساعت کاری، قواعد ارسال، لینک یا متن پاسخ تأییدشده که در قرارداد Zernio وجود ندارد و باید از منبع محصول/مالک بیاید.",
                "appliesWhenFa": "پاسخ به اطلاعات سازمانی یا عبارت تأییدشده نیاز داشته باشد؛ نه برای هر پاسخ.",
            },
            {
                "labelFa": "سابقه تعامل با همین مخاطب",
                "detailFa": "نظرات یا پیام‌های قبلی همین شخص برای پیگیری یا پاسخ زمینه‌محور؛ باید از عملیات خواندنی یا داده ذخیره‌شده تأمین شود و همیشه لازم نیست.",
                "appliesWhenFa": "پاسخ به سابقه یا درخواست قبلی همان مخاطب وابسته باشد.",
            },
            {
                "labelFa": "سطح تصمیم‌گیری پاسخ",
                "detailFa": "این نقشه فرض نمی‌کند هر پاسخ به مدل زبانی، جستجوی معنایی، RAG، حافظه کامل گفتگو، خواندن همه نظرات یک پست یا یک گره طبقه‌بندی جداگانه نیاز دارد؛ پاسخ‌های ساده و قطعی باید تا حد ممکن بدون این‌ها ممکن باشند.",
                "appliesWhenFa": "همیشه به‌عنوان پرسش باز معماری؛ مکانیزم نهایی با رفتار محصول انتخاب می‌شود.",
            },
        ],
        "originsFa": [
            "شناسه‌ها و متن پاسخ از ورودی الزامی قرارداد همین عملیات می‌آیند.",
            "متن نظر/پیام و هویت فرستنده می‌تواند از بار رویداد وب‌هوک یا پاسخ عملیات خواندنی مرتبط بیاید.",
            "زمینه پست/رشته و سابقه مخاطب فقط در صورت نیاز باید با عملیات خواندنی مستند واکشی یا از داده محصول تأمین شود.",
            "دانش کسب‌وکار و متن‌های موردتأیید از منبع محصول/مالک می‌آید و قسمتی از قرارداد Zernio نیست.",
        ],
        "resultsFa": [
            "کنش پاسخ در Instagram/Zernio ارسال و شناسه پاسخ/منبع در پاسخ تایپ‌شده برگردانده می‌شود.",
            "پاسخ ممکن است در رشته نظر یا گفتگو قابل مشاهده شود؛ نمایش و وضعیت نهایی باید با خوانش بعدی یا رویداد مستند تأیید شود.",
            "در صورت خطا، محدودیت ارائه‌دهنده یا نبود صلاحیت، نتیجه ممکن است رد شود یا مسیر بازیابی لازم شود.",
        ],
        "unresolvedFa": [
            "اینکه کدام پاسخ‌ها بدون زمینه و کدام‌ها با زمینه پست/کسب‌وکار لازم‌اند، تصمیم رفتار محصول است.",
            "استفاده از مدل زبانی، جستجو، حافظه یا RAG برای پاسخ‌ها در این نقشه تعیین نشده و نباید فرض شود.",
        ],
    },
    "comment_moderation": {
        "contextFa": [
            {
                "labelFa": "زمینه پست و رشته نظر",
                "detailFa": "کپشن/رسانه پست و نظرات قبلی همان رشته فقط زمانی لازم است که تصمیم پاسخ یا واکنش به آن وابسته باشد.",
                "appliesWhenFa": "پاسخ یا اقدام نیازمند فهم محتوای پست یا ادامه رشته باشد.",
            },
            {
                "labelFa": "قواعد کسب‌وکار",
                "detailFa": "سیاست پاسخ/حذف/ویرایش یا متن‌های تأییدشده که باید از مالک/محصول تعیین شود، نه از قرارداد Zernio.",
                "appliesWhenFa": "اقدام به سیاست یا متن موردتأیید نیاز داشته باشد.",
            },
        ],
        "originsFa": [
            "شناسه نظر/پست و متن اقدام از ورودی الزامی قرارداد همین عملیات می‌آیند.",
            "متن و هویت نظر از رویداد comment.received یا خوانش listPostComments می‌آید.",
            "قواعد کسب‌وکار از منبع محصول/مالک می‌آید.",
        ],
        "resultsFa": [
            "پاسخ، ویرایش یا حذف نظر در سمت Instagram/Zernio اجرا می‌شود.",
            "پاسخ تایپ‌شده شناسه یا وضعیت نتیجه را برمی‌گرداند؛ تغییر نهایی ممکن است به خوانش/رویداد بعدی نیاز داشته باشد.",
        ],
        "unresolvedFa": [
            "اینکه چه اقدام‌هایی خودکار، نیمه‌خودکار یا فقط با تأیید انسانی باشند، تصمیم محصول است.",
        ],
    },
    "comment_view": {
        "contextFa": [
            {
                "labelFa": "دامنه پست یا حساب",
                "detailFa": "انتخاب پست/حساب و فیلترهای خوانش؛ بخشی از ورودی یا زمینه فراخوانی است.",
                "appliesWhenFa": "برای محدودکردن فهرست به پست یا حساب مشخص.",
            },
            {
                "labelFa": "زمینه نمایش",
                "detailFa": "اینکه چه اطلاعاتی برای مالک مفید است و تازگی/صفحه‌بندی چگونه نمایش داده شود؛ از قرارداد نمی‌آید.",
                "appliesWhenFa": "هنگام طراحی تجربه نمایش نظرات.",
            },
        ],
        "originsFa": [
            "پست/حساب/فیلترها از ورودی همین عملیات می‌آید.",
            "فهرست نظرات و فراداده آن‌ها از پاسخ تایپ‌شده Zernio می‌آید.",
        ],
        "resultsFa": [
            "فهرست نظرات یا پست‌های دارای نظر و اطلاعات صفحه‌بندی برای Vitreum برمی‌گردد.",
            "این عملیات به‌خودی‌خود پاسخی ارسال یا نظری را تغییر نمی‌دهد.",
        ],
        "unresolvedFa": [
            "سطح ذخیره‌سازی/نمایش و تازگی اطلاعات در Vitreum تصمیم بعدی است.",
        ],
    },
    "mention_handling": {
        "contextFa": [
            {
                "labelFa": "نوع سطح منشن",
                "detailFa": "در قرارداد تایپ‌شده، منشن می‌تواند از سطح رسانه یا نظر بیاید (mediaId/commentId در بار رویداد)؛ نباید فرض شود منشن همیشه نظر است.",
                "appliesWhenFa": "برای تعیین اینکه پاسخ/اقدام روی کدام سطح انجام شود.",
            },
            {
                "labelFa": "زمینه محتوای منشن",
                "detailFa": "متن منشن، رسانه/پست یا رشته نظر مرتبط فقط در صورت نیاز برای پاسخ یا تصمیم؛ از رویداد/خوانش تأمین می‌شود.",
                "appliesWhenFa": "پاسخ به محتوای منشن وابسته باشد.",
            },
        ],
        "originsFa": [
            "شناسه منشن و شناسه‌های مرتبط از بار رویداد mention.received یا پاسخ listMentions می‌آید.",
            "متن پاسخ از ورودی قرارداد همین عملیات می‌آید.",
            "زمینه و دانش کسب‌وکار در صورت نیاز از خوانش/منبع محصول می‌آید.",
        ],
        "resultsFa": [
            "منشن‌ها فهرست یا همگام‌سازی می‌شوند و پاسخ مستند در سطح مجاز قرارداد ارسال می‌شود.",
            "پاسخ تایپ‌شده یا Job نتیجه را برمی‌گرداند؛ وضعیت نهایی با خوانش/رویداد تأیید می‌شود.",
        ],
        "unresolvedFa": [
            "تفکیک رفتار منشن رسانه و منشن نظر در محصول باید صریح تعیین شود.",
        ],
    },
    "post_like": {
        "contextFa": [
            {
                "labelFa": "صلاحیت دسترسی ارائه‌دهنده",
                "detailFa": "قرارداد این کنش را به نقش‌های برنامه Meta با دسترسی خاص و اتصال Facebook Login محدود کرده است؛ این شرط باید پیش از اقدام بررسی شود.",
                "appliesWhenFa": "برای حساب‌های عادی مشتری ممکن است در دسترس نباشد.",
            },
        ],
        "originsFa": [
            "شناسه پست از ورودی الزامی قرارداد می‌آید.",
            "صلاحیت/وضعیت حساب از عملیات‌های خواندنی account می‌آید.",
        ],
        "resultsFa": [
            "وضعیت لایک پست در Instagram/Zernio تغییر می‌کند یا درخواست با محدودیت ارائه‌دهنده رد می‌شود.",
        ],
        "unresolvedFa": [
            "اینکه لایک/لغو لایک بخشی از رفتار محصول باشد یا نباشد، تصمیم مالک است.",
        ],
    },
    "inbox_view": {
        "contextFa": [
            {
                "labelFa": "دامنه حساب/گفتگو",
                "detailFa": "حساب، گفتگو یا پیام مشخص برای محدودکردن خوانش.",
                "appliesWhenFa": "هنگام خواندن فهرست یا جزئیات.",
            },
            {
                "labelFa": "زمینه نمایش گفتگو",
                "detailFa": "ترتیب/فیلتر و اطلاعات مفید برای مالک؛ از قرارداد نمی‌آید.",
                "appliesWhenFa": "هنگام طراحی تجربه صندوق ورودی.",
            },
        ],
        "originsFa": [
            "شناسه‌ها و فیلترها از ورودی قرارداد می‌آیند.",
            "گفتگوها/پیام‌ها از پاسخ تایپ‌شده Zernio می‌آیند.",
        ],
        "resultsFa": [
            "داده گفتگو/پیام تایپ‌شده برای نمایش یا پردازش در Vitreum برمی‌گردد.",
            "این عملیات پیامی ارسال یا وضعیتی را تغییر نمی‌دهد.",
        ],
        "unresolvedFa": [
            "سطح ذخیره‌سازی و همگام‌سازی صندوق ورودی تصمیم بعدی است.",
        ],
    },
    "inbox_search": {
        "contextFa": [
            {
                "labelFa": "عبارت و دامنه جستجو",
                "detailFa": "حساب/گفتگو و معیار جستجو از ورودی قرارداد می‌آید.",
                "appliesWhenFa": "برای جستجوی هدفمند در گفتگوها یا پیام‌ها.",
            },
        ],
        "originsFa": [
            "عبارت/فیلترها از ورودی قرارداد می‌آید.",
            "نتیجه جستجو از پاسخ تایپ‌شده Zernio می‌آید.",
        ],
        "resultsFa": [
            "گفتگوها یا پیام‌های منطبق با معیار جستجو برمی‌گردد.",
        ],
        "unresolvedFa": [
            "کیفیت/دامنه جستجوی ارائه‌دهنده و نحوه نمایش نتیجه در محصول باید جداگانه ارزیابی شود.",
        ],
    },
    "message_controls": {
        "contextFa": [
            {
                "labelFa": "وضعیت و مالکیت کنترل گفتگو",
                "detailFa": "برای تغییر کنترل یا واکنش/خوانده‌شدن، شناسه گفتگو/پیام و وضعیت کنترل لازم است؛ بخشی از قرارداد و بخشی از وضعیت محلی.",
                "appliesWhenFa": "برای کنش‌های کنترل گفتگو یا نشانگرها.",
            },
        ],
        "originsFa": [
            "شناسه گفتگو/پیام و مقدار کنش از ورودی قرارداد می‌آیند.",
            "وضعیت کنترل/خوانده‌شدن از پاسخ عملیات یا رویداد conversation.control_changed می‌آید.",
        ],
        "resultsFa": [
            "واکنش، نشانگر خوانده‌شدن/تایپ یا تغییر کنترل در سمت ارائه‌دهنده اعمال یا ثبت می‌شود.",
            "پاسخ تایپ‌شده یا رویداد بعدی وضعیت را منعکس می‌کند.",
        ],
        "unresolvedFa": [
            "قواعد مالکیت کنترل و مجوز اقدام خودکار در محصول باید تعیین شود.",
        ],
    },
    "publish_compose": {
        "contextFa": [
            {
                "labelFa": "رسانه و متن پست",
                "detailFa": "لینک/شناسه رسانه آپلودشده، متن کپشن و تنظیمات پست از ورودی قرارداد می‌آید.",
                "appliesWhenFa": "همیشه برای ساخت/اعتبارسنجی پست لازم است.",
            },
            {
                "labelFa": "محدودیت‌ها و سیاست انتشار",
                "detailFa": "نوع حساب، محدودیت روزانه، طول متن/رسانه و قواعد تأیید از قرارداد و قابلیت‌های حساب خوانده می‌شود.",
                "appliesWhenFa": "پیش از انتشار یا زمان‌بندی.",
            },
        ],
        "originsFa": [
            "متن/رسانه/زمان‌بندی از ورودی قرارداد و جریان آپلود می‌آید.",
            "محدودیت‌ها از عملیات‌های خواندنی قابلیت‌های حساب می‌آید.",
            "محتوای کسب‌وکار از منبع محصول/مالک تأمین می‌شود.",
        ],
        "resultsFa": [
            "پست در صف/زمان‌بندی ثبت یا برای انتشار/تأیید ارسال می‌شود و ممکن است پاسخ Job بدهد.",
            "وضعیت نهایی ممکن است از رویدادهای post.* یا خوانش getPost تأیید شود.",
        ],
        "unresolvedFa": [
            "اینکه چه کسی/چه جریانی اجازه انتشار خودکار دارد، تصمیم محصول است.",
        ],
    },
    "media_prepare": {
        "contextFa": [
            {
                "labelFa": "قرارداد رسانه",
                "detailFa": "نوع رسانه، ابعاد/مدت و URL یا منبع رسانه از ورودی قرارداد می‌آید.",
                "appliesWhenFa": "برای اعتبارسنجی/آماده‌سازی رسانه.",
            },
        ],
        "originsFa": [
            "اطلاعات رسانه از ورودی همین عملیات یا آپلود قبلی می‌آید.",
            "قواعد پشتیبانی از پاسخ قرارداد/اعتبارسنجی می‌آید.",
        ],
        "resultsFa": [
            "نتیجه اعتبارسنجی یا رسید آماده‌سازی/لینک آپلود برمی‌گردد.",
        ],
        "unresolvedFa": [
            "ذخیره‌سازی و مدیریت رسانه در محصول باید تعیین شود.",
        ],
    },
    "media_upload": {
        "contextFa": [
            {
                "labelFa": "منبع فایل و URL عمومی",
                "detailFa": "شناسه لینک آپلود، نوع/اندازه فایل یا URL نهایی برای استفاده در پست؛ تابع قرارداد جریان آپلود است.",
                "appliesWhenFa": "در هر مرحله از آپلود یا اتصال به پست.",
            },
        ],
        "originsFa": [
            "شناسه/URL و فایل از ورودی قرارداد و جریان آپلود می‌آید.",
            "وضعیت لینک/آپلود از پاسخ عملیات یا خوانش uploadLink برمی‌گردد.",
        ],
        "resultsFa": [
            "لینک آپلود یا URL رسانه آماده می‌شود و می‌تواند در mediaItems پست استفاده شود.",
        ],
        "unresolvedFa": [
            "مدیریت longevity/پاک‌سازی رسانه و مسئولیت فایل‌ها تصمیم بعدی است.",
        ],
    },
    "webhook_ops": {
        "contextFa": [
            {
                "labelFa": "اشتراک رویدادها و حساب‌ها",
                "detailFa": "فهرست رویدادها، حساب‌ها/پروفایل‌ها و وضعیت فعال‌بودن اشتراک از ورودی قرارداد و پاسخ خوانش می‌آید.",
                "appliesWhenFa": "هنگام ساخت/ویرایش/بررسی وب‌هوک.",
            },
            {
                "labelFa": "راز امضا و آدرس تحویل",
                "detailFa": "مقادیر حساس (مانند secret) هرگز نباید در این نقشه یا پاسخ عمومی نمایش داده شوند؛ وجود/وضعیت آن‌ها فقط از مسیر امن ارائه‌دهنده قابل بررسی است.",
                "appliesWhenFa": "همیشه به‌عنوان محدودیت امنیتی.",
            },
        ],
        "originsFa": [
            "تنظیمات اشتراک از ورودی قرارداد و پاسخ عملیات می‌آید.",
            "وضعیت تحویل/رویدادها از خوانش deliveries و لاگ دریافت امن سمت Vitreum می‌آید.",
        ],
        "resultsFa": [
            "اشتراک وب‌هوک ساخته/ویرایش/غیرفعال می‌شود یا اطلاعات تحویل/اعتبارنامه بدون افشای راز برگردانده می‌شود.",
        ],
        "unresolvedFa": [
            "مقادیر فعال محیط توسعه فقط از طریق بررسی امن محیط قابل تأیید است، نه از پیش‌فرض‌های مستند.",
        ],
    },
    "account_status": {
        "contextFa": [
            {
                "labelFa": "هویت حساب متصل",
                "detailFa": "شناسه حساب/پلتفرم از زمینه اتصال و ورودی می‌آید؛ نمایش وضعیت باید به همان حساب مقید باشد.",
                "appliesWhenFa": "برای خواندن سلامت/قابلیت‌ها یا واکنش به رویداد account.*",
            },
        ],
        "originsFa": [
            "وضعیت حساب از پاسخ تایپ‌شده عملیات یا رویداد account.* می‌آید.",
            "محدودیت‌ها/مجوزها از قرارداد و پاسخ قابلیت‌ها می‌آید.",
        ],
        "resultsFa": [
            "وضعیت/سلامت/محدودیت حساب برای نمایش یا تصمیم بعدی برگردانده می‌شود.",
        ],
        "unresolvedFa": [
            "نحوه نمایش و واکنش خودکار به تغییر وضعیت حساب تصمیم محصول است.",
        ],
    },
    "analytics_view": {
        "contextFa": [
            {
                "labelFa": "بازه زمانی و دامنه متریک",
                "detailFa": "حساب/پست/صندوق ورودی، بازه زمانی و متریک‌های درخواستی از ورودی قرارداد می‌آید.",
                "appliesWhenFa": "برای خواندن متریک‌ها یا بینش‌ها.",
            },
        ],
        "originsFa": [
            "دامنه/بازه از ورودی قرارداد می‌آید.",
            "مقادیر متریک از پاسخ Zernio می‌آید و ممکن است همگام‌سازی ناهمگام باشد.",
        ],
        "resultsFa": [
            "مقادیر یا بینش‌های تایپ‌شده برای نمایش/تحلیل برمی‌گردد.",
        ],
        "unresolvedFa": [
            "تازگی داده و سطح نمایش تحلیل در محصول تصمیم بعدی است.",
        ],
    },
    "event_observation": {
        "contextFa": [
            {
                "labelFa": "زمینه محصول برای واکنش به رویداد",
                "detailFa": "اینکه رویداد فقط ثبت شود، وضعیت نمایش را تغییر دهد یا اقدام بعدی را پیشنهاد دهد؛ از قرارداد نمی‌آید.",
                "appliesWhenFa": "هنگام طراحی رفتار محصول پس از دریافت رویداد.",
            },
            {
                "labelFa": "اطلاعات تکمیلی در صورت نیاز",
                "detailFa": "اگر رویداد برای اقدام به داده بیشتری نیاز دارد، باید با عملیات خواندنی مستند یا داده ذخیره‌شده تأمین شود؛ نباید فرض کرد همه بار در رویداد هست.",
                "appliesWhenFa": "وقتی بار رویداد برای تصمیم کافی نیست.",
            },
        ],
        "originsFa": [
            "بار رویداد از وب‌هوک Zernio و مدل تایپ‌شده ETO می‌آید.",
            "اطلاعات تکمیلی از عملیات خواندنی مرتبط یا داده ذخیره‌شده محصول می‌آید.",
        ],
        "resultsFa": [
            "رویداد پذیرفته، پارس و برای مسیرهای محصول dispatch می‌شود؛ نتیجه نهایی محصول باید جداگانه تعیین شود.",
            "وضعیت دریافت/پردازش در جدول دریافت امن سمت Vitreum نگهداری می‌شود.",
        ],
        "unresolvedFa": [
            "رفتار محصول نهایی برای رویداد و اینکه کدام مسیر ذخیره/نمایش/اقدام لازم است، تصمیم فاز بعد است.",
        ],
    },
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

OWNER_MEANING_FA = {
    "listPostComments": "نظرات ثبت‌شده روی یک پست مشخص اینستاگرام از Zernio درخواست می‌شود تا Vitreum بتواند آن‌ها را نمایش دهد یا برای پاسخ/بررسی استفاده کند.",
    "listCommentedPosts": "فهرست پست‌هایی که نظر دارند از Zernio خوانده می‌شود تا مشخص شود کدام پست‌ها برای مرور نظرات مناسب‌اند.",
    "createComment": "یک نظر جدید روی پست از طریق Zernio ثبت می‌شود؛ این عملیات یک کنش نوشتن عمومی است.",
    "createCommentReply": "پاسخ عمومی به یک نظر مشخص زیر همان پست ارسال می‌شود. متن پاسخ و شناسه نظر از ورودی قرارداد می‌آیند و زمینه پست/کسب‌وکار فقط در صورت نیاز پاسخ لازم است.",
    "createCommentPrivateReply": "پاسخ خصوصی به نویسنده یک نظر از طریق پیام خصوصی مجاز ارائه‌دهنده ارسال می‌شود؛ صلاحیت ارائه‌دهنده و زمینه همان نظر باید در نظر گرفته شود.",
    "updateComment": "متن یک نظر موجود ویرایش می‌شود؛ شناسه نظر و متن جدید از ورودی قرارداد می‌آیند.",
    "deleteComment": "یک نظر مشخص حذف می‌شود؛ این کنش ممکن است در سمت Instagram/Zernio اثر بیرونی ایجاد کند.",
    "likePost": "پست مشخصی لایک می‌شود؛ قرارداد این کنش را به صلاحیت ویژه ارائه‌دهنده و نوع اتصال محدود کرده است.",
    "unlikePost": "لایک پست مشخص برداشته می‌شود؛ مانند likePost به صلاحیت ارائه‌دهنده و اتصال وابسته است.",
    "listMentions": "منشن‌های دریافت‌شده برای حساب از Zernio خوانده می‌شود؛ منشن می‌تواند از سطح رسانه یا نظر بیاید و نباید همیشه با نظر یکی فرض شود.",
    "syncMentions": "همگام‌سازی منشن‌ها آغاز می‌شود و بسته به قرارداد ممکن است Job یا نتیجه ناهمگام برگرداند.",
    "createMentionReply": "پاسخی به یک منشن در سطح مجاز قرارداد ارسال می‌شود؛ شناسه منشن و متن پاسخ از ورودی می‌آیند.",
    "createMediaMentionReply": "پاسخی به منشن مرتبط با رسانه ارسال می‌شود؛ این مسیر از پاسخ منشن نظری جداست.",
    "listConversations": "فهرست گفتگوهای حساب از Zernio خوانده می‌شود تا Vitreum بتواند صندوق ورودی یا زمینه یک مخاطب را ببیند.",
    "getConversation": "جزئیات یک گفتگوی مشخص خوانده می‌شود؛ شناسه گفتگو از ورودی می‌آید.",
    "listConversationMessages": "پیام‌های یک گفتگو خوانده می‌شود؛ این کار خوانش است و پیامی ارسال نمی‌کند.",
    "searchMessages": "در پیام‌ها بر اساس عبارت/دامنه مشخص جستجو می‌شود.",
    "searchConversations": "در گفتگوها بر اساس معیار مشخص جستجو می‌شود.",
    "sendMessage": "یک پیام در گفتگوی مشخص ارسال می‌شود؛ متن/پیوست و شناسه گفتگو از ورودی قرارداد می‌آیند و این کنش اثر بیرونی دارد.",
    "createMessageReaction": "واکنش به یک پیام ثبت می‌شود؛ شناسه پیام/گفتگو و مقدار واکنش از ورودی می‌آید.",
    "deleteMessageReaction": "واکنش ثبت‌شده روی پیام برداشته می‌شود.",
    "createConversationRead": "وضعیت خوانده‌شدن گفتگو/پیام علامت می‌خورد.",
    "createTypingIndicator": "نشانگر در حال تایپ برای گفتگو ارسال می‌شود.",
    "createThreadControlChange": "درخواست/واگذاری/آزادسازی کنترل گفتگو انجام می‌شود؛ قواعد مالکیت کنترل باید رعایت شود.",
    "getPost": "جزئیات یک پست Zernio خوانده می‌شود؛ شناسه postId با platformPostId متفاوت است.",
    "listPosts": "فهرست پست‌های Zernio با فیلترهای قرارداد خوانده می‌شود.",
    "createPost": "یک پست با متن، رسانه و تنظیمات مشخص ساخته یا برای انتشار/زمان‌بندی ثبت می‌شود؛ این کنش اثر بیرونی/وضعیت جدید در Zernio دارد.",
    "validatePost": "ورودی پست پیش از انتشار در برابر قرارداد اعتبارسنجی می‌شود؛ این عملیات خوانش/بررسی است.",
    "updatePost": "مشخصات پست موجود ویرایش می‌شود؛ تغییر ممکن است به مرحله/وضعیت پست وابسته باشد.",
    "deletePost": "پست Zernio حذف می‌شود؛ محدودیت‌های حذف پلتفرمی در بخش محدودیت‌ها جدا شده‌اند.",
    "updatePostCommentSettings": "تنظیم فعال/غیرفعال بودن نظرات یک پست تغییر می‌دهد؛ این یک عملیات تنظیمات پست است.",
    "listWebhooks": "فهرست اشتراک‌های وب‌هوک Zernio خوانده می‌شود؛ مقادیر حساس مانند رازها نباید نمایش داده شوند.",
    "createWebhook": "یک اشتراک وب‌هوک با رویدادها/حساب‌ها/پروفایل‌های مشخص ساخته می‌شود؛ این عملیات تنظیمات سمت Zernio است.",
    "updateWebhook": "تنظیمات یک اشتراک وب‌هوک موجود تغییر می‌کند؛ فقط فیلدهای ارسالی به‌روزرسانی می‌شوند و رازها نباید افشا شوند.",
    "getWebhookCredentials": "اطلاعات اعتبارنامه وب‌هوک برگردانده می‌شود؛ این نقشه هرگز مقدار حساس را نمایش نمی‌دهد.",
    "listAccounts": "فهرست حساب‌های متصل Zernio برای نشان‌دادن وضعیت و زمینه حساب خوانده می‌شود.",
    "getAccount": "جزئیات یک حساب متصل مشخص خوانده می‌شود.",
    "getAccountHealth": "سلامت حساب متصل از نظر توکن/مجوز/محدودیت خوانده می‌شود.",
    "listAccountHealth": "فهرست وضعیت سلامت حساب‌های متصل خوانده می‌شود.",
    "getAccountCapabilities": "قابلیت‌های مجاز حساب (نشر، پیام، نظر، منشن، تحلیل و غیره) خوانده می‌شود تا امکان یک رفتار مشخص ارزیابی شود.",
    "getPublishingLimits": "محدودیت‌های انتشار حساب خوانده می‌شود.",
    "getAccountDailyPostUsage": "مصرف روزانه انتشار حساب خوانده می‌شود.",
    "getAccountMetrics": "متریک‌های حساب برای بازه/دامنه مشخص خوانده می‌شود.",
    "getInboxMetrics": "متریک‌های صندوق ورودی خوانده می‌شود.",
    "getPostMetrics": "متریک‌های یک پست مشخص خوانده می‌شود.",
    "getInsightsMetrics": "بینش‌های حساب/محتوا از Zernio خوانده می‌شود.",
    "listMentionsPlaceholder": "",
    "getJob": "وضعیت و نتیجه یک Job ناهمگام با شناسه jobId خوانده می‌شود.",
    "createQueue": "یک صف زمان‌بندی برای انتشار ساخته می‌شود؛ این عملیات تنظیمات/برنامه‌ریزی سمت Zernio است.",
    "getNextQueueSlot": "نوبت بعدی قابل استفاده در صف زمان‌بندی خوانده می‌شود.",
    "listQueueSlots": "نوبت‌های صف زمان‌بندی خوانده می‌شود.",
    "updateAutomationSettings": "تنظیمات خودکارسازی سمت Zernio تغییر می‌کند؛ این عملیات تنظیمات ارائه‌دهنده است و مقدار فعال محیط را باید جداگانه تأیید کرد.",
    "getAutomationSettings": "تنظیمات خودکارسازی سمت Zernio خوانده می‌شود.",
    "updateConnectionSettings": "تنظیمات جریان اتصال میزبانی‌شده تغییر می‌کند؛ این عملیات تنظیمات زیرساخت اتصال است.",
    "getConnectionSettings": "تنظیمات جریان اتصال میزبانی‌شده خوانده می‌شود.",
    "updateAccount": "مشخصات/تنظیمات یک حساب متصل تغییر می‌کند؛ بخشی از فیلدهای غیر Instagram در قرارداد محدود علامت‌گذاری شده‌اند.",
    "deleteAccount": "یک حساب متصل از Zernio حذف/قطع می‌شود؛ این اقدام اثر جدی روی اتصال دارد و باید در محصول با تأیید و مسیر بازیابی همراه باشد.",
}

DIRECT_EVENT_OPS = {
    "comment.received": [
        "listPostComments", "listCommentedPosts", "createCommentReply", "createCommentPrivateReply",
        "createComment", "updateComment", "deleteComment", "likePost", "unlikePost",
    ],
    "mention.received": [
        "listMentions", "syncMentions", "createMentionReply", "createMediaMentionReply",
        "getAccountMention", "listAccountMentions", "getAccount",
    ],
    "message.received": [
        "listConversations", "getConversation", "listConversationMessages", "searchMessages",
        "getMessageAttachment", "sendMessage", "createMessageReaction", "createConversationRead",
        "createTypingIndicator", "createThreadControlChange",
    ],
    "message.sent": [
        "listConversations", "getConversation", "listConversationMessages", "searchMessages",
        "sendMessage", "createMessageReaction", "createConversationRead", "createTypingIndicator",
        "createThreadControlChange", "getMessageAttachment",
    ],
    "message.read": [
        "listConversations", "getConversation", "listConversationMessages", "searchMessages",
        "sendMessage", "createMessageReaction", "createConversationRead", "createTypingIndicator",
        "createThreadControlChange", "getMessageAttachment",
    ],
    "message.edited": [
        "listConversations", "getConversation", "listConversationMessages", "searchMessages",
        "sendMessage", "createMessageReaction", "createConversationRead", "createTypingIndicator",
        "createThreadControlChange", "getMessageAttachment",
    ],
    "message.deleted": [
        "listConversations", "getConversation", "listConversationMessages", "searchMessages",
        "sendMessage", "createMessageReaction", "createConversationRead", "createTypingIndicator",
        "createThreadControlChange", "getMessageAttachment",
    ],
    "reaction.received": [
        "listConversationMessages", "getConversation", "sendMessage", "createMessageReaction", "deleteMessageReaction",
    ],
    "referral.received": ["listConversations", "getConversation", "listConversationMessages", "sendMessage"],
    "conversation.started": [
        "listConversations", "getConversation", "listConversationMessages", "sendMessage",
        "createThreadControlChange", "updateConversation",
    ],
    "conversation.control_changed": [
        "getConversation", "listConversations", "createThreadControlChange", "sendMessage",
    ],
    "account.connected": [
        "listAccounts", "getAccount", "listAccountHealth", "getAccountHealth", "getAccountCapabilities",
        "getPublishingLimits", "getAccountDailyPostUsage", "getConnection", "getWebhookSubscription",
    ],
    "account.disconnected": [
        "listAccounts", "getAccount", "listAccountHealth", "getAccountHealth", "getConnection",
        "getAccountCapabilities", "createWebhookSubscriptionRepair",
    ],
    "account.recovered": [
        "listAccounts", "getAccount", "listAccountHealth", "getAccountHealth", "getAccountCapabilities",
        "getConnection", "getWebhookSubscription",
    ],
    "account.restricted": [
        "getAccountHealth", "listAccountHealth", "getAccountCapabilities", "getPublishingLimits", "getAccount",
    ],
    "account.permissions_changed": [
        "getAccountCapabilities", "getAccountHealth", "getPublishingLimits", "getAccount", "getConnection",
    ],
    "account.ads.initial_sync_completed": ["getAccount", "getAccountMetrics", "listAccounts"],
    "account.ads.sync_failed": ["getAccount", "getAccountMetrics", "getAccountHealth"],
    "account.ads.sync_recovered": ["getAccount", "getAccountMetrics", "listAccounts"],
    "analytics.synced": [
        "getAccountMetrics", "getInboxMetrics", "getPostMetrics", "getInsightsMetrics", "getMetricsCatalog",
        "listPostWindows", "getPost",
    ],
    "post.scheduled": [
        "getPost", "listPosts", "createPostRetry", "hidePost", "deletePost", "getPostMetrics",
        "listPostWindows", "getPostWindow",
    ],
    "post.pending_approval": [
        "getPost", "listPosts", "createPostReview", "deletePost", "getPostMetrics",
    ],
    "post.published": [
        "getPost", "listPosts", "hidePost", "deletePost", "getPostMetrics", "listPostWindows", "getPostWindow",
    ],
    "post.partial": [
        "getPost", "listPosts", "createPostRetry", "getPostMetrics", "listPostWindows",
    ],
    "post.failed": [
        "getPost", "listPosts", "createPostRetry", "getPostMetrics", "listPostWindows",
    ],
    "post.cancelled": ["getPost", "listPosts", "createPostRetry", "deletePost"],
    "post.recycled": ["getPost", "listPosts", "getPostMetrics", "listPostWindows"],
    "post.authenticity_changed": ["getPost", "listPosts", "getPostMetrics"],
    "post.platform.published": ["getPost", "listPosts", "getPostMetrics", "listPostWindows"],
    "post.platform.failed": ["getPost", "createPostRetry", "getPostMetrics", "listPostWindows"],
    "post.platform.deleted": ["getPost", "listPosts", "getPostMetrics"],
    "post.external.created": ["listExternalPosts", "createExternalPostsSync", "getPost", "listPosts"],
    "post.external.updated": ["listExternalPosts", "createExternalPostsSync", "getPost", "listPosts"],
    "post.external.deleted": ["listExternalPosts", "createExternalPostsSync", "getPost", "listPosts"],
    "post.tracking_completed": [
        "getPost", "getPostMetrics", "listPostWindows", "getPostWindow", "createPostWindow", "getAccountMetrics",
    ],
}

EVENT_AUDIT_DOWNSTREAM = {
    "message.received": (
        "implemented",
        "AdminSocialInboundConsumer پیام را به AdminCustomer/AdminConversation/AdminMessage ذخیره می‌کند و با کلید پیام/رویداد از تکرار جلوگیری می‌کند؛ زمان‌بندی AI فقط در شرایط actionable/non-historical/ownership=ai انجام می‌شود.",
        "partial",
        "مسیر دریافت تا ذخیره پیام و زمان‌بندی شرطی AI وجود دارد؛ گردش‌کار نهایی محصول/Admin و پاسخ خودکار هنوز به‌عنوان رفتار نهایی این نقشه تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs",
    ),
    "message.sent": (
        "noop",
        "AdminSocialInboundConsumer برای تغییر Sent فقط no-op دارد؛ مسیر ذخیره/به‌روزرسانی پیام ارسالی در handler دیده نمی‌شود.",
        "open",
        "رویداد پس از dispatch به handler می‌رسد اما مسیر محصولی مشخصی برای آن پیاده‌سازی نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs",
    ),
    "message.read": (
        "partial",
        "AdminSocialInboundConsumer وضعیت خوانده‌شدن پیام موجود را به‌روزرسانی می‌کند؛ این مسیر به وجود پیام ذخیره‌شده وابسته است.",
        "partial",
        "فقط به‌روزرسانی وضعیت خوانده‌شدن پیام موجود؛ نمایش/گردش‌کار نهایی صندوق ورودی تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs",
    ),
    "message.edited": (
        "partial",
        "AdminSocialInboundConsumer متن پیام موجود را به‌روزرسانی و زمان‌بندی AI معلق را باطل می‌کند؛ پیام ناشناس مسیر ذخیره‌سازی کامل ندارد.",
        "partial",
        "فقط برای پیام موجود؛ رفتار نهایی نمایش/پاسخ به ویرایش تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs",
    ),
    "message.deleted": (
        "partial",
        "AdminSocialInboundConsumer پیام موجود را به‌روزرسانی/حذف منطقی می‌کند و زمان‌بندی AI معلق را باطل می‌کند؛ پیام ناشناس مسیر کامل ندارد.",
        "partial",
        "فقط برای پیام موجود؛ رفتار نهایی نمایش/پاک‌سازی محصول تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs",
    ),
    "comment.received": (
        "implemented",
        "AdminSocialActivityHandler برای نظر غیرخودی یک AdminSocialActivity از نوع Comment ثبت می‌کند.",
        "partial",
        "ثبت فعالیت/رویداد انجام می‌شود، اما گردش‌کار نهایی نظرات Admin (نمایش، پاسخ، مدیریت) در handler وجود ندارد و باید در فاز بعد تصمیم/پیاده‌سازی شود.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
    "mention.received": (
        "implemented",
        "AdminSocialActivityHandler یک AdminSocialActivity از نوع Mention ثبت می‌کند.",
        "partial",
        "ثبت فعالیت انجام می‌شود؛ رفتار نهایی محصول برای منشن (نمایش/پاسخ/تفکیک سطح رسانه و نظر) پیاده‌سازی نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
    "reaction.received": (
        "implemented",
        "AdminSocialActivityHandler فعالیت ReactionAdded/ReactionRemoved را ثبت می‌کند.",
        "partial",
        "ثبت فعالیت انجام می‌شود؛ گردش‌کار نهایی محصول برای واکنش‌ها تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
    "referral.received": (
        "implemented",
        "AdminSocialActivityHandler فعالیت Referral را ثبت می‌کند.",
        "partial",
        "ثبت فعالیت انجام می‌شود؛ رفتار نهایی محصول برای ارجاع/سرنخ تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
    "conversation.started": (
        "partial",
        "AdminSocialActivityHandler در صورت وجود مشتری، رکورد AdminCustomer را لمس می‌کند؛ ایجاد کامل موجودیت‌های گفتگو/پیام از این رویداد دیده نمی‌شود.",
        "partial",
        "واکنش محدود به مشتری موجود؛ گردش‌کار نهایی گفتگوهای جدید تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
    "conversation.control_changed": (
        "partial",
        "AdminSocialActivityHandler در صورت ControlOwner غیر app، ProviderControl گفتگوهای منطبق را به‌روزرسانی می‌کند؛ سایر حالت‌ها/گفتگوی ناشناس پوشش کامل ندارند.",
        "partial",
        "به‌روزرسانی وضعیت کنترل محدود؛ قواعد محصول برای مالکیت/واگذاری کنترل تعیین نشده است.",
        "backend/src/Vitreum.Admin/AdminSocialActivityHandler.cs",
    ),
}

AUDIT_STATUS_FA = {
    "implemented": "پیاده‌سازی شده",
    "partial": "پیاده‌سازی محدود/ناقص",
    "missing": "وجود ندارد",
    "noop": "دریافت می‌شود اما عملیات مؤثری ندارد",
    "open": "رفتار محصول تعیین نشده",
}

WEBHOOK_AUDIT_DEFAULT = (
    "missing",
    "هیچ handler یا مشترک محلی در Vitreum.Admin/Social برای این رویداد یافت نشد؛ فقط دریافت، پارس تایپ‌شده، ذخیره رکورد ورودی و انتشار روی bus انجام می‌شود.",
    "missing",
    "گردش‌کار محصولی/Admin برای این رویداد تعریف یا پیاده‌سازی نشده است؛ دریافت وب‌هوک به‌معنای وجود رفتار نهایی محصول نیست.",
    None,
)

EVENT_PAYLOAD_FIELDS_FA = {
    "comment.received": [
        "Context (TenantId، AccountBindingId، DeliveryId، GeneratedAt)",
        "Comment ID — CommentId (شناسه نظر)",
        "Comment Text — Text (متن نظر)",
        "Post ID — PlatformPostId (شناسه پست روی پلتفرم؛ نه لزوماً شناسه داخلی Zernio)",
        "Author Identity — ActorId (شناسه نویسنده نظر)",
        "CreatedAt، IsOwnAccount",
    ],
    "mention.received": [
        "Context",
        "MentionId، MediaId?، CommentId?، ActorId?، Text?، PublishedAt (منشن می‌تواند سطح رسانه یا سطح نظر داشته باشد)",
    ],
    "message.received": [
        "TenantId، AccountBindingId?، Provider، ProviderEventId، ConversationId",
        "ProviderMessageId?، SenderId، Text?، ObservedAt، Historical، Actionable",
    ],
    "message.sent": ["Context، ConversationId، PlatformMessageId، Change=Sent، ChangedAt"],
    "message.edited": ["Context، ConversationId، PlatformMessageId، Change=Edited، ChangedAt، EditedText?"],
    "message.deleted": ["Context، ConversationId، PlatformMessageId، Change=Deleted، ChangedAt"],
    "message.read": ["Context، ConversationId، PlatformMessageId، Change=Read، ChangedAt"],
    "reaction.received": [
        "Context",
        "PlatformMessageId، ConversationId، ActorId، Emoji، Removed، ReactedAt",
    ],
    "referral.received": [
        "Context",
        "ConversationId، ActorId?، Reference?، Source?، ReceivedAt",
    ],
    "conversation.started": [
        "Context",
        "PlatformConversationId، ActorId?، Change=Started، ControlOwner?، ChangedAt",
    ],
    "conversation.control_changed": [
        "Context",
        "PlatformConversationId، ActorId?، Change=ControlChanged، ControlOwner?، ChangedAt",
    ],
    "analytics.synced": ["Context، SyncedAt، PostsUpdated"],
}


def event_payload_fields_fa(event_id: str) -> list[str]:
    if event_id in EVENT_PAYLOAD_FIELDS_FA:
        return EVENT_PAYLOAD_FIELDS_FA[event_id]
    if event_id.startswith("account."):
        return ["Context", "Change (نوع تغییر حساب طبق قرارداد تایپ‌شده)"]
    if event_id.startswith("post."):
        return ["Context، PostId، PlatformPostId?، Change (نوع تغییر پست طبق قرارداد تایپ‌شده)"]
    return ["بار تایپ‌شده طبق قرارداد Registry وب‌هوک"]


def classify_mechanisms(raw: dict[str, Any], effect: str) -> list[str]:
    if effect == "read":
        return ["requestable_operation"]
    if effect == "outbound_action":
        return ["executable_action"]
    op_id = raw["operationId"]
    area = raw["area"]
    if op_id in EXECUTABLE_MUTATION_OPS:
        return ["executable_action"]
    if effect == "provider_mutation":
        if area in {"publishing", "media", "comments", "mentions"}:
            if op_id.startswith(("createQueue", "deleteQueue", "getQueue", "listQueue", "updateQueue", "deletePostRecycling", "updatePostRecycling", "updatePostCommentSettings")):
                return ["configuration_operation"]
            return ["executable_action"]
        if area == "inbox" and op_id in {
            "createMessageReaction", "deleteMessageReaction", "createConversationRead",
            "createTypingIndicator", "createThreadControlChange",
        }:
            return ["executable_action"]
        return ["configuration_operation"]
    return ["configuration_operation"]


def enrich_interactions() -> dict[str, Any]:
    enriched: dict[str, Any] = {}
    for iid, meta in INTERACTIONS.items():
        profile = INTERACTION_PROFILES.get(iid)
        if profile is None:
            if meta["channel"] == "action":
                profile = {
                    "contextFa": [
                        {
                            "labelFa": "زمینه و قاعده تصمیم",
                            "detailFa": "اطلاعات یا قاعده‌ای که برای استفاده از این کنش در محصول لازم است، از قرارداد Zernio نمی‌آید و باید در فاز طراحی رفتار تعیین شود.",
                            "appliesWhenFa": "هنگام استفاده از این کنش در یک جریان محصول.",
                        }
                    ],
                    "originsFa": [
                        "ورودی‌های اجباری از قرارداد همین عملیات می‌آیند.",
                        "زمینه/قاعده محصول از منبع مالک یا داده ذخیره‌شده Vitreum می‌آید.",
                    ],
                    "resultsFa": [
                        "کنش از طریق endpoint مستند اجرا می‌شود و پاسخ تایپ‌شده یا وضعیت تغییریافته برمی‌گردد.",
                    ],
                    "unresolvedFa": [
                        "اینکه این کنش خودکار، نیمه‌خودکار یا فقط با اقدام انسانی باشد، تصمیم محصول است.",
                    ],
                }
            else:
                profile = {
                    "contextFa": [
                        {
                            "labelFa": "زمینه نمایش/استفاده",
                            "detailFa": "اینکه داده خوانده‌شده کجا و چگونه استفاده شود، از قرارداد Zernio نمی‌آید و تصمیم محصول است.",
                            "appliesWhenFa": "هنگام طراحی تجربه نمایش یا تصمیم بعدی.",
                        }
                    ],
                    "originsFa": [
                        "ورودی‌های اجباری از قرارداد همین عملیات می‌آیند.",
                        "داده خوانده‌شده از پاسخ تایپ‌شده همین عملیات می‌آید.",
                    ],
                    "resultsFa": [
                        "داده یا وضعیت تایپ‌شده برای نمایش یا تصمیم بعدی در Vitreum برمی‌گردد؛ این کنش وضعیت ارائه‌دهنده را تغییر نمی‌دهد.",
                    ],
                    "unresolvedFa": [
                        "سطح نمایش، تازگی و ذخیره‌سازی داده تصمیم بعدی محصول است.",
                    ],
                }
        enriched[iid] = {
            **meta,
            "contextFa": profile["contextFa"],
            "originsFa": profile["originsFa"],
            "resultsFa": profile["resultsFa"],
            "unresolvedFa": profile["unresolvedFa"],
        }
    return enriched


def build_webhook_audit(event_id: str) -> dict[str, Any]:
    persistence_status, persistence_detail, handling_status, handling_detail, handler_source = EVENT_AUDIT_DOWNSTREAM.get(
        event_id, WEBHOOK_AUDIT_DEFAULT
    )
    stages = [
        {
            "id": "reception",
            "labelFa": "دریافت وب‌هوک",
            "status": "implemented",
            "statusFa": AUDIT_STATUS_FA["implemented"],
            "detailFa": "مسیر POST /api/zernio/webhook با تأیید امضای HMAC، تشخیص رویداد ناشناس، مقیدسازی به حساب متصل و ثبت یکتای رکورد در VitreumSocialInboundEvents.",
            "source": "backend/src/Vitreum.Social/ZernioWebhookController.cs; backend/src/Vitreum.Social/ZernioWebhookIngress.cs",
        },
        {
            "id": "parsing",
            "labelFa": "پارس و اعتبارسنجی تایپ‌شده",
            "status": "implemented",
            "statusFa": AUDIT_STATUS_FA["implemented"],
            "detailFa": "ZernioWebhookContractRegistry این نوع رویداد را می‌شناسد، بار را با مدل تایپ‌شده سخت‌گیرانه پارس می‌کند و تطابق رویداد/شناسه تحویل و فیلدهای اجباری را بررسی می‌کند.",
            "source": "backend/src/Vitreum.Social/ZernioWebhookContractRegistry.cs",
        },
        {
            "id": "dispatch",
            "labelFa": "dispatch رویداد",
            "status": "implemented",
            "statusFa": AUDIT_STATUS_FA["implemented"],
            "detailFa": "SocialInboundProcessor رکورد pending را claim می‌کند و ETO تایپ‌شده را از طریق IDistributedEventBus.PublishAsync منتشر می‌کند؛ خطای schema با provider_schema_drift و تلاش مجدد محدود مدیریت می‌شود.",
            "source": "backend/src/Vitreum.Social/SocialInboundProcessor.cs",
        },
        {
            "id": "persistence",
            "labelFa": "ذخیره‌سازی/مسیریابی",
            "status": persistence_status,
            "statusFa": AUDIT_STATUS_FA.get(persistence_status, persistence_status),
            "detailFa": persistence_detail,
            "source": handler_source,
        },
        {
            "id": "handling",
            "labelFa": "رفتار محصول/Admin",
            "status": handling_status,
            "statusFa": AUDIT_STATUS_FA.get(handling_status, handling_status),
            "detailFa": handling_detail,
            "source": handler_source,
        },
    ]
    gaps: list[str] = []
    if persistence_status != "implemented":
        gaps.append("ذخیره‌سازی/مسیریابی: " + persistence_detail)
    if handling_status != "implemented":
        gaps.append("رفتار محصول: " + handling_detail)
    has_gap = persistence_status != "implemented" or handling_status != "implemented"
    return {
        "eventId": event_id,
        "declaredInPinnedContract": True,
        "receivedByBackend": True,
        "parsedAsTypedPayload": True,
        "dispatched": True,
        "persistenceRoutingStatus": persistence_status,
        "productHandlingStatus": handling_status,
        "hasFunctionalHandlingPath": persistence_status == "implemented" and handling_status == "implemented",
        "hasGap": has_gap,
        "receiverOnly": persistence_status in {"missing", "noop"} and handling_status in {"missing", "open"},
        "stages": stages,
        "gapsFa": gaps,
        "summaryFa": (
            "دریافت، پارس تایپ‌شده و dispatch پیاده‌سازی شده است؛ "
            + ("مسیر ذخیره‌سازی/محصول کامل نیست یا محدود است." if has_gap else "مسیر ذخیره‌سازی و رفتار محصول نیز در handler محلی وجود دارد.")
        ),
    }


def build_settings(op: dict[str, Any], mechanisms: list[str], related_ops: list[dict[str, Any]]) -> dict[str, Any]:
    input_fields = (op.get("inputs") or {}).get("fields") or []
    config_like = "configuration_operation" in mechanisms
    fields: list[dict[str, Any]] = []
    if config_like:
        for field in input_fields:
            if field.get("kind") == "path":
                continue
            summary = field.get("schemaSummary") or field.get("type") or "—"
            default_match = re.search(r"default=([^·]+)", summary)
            enum_match = re.search(r"enum=\[([^\]]+)\]", summary)
            fields.append(
                {
                    "name": field["name"],
                    "kind": field.get("kind"),
                    "kindFa": {"query": "پرس‌وجو", "header": "سرآیند", "body": "بدنه درخواست"}.get(field.get("kind"), field.get("kind")),
                    "required": bool(field.get("required")),
                    "type": field.get("type"),
                    "schemaSummary": summary,
                    "defaultFa": default_match.group(1).strip() if default_match else "در قرارداد پین‌شده مقدار پیش‌فرض صریحی ذکر نشده است.",
                    "acceptedValuesFa": enum_match.group(1).strip() if enum_match else summary,
                    "effectFa": field.get("descriptionEn") or "قرارداد توضیح معنایی جداگانه‌ای برای این فیلد نداده است؛ نام/نوع/محدودیت بالا مبنای مستند است.",
                    "restricted": bool(field.get("restricted")),
                    "restrictionKind": field.get("restrictionKind"),
                    "restrictionNoteFa": field.get("restrictionKind") and RESTRICTED_FIELD_KINDS.get(field["restrictionKind"], {}).get("labelFa"),
                }
            )
    config_ops = [
        target["operationId"]
        for target in related_ops
        if any(m in target.get("mechanisms", []) for m in ("configuration_operation",))
    ]
    area_config_ops = [
        target["operationId"]
        for target in related_ops
        if target["operationId"] != op["operationId"]
        and target["area"] == op["area"]
        and "configuration_operation" in target.get("mechanisms", [])
        and any(k in target["operationId"].lower() for k in ("get", "list", "settings", "webhook", "account", "profile", "connection", "automation"))
    ]
    related_config_ids: list[str] = []
    for oid in config_ops + area_config_ops:
        if oid not in related_config_ids:
            related_config_ids.append(oid)
    return {
        "applicable": config_like,
        "ownershipFa": "تعریف این گزینه‌ها متعلق به قرارداد Zernio و وضعیت سمت ارائه‌دهنده/Instagram است؛ Vitreum فقط فراخوان است و این نقشه هیچ تنظیمی را تغییر نمی‌دهد.",
        "activeValuesFa": "مقادیر فعال محیط توسعه از این نقشه قابل تأیید نیستند. مقدار پیش‌فرض مستند، در صورت وجود، به‌معنای تنظیم فعال نیست و مقادیر حساس/اعتبارنامه‌ها هرگز نمایش داده نمی‌شوند.",
        "fields": fields,
        "relatedConfigurationOperationIds": related_config_ids[:8],
    }


def build_owner(
    op: dict[str, Any],
    rich_interactions: dict[str, Any],
    op_index: dict[str, dict[str, Any]],
    direct_events: list[str],
    events_by_id: dict[str, dict[str, Any]],
) -> dict[str, Any]:
    mechanisms = op["mechanisms"]
    area_label = AREA_INFO[op["area"]]["fa"]
    primary = mechanisms[0] if mechanisms else "requestable_operation"
    if primary == "requestable_operation":
        trigger = "درخواست صریح Vitreum؛ کاربر/محصول آینده می‌تواند این خوانش را آغاز کند."
        initiator = "Vitreum آغازکننده درخواست است و Zernio پاسخ تایپ‌شده برمی‌گرداند."
    elif primary == "executable_action":
        trigger = "فراخوانی صریح Vitreum برای اجرای یک کنش قراردادی."
        initiator = "Vitreum آغازکننده است؛ Zernio عملیات را اجرا و در صورت لزوم به Instagram/ارائه‌دهنده ارجاع می‌دهد."
    else:
        trigger = "فراخوانی صریح Vitreum برای مدیریت یا خواندن تنظیمات/وضعیت سمت ارائه‌دهنده."
        initiator = "Vitreum فراخوان است؛ تنظیم/وضعیت متعلق به Zernio یا حساب متصل Instagram است."
    if op.get("invocation") == "operator":
        trigger += " این عملیات در قرارداد نقش اپراتور ارائه‌دهنده دارد."
    if op["id"] in OWNER_MEANING_FA and OWNER_MEANING_FA[op["id"]]:
        meaning = OWNER_MEANING_FA[op["id"]]
    elif primary == "requestable_operation":
        meaning = f"این قابلیت اطلاعات حوزه «{area_label}» را از Zernio درخواست می‌کند تا Vitreum آن را نمایش دهد یا برای تصمیم بعدی به کار ببرد. Vitreum آغازکننده است و Zernio داده تایپ‌شده برمی‌گرداند."
    elif primary == "executable_action":
        meaning = f"این قابلیت یک کنش در حوزه «{area_label}» را از طریق endpoint مستند Zernio اجرا می‌کند؛ Vitreum آغازکننده است و ممکن است اثر بیرونی یا تغییر وضعیت در سمت Zernio/Instagram ایجاد شود."
    else:
        meaning = f"این قابلیت برای مدیریت یا خواندن تنظیمات/وضعیت سمت ارائه‌دهنده در حوزه «{area_label}» تعریف شده است. Vitreum آن را صریحاً فراخوانی می‌کند و مقادیر فعال محیط از این نقشه قابل تأیید نیستند."

    input_fields = (op.get("inputs") or {}).get("fields") or []
    contract_required = []
    for field in input_fields:
        if field.get("required") is True:
            desc = field.get("schemaSummary") or field.get("type") or ""
            if field.get("descriptionEn"):
                desc += " — " + field["descriptionEn"]
            contract_required.append(
                {
                    "labelFa": field["name"],
                    "detailFa": desc.strip(" —"),
                    "originFa": "ورودی الزامی قرارداد Zernio (" + {"path": "پارامتر مسیر", "query": "پرس‌وجو", "header": "سرآیند", "body": "بدنه درخواست"}.get(field.get("kind"), "ورودی") + ")",
                    "restricted": bool(field.get("restricted")),
                }
            )

    available_data = []
    outputs = op.get("outputs") or {}
    out_fields = []
    for f in (outputs.get("responseFields") or []) + (outputs.get("itemFields") or []):
        if f.get("name") and f["name"] not in out_fields:
            out_fields.append(f["name"])
    if outputs.get("responseType") or outputs.get("itemType") or out_fields:
        detail = "مدل پاسخ: " + str(outputs.get("responseType") or "—")
        if outputs.get("itemType") and outputs.get("itemType") != outputs.get("responseType"):
            detail += " · آیتم: " + str(outputs.get("itemType"))
        if out_fields:
            detail += " · فیلدهای نمونه/نمایشی: " + "، ".join(out_fields[:12])
            if len(out_fields) > 12:
                detail += " و " + str(len(out_fields) - 12) + " فیلد دیگر"
        available_data.append(
            {
                "labelFa": "پاسخ تایپ‌شده همین عملیات",
                "detailFa": detail,
                "originFa": "قرارداد پاسخ Zernio (projection تایپ‌شده)",
            }
        )
    if op.get("async"):
        available_data.append(
            {
                "labelFa": "رسید/شناسه Job",
                "detailFa": "عملیات ناهمگام است؛ نتیجه نهایی ممکن است Job/jobId باشد و با عملیات getJob پیگیری شود.",
                "originFa": "قرارداد عملیات Jobدار",
            }
        )
    for event_id in direct_events:
        ev = events_by_id.get(event_id)
        if not ev:
            continue
        available_data.append(
            {
                "labelFa": "داده رویداد " + event_id,
                "detailFa": "در صورت دریافت این رویداد: " + "؛ ".join(event_payload_fields_fa(event_id)),
                "originFa": "بار وب‌هوک تایپ‌شده؛ دریافت آن تضمین‌شده نیست و به اشتراک/رویداد فعال وابسته است.",
            }
        )

    behaviors = []
    conditional_context = []
    seen_context = set()
    retrievable = []
    unresolved_info = []
    seen_unresolved = set()
    for iid in op.get("interactions") or []:
        meta = rich_interactions.get(iid)
        if not meta:
            continue
        same_interaction_ids = []
        read_related_ids = []
        for target in op_index.values():
            if target["operationId"] == op["operationId"]:
                continue
            if iid not in (target.get("interactions") or []):
                continue
            same_interaction_ids.append(target["operationId"])
            if target["effect"] == "read":
                read_related_ids.append(target["operationId"])
        same_area_related = [oid for oid in read_related_ids if op_index[oid]["area"] == op["area"]]
        same_area_same_int = [oid for oid in same_interaction_ids if op_index[oid]["area"] == op["area"]]
        read_ordered = (same_area_related + [oid for oid in read_related_ids if oid not in same_area_related])[:6]
        if not read_ordered and op.get("effect") != "read":
            read_ordered = [
                t["operationId"] for t in op_index.values()
                if t["area"] == op["area"]
                and t["effect"] == "read"
                and t.get("availability") != "blocked"
            ][:6]
        ordered_related = (
            same_area_related + [oid for oid in same_area_same_int if oid not in same_area_related]
        )[:8]
        behaviors.append(
            {
                "id": iid,
                "labelFa": meta["labelFa"],
                "descriptionFa": meta["descriptionFa"],
                "channel": meta.get("channel"),
                "basisFa": meta.get("basisFa"),
                "relatedOperationIds": ordered_related,
                "contextFa": meta.get("contextFa") or [],
                "originsFa": meta.get("originsFa") or [],
                "resultsFa": meta.get("resultsFa") or [],
                "unresolvedFa": meta.get("unresolvedFa") or [],
            }
        )
        for context in meta.get("contextFa") or []:
            key = context.get("labelFa", "") + "|" + context.get("detailFa", "")
            if key not in seen_context:
                seen_context.add(key)
                conditional_context.append(
                    {
                        "labelFa": context.get("labelFa"),
                        "detailFa": context.get("detailFa"),
                        "appliesWhenFa": context.get("appliesWhenFa"),
                        "originFa": "الزام زمینه‌ای/محصولی؛ بخشی از قرارداد ورودی Zernio نیست.",
                        "behaviorId": iid,
                        "behaviorFa": meta["labelFa"],
                    }
                )
        if read_ordered:
            retrievable.append(
                {
                    "labelFa": "اطلاعات قابل واکشی برای «" + meta["labelFa"] + "»",
                    "operationIds": read_ordered,
                    "detailFa": "این عملیات‌های خواندنی مستند می‌توانند اطلاعات تکمیلی را در صورت نیاز و با رعایت محدودیت‌های خود فراهم کنند؛ واکشی همه آن‌ها همیشه لازم نیست.",
                    "originFa": "عملیات‌های خواندنی مرتبط در قرارداد پین‌شده",
                }
            )
        for item in meta.get("unresolvedFa") or []:
            if item not in seen_unresolved:
                seen_unresolved.add(item)
                unresolved_info.append(
                    {
                        "labelFa": "پرسش باز اطلاعات/مکانیزم",
                        "detailFa": item,
                        "originFa": "باید در طراحی رفتار محصول/معماری بعدی روشن شود.",
                    }
                )

    if op.get("availability") == "blocked":
        unresolved_info.append(
            {
                "labelFa": "محدودیت قطعی قرارداد",
                "detailFa": "این عملیات در دامنه Instagram محدودیت قطعی دارد؛ رفتار محصولی بر پایه آن قابل اتکا نیست.",
                "originFa": "محدودیت‌های مستند همین عملیات",
            }
        )
    if any(r.get("fieldCount") for r in op.get("restrictions") or []):
        count = next(r["fieldCount"] for r in op["restrictions"] if r.get("fieldCount"))
        unresolved_info.append(
            {
                "labelFa": "فیلدهای محدود/خارج از دامنه",
                "detailFa": f"{count} فیلد یا حالت ورودی در قرارداد Instagram محدود یا خارج از دامنه مستقیم است؛ جزئیات در بخش محدودیت‌ها و ورودی‌ها آمده است.",
                "originFa": "یادداشت‌های قرارداد فیلدها",
            }
        )
    if not unresolved_info:
        unresolved_info.append(
            {
                "labelFa": "پرسش باز مشخص",
                "detailFa": "برای این عملیات الزام اطلاعاتی نامشخص ثبت نشده است؛ با این حال مکانیزم دقیق رفتار محصول در فاز بعد تعیین می‌شود.",
                "originFa": "این نقشه فقط قرارداد را بازتاب می‌دهد و رفتار محصول را انتخاب نمی‌کند.",
            }
        )

    conditions = []
    for r in op.get("restrictions") or []:
        if r.get("fa"):
            conditions.append({"labelFa": "محدودیت مستند", "detailFa": r["fa"], "originFa": r.get("basis") or "قرارداد پین‌شده"})
    if op.get("runtimeRole") == "provider_operator":
        conditions.append({"labelFa": "نقش قراردادی", "detailFa": "این عملیات برای نقش اپراتور ارائه‌دهنده تعریف شده است، نه لزوماً تجربه مشتری.", "originFa": "نقش‌بندی manifest"})
    elif op.get("runtimeRole"):
        conditions.append({"labelFa": "نقش قراردادی", "detailFa": "نقش manifest: " + str(op.get("runtimeRoleFa") or op.get("runtimeRole")), "originFa": "نقش‌بندی manifest"})
    if op.get("availability") == "conditional":
        conditions.append({"labelFa": "دسترسی مشروط", "detailFa": "قرارداد این عملیات را مشروط به شرایط مجوز/نوع اتصال ارائه‌دهنده کرده است؛ صلاحیت واقعی باید از عملیات‌های خواندنی حساب بررسی شود.", "originFa": "قرارداد پین‌شده"})
    if op.get("async"):
        conditions.append({"labelFa": "ناهمگام", "detailFa": "نتیجه ممکن است فوری نباشد و به Job/jobId نیاز داشته باشد.", "originFa": "قرارداد عملیات"})
    if op.get("idempotency"):
        conditions.append({"labelFa": "تکرارپذیری", "detailFa": "ویژگی idempotency در قرارداد: " + str(op.get("idempotency")), "originFa": "قرارداد پین‌شده"})

    results: list[str] = []
    for behavior in behaviors:
        for res in behavior.get("resultsFa") or []:
            if res not in results:
                results.append(res)
    if not results:
        results.append("پاسخ یا وضعیت تایپ‌شده برای استفاده در Vitreum برگردانده می‌شود؛ رفتار نمایش/ذخیره‌سازی بعدی محصول است.")

    settings = build_settings(op, mechanisms, list(op_index.values()))

    return {
        "meaningFa": meaning,
        "triggerFa": trigger,
        "initiatorFa": initiator,
        "mechanismIds": mechanisms,
        "infoDependencies": {
            "contractRequired": contract_required,
            "availableData": available_data or [
                {
                    "labelFa": "داده پاسخ/رویداد",
                    "detailFa": "داده تایپ‌شده در پاسخ یا رویداد آمده است؛ جزئیات فیلدها در بخش فنی همین صفحه است.",
                    "originFa": "قرارداد تایپ‌شده Zernio",
                }
            ],
            "conditionalContext": conditional_context,
            "retrievable": retrievable,
            "unresolved": unresolved_info,
        },
        "behaviors": behaviors,
        "conditions": conditions,
        "possibleResultsFa": results,
        "settings": settings,
    }


def build_event_owner(
    event: dict[str, Any],
    rich_interactions: dict[str, Any],
    op_index: dict[str, dict[str, Any]],
) -> dict[str, Any]:
    event_id = event["id"]
    related_ops = [oid for oid in DIRECT_EVENT_OPS.get(event_id, []) if oid in op_index]
    audit = event["audit"]
    behaviors = []
    conditional_context = []
    seen_context = set()
    unresolved_info = []
    seen_unresolved = set()
    results = []
    interaction_ids = list(event.get("interactionIds") or ["event_observation"])
    for oid in related_ops:
        for iid in op_index[oid].get("interactions") or []:
            if iid not in interaction_ids:
                interaction_ids.append(iid)
    for iid in interaction_ids:
        meta = rich_interactions.get(iid)
        if not meta:
            continue
        if iid == "event_observation":
            behavior_ops = related_ops
        else:
            behavior_ops = [
                oid for oid in related_ops
                if iid in (op_index[oid].get("interactions") or [])
            ]
        behaviors.append(
            {
                "id": iid,
                "labelFa": meta["labelFa"],
                "descriptionFa": meta["descriptionFa"],
                "channel": meta.get("channel"),
                "basisFa": meta.get("basisFa"),
                "relatedOperationIds": behavior_ops[:8],
                "contextFa": meta.get("contextFa") or [],
                "originsFa": meta.get("originsFa") or [],
                "resultsFa": meta.get("resultsFa") or [],
                "unresolvedFa": meta.get("unresolvedFa") or [],
            }
        )
        for context in meta.get("contextFa") or []:
            key = context.get("labelFa", "") + "|" + context.get("detailFa", "")
            if key not in seen_context:
                seen_context.add(key)
                conditional_context.append(
                    {
                        "labelFa": context.get("labelFa"),
                        "detailFa": context.get("detailFa"),
                        "appliesWhenFa": context.get("appliesWhenFa"),
                        "originFa": "الزام زمینه‌ای/محصولی؛ بخشی از بار قراردادی وب‌هوک نیست.",
                        "behaviorId": iid,
                        "behaviorFa": meta["labelFa"],
                    }
                )
        for item in meta.get("unresolvedFa") or []:
            if item not in seen_unresolved:
                seen_unresolved.add(item)
                unresolved_info.append(
                    {
                        "labelFa": "پرسش باز اطلاعات/مکانیزم",
                        "detailFa": item,
                        "originFa": "باید در طراحی رفتار محصول/معماری بعدی روشن شود.",
                    }
                )
        for res in meta.get("resultsFa") or []:
            if res not in results:
                results.append(res)
    for gap in audit.get("gapsFa") or []:
        unresolved_info.append(
            {
                "labelFa": "شکاف پوشش وب‌هوک",
                "detailFa": gap,
                "originFa": "بازبینی read-only کد دریافت/پردازش سمت Vitreum",
            }
        )
    if not unresolved_info:
        unresolved_info.append(
            {
                "labelFa": "پرسش باز مشخص",
                "detailFa": "شکاف فنی مشخصی در دریافت/پارس/dispatch ثبت نشده؛ رفتار نهایی محصول همچنان تصمیم فاز بعد است.",
                "originFa": "بازبینی سمت Vitreum",
            }
        )
    read_related = [oid for oid in related_ops if op_index[oid].get("effect") == "read"]
    available = []
    for field in event_payload_fields_fa(event_id):
        available.append(
            {
                "labelFa": field.split(" — ")[0] if " — " in field else "بار رویداد تایپ‌شده",
                "detailFa": field,
                "originFa": "وب‌هوک Zernio از طریق ZernioWebhookContractRegistry (ETO تایپ‌شده)",
            }
        )
    retrievable = []
    if read_related:
        retrievable.append(
            {
                "labelFa": "اطلاعات تکمیلی قابل واکشی",
                "operationIds": read_related[:8],
                "detailFa": "این عملیات‌های خواندنی مرتبط می‌توانند در صورت نیاز داده بیشتری فراهم کنند؛ همه آن‌ها برای هر واکنش لازم نیستند.",
                "originFa": "عملیات‌های خواندنی مرتبط در قرارداد پین‌شده",
            }
        )
    conditions = [
        {
            "labelFa": "پیش‌شرط دریافت",
            "detailFa": "اشتراک وب‌هوک فعال برای حساب متصل، تطابق رویداد با حساب متصل و امضای معتبر HMAC لازم است؛ تحویل واقعی به تنظیمات محیطی وابسته است.",
            "originFa": "مسیر دریافت ZernioWebhookIngress و قرارداد وب‌هوک",
        }
    ]
    if audit["hasGap"]:
        conditions.append(
            {
                "labelFa": "پوشش فعلی",
                "detailFa": "دریافت فنی انجام می‌شود، اما مسیر ذخیره‌سازی/رفتار محصول کامل نیست؛ نباید وجود receiver را با وجود گردش‌کار نهایی Admin اشتباه گرفت.",
                "originFa": "بازبینی read-only handlerهای محلی",
            }
        )
    related_config = [oid for oid in ("listWebhooks", "createWebhook", "updateWebhook", "getWebhookSubscription") if oid in op_index]
    return {
        "meaningFa": event.get("labelFa", event_id) + ". این رویداد از Zernio به Vitreum تحویل داده می‌شود؛ Vitreum آغازکننده نیست و برای دریافت آن درخواست API نمی‌فرستد. معنای محصولی رویداد باید با توجه به مسیر دریافت و شکاف‌های پوشش تعیین شود.",
        "triggerFa": "تحویل وب‌هوک توسط Zernio به مسیر POST /api/zernio/webhook در Vitreum.",
        "initiatorFa": "Zernio آغازکننده تحویل است؛ Vitreum دریافت‌کننده و پردازش‌کننده است.",
        "mechanismIds": ["received_event"],
        "infoDependencies": {
            "contractRequired": [
                {
                    "labelFa": "ورودی درخواستی از Vitreum",
                    "detailFa": "ندارد؛ این قابلیت Received Event است و Vitreum برای دریافت آن درخواست API نمی‌فرستد. اشتراک فعال و حساب منطبق پیش‌شرط دریافت است.",
                    "originFa": "مدل دریافت وب‌هوک Zernio",
                }
            ],
            "availableData": available,
            "conditionalContext": conditional_context,
            "retrievable": retrievable,
            "unresolved": unresolved_info,
        },
        "behaviors": behaviors,
        "conditions": conditions,
        "possibleResultsFa": results or ["ثبت دریافت، پارس تایپ‌شده و dispatch رویداد؛ رفتار محصولی نهایی بسته به تصمیم فاز بعد است."],
        "settings": {
            "applicable": False,
            "ownershipFa": "فعال‌بودن اشتراک وب‌هوک و رویدادهای آن تنظیمات سمت Zernio/محیط است؛ این رویداد خودش تنظیم نیست.",
            "activeValuesFa": "مقادیر فعال محیط از این نقشه قابل تأیید نیستند و هیچ راز/امضایی نمایش داده نمی‌شود.",
            "fields": [],
            "relatedConfigurationOperationIds": related_config,
        },
        "audit": audit,
        "relatedOperationIds": related_ops,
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
        if op_id in {"createCommentReply", "createCommentPrivateReply"}:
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
        mechanisms = classify_mechanisms(raw, effect)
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
                "mechanisms": mechanisms,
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

    # Curated event-to-operation links are derived only from the pinned contract/registry
    # and kept explicit so events are never misrepresented as operations or vice versa.
    known_event_ids = {event["id"] for event in events}
    if set(DIRECT_EVENT_OPS) != known_event_ids:
        missing = sorted(known_event_ids - set(DIRECT_EVENT_OPS))
        extra = sorted(set(DIRECT_EVENT_OPS) - known_event_ids)
        raise SystemExit(f"Direct event mapping mismatch: missing={missing} extra={extra}")
    op_direct_events: dict[str, list[str]] = defaultdict(list)
    for event_id, related_ids in DIRECT_EVENT_OPS.items():
        for related_id in related_ids:
            if related_id not in op_index:
                raise SystemExit(f"Event {event_id} references unknown operation {related_id}")
            if event_id not in op_direct_events[related_id]:
                op_direct_events[related_id].append(event_id)
    for op in operations:
        op["directEventIds"] = sorted(op_direct_events.get(op["operationId"], []))

    rich_interactions = enrich_interactions()
    events_by_id = {event["id"]: event for event in events}
    for op in operations:
        op["owner"] = build_owner(
            op,
            rich_interactions,
            op_index,
            op["directEventIds"],
            events_by_id,
        )
    for event in events:
        event["mechanisms"] = ["received_event"]
        event["relatedOperationIds"] = list(DIRECT_EVENT_OPS[event["id"]])
        event["audit"] = build_webhook_audit(event["id"])
        event["owner"] = build_event_owner(event, rich_interactions, op_index)
    events_by_id = {event["id"]: event for event in events}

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
            if iid not in rich_interactions:
                raise SystemExit(f"Area {area} references unknown interaction {iid}")
    for event in events:
        for iid in event.get("interactionIds") or []:
            if iid not in rich_interactions:
                raise SystemExit(f"Event {event['id']} references unknown interaction {iid}")

    mechanisms_order = ["received_event", "requestable_operation", "executable_action", "configuration_operation"]
    areas_payload = {}
    for area in AREA_ORDER:
        ops = [op for op in operations if op["area"] == area]
        family = next(key for key, fam in FAMILIES.items() if area in fam["areas"])
        area_events = [events_by_id[eid] for eid in sorted(events_by_area.get(area, [])) if eid in events_by_id]
        area_mech_counts = Counter()
        for op in ops:
            for mechanism in op["mechanisms"]:
                area_mech_counts[mechanism] += 1
        for event in area_events:
            for mechanism in event["mechanisms"]:
                area_mech_counts[mechanism] += 1
        area_mechanisms = [m for m in mechanisms_order if area_mech_counts.get(m)]
        used_interaction_ids: list[str] = []
        for iid in list(AREA_INFO[area]["interactions"]) + [
            iid for op in ops for iid in (op.get("interactions") or [])
        ] + [
            iid for event in area_events for iid in (event.get("interactionIds") or [])
        ]:
            if iid in rich_interactions and iid not in used_interaction_ids:
                used_interaction_ids.append(iid)
        area_behaviors = []
        area_conditional = []
        area_unresolved = []
        area_results = []
        seen_area_context = set()
        seen_area_unresolved = set()
        for iid in used_interaction_ids:
            meta = rich_interactions[iid]
            related_ops = [op["operationId"] for op in ops if iid in (op.get("interactions") or [])]
            related_events = [event["id"] for event in area_events] if iid == "event_observation" else []
            if iid == "event_observation" and not related_ops:
                related_ops = [op["operationId"] for op in ops if op.get("effect") == "read"]
            area_behaviors.append(
                {
                    "id": iid,
                    "labelFa": meta["labelFa"],
                    "descriptionFa": meta["descriptionFa"],
                    "channel": meta.get("channel"),
                    "basisFa": meta.get("basisFa"),
                    "relatedOperationIds": related_ops,
                    "relatedEventIds": related_events,
                    "contextFa": meta.get("contextFa") or [],
                    "originsFa": meta.get("originsFa") or [],
                    "resultsFa": meta.get("resultsFa") or [],
                    "unresolvedFa": meta.get("unresolvedFa") or [],
                }
            )
            for context in meta.get("contextFa") or []:
                key = context.get("labelFa", "") + "|" + context.get("detailFa", "")
                if key not in seen_area_context:
                    seen_area_context.add(key)
                    area_conditional.append(
                        {
                            "labelFa": context.get("labelFa"),
                            "detailFa": context.get("detailFa"),
                            "appliesWhenFa": context.get("appliesWhenFa"),
                            "originFa": "الزام زمینه‌ای/محصولی؛ بخشی از قرارداد ورودی Zernio نیست.",
                            "behaviorId": iid,
                            "behaviorFa": meta["labelFa"],
                        }
                    )
            for item in meta.get("unresolvedFa") or []:
                if item not in seen_area_unresolved:
                    seen_area_unresolved.add(item)
                    area_unresolved.append(
                        {
                            "labelFa": "پرسش باز اطلاعات/مکانیزم",
                            "detailFa": item,
                            "originFa": "باید در طراحی رفتار محصول/معماری بعدی روشن شود.",
                        }
                    )
            for res in meta.get("resultsFa") or []:
                if res not in area_results:
                    area_results.append(res)
        blocked_ops = [op["operationId"] for op in ops if op.get("availability") == "blocked"]
        if blocked_ops:
            area_unresolved.append(
                {
                    "labelFa": "عملیات با محدودیت قطعی قرارداد",
                    "detailFa": "برای این عملیات در دامنه Instagram محدودیت قطعی ثبت شده و نباید رفتار محصول بر آن‌ها بنا شود: " + "، ".join(blocked_ops),
                    "originFa": "محدودیت‌های مستند همین بخش",
                }
            )
        area_gap_events = [event for event in area_events if (event.get("audit") or {}).get("hasGap")]
        if area_gap_events:
            area_unresolved.append(
                {
                    "labelFa": "شکاف پوشش رویدادهای وب‌هوک",
                    "detailFa": "برای بخشی از رویدادهای این گروه مسیر ذخیره‌سازی/رفتار محصول کامل نیست: " + "، ".join(e["id"] for e in area_gap_events) + ". جزئیات در صفحه هر رویداد آمده است.",
                    "originFa": "بازبینی read-only کد دریافت/پردازش سمت Vitreum",
                }
            )
        area_available = []
        for event in area_events:
            area_available.append(
                {
                    "labelFa": "بار رویداد " + event["id"],
                    "detailFa": "؛ ".join(event_payload_fields_fa(event["id"])),
                    "originFa": "وب‌هوک تایپ‌شده Zernio؛ فقط در صورت اشتراک/تحویل فعال",
                }
            )
        read_ops = [op for op in ops if op.get("effect") == "read"]
        area_retrievable = []
        if read_ops:
            area_retrievable.append(
                {
                    "labelFa": "خوانش‌های مستند این گروه",
                    "operationIds": [op["operationId"] for op in read_ops[:14]],
                    "detailFa": "این عملیات‌های خواندنی اطلاعات تایپ‌شده را در صورت نیاز فراهم می‌کنند؛ واکشی همه آن‌ها همیشه لازم نیست.",
                    "originFa": "عملیات‌های خواندنی همین بخش در قرارداد پین‌شده",
                }
            )
        if not area_results:
            area_results = [
                "داده یا وضعیت تایپ‌شده برای استفاده در Vitreum برمی‌گردد؛ رفتار نمایش/ذخیره‌سازی/اقدام بعدی تصمیم محصول است."
            ]
        config_op_ids = [op["operationId"] for op in ops if "configuration_operation" in op.get("mechanisms", [])]
        area_owner = {
            "meaningFa": (
                AREA_INFO[area]["summaryFa"]
                + " این بخش هم رویدادهای دریافتی و هم عملیات درخواستی/قابل اجرا/تنظیماتی را از هم جدا می‌کند تا مشخص باشد Vitreum آغازکننده است یا دریافت‌کننده، و داده از کجا می‌آید."
            ),
            "triggerFa": "بسته به مکانیزم: تحویل وب‌هوک از Zernio به Vitreum، فراخوانی صریح Vitreum برای درخواست/اجرا، یا مدیریت تنظیمات سمت ارائه‌دهنده.",
            "initiatorFa": "برای Received Event آغازکننده Zernio است؛ برای Requestable Operation، Executable Action و Configuration Operation آغازکننده Vitreum است.",
            "mechanismIds": area_mechanisms,
            "infoDependencies": {
                "contractRequired": [
                    {
                        "labelFa": "ورودی‌های قراردادی هر عملیات",
                        "detailFa": "این بخش یک ورودی واحد ندارد؛ ورودی‌های الزامی هر عملیات به‌صورت تایپ‌شده در صفحه همان عملیات فهرست شده است.",
                        "originFa": "قرارداد درخواست Zernio",
                    }
                ],
                "availableData": area_available or [
                    {
                        "labelFa": "داده پاسخ عملیات‌ها",
                        "detailFa": "داده تایپ‌شده از پاسخ عملیات‌های همین بخش به‌دست می‌آید؛ جزئیات در هر عملیات آمده است.",
                        "originFa": "قرارداد پاسخ Zernio",
                    }
                ],
                "conditionalContext": area_conditional,
                "retrievable": area_retrievable,
                "unresolved": area_unresolved or [
                    {
                        "labelFa": "پرسش باز مشخص",
                        "detailFa": "شکاف اطلاعاتی مشخصی برای این گروه ثبت نشده؛ مکانیزم دقیق رفتار محصول در فاز بعد تعیین می‌شود.",
                        "originFa": "این نقشه فقط قرارداد را بازتاب می‌دهد.",
                    }
                ],
            },
            "behaviors": area_behaviors,
            "conditions": [
                {
                    "labelFa": "صلاحیت و محدودیت قراردادی",
                    "detailFa": "استفاده از قابلیت‌های این بخش به نقش قراردادی، وضعیت حساب متصل، مجوزهای ارائه‌دهنده و محدودیت‌های مستند هر عملیات وابسته است.",
                    "originFa": "manifest، Matrix قابلیت‌ها و محدودیت‌های عملیات",
                }
            ] + (
                [
                    {
                        "labelFa": "دریافت رویداد",
                        "detailFa": "رویدادها فقط در صورت اشتراک وب‌هوک فعال برای حساب متصل و تحویل معتبر Zernio می‌رسند؛ دریافت رویداد به‌معنای وجود رفتار نهایی محصول نیست.",
                        "originFa": "قرارداد Registry و مسیر دریافت وب‌هوک",
                    }
                ]
                if area_events
                else []
            ),
            "possibleResultsFa": area_results,
            "settings": {
                "applicable": bool(config_op_ids),
                "ownershipFa": "تنظیمات این بخش متعلق به قرارداد Zernio و وضعیت سمت ارائه‌دهنده/Instagram است؛ Vitreum فقط فراخوان است.",
                "activeValuesFa": "مقادیر فعال محیط توسعه از این نقشه قابل تأیید نیستند و هیچ راز/اعتبارنامه‌ای نمایش داده نمی‌شود. فیلدهای هر تنظیمات را در صفحه همان عملیات ببینید.",
                "fields": [],
                "relatedConfigurationOperationIds": config_op_ids[:12],
            },
        }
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
            "mechanisms": area_mechanisms,
            "mechanismCounts": {m: area_mech_counts[m] for m in mechanisms_order if area_mech_counts.get(m)},
            "owner": area_owner,
        }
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

    mechanism_counts = Counter()
    for op in operations:
        for mechanism in op["mechanisms"]:
            mechanism_counts[mechanism] += 1
    mechanism_counts["received_event"] = len(events)
    gap_event_ids = [event["id"] for event in events if (event.get("audit") or {}).get("hasGap")]
    functional_event_ids = [
        event["id"] for event in events if (event.get("audit") or {}).get("hasFunctionalHandlingPath")
    ]
    receiver_only_event_ids = [
        event["id"] for event in events if (event.get("audit") or {}).get("receiverOnly")
    ]
    webhook_audit_summary = {
        "eventCount": len(events),
        "functionalHandlingCount": len(functional_event_ids),
        "functionalHandlingEventIds": functional_event_ids,
        "receiverOnlyCount": len(receiver_only_event_ids),
        "receiverOnlyEventIds": receiver_only_event_ids,
        "gapCount": len(gap_event_ids),
        "gapEventIds": gap_event_ids,
        "noteFa": (
            "این بازبینی فقط خواندنی از مسیر دریافت/پارس/مسیریابی و هندلرهای موجود سمت Vitreum است. "
            "کار کردن دریافت‌کننده وب‌هوک به‌معنای وجود گردش‌کار نهایی کسب‌وکار در Admin نیست؛ "
            "برای هر رویداد پنج مرحله دریافت، پارس، مسیریابی، ذخیره/انتشار و رفتار محصول جدا شده است."
        ),
        "stagesFa": [
            {"id": "reception", "labelFa": "دریافت وب‌هوک"},
            {"id": "parsing", "labelFa": "پارس تایپ‌شده"},
            {"id": "dispatch", "labelFa": "مسیریابی/انتشار رویداد"},
            {"id": "persistence", "labelFa": "ذخیره‌سازی/مسیریابی مقصد"},
            {"id": "handling", "labelFa": "پردازش محصول پایین‌دستی"},
        ],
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
            "mechanismCounts": {m: mechanism_counts[m] for m in mechanisms_order},
            "webhookGapEventCount": len(gap_event_ids),
            "webhookFunctionalEventCount": len(functional_event_ids),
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
        "mechanisms": MECHANISMS,
        "interactions": rich_interactions,
        "webhookAudit": webhook_audit_summary,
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
