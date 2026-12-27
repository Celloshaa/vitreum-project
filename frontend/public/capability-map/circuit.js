/* Vitreum <-> Zernio capability circuit viewer. Map data is generated into data.js; owner comments use same-origin Vitreum API. */
(function () {
  "use strict";

  const D = window.VITREUM_CAPABILITY_MAP;
  const viewRoot = document.getElementById("view-root");
  const menuToggle = document.getElementById("menu-toggle");
  const primaryNav = document.getElementById("primary-nav");

  if (!D) {
    viewRoot.innerHTML =
      '<div class="panel"><h1>داده نقشه بارگذاری نشد</h1><p>فایل داده نقشه در دسترس نیست. صفحه را دوباره بارگذاری کنید؛ اگر مشکل ادامه داشت از مدار کل یا فهرست عملیات‌ها شروع کنید.</p><div class="btn-row"><button class="btn btn--primary" type="button" onclick="location.reload()">بارگذاری دوباره</button><a class="btn" href="/">بازگشت به Vitreum</a></div></div>';
    return;
  }

  const CONCEPT_BY_ID = Object.fromEntries(D.concepts.map((c) => [c.id, c]));
  const AREA_BY_ID = D.areas;
  const OP_BY_ID = D.operationById;
  const INTERACTION_BY_ID = D.interactions;
  const RESTRICTION_KINDS = {
    not_instagram: {
      labelFa: "در قرارداد Instagram پشتیبانی نمی‌شود",
      noteFa: "قرارداد Zernio این فیلد یا حالت را برای Instagram محدود اعلام کرده است.",
    },
    provider_restricted: {
      labelFa: "مشروط به مجوز/نوع اتصال ارائه‌دهنده",
      noteFa: "استفاده از این فیلد به شرایط مجوز یا نوع اتصال در سمت ارائه‌دهنده وابسته است.",
    },
    outside_instagram_scope: {
      labelFa: "وابسته به اتصال یا دامنه جداگانه",
      noteFa: "این فیلد به قابلیت یا اتصال جداگانه‌ای خارج از دامنه حساب اجتماعی Instagram وابسته است.",
    },
  };
  const AVAILABILITY = {
    available: { labelFa: "در دامنه قرارداد Instagram", cls: "" },
    conditional: { labelFa: "مشروط به شرایط ارائه‌دهنده", cls: "badge--conditional" },
    blocked: { labelFa: "در دامنه Instagram قابل استفاده نیست", cls: "badge--blocked" },
  };
  const KIND_LABELS = {
    path: "پارامتر مسیر",
    query: "پرس‌وجو",
    header: "سرآیند",
    body: "بدنه درخواست",
  };
  const EFFECT_ORDER = ["read", "outbound_action", "provider_mutation", "provider_management"];

  const activeObservers = [];
  const wiringFrames = new WeakMap();
  let wiringUid = 0;
  let renderSeq = 0;

  function esc(value) {
    return String(value == null ? "" : value).replace(/[&<>"']/g, function (ch) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch];
    });
  }

  function faNumber(n) {
    try {
      return Number(n).toLocaleString("fa-IR");
    } catch {
      return String(n);
    }
  }

  function svgEscape(value) {
    return String(value == null ? "" : value).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
  }

  function methodBadge(method) {
    const m = String(method || "").toUpperCase();
    return '<span class="badge badge--method method-' + esc(m) + '">' + esc(m) + "</span>";
  }

  function effectBadge(effect) {
    return '<span class="badge badge--' + esc(effect) + '">' + esc((D.effects[effect] || {}).labelFa || effect) + "</span>";
  }

  function roleBadge(role) {
    return '<span class="badge badge--' + esc(role) + '">' + esc((D.roles[role] || {}).labelFa || role) + "</span>";
  }

  function availabilityBadge(op) {
    const av = AVAILABILITY[op.availability] || AVAILABILITY.available;
    if (!av.cls) return "";
    return '<span class="badge ' + av.cls + '">' + esc(av.labelFa) + "</span>";
  }

  function areaLink(areaId, withCount) {
    const area = AREA_BY_ID[areaId];
    if (!area) return "";
    return (
      '<a class="badge" href="#/section/' +
      encodeURIComponent(areaId) +
      '" title="' +
      esc(area.summaryFa) +
      '">' +
      esc(area.labelFa) +
      (withCount ? " · " + faNumber(area.operationCount) + " عملیات" : "") +
      "</a>"
    );
  }

  function conceptChip(conceptId) {
    const concept = CONCEPT_BY_ID[conceptId];
    if (!concept) return "";
    return (
      '<a class="chip" href="#/lineage?concept=' +
      encodeURIComponent(conceptId) +
      '">' +
      esc(concept.labelFa) +
      "</a>"
    );
  }

  function opLink(opId) {
    const op = OP_BY_ID[opId];
    if (!op) return "";
    return (
      '<a class="op-link" href="#/op/' +
      encodeURIComponent(opId) +
      '">' +
      methodBadge(op.method) +
      "<span>" +
      esc(opId) +
      "</span></a>"
    );
  }

  function mechanismBadges(ids) {
    const list = Array.isArray(ids) ? ids : [];
    if (!list.length) return "";
    return (
      '<div class="mechanisms" aria-label="نوع مکانیزم قابلیت">' +
      list
        .map((id) => {
          const meta = (D.mechanisms || {})[id] || { labelFa: id, descriptionFa: "" };
          return (
            '<span class="mechanism mechanism--' +
            esc(id) +
            '" title="' +
            esc(meta.descriptionFa || "") +
            '">' +
            esc(meta.labelFa || id) +
            "</span>"
          );
        })
        .join("") +
      "</div>"
    );
  }

  function depItemHtml(item) {
    if (typeof item === "string") return '<li class="dep-item">' + esc(item) + "</li>";
    if (!item || typeof item !== "object") return "";
    const opIds = Array.isArray(item.operationIds) ? item.operationIds.filter((id) => OP_BY_ID[id]) : [];
    return (
      '<li class="dep-item"><strong>' +
      esc(item.labelFa || item.name || "مورد اطلاعاتی") +
      (item.restricted ? ' <span class="badge badge--restricted">محدودیت مستند</span>' : "") +
      "</strong>" +
      (item.detailFa ? '<span>' + esc(item.detailFa) + "</span>" : "") +
      (item.appliesWhenFa ? '<span class="dep-origin">چه زمانی لازم است: ' + esc(item.appliesWhenFa) + "</span>" : "") +
      (item.behaviorFa ? '<span class="dep-origin">رفتار مرتبط: ' + esc(item.behaviorFa) + "</span>" : "") +
      (opIds.length ? '<div class="behavior-ops">' + opIds.map((id) => opLink(id)).join("") + "</div>" : "") +
      (item.originFa ? '<span class="dep-origin">منبع: ' + esc(item.originFa) + "</span>" : "") +
      "</li>"
    );
  }

  function infoDepsHtml(deps) {
    if (!deps) return "";
    const groups = [
      {
        key: "contractRequired",
        cls: "contract",
        title: "ورودی‌های الزامی قرارداد (Contract-required inputs)",
        note: "فقط چیزهایی که قرارداد Zernio برای اجرای این عملیات الزامی کرده است.",
      },
      {
        key: "availableData",
        cls: "event",
        title: "داده در دسترس از رویداد یا پاسخ (Available event data)",
        note: "داده‌ای که وب‌هوک یا پاسخ تایپ‌شده در صورت دریافت/فراخوانی فراهم می‌کند.",
      },
      {
        key: "conditionalContext",
        cls: "context",
        title: "زمینه مشروط موردنیاز (Conditionally required context)",
        note: "اطلاعات تکمیلی برای رفتارهای خاص؛ همیشه و برای هر تعامل لازم نیست.",
      },
      {
        key: "retrievable",
        cls: "retrievable",
        title: "اطلاعات قابل واکشی از Zernio (Retrievable information)",
        note: "اطلاعاتی که با عملیات خواندنی مستند در صورت نیاز قابل دریافت است.",
      },
      {
        key: "unresolved",
        cls: "unresolved",
        title: "نیازهای اطلاعاتی حل‌نشده (Unresolved information requirements)",
        note: "مواردی که دسترسی، منبع یا مکانیزم دقیق آن‌ها هنوز روشن نیست.",
      },
    ];
    return (
      '<div class="dependency-grid">' +
      groups
        .map((g) => {
          const items = deps[g.key] || [];
          return (
            '<div class="dep-card dep-card--' +
            g.cls +
            '"><h3>' +
            esc(g.title) +
            '</h3><p class="small muted">' +
            esc(g.note) +
            "</p>" +
            (items.length
              ? '<ul class="dep-list">' + items.map(depItemHtml).join("") + "</ul>"
              : '<p class="empty-note">مورد مشخصی در این دسته ثبت نشده است.</p>') +
            "</div>"
          );
        })
        .join("") +
      "</div>"
    );
  }

  function behaviorCardsHtml(behaviors, currentOpId) {
    const list = Array.isArray(behaviors) ? behaviors : [];
    if (!list.length) {
      return '<p class="empty-note">رفتار محصولی مشخصی برای این قابلیت در منابع قرارداد نگاشت نشده است؛ این به‌معنای نبود قابلیت فنی نیست و رفتار باید در فاز تصمیم محصول تعیین شود.</p>';
    }
    return (
      '<ul class="owner-list">' +
      list
        .map((b) => {
          const related = (b.relatedOperationIds || []).filter((id) => OP_BY_ID[id]);
          const context = (b.contextFa || [])
            .map((c) => {
              if (typeof c === "string") return "<li>" + esc(c) + "</li>";
              return (
                "<li><strong>" +
                esc(c.labelFa || "") +
                "</strong>" +
                (c.appliesWhenFa ? ' <span class="owner-muted">— ' + esc(c.appliesWhenFa) + "</span>" : "") +
                (c.detailFa ? "<br>" + esc(c.detailFa) : "") +
                "</li>"
              );
            })
            .join("");
          const origins = (b.originsFa || []).map((x) => "<li>" + esc(x) + "</li>").join("");
          const results = (b.resultsFa || []).map((x) => "<li>" + esc(x) + "</li>").join("");
          const unresolved = (b.unresolvedFa || []).map((x) => "<li>" + esc(x) + "</li>").join("");
          return (
            '<li class="behavior-card"><div class="behavior-card__head"><strong>' +
            esc(b.labelFa || b.id || "رفتار") +
            "</strong>" +
            (b.channel ? '<span class="badge">' + esc(b.channel === "read" ? "خوانش/مشاهده" : "کنش/تغییر") + "</span>" : "") +
            "</div>" +
            (b.descriptionFa ? "<p>" + esc(b.descriptionFa) + "</p>" : "") +
            '<dl class="behavior-kv"><div><dt>عملیات مرتبط</dt><dd>' +
            (related.length
              ? '<div class="behavior-ops">' + related.map((id) => opLink(id)).join("") + "</div>"
              : currentOpId
                ? '<div class="behavior-ops">' + opLink(currentOpId) + '<span class="small muted">همین عملیات؛ عملیات مرتبط دیگری در قرارداد نگاشت نشده است.</span></div>'
                : '<span class="small muted">عملیات مرتبط مشخصی نگاشت نشده است.</span>') +
            "</dd></div>" +
            (context ? "<div><dt>زمینه مشروط</dt><dd><ul class=\"clean\">" + context + "</ul></dd></div>" : "") +
            (origins ? "<div><dt>منبع اطلاعات</dt><dd><ul class=\"clean\">" + origins + "</ul></dd></div>" : "") +
            (results ? "<div><dt>نتیجه‌های ممکن</dt><dd><ul class=\"clean\">" + results + "</ul></dd></div>" : "") +
            (unresolved ? "<div><dt>پرسش‌های حل‌نشده</dt><dd><ul class=\"clean\">" + unresolved + "</ul></dd></div>" : "") +
            "</dl>" +
            (b.basisFa ? '<p class="small dim">مبنا: ' + esc(b.basisFa) + "</p>" : "") +
            "</li>"
          );
        })
        .join("") +
      "</ul>"
    );
  }

  function settingsHtml(settings) {
    if (!settings) return "";
    const fields = Array.isArray(settings.fields) ? settings.fields : [];
    const related = (settings.relatedConfigurationOperationIds || []).filter((id) => OP_BY_ID[id]);
    const fieldsHtml = fields.length
      ? '<details class="settings-details"><summary>فیلدها و گزینه‌های مستند تنظیمات (' +
        faNumber(fields.length) +
        ')</summary><ul class="settings-fields">' +
        fields
          .map(
            (f) =>
              '<li class="settings-field"><strong><span class="mono ltr">' +
              esc(f.name || "") +
              "</span></strong> " +
              '<span class="badge">' +
              esc(f.kindFa || f.kind || "فیلد") +
              "</span> " +
              '<span class="badge">' +
              (f.required ? "الزامی" : "اختیاری") +
              "</span>" +
              (f.restricted ? ' <span class="badge badge--restricted">محدودیت مستند</span>' : "") +
              '<div class="small">نوع/مقادیر پذیرفته‌شده: ' +
              esc(f.acceptedValuesFa || f.schemaSummary || f.type || "طبق قرارداد") +
              "</div>" +
              '<div class="small">معنا/اثر مستند: ' +
              esc(f.effectFa || "معنای جداگانه‌ای در قرارداد ثبت نشده است.") +
              "</div>" +
              '<div class="small">پیش‌فرض مستند: ' +
              esc(f.defaultFa || "در قرارداد مقدار پیش‌فرض صریحی ذکر نشده است.") +
              "</div>" +
              (f.restrictionNoteFa ? '<div class="small muted">' + esc(f.restrictionNoteFa) + "</div>" : "") +
              "</li>"
          )
          .join("") +
        "</ul></details>"
      : '<p class="small muted">فیلد تنظیماتی قابل‌نمایش برای این مورد در قرارداد پین‌شده استخراج نشده است؛ این به‌معنای نبود تنظیم در سمت ارائه‌دهنده نیست.</p>';
    return (
      '<div class="owner-block"><h2>تنظیمات و گزینه‌های قابل‌تنظیم</h2>' +
      '<p class="small">' +
      esc(settings.ownershipFa || "") +
      "</p>" +
      '<p class="small muted">' +
      esc(settings.activeValuesFa || "") +
      "</p>" +
      fieldsHtml +
      (related.length
        ? '<p class="small">عملیات‌های تنظیماتی مرتبط:</p><div class="behavior-ops">' +
          related.map((id) => opLink(id)).join("") +
          "</div>"
        : "") +
      "</div>"
    );
  }

  function auditHtml(audit) {
    if (!audit) return "";
    const stages = Array.isArray(audit.stages) ? audit.stages : [];
    const gaps = Array.isArray(audit.gapsFa) ? audit.gapsFa : [];
    return (
      '<div class="audit-panel"><p>' +
      esc(audit.summaryFa || "") +
      "</p>" +
      (stages.length
        ? '<ol class="audit-stages">' +
          stages
            .map(
              (st) =>
                '<li class="audit-stage audit-stage--' +
                esc(st.status || "open") +
                '"><span class="audit-stage__label">' +
                esc(st.labelFa || st.id || "") +
                '</span><span class="audit-stage__status">' +
                esc(st.statusFa || st.status || "") +
                '</span><span class="small">' +
                esc(st.detailFa || "") +
                (st.source ? '<br><span class="mono ltr small">' + esc(st.source) + "</span>" : "") +
                "</span></li>"
            )
            .join("") +
          "</ol>"
        : "") +
      (gaps.length
        ? gaps.map((g) => '<p class="audit-gap">شکاف: ' + esc(g) + "</p>").join("")
        : '<p class="audit-gap audit-gap--ok">شکاف عملکردی مشخصی در این بازبینی ثبت نشد؛ با این حال این بازبینی جایگزین تصمیم محصول یا آزمون زنده نیست.</p>') +
      "</div>"
    );
  }

  function ownerHtml(owner, opts) {
    if (!owner) return "";
    const options = opts || {};
    const conditions = (owner.conditions || [])
      .map((c) => "<li><strong>" + esc(c.labelFa || "") + ":</strong> " + esc(c.detailFa || "") + (c.originFa ? ' <span class="dep-origin">منبع: ' + esc(c.originFa) + "</span>" : "") + "</li>")
      .join("");
    const results = (owner.possibleResultsFa || []).map((r) => "<li>" + esc(r) + "</li>").join("");
    return (
      '<section class="owner-flow capability-page" aria-label="توضیح مالک‌محور قابلیت">' +
      '<div class="owner-block"><h2>این قابلیت به زبان ساده</h2><p class="owner-lead">' +
      esc(owner.meaningFa || "") +
      "</p>" +
      mechanismBadges(owner.mechanismIds) +
      "</div>" +
      '<div class="owner-block"><h2>محرک و آغازکننده</h2><dl class="owner-kv"><div><dt>چه چیزی آن را آغاز می‌کند؟</dt><dd>' +
      esc(owner.triggerFa || "") +
      "</dd></div><div><dt>چه کسی آغازکننده است؟</dt><dd>" +
      esc(owner.initiatorFa || "") +
      "</dd></div></dl></div>" +
      '<div class="owner-block"><h2>رفتارهای ممکن و عملیات مرتبط</h2>' +
      behaviorCardsHtml(owner.behaviors, options.currentOpId) +
      "</div>" +
      '<div class="owner-block"><h2>اطلاعات لازم و منبع هر کدام</h2>' +
      infoDepsHtml(owner.infoDependencies) +
      "</div>" +
      '<div class="owner-block"><h2>شرط‌ها، محدودیت‌ها و نتیجه‌های ممکن</h2>' +
      (conditions ? '<ul class="clean">' + conditions + "</ul>" : '<p class="empty-note">شرط مستندی ثبت نشده است.</p>') +
      '<h3>نتیجه‌های ممکن</h3>' +
      (results ? '<ul class="clean">' + results + "</ul>" : '<p class="empty-note">نتیجه‌ای ثبت نشده است.</p>') +
      "</div>" +
      settingsHtml(owner.settings) +
      "</section>"
    );
  }

  /* ---------------- Owner-facing message flow maps (DM + comments) ---------------- */

  function flowLegendHtml() {
    return (
      '<div class="mf-legend" aria-label="راهنمای شکل‌های فلوچارت">' +
      '<span><i class="mf-key mf-key--start"></i>شروع / پایان</span>' +
      '<span><i class="mf-key mf-key--type"></i>نوع پیام</span>' +
      '<span><i class="mf-key mf-key--step"></i>مرحله / سرویس</span>' +
      '<span><i class="mf-key mf-key--dec"></i>تصمیم</span>' +
      '<span><i class="mf-key mf-key--human"></i>تحویل به انسان</span>' +
      "</div>"
    );
  }

  function flowSvgDm() {
    return `
<svg viewBox="0 0 1440 1280" role="img" aria-labelledby="mf-dm-title mf-dm-desc" xmlns="http://www.w3.org/2000/svg">
  <title id="mf-dm-title">فلوچارت جریان دایرکت اینستاگرام</title>
  <desc id="mf-dm-desc">پیام جدید دریافت می‌شود، نود تشخیص نوع پیام شاخه‌های سلام، قیمت، نوبت، مشاوره و تصویر/ویس، تشکر و ایموجی، شکایت و موضوع حساس و اسپم را جدا می‌کند و هر شاخه به پاسخ، سکوت یا تحویل به پنل Vitreum می‌رسد.</desc>
  <defs>
    <marker id="mfArrowDm" markerWidth="11" markerHeight="11" refX="9" refY="5.5" orient="auto">
      <path d="M0,0 L10,5.5 L0,11 z" fill="#5c687b"/>
    </marker>
  </defs>

  <text x="720" y="34" text-anchor="middle" class="mf-title">فلوچارت دایرکت (DM)</text>
  <text x="720" y="58" text-anchor="middle" class="mf-sub">جریان پیشنهادی محصول — از دریافت پیام تا پاسخ، سکوت یا تحویل به انسان</text>

  <!-- start -->
  <rect x="520" y="76" width="400" height="60" rx="30" class="mf-start"/>
  <text x="720" y="102" text-anchor="middle" class="mf-box-t">پیام جدید اینستاگرام</text>
  <text x="720" y="124" text-anchor="middle" class="mf-box-s">دایرکت یا پاسخ به استوری</text>
  <path d="M720 136 V152" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <!-- detection diamond -->
  <polygon points="720,155 1020,255 720,355 420,255" class="mf-dec"/>
  <text x="720" y="240" text-anchor="middle" class="mf-dec-t">تشخیص نوع پیام</text>
  <text x="720" y="266" text-anchor="middle" class="mf-box-s">یک فراخوانی مدل روی متن، تصویر، ویس</text>
  <text x="720" y="288" text-anchor="middle" class="mf-box-s">و زمینه همین گفتگو</text>

  <!-- side notes -->
  <rect x="30" y="142" width="350" height="190" rx="12" class="mf-note"/>
  <text x="205" y="174" text-anchor="middle" class="mf-note-t">ورودی‌های تشخیص (همیشه)</text>
  <text x="205" y="200" text-anchor="middle" class="mf-small">• متن همین پیام</text>
  <text x="205" y="223" text-anchor="middle" class="mf-small">• تصویر و ویس + تحلیل همیشگی آن‌ها</text>
  <text x="205" y="246" text-anchor="middle" class="mf-small">• تاریخچه همین گفتگو از دیتابیس Vitreum</text>
  <text x="205" y="269" text-anchor="middle" class="mf-small">• مخاطب کانونیک: IG User ID</text>
  <text x="205" y="292" text-anchor="middle" class="mf-small">• راهنمای تأییدشده + لحن و قوانین</text>
  <text x="205" y="315" text-anchor="middle" class="mf-small">• اگر پاسخ به استوری/پست است: همان مرجع</text>

  <rect x="1060" y="142" width="350" height="190" rx="12" class="mf-note"/>
  <text x="1235" y="174" text-anchor="middle" class="mf-note-t">قواعد ورود و ترتیب</text>
  <text x="1235" y="200" text-anchor="middle" class="mf-small">• webhook تکراری: نادیده؛ نه رکورد دوم، نه پاسخ</text>
  <text x="1235" y="223" text-anchor="middle" class="mf-small">• backfill/تاریخچه: یک‌بار ذخیره؛ بدون پاسخ خودکار</text>
  <text x="1235" y="246" text-anchor="middle" class="mf-small">• پیام‌های پشت‌سرهم: تا ارسال پاسخ اول یک متن</text>
  <text x="1235" y="269" text-anchor="middle" class="mf-small">  پیوسته؛ بعد از ارسال، پیام بعدی نوبت تازه</text>
  <text x="1235" y="292" text-anchor="middle" class="mf-small">• بدون تایمر و بدون واکنش ساختگی</text>

  <!-- branch bus -->
  <path d="M720 355 V390" class="mf-arrow"/>
  <path d="M144 390 H1296" class="mf-arrow"/>
  <path d="M1296 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M1104 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M912 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M720 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M528 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M336 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M144 390 V408" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <!-- message types (right to left) -->
  <rect x="1206" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="1296" y="438" text-anchor="middle" class="mf-branch-t">سلام و</text>
  <text x="1296" y="460" text-anchor="middle" class="mf-branch-t">شروع گفتگو</text>
  <text x="1296" y="482" text-anchor="middle" class="mf-branch-s">خوش‌آمد و معرفی</text>

  <rect x="1014" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="1104" y="438" text-anchor="middle" class="mf-branch-t">قیمت، هزینه</text>
  <text x="1104" y="460" text-anchor="middle" class="mf-branch-t">یا شرایط</text>
  <text x="1104" y="482" text-anchor="middle" class="mf-branch-s">سؤال عددی یا خدمات</text>

  <rect x="822" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="912" y="438" text-anchor="middle" class="mf-branch-t">نوبت، آدرس</text>
  <text x="912" y="460" text-anchor="middle" class="mf-branch-t">یا ساعات</text>
  <text x="912" y="482" text-anchor="middle" class="mf-branch-s">رزرو و دسترسی</text>

  <rect x="630" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="720" y="438" text-anchor="middle" class="mf-branch-t">مشاوره، تصویر</text>
  <text x="720" y="460" text-anchor="middle" class="mf-branch-t">یا ویس</text>
  <text x="720" y="482" text-anchor="middle" class="mf-branch-s">عکس، صدا، ارجاع استوری/پست</text>

  <rect x="438" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="528" y="438" text-anchor="middle" class="mf-branch-t">تشکر، خالی</text>
  <text x="528" y="460" text-anchor="middle" class="mf-branch-t">یا فقط ایموجی</text>
  <text x="528" y="482" text-anchor="middle" class="mf-branch-s">بدون درخواست مشخص</text>

  <rect x="246" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="336" y="438" text-anchor="middle" class="mf-branch-t">شکایت، درخواست</text>
  <text x="336" y="460" text-anchor="middle" class="mf-branch-t">انسان یا حساس</text>
  <text x="336" y="482" text-anchor="middle" class="mf-branch-s">تعهد، دلخوری، فرمول</text>

  <rect x="54" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="144" y="438" text-anchor="middle" class="mf-branch-t">اسپم، تبلیغ</text>
  <text x="144" y="460" text-anchor="middle" class="mf-branch-t">یا نامربوط</text>
  <text x="144" y="482" text-anchor="middle" class="mf-branch-s">پیام بی‌ربط</text>

  <!-- type to action arrows -->
  <path d="M1296 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M1104 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M912 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M720 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M528 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M336 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M144 496 V540" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <!-- type action boxes -->
  <rect x="1206" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="1296" y="576" text-anchor="middle" class="mf-box-t">پاسخ کوتاه خوش‌آمد</text>
  <text x="1296" y="602" text-anchor="middle" class="mf-box-s">طبق لحن و دستورالعمل</text>

  <rect x="1014" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="1104" y="576" text-anchor="middle" class="mf-box-t">جستجوی راهنمای تأییدشده</text>
  <text x="1104" y="602" text-anchor="middle" class="mf-box-s">قیمت و شرایط مجاز</text>

  <rect x="822" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="912" y="570" text-anchor="middle" class="mf-box-t">پاسخ از راهنما</text>
  <text x="912" y="590" text-anchor="middle" class="mf-box-t">و دستورالعمل</text>
  <text x="912" y="614" text-anchor="middle" class="mf-box-s">نوبت، آدرس، ساعات</text>

  <rect x="630" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="720" y="570" text-anchor="middle" class="mf-box-t">تحلیل همیشگی</text>
  <text x="720" y="590" text-anchor="middle" class="mf-box-t">تصویر و ویس</text>
  <text x="720" y="614" text-anchor="middle" class="mf-box-s">بینایی/OCR + رونویسی صدا</text>

  <rect x="438" y="542" width="180" height="92" rx="12" class="mf-end"/>
  <text x="528" y="574" text-anchor="middle" class="mf-box-t">سکوت پیش‌فرض</text>
  <text x="528" y="600" text-anchor="middle" class="mf-box-s">بدون پاسخ و</text>
  <text x="528" y="620" text-anchor="middle" class="mf-box-s">بدون واکنش ثابت</text>

  <rect x="246" y="542" width="180" height="92" rx="12" class="mf-human"/>
  <text x="336" y="570" text-anchor="middle" class="mf-box-t">تحویل فوری</text>
  <text x="336" y="590" text-anchor="middle" class="mf-box-t">به پنل Vitreum</text>
  <text x="336" y="614" text-anchor="middle" class="mf-box-s">با خلاصه و دلیل</text>

  <rect x="54" y="542" width="180" height="92" rx="12" class="mf-end"/>
  <text x="144" y="576" text-anchor="middle" class="mf-box-t">سکوت</text>
  <text x="144" y="602" text-anchor="middle" class="mf-box-s">بدون پاسخ</text>

  <!-- arrows to shared prep / silence / handoff -->
  <path d="M1296 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M1104 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M912 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M720 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M528 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M336 634 V808" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <path d="M144 634 V688" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <!-- shared reply preparation -->
  <rect x="660" y="690" width="740" height="78" rx="12" class="mf-step"/>
  <text x="1030" y="723" text-anchor="middle" class="mf-box-t">ساخت پاسخ از راهنمای تأییدشده + لحن، قوانین و زمینه گفتگو</text>
  <text x="1030" y="748" text-anchor="middle" class="mf-box-s">برای مشاوره، تحلیل تصویر/ویس همیشه بخشی از ورودی است</text>
  <path d="M1030 768 V810" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <!-- answer decision -->
  <polygon points="1030,812 1260,878 1030,944 800,878" class="mf-dec"/>
  <text x="1030" y="870" text-anchor="middle" class="mf-dec-t">پاسخ مطمئن، مجاز</text>
  <text x="1030" y="893" text-anchor="middle" class="mf-dec-t">و بی‌ابهام است؟</text>

  <!-- yes path -->
  <path d="M1030 944 V983" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <text x="1064" y="968" text-anchor="middle" class="mf-lbl">بله</text>

  <rect x="840" y="985" width="380" height="88" rx="12" class="mf-step"/>
  <text x="1030" y="1014" text-anchor="middle" class="mf-box-t">کنترل نهایی ارسال</text>
  <text x="1030" y="1037" text-anchor="middle" class="mf-box-s">اگر مالک در این فاصله دستی پاسخ داده،</text>
  <text x="1030" y="1057" text-anchor="middle" class="mf-box-s">یا ارسال تکراری باشد → ارسال نشود</text>
  <path d="M1030 1073 V1106" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <rect x="820" y="1108" width="420" height="84" rx="12" class="mf-send"/>
  <text x="1030" y="1138" text-anchor="middle" class="mf-box-t">ارسال پاسخ با Social Command زنیو</text>
  <text x="1030" y="1163" text-anchor="middle" class="mf-box-s">ثبت پاسخ و زمان ارسال در تاریخچه همان گفتگو</text>
  <path d="M1030 1192 V1220" class="mf-arrow" marker-end="url(#mfArrowDm)"/>

  <rect x="900" y="1222" width="260" height="46" rx="23" class="mf-send"/>
  <text x="1030" y="1251" text-anchor="middle" class="mf-box-t">پایان: پاسخ ارسال شد</text>

  <!-- no path -->
  <path d="M800 878 H642" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <text x="721" y="864" text-anchor="middle" class="mf-lbl">خیر</text>

  <!-- silence outcomes -->
  <rect x="400" y="690" width="240" height="92" rx="12" class="mf-end"/>
  <text x="520" y="721" text-anchor="middle" class="mf-box-t">پایان: بدون پاسخ</text>
  <text x="520" y="745" text-anchor="middle" class="mf-box-s">سکوت پیش‌فرض</text>
  <text x="520" y="765" text-anchor="middle" class="mf-box-s">اگر سؤال باز باشد، مسیر سؤال</text>

  <rect x="40" y="690" width="200" height="92" rx="12" class="mf-end"/>
  <text x="140" y="724" text-anchor="middle" class="mf-box-t">پایان: بدون پاسخ</text>
  <text x="140" y="750" text-anchor="middle" class="mf-box-s">اسپم / بی‌ربط</text>

  <!-- human handoff -->
  <rect x="30" y="810" width="610" height="160" rx="14" class="mf-human"/>
  <text x="335" y="840" text-anchor="middle" class="mf-box-t">تحویل به پنل Vitreum — کنترل انسانی</text>
  <text x="335" y="866" text-anchor="middle" class="mf-small">دلیل: پاسخ مطمئن یا مجاز نداریم، درخواست انسان، شکایت یا موضوع حساس</text>
  <text x="335" y="890" text-anchor="middle" class="mf-small">پنل Vitreum خلاصه گفتگو، دلیل و فایل‌ها را به مالک نشان می‌دهد</text>
  <text x="335" y="914" text-anchor="middle" class="mf-small">مالک مستقیم با API زنیو پاسخ می‌دهد؛ AI خاموش می‌ماند</text>
  <text x="335" y="938" text-anchor="middle" class="mf-small">بازگشت به AI فقط با دستور صریح مالک</text>
  <path d="M335 970 V998" class="mf-arrow" marker-end="url(#mfArrowDm)"/>
  <rect x="190" y="1000" width="290" height="44" rx="22" class="mf-human"/>
  <text x="335" y="1028" text-anchor="middle" class="mf-box-t">پایان: پاسخ انسانی</text>
</svg>`;
  }

  function flowSvgComments() {
    return `
<svg viewBox="0 0 1440 1280" role="img" aria-labelledby="mf-cm-title mf-cm-desc" xmlns="http://www.w3.org/2000/svg">
  <title id="mf-cm-title">فلوچارت جریان کامنت اینستاگرام</title>
  <desc id="mf-cm-desc">کامنت جدید دریافت می‌شود، نود تشخیص نوع کامنت شاخه‌های ایموجی، تشکر، کلمه کلیدی CTA پست، قیمت، سؤال فنی، شکایت و اسپم را جدا می‌کند و هر شاخه به پاسخ عمومی، سکوت یا تحویل به پنل Vitreum می‌رسد.</desc>
  <defs>
    <marker id="mfArrowCm" markerWidth="11" markerHeight="11" refX="9" refY="5.5" orient="auto">
      <path d="M0,0 L10,5.5 L0,11 z" fill="#5c687b"/>
    </marker>
  </defs>

  <text x="720" y="34" text-anchor="middle" class="mf-title">فلوچارت کامنت اینستاگرام</text>
  <text x="720" y="58" text-anchor="middle" class="mf-sub">جریان پیشنهادی محصول — پاسخ عمومی امن، سکوت یا تحویل به انسان</text>

  <rect x="520" y="76" width="400" height="60" rx="30" class="mf-start"/>
  <text x="720" y="102" text-anchor="middle" class="mf-box-t">کامنت جدید اینستاگرام</text>
  <text x="720" y="124" text-anchor="middle" class="mf-box-s">زیر پست یا پاسخ به کامنت</text>
  <path d="M720 136 V152" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <polygon points="720,155 1020,255 720,355 420,255" class="mf-dec"/>
  <text x="720" y="240" text-anchor="middle" class="mf-dec-t">تشخیص نوع کامنت</text>
  <text x="720" y="266" text-anchor="middle" class="mf-box-s">یک فراخوانی مدل روی متن کامنت،</text>
  <text x="720" y="288" text-anchor="middle" class="mf-box-s">پست مرجع و زمینه گفتگو</text>

  <rect x="30" y="142" width="350" height="190" rx="12" class="mf-note"/>
  <text x="205" y="174" text-anchor="middle" class="mf-note-t">ورودی‌های تشخیص (همیشه)</text>
  <text x="205" y="200" text-anchor="middle" class="mf-small">• متن کامنت (یا خالی / ایموجی)</text>
  <text x="205" y="223" text-anchor="middle" class="mf-small">• نویسنده کانونیک: IG User ID</text>
  <text x="205" y="246" text-anchor="middle" class="mf-small">• پست مرجع: کپشن، نوع پست و CTA</text>
  <text x="205" y="269" text-anchor="middle" class="mf-small">• خلاصه رسانه همان پست</text>
  <text x="205" y="292" text-anchor="middle" class="mf-small">• اگر پاسخ به کامنت است: متن والد</text>
  <text x="205" y="315" text-anchor="middle" class="mf-small">• راهنمای تأییدشده و سیاست پاسخ عمومی</text>

  <rect x="1060" y="142" width="350" height="190" rx="12" class="mf-note"/>
  <text x="1235" y="174" text-anchor="middle" class="mf-note-t">قواعد ورود و مرزها</text>
  <text x="1235" y="200" text-anchor="middle" class="mf-small">• webhook تکراری نادیده؛ کامنت قدیمی فقط تاریخچه</text>
  <text x="1235" y="223" text-anchor="middle" class="mf-small">• هر کامنت یک تصمیم؛ بدون تایمر</text>
  <text x="1235" y="246" text-anchor="middle" class="mf-small">• پاسخ عمومی هرگز حاوی اطلاعات دایرکت نیست</text>
  <text x="1235" y="269" text-anchor="middle" class="mf-small">• دایرکت/پاسخ خصوصی فقط اگر API رسمی و شرایط</text>
  <text x="1235" y="292" text-anchor="middle" class="mf-small">  پلتفرم اجازه دهد</text>
  <text x="1235" y="315" text-anchor="middle" class="mf-small">• تشکر و ایموجی: سکوت پیش‌فرض، بدون واکنش ثابت</text>

  <path d="M720 355 V390" class="mf-arrow"/>
  <path d="M144 390 H1296" class="mf-arrow"/>
  <path d="M1296 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M1104 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M912 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M720 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M528 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M336 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M144 390 V408" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <rect x="1206" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="1296" y="438" text-anchor="middle" class="mf-branch-t">فقط ایموجی</text>
  <text x="1296" y="460" text-anchor="middle" class="mf-branch-t">یا خالی</text>
  <text x="1296" y="482" text-anchor="middle" class="mf-branch-s">بدون درخواست مشخص</text>

  <rect x="1014" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="1104" y="438" text-anchor="middle" class="mf-branch-t">تشکر /</text>
  <text x="1104" y="460" text-anchor="middle" class="mf-branch-t">تعریف ساده</text>
  <text x="1104" y="482" text-anchor="middle" class="mf-branch-s">بدون سؤال جدید</text>

  <rect x="822" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="912" y="438" text-anchor="middle" class="mf-branch-t">کلمه کلیدی</text>
  <text x="912" y="460" text-anchor="middle" class="mf-branch-t">CTA همان پست</text>
  <text x="912" y="482" text-anchor="middle" class="mf-branch-s">مثلاً «بژ»</text>

  <rect x="630" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="720" y="438" text-anchor="middle" class="mf-branch-t">قیمت، هزینه</text>
  <text x="720" y="460" text-anchor="middle" class="mf-branch-t">یا شرایط</text>
  <text x="720" y="482" text-anchor="middle" class="mf-branch-s">سؤال عمومی خدمات</text>

  <rect x="438" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="528" y="438" text-anchor="middle" class="mf-branch-t">سؤال فنی، تجربه</text>
  <text x="528" y="460" text-anchor="middle" class="mf-branch-t">یا جزئیات</text>
  <text x="528" y="482" text-anchor="middle" class="mf-branch-s">نیاز به بررسی بیشتر</text>

  <rect x="246" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="336" y="438" text-anchor="middle" class="mf-branch-t">شکایت یا</text>
  <text x="336" y="460" text-anchor="middle" class="mf-branch-t">موضوع حساس</text>
  <text x="336" y="482" text-anchor="middle" class="mf-branch-s">دلخوری، تعهد، حقوقی</text>

  <rect x="54" y="410" width="180" height="86" rx="12" class="mf-type"/>
  <text x="144" y="438" text-anchor="middle" class="mf-branch-t">اسپم، تبلیغ</text>
  <text x="144" y="460" text-anchor="middle" class="mf-branch-t">یا نامربوط</text>
  <text x="144" y="482" text-anchor="middle" class="mf-branch-s">پیام بی‌ربط</text>

  <path d="M1296 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M1104 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M912 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M720 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M528 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M336 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M144 496 V540" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <rect x="1206" y="542" width="180" height="92" rx="12" class="mf-end"/>
  <text x="1296" y="576" text-anchor="middle" class="mf-box-t">سکوت</text>
  <text x="1296" y="602" text-anchor="middle" class="mf-box-s">بدون پاسخ</text>

  <rect x="1014" y="542" width="180" height="92" rx="12" class="mf-end"/>
  <text x="1104" y="574" text-anchor="middle" class="mf-box-t">سکوت پیش‌فرض</text>
  <text x="1104" y="600" text-anchor="middle" class="mf-box-s">پاسخ کوتاه فقط اگر</text>
  <text x="1104" y="620" text-anchor="middle" class="mf-box-s">سیاست اجازه دهد</text>

  <rect x="822" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="912" y="570" text-anchor="middle" class="mf-box-t">پاسخ کوتاه</text>
  <text x="912" y="590" text-anchor="middle" class="mf-box-t">تعریف‌شده پست</text>
  <text x="912" y="614" text-anchor="middle" class="mf-box-s">متن ثابت همان پست/CTA</text>

  <rect x="630" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="720" y="574" text-anchor="middle" class="mf-box-t">پاسخ عمومی از راهنما</text>
  <text x="720" y="602" text-anchor="middle" class="mf-box-s">فقط اطلاعات عمومی مجاز</text>

  <rect x="438" y="542" width="180" height="92" rx="12" class="mf-step"/>
  <text x="528" y="570" text-anchor="middle" class="mf-box-t">بررسی کپشن و</text>
  <text x="528" y="590" text-anchor="middle" class="mf-box-t">رسانه پست + راهنما</text>
  <text x="528" y="614" text-anchor="middle" class="mf-box-s">در صورت نیاز: دایرکت یا تحویل</text>

  <rect x="246" y="542" width="180" height="92" rx="12" class="mf-human"/>
  <text x="336" y="570" text-anchor="middle" class="mf-box-t">تحویل فوری</text>
  <text x="336" y="590" text-anchor="middle" class="mf-box-t">به پنل Vitreum</text>
  <text x="336" y="614" text-anchor="middle" class="mf-box-s">با خلاصه، پست و دلیل</text>

  <rect x="54" y="542" width="180" height="92" rx="12" class="mf-end"/>
  <text x="144" y="576" text-anchor="middle" class="mf-box-t">سکوت</text>
  <text x="144" y="602" text-anchor="middle" class="mf-box-s">بدون پاسخ</text>

  <path d="M1296 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M1104 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M912 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M720 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M528 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M336 634 V808" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <path d="M144 634 V688" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <rect x="420" y="690" width="540" height="78" rx="12" class="mf-step"/>
  <text x="690" y="723" text-anchor="middle" class="mf-box-t">ساخت پاسخ عمومی مجاز</text>
  <text x="690" y="748" text-anchor="middle" class="mf-box-s">راهنمای تأییدشده + کپشن/CTA پست + زمینه کامنت والد</text>
  <path d="M690 768 V810" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <polygon points="690,812 910,878 690,944 470,878" class="mf-dec"/>
  <text x="690" y="870" text-anchor="middle" class="mf-dec-t">پاسخ عمومی مطمئن،</text>
  <text x="690" y="893" text-anchor="middle" class="mf-dec-t">مجاز و بی‌خطر است؟</text>

  <path d="M690 944 V983" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <text x="724" y="968" text-anchor="middle" class="mf-lbl">بله</text>

  <rect x="500" y="985" width="380" height="88" rx="12" class="mf-step"/>
  <text x="690" y="1014" text-anchor="middle" class="mf-box-t">کنترل نهایی ارسال</text>
  <text x="690" y="1037" text-anchor="middle" class="mf-box-s">اگر مالک دستی پاسخ داده یا ارسال</text>
  <text x="690" y="1057" text-anchor="middle" class="mf-box-s">تکراری باشد → ارسال نشود</text>
  <path d="M690 1073 V1106" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <rect x="480" y="1108" width="420" height="84" rx="12" class="mf-send"/>
  <text x="690" y="1138" text-anchor="middle" class="mf-box-t">ارسال پاسخ عمومی با Social Command زنیو</text>
  <text x="690" y="1163" text-anchor="middle" class="mf-box-s">ثبت پاسخ عمومی در تاریخچه همان پست</text>
  <path d="M690 1192 V1220" class="mf-arrow" marker-end="url(#mfArrowCm)"/>

  <rect x="570" y="1222" width="240" height="46" rx="23" class="mf-send"/>
  <text x="690" y="1251" text-anchor="middle" class="mf-box-t">پایان: پاسخ عمومی ثبت شد</text>

  <path d="M470 878 H402" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <text x="436" y="864" text-anchor="middle" class="mf-lbl">خیر</text>

  <rect x="980" y="690" width="420" height="92" rx="12" class="mf-end"/>
  <text x="1190" y="721" text-anchor="middle" class="mf-box-t">پایان: بدون پاسخ (سکوت پیش‌فرض)</text>
  <text x="1190" y="746" text-anchor="middle" class="mf-box-s">ایموجی/خالی یا تشکر خالص</text>
  <text x="1190" y="766" text-anchor="middle" class="mf-box-s">بدون واکنش ثابت</text>

  <rect x="40" y="690" width="200" height="92" rx="12" class="mf-end"/>
  <text x="140" y="724" text-anchor="middle" class="mf-box-t">پایان: بدون پاسخ</text>
  <text x="140" y="750" text-anchor="middle" class="mf-box-s">اسپم / بی‌ربط</text>

  <rect x="20" y="810" width="380" height="160" rx="14" class="mf-human"/>
  <text x="210" y="840" text-anchor="middle" class="mf-box-t">تحویل به پنل Vitreum — کنترل انسانی</text>
  <text x="210" y="866" text-anchor="middle" class="mf-small">دلیل: پاسخ مطمئن/مجاز نداریم،</text>
  <text x="210" y="890" text-anchor="middle" class="mf-small">درخواست انسان، شکایت یا موضوع حساس</text>
  <text x="210" y="914" text-anchor="middle" class="mf-small">مالک مستقیم با API زنیو پاسخ می‌دهد؛</text>
  <text x="210" y="938" text-anchor="middle" class="mf-small">AI تا بازگشت صریح خاموش می‌ماند</text>
  <path d="M210 970 V998" class="mf-arrow" marker-end="url(#mfArrowCm)"/>
  <rect x="90" y="1000" width="240" height="44" rx="22" class="mf-human"/>
  <text x="210" y="1028" text-anchor="middle" class="mf-box-t">پایان: پاسخ انسانی</text>
</svg>`;
  }

  function flowKeyPointsHtml(kind) {
    const points = kind === "dm"
      ? [
          ["backfill و تکراری نود تصمیم نیستند", "پیام تکراری webhook اصلاً رکورد دوم یا پاسخ نمی‌گیرد. backfill یا تاریخچه فقط یک‌بار برای کامل‌شدن سابقه ذخیره می‌شود و پاسخ خودکار ندارد. به همین دلیل نود اول بعد از دریافت پیام، «تشخیص نوع پیام» است."],
          ["کنترل انسانی فقط در نقطه شکست", "تا وقتی پاسخ مطمئن و مجاز داریم، مسیر عادی است. فقط وقتی پاسخ مطمئن یا مجاز نداریم، مشتری انسان می‌خواهد، یا پیام شکایت/موضوع حساس است، به پنل Vitreum تحویل می‌دهیم؛ سپس مالک مستقیم با API زنیو پاسخ می‌دهد و AI تا بازگشت صریح خاموش می‌ماند."],
          ["نوع پیام، سکوت و رفتار چت‌باتی", "تشخیص نوع پیام در یک نود و روی متن، تصویر، ویس و زمینه گفتگو انجام می‌شود؛ نه فهرست کلمات. خالی، فقط ایموجی و تشکر خالص پیش‌فرض سکوت دارند و واکنش ثابت نمی‌سازیم. اگر همان پیام سؤال یا درخواست واقعی دارد، مسیر همان نوع اجرا می‌شود. پاسخ کوتاه طبیعی فقط وقتی ارزش گفتگو دارد و سیاست اجازه می‌دهد."],
          ["تصویر و ویس همیشه پشتیبانی می‌شوند", "هر تصویر یا ویس ذخیره و تحلیل می‌شود (بینایی/OCR و رونویسی صدا)؛ شرط «اگر قابلیت فعال باشد» وجود ندارد. تحلیل رسانه بخشی از ورودی هر شاخه، به‌ویژه مشاوره، است."],
          ["قوانین و لحن از دستور صریح مالک", "لحن، قوانین و پاسخ‌های مجاز از راهنمای تأییدشده و دستورالعمل صریح کسب‌وکار می‌آیند. در نسخه اول از روی پاسخ‌های قبلی یاد نمی‌گیریم؛ یادگیری خودکار می‌تواند بعداً با تصمیم صریح مالک اضافه شود."],
          ["پیام‌های پشت‌سرهم بدون تایمر", "تا وقتی پاسخ اول ارسال نشده، پیام‌های پیوسته یک متن واحد حساب می‌شوند. بعد از ارسال پاسخ، پیام بعدی نوبت تازه خودش است. مفهوم «متن پیام‌های حل‌نشده تا revision جاری» حذف شد."],
        ]
      : [
          ["اول نوع کامنت، بعد مسیر", "با یک نود «تشخیص نوع کامنت» متن کامنت، پست مرجع، در صورت پاسخ‌بودن کامنت والد و سیاست پاسخ عمومی بررسی می‌شود؛ هر نوع شاخه مسیر خودش را دارد."],
          ["پاسخ عمومی امن", "پاسخ عمومی فقط از راهنمای مجاز عمومی، کپشن و زمینه همان پست ساخته می‌شود و هرگز اطلاعات خصوصی دایرکت در آن نمی‌آید. دعوت به دایرکت یا پاسخ خصوصی فقط وقتی مجاز است که API رسمی و شرایط پلتفرم تأیید شده باشد."],
          ["کلمه کلیدی CTA همان پست", "کلمه‌ای مثل «بژ» یک اقدام تعریف‌شده برای همان پست است (پاسخ کوتاه یا مسیر مجاز دایرکت)، نه فهرست کلیدواژه جهانی."],
          ["سکوت پیش‌فرض برای بی‌درخواست‌ها", "ایموجی/خالی، تشکر خالص و اسپم بدون پاسخ می‌مانند؛ واکنش ثابت نمی‌سازیم. اگر کامنت هم تشکر و هم سؤال داشته باشد، مسیر سؤال اجرا می‌شود."],
          ["کمبود قطعیت → تحویل", "سؤال فنی/تجربه‌ای که پاسخ مطمئن عمومی ندارد یا به تصویر و سابقه مشتری نیاز دارد، حدس زده نمی‌شود؛ به پنل Vitreum تحویل می‌شود یا اگر سیاست و API اجازه دهد به دایرکت هدایت می‌شود."],
          ["زمینه واقعی کامنت", "خروجی تشخیص فقط از داده‌های موجود همان کانال است: متن کامنت، نویسنده کانونیک با IG User ID، کپشن/نوع پست/CTA/خلاصه رسانه همان پست و در پاسخ به کامنت، متن کامنت والد. جاسازی همه کامنت‌ها لازم نیست."],
        ];
    return (
      '<div class="mf-points">' +
      points
        .map(
          (p) =>
            '<article class="mf-point"><h3>' +
            esc(p[0]) +
            "</h3><p>" +
            esc(p[1]) +
            "</p></article>"
        )
        .join("") +
      "</div>"
    );
  }

  function flowSharedNotesHtml() {
    const core = [
      ["مخاطب کانونیک", "یک هویت برای هر کاربر اینستاگرام با Provider + ProviderCustomerId (IG User ID)، نام کاربری و نام نمایشی. اتصال بین کامنت و دایرکت فقط وقتی معتبر است که ارائه‌دهنده شناسه رسمی یکسان بدهد."],
      ["ثبت یک‌باره و ترتیب", "هر پیام یا کامنت زنده یک بار ثبت می‌شود. تکرار webhook نادیده گرفته می‌شود و تاریخچه/backfill پاسخ خودکار نمی‌گیرد. پیام‌های پیوسته تا ارسال پاسخ، یک متن‌اند؛ بعد از ارسال، پیام بعدی نوبت تازه است."],
      ["تشخیص و تصمیم", "یک فراخوانی مدل برای تشخیص نوع و اقدام روی متن، تصویر/ویس تحلیل‌شده، تاریخچه همین گفتگو، پست/استوری مرجع و راهنمای تأییدشده. خروجی فقط یکی از این‌هاست: پاسخ، درخواست اطلاعات لازم، تحویل به انسان، یا سکوت."],
      ["ارسال و گارد نهایی", "ارسال با Social Command زنیو انجام می‌شود. پیش از ارسال بررسی می‌شود مالک در این فاصله دستی پاسخ نداده باشد، ارسال تکراری نباشد و حساب اجازه ارسال داشته باشد. پاسخ ارسالی در همان تاریخچه ثبت می‌شود."],
      ["تحویل انسان", "پنل Vitreum خلاصه گفتگو/کامنت، دلیل تحویل و فایل‌ها را نشان می‌دهد. مالک مستقیم با API زنیو پاسخ می‌دهد؛ AI تا بازگشت صریح مالک خاموش می‌ماند."],
      ["قوانین، لحن و راهنما", "راهنمای تأییدشده نسخه‌دار و دستورالعمل صریح مالک. در نسخه اول یادگیری خودکار از پاسخ‌های قبلی وجود ندارد؛ موارد تأییدنشده پاسخ داده نمی‌شوند و تحویل می‌شوند."],
    ];
    const rows = [
      ["پیام/کامنت زنده", "AdminMessages: ProviderMessageId، ProviderEventId، متن، زمان رخداد، Source، گفتگو و مخاطب", "یک‌بار ذخیره؛ تکرار webhook نادیده گرفته می‌شود."],
      ["backfill / تاریخچه", "همان AdminMessages با Source = provider-history و نشانه Historical در رویداد", "فقط برای کامل‌شدن سابقه ذخیره می‌شود؛ پاسخ خودکار ندارد."],
      ["مخاطب کانونیک", "Conversation: CounterpartyNamespace + CounterpartyNativeId و ConversationMessage: AuthorIdentityNamespace + AuthorNativeId", "یک هویت تأییدشده در محدوده مالک، پلتفرم و حساب؛ اتصال کامنت به دایرکت فقط با برابری شناسه بومی همان حساب."],
      ["تاریخچه گفتگو", "AdminMessages همان گفتگو به ترتیب زمان", "فقط زمینه است؛ «متن حل‌نشده تا revision جاری» حذف شد."],
      ["تصویر و ویس", "پیوست رویداد + فایل ذخیره‌شده + خروجی تحلیل (بینایی/OCR/رونویسی)", "همیشه بخشی از ورودی؛ در کد فعلی AdminMessage فقط متن دارد و ستون/جدول پیوست باید اضافه شود."],
      ["راهنما، قوانین و لحن", "BusinessKnowledgeItems تأییدشده و نسخه‌دار + دستورالعمل صریح tenant", "در نسخه اول مالک می‌نویسد؛ یادگیری خودکار از پاسخ‌های قبلی وجود ندارد."],
      ["زمینه استوری/پست", "استوری مرجع در پاسخ استوری؛ برای کامنت: کپشن، نوع پست، CTA، خلاصه رسانه و در پاسخ، کامنت والد", "فقط زمینه همان پیام یا کامنت؛ جاسازی همه کامنت‌ها لازم نیست."],
      ["تحویل انسان", "AdminConversation.Ownership = human + پنل Vitreum + Social SendMessage زنیو", "مالک مستقیم پاسخ می‌دهد؛ AI تا بازگشت صریح خاموش است."],
      ["فکت‌های ذخیره‌شده", "E06 MemoryItem فعلی + MemoryItemMedia", "CRM/RelationshipFacts حذف شده است؛ دانش فعلی از تدریس و ویرایش مالک نگهداری می‌شود."],
    ];
    return (
      '<section class="flow-shared" aria-label="هسته مشترک و داده‌های واقعی">' +
      '<div class="section-heading"><h2>هسته مشترک دایرکت و کامنت</h2><span class="hint">قواعد یکسان برای هر دو کانال؛ فقط کانال و زمینه مرجع فرق می‌کند.</span></div>' +
      '<div class="mf-core-grid">' +
      core
        .map(
          (c) =>
            '<article class="mf-core"><h3>' + esc(c[0]) + "</h3><p>" + esc(c[1]) + "</p></article>"
        )
        .join("") +
      "</div>" +
      '<div class="section-heading"><h2>داده‌های واقعی و شکاف‌های پیاده‌سازی</h2><span class="hint">این جدول نشان می‌دهد هر ورودی از کدام مدل فعلی می‌آید و کدام بخش هنوز پیاده نشده است.</span></div>' +
      '<div class="flow-table-wrap"><table class="flow-data-table"><thead><tr><th>مورد</th><th>منبع واقعی در کد فعلی</th><th>نکته عملیاتی</th></tr></thead><tbody>' +
      rows
        .map(
          (r) =>
            "<tr><td>" + esc(r[0]) + "</td><td>" + esc(r[1]) + "</td><td>" + esc(r[2]) + "</td></tr>"
        )
        .join("") +
      "</tbody></table></div>" +
      '<div class="notice notice--warn">این دو فلوچارت جریان محصول پیشنهادی و اصلاح‌شده است، نه ادعای پیاده‌سازی کامل. بخش تصویر/ویس و تحلیل رسانه باید در مدل پیام و پردازش رویداد اضافه شود؛ پاسخ‌های ارسالی همچنان فقط از راهنمای تأییدشده و دستور مالک تولید می‌شوند.</div>' +
      "</section>"
    );
  }

  function messageFlowBlock(kind, includeShared) {
    const dm = kind === "dm";
    const title = dm ? "فلوچارت جریان دایرکت (DM)" : "فلوچارت جریان کامنت";
    const anchor = dm ? "flow-dm" : "flow-comments";
    return (
      '<section class="flow-section" id="' + anchor + '" aria-label="' + esc(title) + '">' +
      '<div class="section-heading"><h2>' + esc(title) + '</h2><span class="hint">بر پایه مدل واقعی پیام‌ها، مخاطب کانونیک و راهنمای تأییدشده؛ بدون تصویر تولیدشده.</span></div>' +
      flowLegendHtml() +
      '<div class="msg-flow-card">' + (dm ? flowSvgDm() : flowSvgComments()) + "</div>" +
      flowKeyPointsHtml(kind) +
      (includeShared ? flowSharedNotesHtml() : "") +
      "</section>"
    );
  }

  function renderFlows() {
    setTitle("جریان پیام‌ها");
    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "جریان پیام‌ها" }]) +
      '<header class="page-head"><h1>جریان پیام‌ها — دایرکت و کامنت</h1><p class="lede">فلوچارت HTML جریان پیشنهادی برای هر دو کانال: پیام یا کامنت دریافت می‌شود، نود «تشخیص نوع» شاخه‌ها را جدا می‌کند و هر شاخه به پاسخ، سکوت یا تحویل به انسان می‌رسد.</p></header>' +
      '<div class="notice">این سند جای تصویر فلوچارت را می‌گیرد و داخل همان نقشه قابلیت‌هاست. برای دیدن همان نمودار در بخش قرارداد، به <a href="#/section/inbox">صندوق ورودی</a> یا <a href="#/section/comments">نظرات</a> بروید. وجود کنترل انسانی در ابتدای مسیر، backfill/تکراری به‌عنوان نود تصمیم، فکت‌های مبهم، و قید «اگر قابلیت فعال باشد» حذف شدند.</div>' +
      '<div class="btn-row"><a class="btn btn--primary" href="#/section/inbox">بخش صندوق ورودی</a><a class="btn" href="#/section/comments">بخش نظرات</a><a class="btn" href="#/ops?area=inbox">عملیات دایرکت</a></div>' +
      messageFlowBlock("dm", false) +
      messageFlowBlock("comments", false) +
      flowSharedNotesHtml() +
      '<div class="btn-row"><a class="btn btn--primary" href="#/master">مدار کل</a><a class="btn" href="#/sections">همه بخش‌ها</a><a class="btn" href="#/lineage">داده و مبدأ</a></div>';
  }

  function formatCommentTime(value) {
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return String(value || "");
    try {
      return date.toLocaleString("fa-IR", { dateStyle: "medium", timeStyle: "short" });
    } catch {
      return date.toISOString();
    }
  }

  function commentSectionHtml(itemType, itemId) {
    return (
      '<section class="comment-section" data-comment-type="' +
      esc(itemType) +
      '" data-comment-id="' +
      esc(itemId) +
      '" aria-label="نظرات مالک">' +
      "<h2>نظرات مالک</h2>" +
      '<p class="small muted">نظرها به‌صورت متن ساده و به‌ترتیب زمانی نگه داشته می‌شوند؛ ویرایش، حذف، پاسخ یا واکنش وجود ندارد و نظر جدید جای نظرهای قبلی را نمی‌گیرد.</p>' +
      '<div class="comment-state" data-comment-state>در حال بارگذاری نظرها…</div>' +
      '<ul class="comment-list" data-comment-list hidden></ul>' +
      '<div data-comment-form-wrap></div></section>'
    );
  }

  function commentItemsHtml(comments) {
    if (!comments.length) return "";
    return (
      '<ul class="comment-list">' +
      comments
        .map(
          (c) =>
            '<li class="comment-item" data-comment-id="' +
            esc(c.id || "") +
            '"><div class="comment-meta"><strong>' +
            esc(c.authorLabel || "مالک Vitreum") +
            "</strong><span>" +
            esc(formatCommentTime(c.createdAtUtc)) +
            '</span><span class="mono ltr" title="شناسه ثابت نظر">' +
            esc(String(c.id || "").slice(0, 8)) +
            "</span></div><p class=\"comment-body\">" +
            esc(c.body || "") +
            "</p></li>"
        )
        .join("") +
      "</ul>"
    );
  }

  function commentFormHtml() {
    return (
      '<form class="comment-form"><span class="small">نظر مالک (متن ساده)</span>' +
      '<textarea class="comment-input" aria-label="متن نظر مالک" name="body" maxlength="8000" required placeholder="نظر، اصلاح یا تصمیم خود را اینجا بنویسید…"></textarea>' +
      '<div class="comment-actions"><button class="btn btn--primary" type="submit">ثبت نظر</button>' +
      '<span class="comment-status" data-comment-submit-status></span></div></form>'
    );
  }

  function signInNoticeHtml() {
    return (
      '<div class="comment-signin">برای دیدن یا ثبت نظرهای مالک باید با حساب مالک Vitreum وارد شده باشید. ' +
      '<a href="/" target="_blank" rel="noopener">ورود به Vitreum</a> — سپس اینجا دوباره بررسی کنید.' +
      ' <button class="btn btn--small" type="button" data-comment-retry>بررسی دوباره</button></div>'
    );
  }

  function attachCommentForm(section, itemType, itemId, reload) {
    const wrap = section.querySelector("[data-comment-form-wrap]");
    if (!wrap || wrap.dataset.ready === "1") return;
    wrap.dataset.ready = "1";
    wrap.innerHTML = commentFormHtml();
    const form = wrap.querySelector("form");
    const status = wrap.querySelector("[data-comment-submit-status]");
    const textarea = wrap.querySelector("textarea");
    const button = wrap.querySelector("button[type=submit]");
    form.addEventListener("submit", async function (event) {
      event.preventDefault();
      const value = textarea.value;
      if (!value.trim()) {
        status.className = "comment-status comment-status--error";
        status.textContent = "متن نظر خالی است؛ یک پیام بنویسید.";
        textarea.focus();
        return;
      }
      if (value.length > 8000) {
        status.className = "comment-status comment-status--error";
        status.textContent = "متن نظر بیش از حد مجاز (۸۰۰۰ نویسه) است.";
        return;
      }
      button.disabled = true;
      status.className = "comment-status";
      status.textContent = "در حال ثبت نظر…";
      try {
        const response = await fetch("/api/capability-map/comments", {
          method: "POST",
          headers: { "Content-Type": "application/json", Accept: "application/json" },
          credentials: "same-origin",
          body: JSON.stringify({ itemType: itemType, itemId: itemId, body: value }),
        });
        if (response.status === 201) {
          textarea.value = "";
          status.className = "comment-status";
          status.textContent = "نظر ثبت شد و در فهرست زمانی اضافه شد.";
          await reload();
        } else if (response.status === 401) {
          wrap.innerHTML = signInNoticeHtml();
          bindRetry(wrap, reload);
        } else {
          status.className = "comment-status comment-status--error";
          status.textContent =
            response.status === 403
              ? "ارسال از این صفحه مجاز نیست. صفحه را دوباره باز کنید و تلاش کنید."
              : "ثبت نظر انجام نشد. متن شما حفظ شده است؛ کمی بعد دوباره تلاش کنید.";
        }
      } catch {
        status.className = "comment-status comment-status--error";
        status.textContent = "ارتباط با سرور برقرار نشد. متن شما حفظ شده است؛ دوباره تلاش کنید.";
      } finally {
        button.disabled = false;
      }
    });
  }

  function bindRetry(container, reload) {
    const retry = container.querySelector("[data-comment-retry]");
    if (retry) {
      retry.addEventListener("click", function () {
        reload();
      });
    }
  }

  function mountComments(root, seq) {
    const sections = Array.from(root.querySelectorAll(".comment-section[data-comment-type]"));
    if (!sections.length) return;
    const fetchAll = sections.length > 1;
    const single = sections[0];
    const url = fetchAll
      ? "/api/capability-map/comments"
      : "/api/capability-map/comments?itemType=" +
        encodeURIComponent(single.dataset.commentType) +
        "&itemId=" +
        encodeURIComponent(single.dataset.commentId);

    async function load() {
      if (seq !== renderSeq) return;
      sections.forEach(function (section) {
        const state = section.querySelector("[data-comment-state]");
        if (state) state.textContent = "در حال بارگذاری نظرها…";
      });
      try {
        const response = await fetch(url, {
          headers: { Accept: "application/json" },
          credentials: "same-origin",
        });
        if (seq !== renderSeq) return;
        if (response.status === 401) {
          sections.forEach(function (section) {
            const state = section.querySelector("[data-comment-state]");
            const list = section.querySelector("[data-comment-list]");
            const wrap = section.querySelector("[data-comment-form-wrap]");
            if (state) state.textContent = "";
            if (list) {
              list.hidden = true;
              list.innerHTML = "";
            }
            if (wrap) {
              wrap.dataset.ready = "";
              wrap.innerHTML = signInNoticeHtml();
              bindRetry(wrap, load);
            }
          });
          return;
        }
        if (!response.ok) throw new Error("comment load failed");
        const payload = await response.json();
        if (seq !== renderSeq) return;
        const comments = Array.isArray(payload.comments) ? payload.comments : [];
        sections.forEach(function (section) {
          const type = section.dataset.commentType;
          const id = section.dataset.commentId;
          const matching = fetchAll
            ? comments.filter((c) => c.itemType === type && c.itemId === id)
            : comments;
          const state = section.querySelector("[data-comment-state]");
          const list = section.querySelector("[data-comment-list]");
          if (state) state.textContent = matching.length ? "" : "هنوز نظری ثبت نشده است؛ اولین نظر را بنویسید.";
          if (list) {
            list.hidden = true;
            list.innerHTML = "";
          }
          const wrap = section.querySelector("[data-comment-form-wrap]");
          if (wrap) {
            attachCommentForm(section, type, id, load);
            const oldList = wrap.querySelector("[data-comment-rendered-list]");
            if (oldList) oldList.remove();
            const oldSignin = wrap.querySelector(".comment-signin");
            if (oldSignin) oldSignin.remove();
            const container = document.createElement("div");
            container.dataset.commentRenderedList = "1";
            container.innerHTML = commentItemsHtml(matching);
            wrap.insertBefore(container, wrap.querySelector("form"));
          }
        });
      } catch {
        if (seq !== renderSeq) return;
        sections.forEach(function (section) {
          const state = section.querySelector("[data-comment-state]");
          if (state) {
            state.innerHTML =
              '<span class="comment-status comment-status--error">بارگذاری نظرها انجام نشد.</span> ' +
              '<button class="btn btn--small" type="button" data-comment-retry>تلاش دوباره</button>';
            bindRetry(state, load);
          }
        });
      }
    }

    load();
  }

  function nodeTag(id, classes, inner, href) {
    const tag = href ? "a" : "div";
    const hrefAttr = href ? ' href="' + esc(href) + '"' : "";
    return (
      "<" +
      tag +
      ' class="node ' +
      esc(classes) +
      '" data-node="' +
      esc(id) +
      '"' +
      hrefAttr +
      ">" +
      inner +
      "</" +
      tag +
      ">"
    );
  }

  function circuitHtml(variant, lanesHtml, edges) {
    return (
      '<div class="circuit" data-circuit data-edges="' +
      esc(JSON.stringify(edges)) +
      '">' +
      '<div class="circuit-stage circuit-stage--' +
      esc(variant) +
      '">' +
      '<svg class="circuit-wires" aria-hidden="true"></svg>' +
      lanesHtml +
      "</div></div>"
    );
  }

  function edgeLegend(items) {
    return (
      '<div class="legend" aria-label="راهنمای خطوط مدار">' +
      items
        .map(
          (item) =>
            '<span class="legend-item"><span class="legend-line legend-line--' +
            esc(item.type) +
            '"></span>' +
            esc(item.label) +
            "</span>"
        )
        .join("") +
      "</div>"
    );
  }

  function crumb(items) {
    return (
      '<nav aria-label="مسیر صفحه"><ol class="crumbs">' +
      items
        .map((item, idx) => {
          if (idx === items.length - 1) return "<li aria-current=\"page\">" + esc(item.label) + "</li>";
          return '<li><a href="' + esc(item.href) + '">' + esc(item.label) + "</a></li>";
        })
        .join("") +
      "</ol></nav>"
    );
  }

  function setTitle(parts) {
    document.title = (parts ? parts + " | " : "") + "نقشه مدار قابلیت‌ها | Vitreum × Zernio";
  }

  /* ---------------- Wiring engine ---------------- */

  function edgeGeometry(a, b, horizontal) {
    const dx = b.cx - a.cx;
    const dy = b.cy - a.cy;
    let sx;
    let sy;
    let tx;
    let ty;
    if (horizontal) {
      if (dx < 0) {
        sx = a.left - 4;
        tx = b.right + 4;
      } else {
        sx = a.right + 4;
        tx = b.left - 4;
      }
      sy = a.cy;
      ty = b.cy;
      const bend = Math.max(24, Math.min(120, Math.abs(tx - sx) * 0.45));
      const c1x = sx + (dx < 0 ? -bend : bend);
      const c2x = tx + (dx < 0 ? bend : -bend);
      return { d: "M " + sx + " " + sy + " C " + c1x + " " + sy + ", " + c2x + " " + ty + ", " + tx + " " + ty, mx: (sx + 3 * c1x + 3 * c2x + tx) / 8, my: (sy + ty) / 2 };
    }
    if (dy < 0) {
      sy = a.top - 4;
      ty = b.bottom + 4;
    } else {
      sy = a.bottom + 4;
      ty = b.top - 4;
    }
    sx = a.cx;
    tx = b.cx;
    const bend = Math.max(18, Math.min(90, Math.abs(ty - sy) * 0.45));
    const c1y = sy + (dy < 0 ? -bend : bend);
    const c2y = ty + (dy < 0 ? bend : -bend);
    return { d: "M " + sx + " " + sy + " C " + sx + " " + c1y + ", " + tx + " " + c2y + ", " + tx + " " + ty, mx: (sx + tx) / 2, my: (sy + 3 * c1y + 3 * c2y + ty) / 8 };
  }

  function wireCircuit(root) {
    const stage = root.querySelector(".circuit-stage");
    const svg = root.querySelector(".circuit-wires");
    if (!stage || !svg) return;
    let edges;
    try {
      edges = JSON.parse(root.dataset.edges || "[]");
    } catch {
      edges = [];
    }
    const stageRect = stage.getBoundingClientRect();
    if (stageRect.width < 10 || stageRect.height < 10) return;
    const laneRects = new Map();
    root.querySelectorAll(".circuit-lane").forEach((lane) => {
      laneRects.set(lane, lane.getBoundingClientRect());
    });
    const nodes = new Map();
    root.querySelectorAll("[data-node]").forEach((el) => {
      const r = el.getBoundingClientRect();
      nodes.set(el.dataset.node, {
        left: r.left - stageRect.left,
        right: r.right - stageRect.left,
        top: r.top - stageRect.top,
        bottom: r.bottom - stageRect.top,
        cx: (r.left + r.right) / 2 - stageRect.left,
        cy: (r.top + r.bottom) / 2 - stageRect.top,
        lane: el.closest(".circuit-lane"),
      });
    });
    if (!root.dataset.uid) root.dataset.uid = "circuit-" + ++wiringUid;
    const uid = root.dataset.uid;
    const colors = {
      flow: "#72d5c4",
      action: "#e0a15c",
      event: "#edc36b",
      related: "#b5a7e8",
      muted: "#7e9e9a",
    };
    const defs = Object.keys(colors)
      .map(
        (type) =>
          '<marker id="' +
          uid +
          "-arrow-" +
          type +
          '" viewBox="0 0 10 10" refX="8.5" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M 0 0 L 10 5 L 0 10 z" fill="' +
          colors[type] +
          '"/></marker>'
      )
      .join("");
    let markup = "<defs>" + defs + "</defs>";
    const showLabels = stageRect.width >= 760;
    edges.forEach((edge) => {
      const a = nodes.get(edge.from);
      const b = nodes.get(edge.to);
      if (!a || !b) return;
      const la = a.lane ? laneRects.get(a.lane) : null;
      const lb = b.lane ? laneRects.get(b.lane) : null;
      const horizontal = Boolean(a.lane && b.lane && a.lane !== b.lane && la && lb && Math.abs(la.left - lb.left) > 24);
      const geo = edgeGeometry(a, b, horizontal);
      const type = colors[edge.type] ? edge.type : "flow";
      const dashed = type === "muted" ? ' stroke-dasharray="5 6"' : "";
      const startMarker = edge.both ? ' marker-start="url(#' + uid + "-arrow-" + type + ')"' : "";
      markup +=
        '<path class="wire wire--' +
        type +
        '" d="' +
        geo.d +
        '" fill="none" stroke="' +
        colors[type] +
        '" stroke-width="1.8" stroke-linecap="round"' +
        dashed +
        startMarker +
        ' marker-end="url(#' +
        uid +
        "-arrow-" +
        type +
        ')"><title>' +
        svgEscape(edge.label || "") +
        "</title></path>";
      if (edge.label && showLabels) {
        markup +=
          '<text class="wire-label" x="' +
          geo.mx +
          '" y="' +
          geo.my +
          '" direction="rtl" text-anchor="middle" dominant-baseline="central" fill="#b7cbc7" stroke="#06181d" stroke-width="4" paint-order="stroke" font-size="10.5" font-family="Vazirmatn Arabic, Vazirmatn Latin, Tahoma, sans-serif">' +
          svgEscape(edge.label) +
          "</text>";
      }
    });
    svg.setAttribute("viewBox", "0 0 " + stageRect.width + " " + stageRect.height);
    svg.innerHTML = markup;
  }

  function scheduleWire(root) {
    if (wiringFrames.has(root)) return;
    const frame = requestAnimationFrame(function () {
      wiringFrames.delete(root);
      if (root.isConnected) wireCircuit(root);
    });
    wiringFrames.set(root, frame);
  }

  function wireAll() {
    activeObservers.splice(0).forEach((ro) => ro.disconnect());
    document.querySelectorAll(".circuit[data-circuit]").forEach((root) => {
      scheduleWire(root);
      if ("ResizeObserver" in window) {
        const stage = root.querySelector(".circuit-stage");
        if (stage) {
          const ro = new ResizeObserver(function () {
            scheduleWire(root);
          });
          ro.observe(stage);
          root.querySelectorAll("[data-node]").forEach((node) => ro.observe(node));
          activeObservers.push(ro);
        }
      }
    });
  }

  let globalWireListenersAttached = false;
  function attachGlobalWireListeners() {
    if (globalWireListenersAttached) return;
    globalWireListenersAttached = true;
    let resizeQueued = false;
    window.addEventListener("resize", function () {
      if (resizeQueued) return;
      resizeQueued = true;
      requestAnimationFrame(function () {
        resizeQueued = false;
        document.querySelectorAll(".circuit[data-circuit]").forEach(scheduleWire);
      });
    });
    document.addEventListener(
      "toggle",
      function () {
        document.querySelectorAll(".circuit[data-circuit]").forEach(scheduleWire);
      },
      true
    );
  }

  /* ---------------- Shared fragments ---------------- */

  function opCard(op) {
    const restrictionCount = op.restrictions.filter((r) => !r.fieldCount).length;
    const extra = [];
    if (op.availability !== "available") extra.push(availabilityBadge(op));
    if (restrictionCount > 0) extra.push('<span class="badge badge--restricted">محدودیت مستند</span>');
    if (op.async) extra.push('<span class="badge">ناهمگام / Job</span>');
    return (
      '<a class="op-card" href="#/op/' +
      encodeURIComponent(op.id) +
      '">' +
      '<div class="op-card__head">' +
      methodBadge(op.method) +
      "<h3><span class=\"mono\">" +
      esc(op.id) +
      "</span></h3></div>" +
      '<span class="op-card__path">' +
      esc(op.path) +
      "</span>" +
      mechanismBadges(op.mechanisms) +
      '<div class="op-card__meta">' +
      '<span class="badge">' +
      esc(areaLabelSafe(op.area)) +
      "</span>" +
      effectBadge(op.effect) +
      roleBadge(op.runtimeRole) +
      extra.join("") +
      "</div>" +
      "<p>" +
      esc(op.purposeFa) +
      "</p></a>"
    );
  }

  function areaLabelSafe(areaId) {
    return (AREA_BY_ID[areaId] || {}).labelFa || areaId;
  }

  function renderFieldRow(field) {
    const restriction = field.restrictionKind ? RESTRICTION_KINDS[field.restrictionKind] : null;
    const badges = [];
    if (field.required === true) badges.push('<span class="badge">الزامی</span>');
    if (field.required === false) badges.push('<span class="badge">اختیاری</span>');
    if (field.restricted && restriction) badges.push('<span class="badge badge--restricted">' + esc(restriction.labelFa) + "</span>");
    if (field.nestedRestrictedCount) badges.push('<span class="badge badge--restricted">' + faNumber(field.nestedRestrictedCount) + " زیرفیلد محدود</span>");
    const typeText = field.type ? String(field.type) : field.schemaSummary || "";
    const schemaExtra = field.schemaSummary && field.schemaSummary !== "—" && field.schemaSummary !== typeText ? field.schemaSummary : "";
    const nested = Array.isArray(field.nested) && field.nested.length
      ? '<details><summary>جزئیات زیرفیلدها (' +
        faNumber(field.nested.length) +
        (field.nestedTruncated ? " از " + faNumber(field.nested.length + field.nestedTruncated) : "") +
        ')</summary><ul class="nested-list">' +
        field.nested
          .map((n) => {
            const nr = n.restrictionKind ? RESTRICTION_KINDS[n.restrictionKind] : null;
            return (
              '<li class="' +
              (n.restricted ? "restricted" : "") +
              '"><span class="field-name">' +
              esc(n.path) +
              '</span> <span class="field-type">' +
              esc(n.type || n.schemaSummary || "") +
              "</span>" +
              (n.schemaSummary && n.schemaSummary !== n.type ? ' <span class="kind-label">' + esc(n.schemaSummary) + "</span>" : "") +
              (nr ? ' <span class="badge badge--restricted">' + esc(nr.labelFa) + "</span>" : "") +
              (n.descriptionEn ? '<p class="field-desc en">' + esc(n.descriptionEn) + "</p>" : "") +
              "</li>"
            );
          })
          .join("") +
        "</ul></details>"
      : "";
    return (
      '<div class="field-row ' +
      (field.restricted ? "field-row--restricted" : "") +
      '">' +
      '<div class="field-row__head"><span class="field-name">' +
      esc(field.name) +
      '</span><span class="kind-label">' +
      esc(KIND_LABELS[field.kind] || field.kind) +
      "</span>" +
      badges.join("") +
      (typeText ? '<span class="field-type">' + esc(typeText) + "</span>" : "") +
      "</div>" +
      (schemaExtra ? '<span class="kind-label">' + esc(schemaExtra) + "</span>" : "") +
      (field.descriptionEn ? '<p class="field-desc en">' + esc(field.descriptionEn) + "</p>" : "") +
      (field.restricted && restriction ? '<p class="field-desc">' + esc(restriction.noteFa) + "</p>" : "") +
      nested +
      "</div>"
    );
  }

  function inputSectionHtml(op) {
    const inputs = op.inputs || { fields: [] };
    const fields = inputs.fields || [];
    const pieces = [];
    if (inputs.requestType) {
      pieces.push('<p class="small muted">نوع بدنه درخواست: <code>' + esc(inputs.requestType) + "</code></p>");
    }
    if (!fields.length) {
      pieces.push('<div class="notice">برای این عملیات ورودی اختصاصی در قرارداد فهرست نشده است؛ زمینه فراخوانی از مسیر، نقش عملیات و زمینه حساب تعیین می‌شود.</div>');
      return pieces.join("");
    }
    const kinds = ["path", "query", "header", "body"];
    kinds.forEach((kind) => {
      const group = fields.filter((f) => f.kind === kind);
      if (!group.length) return;
      pieces.push(
        '<h3 class="small" style="margin:12px 0 6px">' +
          esc(KIND_LABELS[kind] || kind) +
          ' <span class="dim">(' +
          faNumber(group.length) +
          ")</span></h3>" +
          '<div class="field-table">' +
          group.map(renderFieldRow).join("") +
          "</div>"
      );
    });
    const restricted = inputs.restrictedFieldSummary;
    if (restricted && restricted.count) {
      pieces.push(
        '<details class="detail-block"><summary>فیلدهای محدود یا خارج از دامنه مستقیم Instagram (' +
          faNumber(restricted.count) +
          ")</summary>" +
          '<div class="field-table">' +
          restricted.fields
            .map(
              (f) =>
                '<div class="field-row field-row--restricted"><div class="field-row__head"><span class="field-name">' +
                esc(f.field) +
                '</span><span class="badge badge--restricted">' +
                esc(f.labelFa) +
                '</span></div><p class="field-desc">' +
                esc(f.noteFa) +
                "</p>" +
                (f.descriptionEn ? '<p class="field-desc en">' + esc(f.descriptionEn) + "</p>" : "") +
                "</div>"
            )
            .join("") +
          "</div>" +
          (restricted.truncated ? '<p class="small muted">و ' + faNumber(restricted.truncated) + " فیلد دیگر در قرارداد محدود علامت خورده است.</p>" : "") +
          "</details>"
      );
    }
    return pieces.join("");
  }

  function outputFieldsTable(fields, emptyText) {
    if (!fields || !fields.length) {
      return '<div class="notice">' + esc(emptyText) + "</div>";
    }
    return (
      '<div class="field-table">' +
      fields
        .map(
          (f) =>
            '<div class="field-row"><div class="field-row__head"><span class="field-name">' +
            esc(f.name) +
            "</span>" +
            (f.required ? '<span class="badge">الزامی</span>' : "") +
            '<span class="field-type">' +
            esc(f.type || "—") +
            "</span></div></div>"
        )
        .join("") +
      "</div>"
    );
  }

  function outputSectionHtml(op) {
    const out = op.outputs || {};
    const pieces = [];
    pieces.push(
      '<p class="small muted">پاسخ: <code>' +
        esc(out.responseType || "—") +
        "</code>" +
        (out.itemType && out.itemType !== out.responseType ? ' · آیتم: <code>' + esc(out.itemType) + "</code>" : "") +
        "</p>"
    );
    if (out.responseSchemaRef) {
      pieces.push('<p class="small dim">مرجع قرارداد: <code>' + esc(out.responseSchemaRef) + "</code>" + (out.itemSchemaRef ? ' · <code>' + esc(out.itemSchemaRef) + "</code>" : "") + "</p>");
    }
    pieces.push("<h3 class=\"small\" style=\"margin:12px 0 6px\">پوسته پاسخ</h3>");
    pieces.push(outputFieldsTable(out.responseFields || [], "فیلدهای سطح‌بالای پوسته پاسخ در منابع این نقشه فهرست نشده‌اند؛ نوع تایپ‌شده قرارداد مرجع است."));
    if (out.itemType && out.itemType !== out.responseType) {
      pieces.push("<h3 class=\"small\" style=\"margin:14px 0 6px\">آیتم‌های پاسخ</h3>");
      pieces.push(outputFieldsTable(out.itemFields || [], "فیلدهای آیتم در منابع این نقشه فهرست نشده‌اند؛ نوع تایپ‌شده قرارداد مرجع است."));
    }
    return pieces.join("");
  }

  function restrictionsHtml(restrictions) {
    const items = restrictions || [];
    if (!items.length) {
      return '<div class="notice">در منابع قرارداد پین‌شده محدودیت مستندی برای این عملیات ثبت نشده است. این وضعیت به معنای تضمین پذیرش زنده در ارائه‌دهنده نیست.</div>';
    }
    return items
      .map(
        (r) =>
          '<div class="restriction-card"><p>' +
          esc(r.fa) +
          "</p>" +
          (r.en ? '<p class="en-block">' + esc(r.en) + "</p>" : "") +
          '<p class="basis">مبنا: ' +
          esc(r.basis || "قرارداد پین‌شده") +
          (r.fieldCount ? " · " + faNumber(r.fieldCount) + " فیلد محدود" : "") +
          "</p></div>"
      )
      .join("");
  }

  function openQuestionsHtml(op) {
    const questions = op.openQuestions || [];
    return (
      '<ul class="clean">' +
      questions.map((q) => "<li>" + esc(q) + "</li>").join("") +
      "</ul>"
    );
  }

  function eventDetailsHtml(ev, compact) {
    const audit = ev.audit || {};
    return (
      '<div class="panel">' +
      '<details' +
      (compact ? "" : " open") +
      '><summary><span class="badge badge--event">رویداد دریافتی</span> <span class="mono">' +
      esc(ev.id) +
      "</span> — " +
      esc(ev.labelFa) +
      ' <span class="mechanism mechanism--received_event">' +
      esc(((D.mechanisms || {}).received_event || {}).labelFa || "Received Event") +
      "</span></summary>" +
      '<p class="small muted">خلاصه قرارداد: <span class="ltr-inline">' +
      esc(ev.summaryEn || "—") +
      "</span></p>" +
      '<p class="small">بار داده: <code>' +
      esc(ev.payloadSchema || "—") +
      "</code></p>" +
      (ev.noteFa ? '<p class="small">' + esc(ev.noteFa) + "</p>" : "") +
      '<p class="small dim">مبنا: ' +
      esc(ev.basisFa) +
      (ev.manifestArea && ev.manifestArea !== ev.area ? " · گروه اصلی در manifest رویداد: " + esc(ev.manifestArea) : "") +
      "</p>" +
      (audit.summaryFa ? '<div class="notice small">' + esc(audit.summaryFa) + "</div>" : "") +
      '<div class="chips">' +
      (ev.interactionIds || [])
        .map((id) => {
          const inter = INTERACTION_BY_ID[id];
          return inter ? '<span class="chip">' + esc(inter.labelFa) + "</span>" : "";
        })
        .join("") +
      '<a class="chip" href="#/lineage?concept=webhookEvent">مدل داده رویداد</a>' +
      "</div>" +
      '<div class="event-back-row"><a class="btn btn--small btn--primary" href="#/event/' +
      encodeURIComponent(ev.id) +
      '">صفحه کامل رویداد، اطلاعات و بازبینی وب‌هوک</a></div>' +
      "</details></div>"
    );
  }

  /* ---------------- Master ---------------- */

  function renderMaster() {
    setTitle("مدار کل");
    const providerOps = D.operations.filter((o) => o.runtimeRole === "provider_operator");
    const providerAreas = [...new Set(providerOps.map((o) => o.area))];
    const explicitOps = D.operations.filter((o) => o.invocation === "explicit");
    const familyIds = Object.keys(D.families);
    const explicitFamilies = familyIds.filter((key) =>
      D.operations.some((o) => o.invocation === "explicit" && D.families[key].areas.includes(o.area))
    );
    const operatorFamilies = familyIds.filter((key) =>
      D.operations.some((o) => o.invocation === "operator" && D.families[key].areas.includes(o.area))
    );
    const concepts = D.concepts;

    const readInteractionIds = [
      "account_status", "account_eligibility", "inbox_view", "inbox_search", "comment_view",
      "mention_handling", "analytics_view", "post_insights", "external_posts_sync",
      "provider_automation_templates", "operator_billing_usage", "async_job_tracking",
    ].filter((id) => INTERACTION_BY_ID[id]);
    const actionInteractionIds = [
      "reply_dispatch", "comment_moderation", "message_controls", "post_like", "publish_compose",
      "publish_recovery", "approval_flow", "queue_planning", "post_controls", "media_prepare",
      "media_upload", "tracking_windows", "collaboration_handling",
    ].filter((id) => INTERACTION_BY_ID[id]);
    const operateInteractionIds = [
      "connection_lifecycle", "operator_connection_setup", "profile_admin", "business_admin",
      "message_maintenance", "webhook_ops", "operator_delivery_debug", "automation_ops",
      "lead_form_ops", "ads_report",
    ].filter((id) => INTERACTION_BY_ID[id]);

    function interactionNode(id, title, ids, sub) {
      return nodeTag(
        id,
        "node--interaction",
        '<div class="node-title">' +
          esc(title) +
          ' <span class="badge">' +
          faNumber(ids.length) +
          "</span></div>" +
          '<p class="node-sub">' +
          esc(sub) +
          "</p>" +
          '<div class="node-meta">' +
          ids
            .slice(0, 4)
            .map((iid) => '<span class="chip">' + esc(INTERACTION_BY_ID[iid].labelFa) + "</span>")
            .join("") +
          (ids.length > 4 ? '<span class="chip">+' + faNumber(ids.length - 4) + " گزینه دیگر</span>" : "") +
          "</div>" +
          '<details class="node-details"><summary>فهرست کامل تعامل‌های ممکن</summary><p>' +
          esc(ids.map((iid) => INTERACTION_BY_ID[iid].labelFa).join("، ")) +
          "</p></details>"
      );
    }

    const triggerLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">سطح Instagram، رویداد و فرمان</p>' +
      nodeTag(
        "m-trigger-events",
        "node--trigger node--event-source",
        '<div class="node-title">رویداد ورودی وب‌هوک <span class="badge badge--event">ورودی</span></div>' +
          '<p class="node-sub">' +
          faNumber(D.meta.typedEventCount) +
          " رویداد تایپ‌شده در Registry؛ رویدادها وضعیت یا رخداد را می‌آورند و به‌خودی‌خود فرمان اجرای عملیات نیستند.</p>" +
          '<div class="node-meta"><a class="badge" href="#/lineage?concept=webhookEvent">مدل داده رویداد</a><a class="badge" href="#/lineage">مفاهیم داده</a></div>'
      ) +
      nodeTag(
        "m-trigger-explicit",
        "node--trigger",
        '<div class="node-title">فراخوانی صریح Vitreum</div>' +
          '<p class="node-sub">' +
          faNumber(explicitOps.length) +
          " عملیات هسته یا اختیاری با فراخوانی صریح در " +
          faNumber(D.meta.areaCount) +
          " گروه؛ هر عملیات با ورودی تایپ‌شده، اثر مشخص و نقش قراردادی خود فراخوانی می‌شود.</p>" +
          '<div class="node-meta"><span class="badge">فرمان</span><a class="badge" href="#/ops">مرور همه عملیات</a></div>'
      ) +
      nodeTag(
        "m-trigger-operator",
        "node--trigger",
        '<div class="node-title">ابزار مدیریتی / اپراتوری</div>' +
          '<p class="node-sub">' +
          faNumber(providerOps.length) +
          " عملیات با نقش قراردادی provider_operator در گروه‌های " +
          esc(providerAreas.map(areaLabelSafe).join("، ")) +
          ".</p>" +
          '<div class="node-meta"><span class="badge badge--operator">مدیریت ارائه‌دهنده</span><a class="badge" href="#/ops?role=provider_operator">مرور این عملیات</a></div>'
      ) +
      "</div>";

    const familyLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">عملیات Zernio بر پایه manifest</p>' +
      familyIds
        .map((key) => {
          const fam = D.families[key];
          const familyInteractionIds = [];
          fam.areas.forEach((a) => {
            (D.areas[a].interactionIds || []).forEach((iid) => {
              if (!familyInteractionIds.includes(iid) && INTERACTION_BY_ID[iid]) familyInteractionIds.push(iid);
            });
          });
          return nodeTag(
            "m-family-" + key,
            "node--op family-node",
            '<div class="node-title"><span>' +
              esc(fam.labelFa) +
              '</span><span class="badge">' +
              faNumber(fam.operationCount) +
              "</span></div>" +
              '<p class="node-sub">' +
              esc(fam.summaryFa) +
              "</p>" +
              '<div class="family-areas">' +
              fam.areas
                .map(
                  (a) =>
                    '<a class="area-link" href="#/section/' +
                    encodeURIComponent(a) +
                    '"><span>' +
                    esc(D.areas[a].labelFa) +
                    '</span><span class="count">' +
                    faNumber(D.areas[a].operationCount) +
                    "</span></a>"
                )
                .join("") +
              "</div>" +
              '<details class="node-details"><summary>تعامل‌های ممکن این خانواده</summary><p>' +
              esc(familyInteractionIds.map((iid) => INTERACTION_BY_ID[iid].labelFa).join("، ")) +
              "</p></details>"
          );
        })
        .join("") +
      "</div>";

    const dataLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">داده تایپ‌شده و مبدأ</p>' +
      nodeTag(
        "m-data-output",
        "node--data",
        '<div class="node-title">داده خروجی تایپ‌شده</div>' +
          '<p class="node-sub">مدل‌های پاسخ و آیتم قرارداد Zernio؛ داده خام ارائه‌دهنده از مرز تایپ‌شده عبور نمی‌کند.</p>' +
          '<div class="node-meta"><span class="badge">پاسخ / آیتم</span><a class="badge" href="#/lineage">مفاهیم و مبدأ</a></div>'
      ) +
      nodeTag(
        "m-data-events",
        "node--data node--event-source",
        '<div class="node-title">بار داده رویداد</div>' +
          '<p class="node-sub">' +
          faNumber(D.meta.typedEventCount) +
          " قرارداد WebhookPayload برای رویدادهای تایپ‌شده؛ رویدادهای بدون نگاشت تایپ‌شده جزء قابلیت‌های این نقشه نیستند.</p>" +
          '<div class="node-meta"><a class="badge" href="#/lineage?concept=webhookEvent">Webhook contract</a></div>'
      ) +
      nodeTag(
        "m-data-concepts",
        "node--data",
        '<div class="node-title">مفاهیم مشترک داده</div>' +
          '<p class="node-sub">یک تعریف واحد برای هویت حساب، گفتگو، پیام، پست، نظر، منشن، رسانه، رویداد و Job.</p>' +
          '<div class="chips">' +
          concepts
            .slice(0, 11)
            .map((c) => conceptChip(c.id))
            .join("") +
          "</div>"
      ) +
      "</div>";

    const interactionLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">تعامل ممکن Vitreum</p>' +
      interactionNode("m-int-observe", "مشاهده و خواندن", readInteractionIds, "مشاهده وضعیت، گفتگو، نظر، منشن، محتوا و متریک‌ها. رفتار محصول انتخاب نشده است.") +
      interactionNode("m-int-act", "کنش بیرونی", actionInteractionIds, "پاسخ، انتشار، تعامل و کنترل محتوا. هر مسیر فقط گزینه ممکن قراردادی است.") +
      interactionNode("m-int-operate", "مدیریت وضعیت و زیرساخت", operateInteractionIds, "اتصال، صف و زیرساخت، خودکارسازی، وب‌هوک و صورت‌حساب؛ بخشی از آن‌ها نقش اپراتوری دارند.") +
      nodeTag(
        "m-int-open",
        "node--interaction",
        '<div class="node-title">تصمیم‌های باز محصول</div>' +
          '<p class="node-sub">' +
          faNumber(D.decisions.length) +
          " پرسش محصولی که قرارداد پاسخ آن‌ها را تعیین نمی‌کند و برای فاز بعد باید توسط مالک انتخاب شوند.</p>" +
          '<div class="node-meta"><a class="badge" href="#/decisions">مشاهده پرسش‌های باز</a></div>'
      ) +
      "</div>";

    const resultLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">نتیجه یا کنش بیرونی</p>' +
      nodeTag(
        "m-res-data",
        "node--result",
        '<div class="node-title">داده یا وضعیت برای Vitreum</div>' +
          '<p class="node-sub">نتیجه خوانش یا رسید عملیات برای نمایش، پردازش یا تصمیم بعدی در Vitreum.</p>'
      ) +
      nodeTag(
        "m-res-action",
        "node--result node--effect",
        '<div class="node-title">کنش یا تغییر بیرونی</div>' +
          '<p class="node-sub">ارسال پیام/پاسخ، تغییر محتوا یا تغییر وضعیت سمت Zernio/Instagram در عملیات کنشی، تغییردهنده یا مدیریتی.</p>'
      ) +
      nodeTag(
        "m-res-event",
        "node--result node--event-source",
        '<div class="node-title">به‌روزرسانی وضعیت از رویداد</div>' +
          '<p class="node-sub">نتیجه مصرف رویداد ورودی؛ به‌روزرسانی وضعیت یا شروع بررسی، نه فرمان خودکار برای نوشتن.</p>'
      ) +
      "</div>";

    const edges = [
      { from: "m-trigger-events", to: "m-data-events", type: "event" },
      { from: "m-data-events", to: "m-int-observe", type: "event" },
      ...explicitFamilies.map((key) => ({ from: "m-trigger-explicit", to: "m-family-" + key, type: "flow" })),
      ...operatorFamilies.map((key) => ({ from: "m-trigger-operator", to: "m-family-" + key, type: "flow" })),
      ...familyIds.map((key) => ({ from: "m-family-" + key, to: "m-data-output", type: "flow" })),
      ...familyIds.map((key) => ({ from: "m-family-" + key, to: "m-res-action", type: "action" })),
      { from: "m-data-output", to: "m-int-observe", type: "flow" },
      { from: "m-data-output", to: "m-int-act", type: "flow" },
      { from: "m-data-output", to: "m-int-operate", type: "flow" },
      { from: "m-int-observe", to: "m-res-data", type: "flow" },
      { from: "m-int-observe", to: "m-res-event", type: "event" },
      { from: "m-int-act", to: "m-res-action", type: "action" },
      { from: "m-int-operate", to: "m-res-action", type: "action" },
    ];

    const legend = edgeLegend([
      { type: "flow", label: "فرمان / داده تایپ‌شده / نتیجه خواندنی" },
      { type: "action", label: "کنش یا تغییر وضعیت بیرونی (در عملیات غیرخواندنی)" },
      { type: "event", label: "ورود یا مصرف رویداد وب‌هوک" },
    ]);

    const notes =
      '<div class="master-notes">' +
      '<div class="panel"><h2>مدل واحد قابلیت و رابطه</h2><p class="small muted">همه بخش‌ها و مدارهای عملیات از همین مدل و همین شناسه‌های واحد ساخته می‌شوند. مدل، جریان خطی واحد نیست؛ مسیرهای خواندن، رویداد، کنش و مدیریت از هم جدا می‌مانند.</p>' +
      '<ol class="model-strip">' +
      '<li class="model-step"><strong>۱. سطح Instagram: رخداد، رویداد یا فرمان</strong><span>رویداد وب‌هوک از بیرون می‌آید؛ فرمان عملیات را Vitreum با ورودی تایپ‌شده صریحاً فراخوانی می‌کند؛ نقش provider_operator ابزار مدیریتی/اپراتوری را جدا می‌کند.</span></li>' +
      '<li class="model-step"><strong>۲. عملیات Zernio</strong><span>هر عملیات یک شناسه یکتا، مسیر، نوع اثر (خوانش، کنش بیرونی، تغییر وضعیت، مدیریت) و نقش قراردادی دارد.</span></li>' +
      '<li class="model-step"><strong>۳. داده تایپ‌شده</strong><span>ورودی‌ها از مسیر/پرس‌وجو/سرآیند/بدنه تایپ‌شده و خروجی‌ها از مدل‌های پاسخ و آیتم می‌آیند؛ رویدادها بار داده تایپ‌شده مستقل دارند.</span></li>' +
      '<li class="model-step"><strong>۴. تعامل ممکن Vitreum</strong><span>گزینه‌های ممکن بر پایه قرارداد؛ هیچ‌کدام به‌معنای انتخاب رفتار محصول نیست. انتخاب‌ها در پرسش‌های باز آمده‌اند.</span></li>' +
      '<li class="model-step"><strong>۵. روابط عملیاتی</strong><span>رابطه‌ها فقط از مسیر قرارداد، شناسه مشترک، قرارداد Job یا ادامه مستند آپلود مشتق می‌شوند و هر رابطه مبنا و جهت دارد.</span></li>' +
      '<li class="model-step"><strong>۶. نتیجه یا کنش بیرونی</strong><span>نتیجه خواندنی/رسید برای Vitreum یا کنش/تغییر وضعیت در سمت ارائه‌دهنده. رویداد نیز می‌تواند وضعیت را به‌روزرسانی کند.</span></li>' +
      "</ol></div>" +
      '<div class="panel"><h2>قواعد خواندن نقشه</h2><ul class="clean">' +
      "<li>جهت پیکان‌ها معنای رابطه را نشان می‌دهد؛ خطوط هم‌خانواده مسیر یا شناسه مشترک جهت «هر دو» دارند.</li>" +
      "<li>نمودار هر بخش، عملیات را بر اساس اثر گروه‌بندی می‌کند و هر کارت عملیات به مدار فردی همان عملیات می‌رود.</li>" +
      "<li>در مدار عملیات، تعامل ممکن و نتیجه از هم جدا نمایش داده می‌شوند؛ عملیات خواندنی اثر بیرونی ندارد.</li>" +
      "<li>وضعیت اجرا، آزمون یا استقرار در مدارهای منطقی نمایش داده نمی‌شود؛ محدودیت‌ها فقط محدودیت مستند قرارداد هستند.</li>" +
      "<li>رویدادها محرک مستقیم عملیات نوشتنی نیستند؛ برای دیدن شرایط، اطلاعات لازم و بازبینی پوشش هر رویداد صفحه کامل همان رویداد را باز کنید.</li>" +
      "</ul>" +
      '<div class="btn-row"><a class="btn btn--primary" href="#/sections">ورود به بخش‌ها</a><a class="btn" href="#/ops">مرور ' + faNumber(D.meta.operationCount) + ' عملیات</a><a class="btn" href="#/lineage">داده و مبدأ</a><a class="btn" href="#/decisions">پرسش‌های باز</a></div>' +
      "</div>" +
      '<div class="panel"><h2>بازبینی پوشش وب‌هوک (فقط خواندنی)</h2>' +
      '<p class="small muted">' + esc((D.webhookAudit || {}).noteFa || "") + "</p>" +
      '<p class="small">' +
      faNumber((D.webhookAudit || {}).eventCount || 0) +
      " رویداد تایپ‌شده بررسی شد؛ " +
      faNumber((D.webhookAudit || {}).gapCount || 0) +
      " رویداد دست‌کم یک شکاف ذخیره‌سازی/مسیریابی یا رفتار محصول دارد و " +
      faNumber((D.webhookAudit || {}).receiverOnlyCount || 0) +
      " رویداد فقط دریافت می‌شود یا پردازش مؤثر ندارد.</p>" +
      '<details class="detail-block"><summary>رویدادهای دارای شکاف در بازبینی فعلی (' +
      faNumber(((D.webhookAudit || {}).gapEventIds || []).length) +
      ")</summary>" +
      '<div class="behavior-ops">' +
      ((D.webhookAudit || {}).gapEventIds || [])
        .map((id) => {
          const ev = D.eventsById[id];
          return ev
            ? '<a class="badge badge--event" href="#/event/' + encodeURIComponent(id) + '">' + esc(id) + "</a>"
            : "";
        })
        .join("") +
      "</div></details></div>" +
      "</div>";

    const sourceNote =
      '<details class="panel detail-block"><summary>درباره داده و مبنای این نقشه</summary>' +
      '<p class="small muted">' +
      esc(D.meta.scopeFa) +
      " دامنه شامل " +
      faNumber(D.meta.operationCount) +
      " عملیات Instagram در manifest پین‌شده است؛ " +
      faNumber(D.meta.excludedOperationCount) +
      " عملیات خارج از این دامنه در نقشه نیامده‌اند و " +
      faNumber(D.meta.typedEventCount) +
      " رویداد تایپ‌شده وب‌هوک پوشش داده شده است.</p>" +
      '<p class="small muted">مرجع OpenAPI: <code>' +
      esc((D.meta.openapi || {}).apiVersion || "—") +
      "</code> · server: <code>" +
      esc((D.meta.openapi || {}).server || "—") +
      "</code> · sha256: <code>" +
      esc((D.meta.openapi || {}).sha256 || "—") +
      "</code></p>" +
      '<p class="small dim">منابع: ' +
      D.meta.sources.map((s) => "<code>" + esc(s) + "</code>").join(" · ") +
      "</p></details>";

    viewRoot.innerHTML =
      crumb([{ label: "مدار کل" }]) +
      '<header class="page-head"><h1>مدار کل قابلیت‌ها و تعامل‌های Vitreum × Zernio</h1>' +
      '<p class="lede">یک مدل واحد از آنچه قرارداد فعلی Zernio به Vitreum می‌دهد: از سطح Instagram و رویداد/فرمان، به عملیات Zernio، داده تایپ‌شده، تعامل‌های ممکن، روابط مستند و در نهایت نتیجه یا کنش بیرونی. این نقشه فقط قرارداد را نشان می‌دهد و رفتار محصول را انتخاب نمی‌کند.</p>' +
      '<div class="stat-strip">' +
      '<div class="stat"><strong>' + faNumber(D.meta.operationCount) + "</strong><span>عملیات در دامنه Instagram</span></div>" +
      '<div class="stat"><strong>' + faNumber(D.meta.areaCount) + "</strong><span>گروه قابلیت</span></div>" +
      '<div class="stat"><strong>' + faNumber(D.meta.typedEventCount) + "</strong><span>رویداد تایپ‌شده وب‌هوک</span></div>" +
      '<div class="stat"><strong>' + faNumber(D.concepts.length) + "</strong><span>مفهوم مشترک داده</span></div>" +
      "</div></header>" +
      '<section aria-label="مدار کل">' +
      circuitHtml("master", triggerLane + familyLane + dataLane + interactionLane + resultLane, edges) +
      legend +
      "</section>" +
      notes +
      sourceNote;
  }

  /* ---------------- Sections index ---------------- */

  function renderSections() {
    setTitle("بخش‌ها");
    const cards = D.areaOrder
      .map((areaId) => {
        const area = AREA_BY_ID[areaId];
        return (
          '<a class="area-card" href="#/section/' +
          encodeURIComponent(areaId) +
          '">' +
          '<div class="area-card__head"><span class="badge">' +
          esc(D.families[area.family].labelFa) +
          "</span><h3>" +
          esc(area.labelFa) +
          '</h3><span class="mono small dim">' +
          esc(areaId) +
          "</span></div>" +
          "<p>" +
          esc(area.summaryFa) +
          "</p>" +
          mechanismBadges(area.mechanisms) +
          '<div class="op-card__meta"><span class="badge">' +
          faNumber(area.operationCount) +
          ' عملیات</span><span class="badge badge--event">' +
          faNumber(area.eventIds.length) +
          ' رویداد</span><span class="badge">' +
          faNumber(area.interactionIds.length) +
          " تعامل ممکن</span></div></a>"
        );
      })
      .join("");
    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "بخش‌ها" }]) +
      '<header class="page-head"><h1>بخش‌های قابلیت</h1><p class="lede">هر بخش یک گروه واقعی از manifest عملیات Instagram است. مدار هر بخش نشان می‌دهد چه چیزی از رویداد یا فرمان می‌آید، کدام عملیات دخیل‌اند، چه داده تایپ‌شده‌ای وجود دارد و چه تعامل‌ها و نتیجه‌هایی ممکن است.</p></header>' +
      '<div class="area-grid">' +
      cards +
      "</div>" +
      '<div class="btn-row"><a class="btn btn--primary" href="#/master">بازگشت به مدار کل</a><a class="btn" href="#/ops">همه عملیات</a></div>';
  }

  /* ---------------- Section circuit ---------------- */

  function sectionOpsGroups(ops) {
    return EFFECT_ORDER.map((effect) => ({
      effect: effect,
      ops: ops.filter((o) => o.effect === effect),
    })).filter((g) => g.ops.length);
  }

  function renderSection(areaId) {
    const area = AREA_BY_ID[areaId];
    if (!area) {
      renderNotFound("بخش موردنظر در نقشه پیدا نشد.");
      return;
    }
    setTitle(area.labelFa);
    const ops = area.operationIds.map((id) => OP_BY_ID[id]).filter(Boolean);
    const areaEvents = area.eventIds.map((id) => D.eventsById[id]).filter(Boolean);
    const groups = sectionOpsGroups(ops);
    const explicitCount = ops.filter((o) => o.invocation === "explicit").length;
    const operatorCount = ops.filter((o) => o.invocation === "operator").length;
    const uniqueResponseTypes = [...new Set(ops.flatMap((o) => [o.outputs.responseType, o.outputs.itemType].filter(Boolean)))];
    const uniqueEventSchemas = [...new Set(areaEvents.map((e) => e.payloadSchema).filter(Boolean))];
    const conceptIds = [...new Set(ops.flatMap((o) => o.concepts || []))];
    const usedInteractions = [];
    ops.forEach((o) => (o.interactions || []).forEach((iid) => {
      if (!usedInteractions.includes(iid)) usedInteractions.push(iid);
    }));
    if (areaEvents.length && !usedInteractions.includes("event_observation")) usedInteractions.unshift("event_observation");
    const readInts = usedInteractions.filter((iid) => (INTERACTION_BY_ID[iid] || {}).channel === "read");
    const actionInts = usedInteractions.filter((iid) => (INTERACTION_BY_ID[iid] || {}).channel === "action");
    const hasEventInt = usedInteractions.includes("event_observation") || areaEvents.length > 0;
    const effectiveActionOps = ops.filter((o) => o.effect !== "read" && o.availability !== "blocked");

    let triggerLane = '<div class="circuit-lane"><p class="lane-title">محرک و ورودی این گروه</p>';
    if (areaEvents.length) {
      triggerLane += nodeTag(
        "s-trigger-events",
        "node--trigger node--event-source",
        '<div class="node-title">رویدادهای ورودی این گروه <span class="badge badge--event">' +
          faNumber(areaEvents.length) +
          "</span></div>" +
          '<p class="node-sub">رویدادهای تایپ‌شده Registry برای همین گروه؛ ورودی مستقل از فراخوانی عملیات.</p>' +
          '<div class="chips">' +
          areaEvents
            .slice(0, 4)
            .map((e) => '<span class="chip mono">' + esc(e.id) + "</span>")
            .join("") +
          (areaEvents.length > 4 ? '<span class="chip">+' + faNumber(areaEvents.length - 4) + "</span>" : "") +
          "</div>"
      );
    }
    if (explicitCount) {
      triggerLane += nodeTag(
        "s-trigger-explicit",
        "node--trigger",
        '<div class="node-title">فراخوانی صریح Vitreum <span class="badge">' +
          faNumber(explicitCount) +
          " عملیات</span></div>" +
          '<p class="node-sub">عملیات هسته یا اختیاری این گروه که با ورودی تایپ‌شده و زمینه حساب/پروفایل فراخوانی می‌شوند.</p>'
      );
    }
    if (operatorCount) {
      triggerLane += nodeTag(
        "s-trigger-operator",
        "node--trigger",
        '<div class="node-title">ابزار مدیریتی / اپراتوری <span class="badge badge--operator">' +
          faNumber(operatorCount) +
          " عملیات</span></div>" +
          '<p class="node-sub">عملیات با نقش قراردادی provider_operator برای مدیریت یا دید اپراتوری سمت Zernio.</p>'
      );
    }
    triggerLane += "</div>";

    let opsLane = '<div class="circuit-lane"><p class="lane-title">عملیات این گروه</p>';
    groups.forEach((group) => {
      const meta = D.effects[group.effect];
      opsLane += nodeTag(
        "s-ops-" + group.effect,
        "node--op",
        '<div class="node-title"><span>' +
          esc(meta.labelFa) +
          '</span><span class="badge">' +
          faNumber(group.ops.length) +
          "</span></div>" +
          '<p class="node-sub">' +
          esc(meta.shortFa) +
          "</p>" +
          '<div class="node-op-list">' +
          group.ops.map((o) => opLink(o.id)).join("") +
          "</div>"
      );
    });
    opsLane += "</div>";

    let dataLane = '<div class="circuit-lane"><p class="lane-title">داده تایپ‌شده و اثر</p>';
    dataLane += nodeTag(
      "s-data-output",
      "node--data",
      '<div class="node-title">خروجی‌های تایپ‌شده <span class="badge">' +
        faNumber(uniqueResponseTypes.length) +
        "</span></div>" +
        '<p class="node-sub">مدل‌های پاسخ و آیتم قرارداد برای عملیات این گروه.</p>' +
        '<div class="chips">' +
        uniqueResponseTypes
          .slice(0, 3)
          .map((t) => '<span class="chip mono">' + esc(t) + "</span>")
          .join("") +
        (uniqueResponseTypes.length > 3 ? '<span class="chip">+' + faNumber(uniqueResponseTypes.length - 3) + "</span>" : "") +
        "</div>" +
        '<details class="node-details"><summary>همه مدل‌های خروجی</summary><p class="ltr-inline">' +
        esc(uniqueResponseTypes.join(" · ")) +
        "</p></details>"
    );
    if (areaEvents.length) {
      dataLane += nodeTag(
        "s-data-event",
        "node--data node--event-source",
        '<div class="node-title">بار داده رویداد <span class="badge badge--event">' +
          faNumber(areaEvents.length) +
          "</span></div>" +
          '<p class="node-sub">قراردادهای WebhookPayload برای رویدادهای این گروه.</p>' +
          '<div class="chips">' +
          uniqueEventSchemas
            .slice(0, 2)
            .map((s) => '<span class="chip mono">' + esc(s.replace("#/components/schemas/", "")) + "</span>")
            .join("") +
          (uniqueEventSchemas.length > 2 ? '<span class="chip">+' + faNumber(uniqueEventSchemas.length - 2) + "</span>" : "") +
          "</div>"
      );
    }
    if (conceptIds.length) {
      dataLane += nodeTag(
        "s-concepts",
        "node--data",
        '<div class="node-title">مفاهیم داده در این گروه</div>' +
          '<p class="node-sub">تعریف واحد مفاهیم مشترک؛ برای دیدن منبع، شناسه، مصرف‌کننده و محدودیت‌ها باز کنید.</p>' +
          '<div class="chips">' +
          conceptIds.map((id) => conceptChip(id)).join("") +
          "</div>"
      );
    }
    if (effectiveActionOps.length) {
      const effectKinds = [...new Set(effectiveActionOps.map((o) => o.effect))];
      dataLane += nodeTag(
        "s-effect",
        "node--effect",
        '<div class="node-title">اثر بیرونی یا تغییر وضعیت</div>' +
          '<p class="node-sub">عملیات غیرخواندنی این گروه (' +
          faNumber(effectiveActionOps.length) +
          " مورد) کنش بیرونی یا وضعیتی در سمت Zernio/Instagram ایجاد یا تغییر می‌دهند.</p>" +
          '<div class="chips">' +
          effectKinds.map((e) => '<span class="chip">' + esc(D.effects[e].labelFa) + "</span>").join("") +
          "</div>"
      );
    }
    dataLane += "</div>";

    let resultLane = '<div class="circuit-lane"><p class="lane-title">تعامل ممکن و نتیجه</p>';
    if (readInts.length) {
      resultLane += nodeTag(
        "s-int-read",
        "node--interaction",
        '<div class="node-title">مشاهده و خواندن <span class="badge">' +
          faNumber(readInts.length) +
          "</span></div>" +
          '<p class="node-sub">گزینه ممکن؛ رفتار محصول انتخاب نشده است.</p>' +
          '<div class="chips">' +
          readInts.map((iid) => '<span class="chip">' + esc(INTERACTION_BY_ID[iid].labelFa) + "</span>").join("") +
          "</div>"
      );
    }
    if (actionInts.length) {
      resultLane += nodeTag(
        "s-int-action",
        "node--interaction",
        '<div class="node-title">کنش یا مدیریت <span class="badge">' +
          faNumber(actionInts.length) +
          "</span></div>" +
          '<p class="node-sub">گزینه ممکن؛ هر کنش فقط در صورت انتخاب رفتار محصول و مجوز قراردادی معنا دارد.</p>' +
          '<div class="chips">' +
          actionInts.map((iid) => '<span class="chip">' + esc(INTERACTION_BY_ID[iid].labelFa) + "</span>").join("") +
          "</div>"
      );
    }
    if (hasEventInt) {
      const eventInteraction = INTERACTION_BY_ID.event_observation;
      resultLane += nodeTag(
        "s-int-event",
        "node--interaction node--event-source",
        '<div class="node-title">دریافت و واکنش به رویداد</div>' +
          '<p class="node-sub">' +
          esc(eventInteraction.descriptionFa) +
          "</p>" +
          '<div class="node-meta"><span class="badge badge--event">رویداد</span><a class="badge" href="#/lineage?concept=webhookEvent">مدل داده رویداد</a></div>'
      );
    }
    resultLane += nodeTag(
      "s-res-data",
      "node--result",
      '<div class="node-title">داده یا وضعیت برای Vitreum</div>' +
        '<p class="node-sub">نتیجه خوانش یا رسید عملیات برای نمایش یا تصمیم بعدی.</p>'
    );
    if (effectiveActionOps.length) {
      resultLane += nodeTag(
        "s-res-action",
        "node--result node--effect",
        '<div class="node-title">کنش یا تغییر بیرونی</div>' +
          '<p class="node-sub">کنش ارسال‌شده یا وضعیت تغییریافته در سمت Zernio/Instagram.</p>'
      );
    }
    if (hasEventInt) {
      resultLane += nodeTag(
        "s-res-event",
        "node--result node--event-source",
        '<div class="node-title">به‌روزرسانی وضعیت از رویداد</div>' +
          '<p class="node-sub">وضعیت یا بررسی آغازشده بر اساس رویداد؛ نه فرمان خودکار نوشتن.</p>'
      );
    }
    resultLane += "</div>";

    const edges = [];
    groups.forEach((group) => {
      const hasExplicit = group.ops.some((o) => o.invocation === "explicit");
      const hasOperator = group.ops.some((o) => o.invocation === "operator");
      if (hasExplicit) edges.push({ from: "s-trigger-explicit", to: "s-ops-" + group.effect, type: "flow" });
      if (hasOperator) edges.push({ from: "s-trigger-operator", to: "s-ops-" + group.effect, type: "flow" });
      edges.push({ from: "s-ops-" + group.effect, to: "s-data-output", type: "flow" });
      if (group.effect !== "read" && group.ops.some((o) => o.availability !== "blocked")) {
        edges.push({ from: "s-ops-" + group.effect, to: "s-effect", type: "action" });
      }
    });
    if (areaEvents.length) {
      edges.push({ from: "s-trigger-events", to: "s-data-event", type: "event" });
      edges.push({ from: "s-data-event", to: "s-int-event", type: "event" });
    }
    if (readInts.length) edges.push({ from: "s-data-output", to: "s-int-read", type: "flow" });
    if (actionInts.length) edges.push({ from: "s-data-output", to: "s-int-action", type: "flow" });
    if (!readInts.length && !actionInts.length) edges.push({ from: "s-data-output", to: "s-res-data", type: "muted" });
    if (readInts.length) edges.push({ from: "s-int-read", to: "s-res-data", type: "flow" });
    if (actionInts.length) edges.push({ from: "s-int-action", to: "s-res-data", type: "flow" });
    if (effectiveActionOps.length) edges.push({ from: "s-effect", to: "s-res-action", type: "action" });
    if (hasEventInt) {
      edges.push({ from: "s-int-event", to: "s-res-event", type: "event" });
      edges.push({ from: "s-int-event", to: "s-res-data", type: "event" });
    }
    if (conceptIds.length) edges.push({ from: "s-data-output", to: "s-concepts", type: "muted" });

    const legend = edgeLegend([
      { type: "flow", label: "فرمان، خروجی تایپ‌شده یا نتیجه خواندنی" },
      { type: "action", label: "کنش/تغییر وضعیت بیرونی" },
      { type: "event", label: "ورود یا مصرف رویداد" },
      { type: "muted", label: "پیوند مفهومی/اطلاعاتی" },
    ]);

    const eventCards = areaEvents.length
      ? areaEvents.map((e) => eventDetailsHtml(e, true)).join("")
      : '<div class="notice">برای این گروه رویداد تایپ‌شده‌ای در Registry وب‌هوک فعلی ثبت نشده است.</div>';

    const messageFlowSection =
      area.id === "inbox"
        ? messageFlowBlock("dm", true)
        : area.id === "comments"
          ? messageFlowBlock("comments", true)
          : "";

    const relations = [];
    const relSeen = new Set();
    ops.forEach((o) => {
      (o.related || []).forEach((r) => {
        if (!area.operationIds.includes(r.operationId)) return;
        const key = o.id + ">" + r.operationId + ">" + r.type;
        if (relSeen.has(key)) return;
        relSeen.add(key);
        relations.push({ from: o.id, to: r.operationId, rel: r });
      });
    });
    const relationList = relations.length
      ? '<details class="panel detail-block"><summary>روابط عملیاتی مستند در این گروه (' +
        faNumber(relations.length) +
        ')</summary><div class="field-table">' +
        relations
          .slice(0, 80)
          .map(
            (r) =>
              '<div class="field-row"><div class="field-row__head">' +
              opLink(r.from) +
              '<span class="badge">' +
              esc(r.rel.labelFa) +
              '</span><span class="dim">←</span>' +
              opLink(r.to) +
              "</div>" +
              '<p class="field-desc">' +
              esc(r.rel.basisFa) +
              "</p></div>"
          )
          .join("") +
        (relations.length > 80 ? '<p class="small muted">و ' + faNumber(relations.length - 80) + " رابطه دیگر.</p>" : "") +
        "</div></details>"
      : "";

    viewRoot.innerHTML =
      crumb([
        { label: "مدار کل", href: "#/master" },
        { label: "بخش‌ها", href: "#/sections" },
        { label: area.labelFa },
      ]) +
      '<header class="page-head"><h1>' +
      esc(area.labelFa) +
      ' <span class="mono small dim">' +
      esc(area.id) +
      "</span></h1>" +
      '<p class="lede">' +
      esc(area.summaryFa) +
      "</p>" +
      mechanismBadges(area.mechanisms) +
      '<div class="op-card__meta"><span class="badge">' +
      esc(D.families[area.family].labelFa) +
      '</span><span class="badge">' +
      faNumber(area.operationCount) +
      ' عملیات</span><span class="badge badge--event">' +
      faNumber(areaEvents.length) +
      ' رویداد</span><span class="badge badge--wrap">' +
      esc(area.basisFa) +
      "</span></div></header>" +
      messageFlowSection +
      ownerHtml(area.owner, {}) +
      '<section aria-label="مدار بخش">' +
      circuitHtml("section", triggerLane + opsLane + dataLane + resultLane, edges) +
      legend +
      "</section>" +
      '<div class="btn-row"><a class="btn btn--primary" href="#/ops?area=' +
      encodeURIComponent(area.id) +
      '">مرور عملیات این گروه</a><a class="btn" href="#/master">مدار کل</a><a class="btn" href="#/sections">همه بخش‌ها</a></div>' +
      '<section><div class="section-heading"><h2>عملیات این بخش</h2><span class="hint">هر کارت به مدار فردی عملیات می‌رود.</span></div><div class="op-grid">' +
      ops.map(opCard).join("") +
      "</div></section>" +
      '<section><div class="section-heading"><h2>رویدادهای ورودی این بخش</h2><span class="hint">رویدادها مستقل از فرمان‌های عملیات‌اند؛ برای شرایط و بازبینی هر رویداد صفحه کامل آن را باز کنید.</span></div>' +
      eventCards +
      "</section>" +
      relationList +
      commentSectionHtml("area", area.id);
  }

  /* ---------------- Operations list ---------------- */

  function renderOps(query) {
    setTitle("عملیات‌ها");
    const initial = {
      q: query.get("q") || "",
      area: AREA_BY_ID[query.get("area")] ? query.get("area") : "",
      effect: D.effects[query.get("effect")] ? query.get("effect") : "",
      role: D.roles[query.get("role")] ? query.get("role") : "",
    };
    const areaOptions =
      '<option value="">همه گروه‌ها</option>' +
      D.areaOrder.map((a) => '<option value="' + a + '"' + (initial.area === a ? " selected" : "") + ">" + esc(AREA_BY_ID[a].labelFa) + " (" + faNumber(AREA_BY_ID[a].operationCount) + ")</option>").join("");
    const effectOptions =
      '<option value="">همه انواع اثر</option>' +
      EFFECT_ORDER.map((e) => '<option value="' + e + '"' + (initial.effect === e ? " selected" : "") + ">" + esc(D.effects[e].labelFa) + "</option>").join("");
    const roleOptions =
      '<option value="">همه نقش‌ها</option>' +
      Object.keys(D.roles).map((r) => '<option value="' + r + '"' + (initial.role === r ? " selected" : "") + ">" + esc(D.roles[r].labelFa) + "</option>").join("");

    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "عملیات‌ها" }]) +
      '<header class="page-head"><h1>مرور عملیات‌های قراردادی</h1><p class="lede">هر ۱۷۰ عملیات دامنه Instagram، با شناسه فنی یکتا، مسیر، نوع اثر و نقش قراردادی. جستجو و فیلترها فقط روی همین مجموعه داده واحد کار می‌کنند.</p></header>' +
      '<div class="ops-toolbar" role="search" aria-label="فیلتر عملیات">' +
      '<div class="field-control field-control--search"><label for="op-search">جستجو</label><input id="op-search" type="search" placeholder="شناسه، مسیر یا خلاصه قرارداد…" value="' +
      esc(initial.q) +
      '" autocomplete="off" /></div>' +
      '<div class="field-control"><label for="op-area">گروه قابلیت</label><select id="op-area">' +
      areaOptions +
      "</select></div>" +
      '<div class="field-control"><label for="op-effect">نوع اثر</label><select id="op-effect">' +
      effectOptions +
      "</select></div>" +
      '<div class="field-control"><label for="op-role">نقش قراردادی</label><select id="op-role">' +
      roleOptions +
      "</select></div>" +
      "</div>" +
      '<div class="filter-status"><span id="op-count" aria-live="polite"></span><button class="btn btn--small btn--ghost" id="op-clear" type="button">پاک‌کردن فیلترها</button></div>' +
      '<div class="op-grid" id="op-list"></div>';

    const search = document.getElementById("op-search");
    const areaSel = document.getElementById("op-area");
    const effectSel = document.getElementById("op-effect");
    const roleSel = document.getElementById("op-role");
    const clearBtn = document.getElementById("op-clear");
    const list = document.getElementById("op-list");
    const count = document.getElementById("op-count");

    function update() {
      const q = search.value.trim().toLowerCase();
      const area = areaSel.value;
      const effect = effectSel.value;
      const role = roleSel.value;
      const filtered = D.operations.filter((op) => {
        if (area && op.area !== area) return false;
        if (effect && op.effect !== effect) return false;
        if (role && op.runtimeRole !== role) return false;
        if (!q) return true;
        return (
          op.id.toLowerCase().includes(q) ||
          op.path.toLowerCase().includes(q) ||
          op.summaryEn.toLowerCase().includes(q) ||
          op.purposeFa.toLowerCase().includes(q) ||
          areaLabelSafe(op.area).toLowerCase().includes(q) ||
          op.interactions.some((iid) => (INTERACTION_BY_ID[iid] || {}).labelFa.toLowerCase().includes(q))
        );
      });
      count.textContent = faNumber(filtered.length) + " از " + faNumber(D.operations.length) + " عملیات";
      if (!filtered.length) {
        list.innerHTML =
          '<div class="panel" style="grid-column:1/-1"><h3>عملیاتی با این فیلترها پیدا نشد</h3><p class="small muted">عبارت جستجو را کوتاه‌تر کنید یا فیلترها را پاک کنید.</p><div class="btn-row"><button class="btn btn--primary" type="button" id="op-empty-clear">پاک‌کردن فیلترها</button><a class="btn" href="#/sections">مرور بخش‌ها</a></div></div>';
        const btn = document.getElementById("op-empty-clear");
        if (btn) btn.addEventListener("click", clearFilters);
      } else {
        list.innerHTML = filtered.map(opCard).join("");
      }
      const params = new URLSearchParams();
      if (q) params.set("q", search.value.trim());
      if (area) params.set("area", area);
      if (effect) params.set("effect", effect);
      if (role) params.set("role", role);
      const qs = params.toString();
      history.replaceState(null, "", "#/ops" + (qs ? "?" + qs : ""));
    }

    function clearFilters() {
      search.value = "";
      areaSel.value = "";
      effectSel.value = "";
      roleSel.value = "";
      update();
      search.focus();
    }

    search.addEventListener("input", update);
    areaSel.addEventListener("change", update);
    effectSel.addEventListener("change", update);
    roleSel.addEventListener("change", update);
    clearBtn.addEventListener("click", clearFilters);
    update();
  }

  /* ---------------- Operation circuit ---------------- */

  function renderOp(opId) {
    const op = OP_BY_ID[opId];
    if (!op) {
      renderNotFound("عملیات موردنظر در دامنه قرارداد Instagram پیدا نشد.");
      return;
    }
    setTitle(op.id);
    const area = AREA_BY_ID[op.area];
    const areaOps = area.operationIds.map((id) => OP_BY_ID[id]).filter(Boolean);
    const idx = areaOps.findIndex((o) => o.id === op.id);
    const prev = idx > 0 ? areaOps[idx - 1] : null;
    const next = idx >= 0 && idx < areaOps.length - 1 ? areaOps[idx + 1] : null;
    const hasExternalEffect = op.effect !== "read" && op.availability !== "blocked";
    const interactions = op.interactions || [];
    const relatedDecisions = D.decisions.filter((d) => d.operationIds.includes(op.id));
    const areaEvents = op.events.map((id) => D.eventsById[id]).filter(Boolean);

    // lane 1: trigger + typed inputs
    let triggerInner =
      '<div class="node-title">' +
      esc(op.invocation === "operator" ? "فراخوانی مدیریتی / اپراتوری" : "فراخوانی صریح Vitreum") +
      "</div>" +
      '<p class="node-sub">' +
      esc(op.invocationFa) +
      ". " +
      esc(op.runtimeRoleDescriptionFa || "") +
      "</p>" +
      '<div class="node-meta">' +
      roleBadge(op.runtimeRole) +
      effectBadge(op.effect) +
      availabilityBadge(op) +
      (op.async ? '<span class="badge">ناهمگام / Job</span>' : "") +
      "</div>";
    if (op.async && op.id !== "getJob") {
      triggerInner +=
        '<p class="node-sub">نتیجه ممکن است Job باشد؛ پیگیری با <a href="#/op/getJob">getJob</a> از طریق jobId در قرارداد آمده است.</p>';
    }

    const inputFields = (op.inputs && op.inputs.fields) || [];
    const topInputNames = inputFields.slice(0, 10).map((f) => f.name);
    const inputsInner =
      '<div class="node-title">ورودی‌های تایپ‌شده <span class="badge">' +
      faNumber(inputFields.length) +
      "</span></div>" +
      '<p class="node-sub">' +
      (op.inputs && op.inputs.requestType
        ? "مدل بدنه: " + esc(op.inputs.requestType)
        : inputFields.length
          ? "پارامترهای مسیر، پرس‌وجو، سرآیند یا بدنه قرارداد"
          : "ورودی اختصاصی در منابع قرارداد فهرست نشده است") +
      "</p>" +
      (topInputNames.length
        ? '<div class="chips">' +
          topInputNames.map((n) => '<span class="chip mono">' + esc(n) + "</span>").join("") +
          (inputFields.length > topInputNames.length ? '<span class="chip">+' + faNumber(inputFields.length - topInputNames.length) + "</span>" : "") +
          "</div>"
        : "");

    const laneTrigger =
      '<div class="circuit-lane">' +
      '<p class="lane-title">محرک و ورودی</p>' +
      nodeTag("o-trigger", "node--trigger", triggerInner) +
      nodeTag("o-inputs", "node--data", inputsInner) +
      "</div>";

    const laneOp =
      '<div class="circuit-lane">' +
      '<p class="lane-title">عملیات Zernio</p>' +
      nodeTag(
        "o-main",
        "node--op",
        '<div class="node-title">' +
          methodBadge(op.method) +
          '<span class="mono">' +
          esc(op.id) +
          "</span></div>" +
          '<span class="node-path">' +
          esc(op.path) +
          "</span>" +
          '<p class="node-sub ltr-inline">' +
          esc(op.summaryEn || "—") +
          "</p>" +
          '<div class="node-meta">' +
          effectBadge(op.effect) +
          roleBadge(op.runtimeRole) +
          availabilityBadge(op) +
          "</div>"
      ) +
      "</div>";

    const out = op.outputs || {};
    const outFields = [...(out.responseFields || []), ...(out.itemFields || [])].slice(0, 10);
    const outputsInner =
      '<div class="node-title">خروجی تایپ‌شده</div>' +
      '<p class="node-sub"><span class="mono">' +
      esc(out.responseType || "—") +
      "</span>" +
      (out.itemType && out.itemType !== out.responseType ? ' → <span class="mono">' + esc(out.itemType) + "</span>" : "") +
      "</p>" +
      (outFields.length
        ? '<div class="chips">' +
          outFields.map((f) => '<span class="chip mono">' + esc(f.name) + "</span>").join("") +
          "</div>"
        : '<p class="node-sub">مدل تایپ‌شده ثبت شده است؛ فهرست فیلدهای تفصیلی در منابع این نقشه نیامده است.</p>') +
      (op.async ? '<p class="node-sub">پاسخ Job/jobId را می‌توان از /jobs/{jobId} پیگیری کرد.</p>' : "");

    let effectTitle;
    let effectSub;
    if (hasExternalEffect) {
      effectTitle = "اثر بیرونی / تغییر وضعیت";
      effectSub = op.effectDescriptionFa + (op.availability === "conditional" ? " این اثر مشروط به شرایط مستند ارائه‌دهنده است." : "");
    } else if (op.availability === "blocked") {
      effectTitle = "اثر بیرونی در دامنه Instagram: ندارد";
      effectSub = "این عملیات در دامنه Instagram محدودیت قطعی قرارداد دارد؛ اثر بیرونی قابل استفاده برای محصول تعریف نمی‌شود. محدودیت‌ها را ببینید.";
    } else {
      effectTitle = "اثر بیرونی: ندارد";
      effectSub = "این عملیات فقط می‌خواند و وضعیت سمت Zernio یا Instagram را تغییر نمی‌دهد.";
    }
    const outputsLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">داده و اثر</p>' +
      nodeTag("o-output", "node--data", outputsInner) +
      nodeTag("o-effect", hasExternalEffect ? "node--effect" : "node--muted", '<div class="node-title">' + esc(effectTitle) + "</div><p class=\"node-sub\">" + esc(effectSub) + "</p>") +
      "</div>";

    let interactionsInner;
    let resultDataSub;
    if (interactions.length) {
      interactionsInner =
        '<div class="node-title">تعامل ممکن Vitreum <span class="badge badge--interaction">' +
        faNumber(interactions.length) +
        "</span></div>" +
        '<p class="node-sub">گزینه ممکن بر پایه قرارداد؛ رفتار محصول انتخاب نشده است.</p>' +
        '<div class="chips">' +
        interactions.map((iid) => '<span class="chip">' + esc((INTERACTION_BY_ID[iid] || {}).labelFa || iid) + "</span>").join("") +
        "</div>";
      resultDataSub =
        op.async
          ? "jobId یا رسید عملیات برای پیگیری و به‌روزرسانی وضعیت در Vitreum."
          : "داده یا وضعیت تایپ‌شده برگشتی برای نمایش، پردازش یا تصمیم بعدی در Vitreum.";
    } else {
      interactionsInner =
        '<div class="node-title">تعامل ممکن Vitreum</div>' +
        '<p class="node-sub">' +
        (op.availability === "blocked"
          ? "در دامنه Instagram این عملیات محدودیت قطعی قرارداد دارد و تعامل محصولی برای آن پیشنهاد نمی‌شود؛ محدودیت‌ها را ببینید."
          : "در منابع قرارداد تعامل محصولی مشخصی برای این عملیات نگاشت نشده است.") +
        "</p>";
      resultDataSub = "خروجی قرارداد؛ در دامنه Instagram برای تعامل محصولی این عملیات قابل استفاده نیست یا نگاشت نشده است.";
    }
    const resultDataInner =
      '<div class="node-title">نتیجه برای Vitreum</div><p class="node-sub">' + esc(resultDataSub) + "</p>";

    let resultLane =
      '<div class="circuit-lane">' +
      '<p class="lane-title">تعامل و نتیجه</p>' +
      nodeTag("o-interactions", "node--interaction" + (interactions.length ? "" : " node--muted"), interactionsInner) +
      nodeTag("o-result-data", "node--result", resultDataInner);
    if (hasExternalEffect) {
      resultLane += nodeTag(
        "o-result-action",
        "node--result node--effect",
        '<div class="node-title">نتیجه بیرونی</div><p class="node-sub">کنش ارسال‌شده یا وضعیت تغییریافته در سمت Zernio/Instagram.</p>'
      );
    }
    resultLane += "</div>";

    const edges = [
      { from: "o-trigger", to: "o-main", type: "flow", label: "فرمان" },
      { from: "o-inputs", to: "o-main", type: "flow", label: "ورودی" },
      { from: "o-main", to: "o-output", type: "flow", label: "پاسخ" },
    ];
    if (hasExternalEffect) {
      edges.push({ from: "o-main", to: "o-effect", type: "action", label: "اثر" });
      edges.push({ from: "o-effect", to: "o-result-action", type: "action" });
    }
    if (interactions.length) {
      edges.push({ from: "o-output", to: "o-interactions", type: "flow", label: "داده" });
      edges.push({ from: "o-interactions", to: "o-result-data", type: "flow" });
    } else {
      edges.push({ from: "o-output", to: "o-result-data", type: "muted" });
    }

    const legend = edgeLegend([
      { type: "flow", label: "فرمان، ورودی تایپ‌شده، داده یا نتیجه" },
      { type: "action", label: "کنش/اثر بیرونی" },
      { type: "muted", label: "خروجی بدون تعامل محصولی در دامنه Instagram" },
    ]);

    // Related operations circuit
    let relatedHtml;
    if (op.related && op.related.length) {
      const relNodes = op.related
        .map((rel, i) => {
          const target = OP_BY_ID[rel.operationId];
          if (!target) return "";
          return (
            '<a class="node node--op" data-node="r-' +
            i +
            '" href="#/op/' +
            encodeURIComponent(rel.operationId) +
            '">' +
            '<div class="node-title">' +
            methodBadge(target.method) +
            '<span class="mono">' +
            esc(target.id) +
            "</span></div>" +
            '<p class="node-sub">' +
            esc(rel.labelFa) +
            " · جهت: " +
            (rel.direction === "in" ? "به این عملیات" : rel.direction === "out" ? "از این عملیات" : "دوطرفه") +
            "</p>" +
            '<p class="node-sub">مبنا: ' +
            esc(rel.basisFa) +
            "</p></a>"
          );
        })
        .join("");
      const relEdges = op.related.map((rel, i) => ({
        from: rel.direction === "in" ? "r-" + i : "r-current",
        to: rel.direction === "in" ? "r-current" : "r-" + i,
        type: "related",
        both: rel.direction === "both",
      }));
      const relLaneCurrent =
        '<div class="circuit-lane"><p class="lane-title">عملیات جاری</p>' +
        nodeTag(
          "r-current",
          "node--op node--current",
          '<div class="node-title">' +
            methodBadge(op.method) +
            '<span class="mono">' +
            esc(op.id) +
            "</span></div>" +
            '<p class="node-sub">' +
            esc(area.labelFa) +
            " · " +
            esc(op.effectFa) +
            "</p>"
        ) +
        "</div>";
      const relLaneList =
        '<div class="circuit-lane"><p class="lane-title">عملیات مرتبط با مبنای مستند</p><div class="related-list">' +
        relNodes +
        "</div></div>";
      relatedHtml =
        '<div class="section-heading"><h2>مدار عملیات‌های مرتبط</h2><span class="hint">جهت پیکان از نوع رابطه قراردادی می‌آید؛ رابطه به‌معنای ترتیب اجرای محصول نیست.</span></div>' +
        circuitHtml("related", relLaneCurrent + relLaneList, relEdges) +
        edgeLegend([{ type: "related", label: "رابطه مستند قرارداد (مسیر، شناسه، Job یا ادامه آپلود)" }]);
    } else {
      relatedHtml =
        '<div class="section-heading"><h2>مدار عملیات‌های مرتبط</h2></div>' +
        '<div class="notice">برای این عملیات رابطه منبع، شناسه یا Job مستندی در قرارداد پین‌شده یافت نشد. عملیات همچنان در بخش «' +
        esc(area.labelFa) +
        '» قابل مرور است.</div>';
    }

    const relatedOpsSection = op.related.length
      ? ""
      : '<div class="notice" style="margin-top:8px">از طریق این لینک‌ها می‌توانید به بخش یا فهرست عملیات برگردید: <a href="#/section/' +
        encodeURIComponent(area.id) +
        '">' +
        esc(area.labelFa) +
        '</a> یا <a href="#/ops">همه عملیات‌ها</a>.</div>';

    const conceptCards = (op.concepts || [])
      .map((cid) => {
        const c = CONCEPT_BY_ID[cid];
        if (!c) return "";
        return (
          '<div class="concept-card"><h3>' +
          esc(c.labelFa) +
          '</h3><p>' +
          esc(c.definitionFa) +
          '</p><p class="small"><strong>محدودیت مستند:</strong> ' +
          esc(c.constraintsFa) +
          '</p><a class="chip" href="#/lineage?concept=' +
          encodeURIComponent(c.id) +
          '">تعریف کامل و مبدأ داده</a></div>'
        );
      })
      .join("");

    const decisionNote = relatedDecisions.length
      ? '<div class="notice notice--warn"><strong>پرسش‌های باز مرتبط با این عملیات:</strong> ' +
        relatedDecisions
          .map((d) => '<a href="#/decisions">' + esc(d.id) + " — " + esc(d.titleFa) + "</a>")
          .join(" · ") +
        "</div>"
      : "";

    const opNav =
      '<nav class="op-nav" aria-label="پیمایش عملیات در این گروه">' +
      (prev
        ? '<a class="btn" href="#/op/' + encodeURIComponent(prev.id) + '">→ عملیات قبلی</a>'
        : '<span class="btn btn--disabled" aria-disabled="true">→ عملیات قبلی</span>') +
      '<a class="btn" href="#/section/' + encodeURIComponent(area.id) + '">بازگشت به بخش ' + esc(area.labelFa) + "</a>" +
      (next
        ? '<a class="btn" href="#/op/' + encodeURIComponent(next.id) + '">عملیات بعدی ←</a>'
        : '<span class="btn btn--disabled" aria-disabled="true">عملیات بعدی ←</span>') +
      "</nav>";

    const relatedOut = (op.related || [])
      .map((r) => {
        const target = OP_BY_ID[r.operationId];
        if (!target) return "";
        return (
          '<div class="field-row"><div class="field-row__head">' +
          opLink(r.operationId) +
          '<span class="badge">' +
          esc(r.labelFa) +
          '</span><span class="badge">' +
          (r.direction === "in" ? "به این عملیات" : r.direction === "out" ? "از این عملیات" : "دوطرفه") +
          "</span></div>" +
          '<p class="field-desc">مبنا: ' +
          esc(r.basisFa) +
          "</p></div>"
        );
      })
      .join("");

    viewRoot.innerHTML =
      crumb([
        { label: "مدار کل", href: "#/master" },
        { label: "بخش‌ها", href: "#/sections" },
        { label: area.labelFa, href: "#/section/" + encodeURIComponent(area.id) },
        { label: op.id },
      ]) +
      '<header class="page-head"><div class="op-ident">' +
      methodBadge(op.method) +
      '<h1 class="mono">' +
      esc(op.id) +
      '</h1><span class="badge">' +
      esc(area.labelFa) +
      "</span></div>" +
      '<p class="op-path">' +
      esc(op.path) +
      "</p>" +
      '<p class="lede">' +
      esc(op.purposeFa) +
      "</p>" +
      mechanismBadges(op.mechanisms) +
      '<p class="small ltr-inline muted">' +
      esc(op.summaryEn || "") +
      "</p>" +
      '<div class="op-card__meta">' +
      effectBadge(op.effect) +
      roleBadge(op.runtimeRole) +
      availabilityBadge(op) +
      (op.async ? '<span class="badge">ناهمگام / Job</span>' : "") +
      (op.idempotency ? '<span class="badge">idempotency: ' + esc(op.idempotency) + "</span>" : "") +
      (op.pagination ? '<span class="badge">صفحه‌بندی: ' + esc(String(op.pagination)) + "</span>" : "") +
      "</div></header>" +
      ownerHtml(op.owner, { currentOpId: op.id }) +
      '<section aria-label="مدار عملیات">' +
      circuitHtml("operation", laneTrigger + laneOp + outputsLane + resultLane, edges) +
      legend +
      "</section>" +
      relatedHtml +
      relatedOpsSection +
      '<div class="op-detail-grid">' +
      '<section class="panel"><h2>محدودیت‌ها و پیش‌شرط‌های مستند</h2>' +
      restrictionsHtml(op.restrictions) +
      (op.availability === "conditional"
        ? '<p class="small muted">توجه: این عملیات در قرارداد برای عموم حساب‌ها مشروط است؛ تعامل ممکن آن فقط در صورت فراهم‌بودن شرایط ارائه‌دهنده معنا دارد.</p>'
        : "") +
      (op.idempotency || op.pagination
        ? '<p class="small muted">' +
          (op.idempotency ? "ویژگی idempotency در قرارداد: " + esc(String(op.idempotency)) + ". " : "") +
          (op.pagination ? "قرارداد صفحه‌بندی: " + esc(String(op.pagination)) + "." : "") +
          "</p>"
        : "") +
      "</section>" +
      '<section class="panel"><h2>پرسش‌های معماری باز برای فاز بعد</h2>' +
      (op.openQuestions && op.openQuestions.length
        ? openQuestionsHtml(op)
        : '<div class="notice">پرسش معماری باز مشخصی برای این عملیات ثبت نشده است.</div>') +
      '<p class="small muted">این پرسش‌ها مربوط به تصمیم‌های معماری/وضعیت/حافظه/ابزار در فازهای بعد هستند و رفتار محصول را در این نقشه انتخاب نمی‌کنند.</p>' +
      decisionNote +
      "</section>" +
      "</div>" +
      '<section class="panel"><h2>ورودی‌های تایپ‌شده و قرارداد درخواست</h2>' +
      inputSectionHtml(op) +
      "</section>" +
      '<section class="panel"><h2>خروجی تایپ‌شده و قرارداد پاسخ</h2>' +
      outputSectionHtml(op) +
      "</section>" +
      '<section class="panel"><h2>داده و مبدأ در مفاهیم مشترک</h2>' +
      (conceptCards || '<div class="notice">این عملیات به مفهوم مشترک ثبت‌شده‌ای نگاشت نشده است.</div>') +
      '<div class="btn-row"><a class="btn btn--small" href="#/lineage">مدل کامل داده و مبدأ</a></div>' +
      "</section>" +
      (relatedOut
        ? '<section class="panel"><h2>فهرست روابط عملیاتی مستند</h2><div class="field-table">' + relatedOut + "</div></section>"
        : "") +
      '<section class="panel"><h2>رویدادهای هم‌گروه</h2>' +
      (areaEvents.length
        ? '<p class="small muted">این رویدادها به گروه «' +
          esc(area.labelFa) +
          '» تعلق دارند اما محرک مستقیم این عملیات نیستند؛ شرایط هر رویداد در کارت آن آمده است.</p>' +
          areaEvents.map((e) => eventDetailsHtml(e, true)).join("")
        : '<div class="notice">برای گروه این عملیات رویداد تایپ‌شده‌ای در Registry وب‌هوک ثبت نشده است.</div>') +
      "</section>" +
      commentSectionHtml("operation", op.id) +
      opNav;
  }

  /* ---------------- Event page ---------------- */

  function renderEvent(eventId) {
    const ev = D.eventsById[eventId];
    if (!ev) {
      renderNotFound("رویداد موردنظر در Registry وب‌هوک این نقشه پیدا نشد.");
      return;
    }
    setTitle(ev.id);
    const area = ev.area && AREA_BY_ID[ev.area] ? AREA_BY_ID[ev.area] : null;
    const relatedOps = (ev.relatedOperationIds || []).map((id) => OP_BY_ID[id]).filter(Boolean);
    const crumbs = [{ label: "مدار کل", href: "#/master" }];
    if (area) {
      crumbs.push({ label: "بخش‌ها", href: "#/sections" });
      crumbs.push({ label: area.labelFa, href: "#/section/" + encodeURIComponent(area.id) });
    }
    crumbs.push({ label: ev.id });
    const relatedHtml = relatedOps.length
      ? '<div class="op-grid">' + relatedOps.map(opCard).join("") + "</div>"
      : '<div class="notice">عملیات مرتبط مستقیمی برای این رویداد در نگاشت قرارداد ثبت نشده است.</div>';
    const backHref = area ? "#/section/" + encodeURIComponent(area.id) : "#/master";
    const backLabel = area ? "بازگشت به بخش " + area.labelFa : "بازگشت به مدار کل";
    viewRoot.innerHTML =
      crumb(crumbs) +
      '<header class="page-head event-page-head"><h1><span class="mono ltr">' +
      esc(ev.id) +
      "</span></h1>" +
      '<p class="lede">' +
      esc(ev.labelFa) +
      "</p>" +
      mechanismBadges(["received_event"]) +
      '<p class="small ltr-inline muted">' +
      esc(ev.summaryEn || "") +
      "</p>" +
      '<div class="op-card__meta"><span class="badge badge--event">رویداد وب‌هوک تایپ‌شده</span>' +
      (area ? areaLink(area.id, true) : "") +
      '<span class="badge badge--wrap">مبنا: ' +
      esc(ev.basisFa || "") +
      "</span></div></header>" +
      ownerHtml(ev.owner, {}) +
      '<section class="panel"><h2>بازبینی پوشش وب‌هوک (فقط خواندنی)</h2>' +
      '<p class="small muted">پنج مرحله جدا شده‌اند: دریافت، پارس تایپ‌شده، مسیریابی/انتشار، ذخیره‌سازی/مسیریابی مقصد و پردازش محصول پایین‌دستی. کار کردن دریافت‌کننده به‌معنای وجود گردش‌کار نهایی Admin نیست.</p>' +
      auditHtml(ev.audit) +
      "</section>" +
      '<section class="panel"><h2>مشخصات فنی تایپ‌شده رویداد</h2><dl class="owner-kv">' +
      '<div><dt>شناسه دقیق رویداد</dt><dd><span class="mono ltr">' +
      esc(ev.id) +
      "</span></dd></div>" +
      '<div><dt>بار داده (Schema)</dt><dd><code>' +
      esc(ev.payloadSchema || "—") +
      "</code></dd></div>" +
      (ev.noteFa ? "<div><dt>یادداشت قرارداد</dt><dd>" + esc(ev.noteFa) + "</dd></div>" : "") +
      (ev.manifestArea && ev.manifestArea !== ev.area
        ? "<div><dt>گروه اصلی در manifest</dt><dd><span class=\"mono ltr\">" + esc(ev.manifestArea) + "</span></dd></div>"
        : "") +
      "</dl>" +
      '<div class="chips"><a class="chip" href="#/lineage?concept=webhookEvent">مدل داده رویداد</a></div></section>' +
      '<section><div class="section-heading"><h2>عملیات مستند مرتبط با این رویداد</h2><span class="hint">این عملیات‌ها Receive Event را به خوانش، پاسخ یا کنش قابل اجرا وصل می‌کنند؛ رفتار نهایی محصول انتخاب نشده است.</span></div>' +
      relatedHtml +
      "</section>" +
      commentSectionHtml("event", ev.id) +
      '<div class="btn-row"><a class="btn btn--primary" href="' +
      esc(backHref) +
      '">' +
      esc(backLabel) +
      '</a><a class="btn" href="' +
      (area ? '#/ops?area=' + encodeURIComponent(area.id) : "#/ops") +
      '">عملیات این گروه</a></div>';
  }

  /* ---------------- Lineage ---------------- */

  const CONCEPT_EVENT_AREAS = {
    instagramAccount: ["account"],
    connection: ["account"],
    conversation: ["inbox"],
    message: ["inbox"],
    post: ["publishing", "external_posts"],
    comment: ["comments"],
    mention: ["mentions"],
    webhookEvent: null,
  };

  function renderLineage(query) {
    setTitle("داده و مبدأ");
    const target = query.get("concept");
    const targetConcept = CONCEPT_BY_ID[target];
    const cards = D.concepts
      .map((c) => {
        const ids = c.operationIds || [];
        const events = c.id === "webhookEvent"
          ? D.events
          : D.events.filter((e) => (CONCEPT_EVENT_AREAS[c.id] || []).includes(e.area));
        const opLinks = ids.map((id) => opLink(id)).join("");
        return (
          '<article class="concept-card' +
          (targetConcept && targetConcept.id === c.id ? " is-target" : "") +
          '" id="concept-' +
          esc(c.id) +
          '">' +
          '<div class="area-card__head"><h2>' +
          esc(c.labelFa) +
          '</h2><span class="mono small dim">' +
          esc(c.id) +
          "</span>" +
          (targetConcept && targetConcept.id === c.id ? '<span class="badge badge--event">مفهوم انتخابی شما</span>' : "") +
          "</div>" +
          "<p>" +
          esc(c.definitionFa) +
          "</p>" +
          '<dl class="concept-dl">' +
          "<div><dt>منبع داده</dt><dd>" +
          esc(c.sourceFa) +
          "</dd></div>" +
          "<div><dt>جهت جریان</dt><dd>" +
          esc(c.directionFa) +
          "</dd></div>" +
          "<div><dt>شناسه‌ها و کلیدها</dt><dd>" +
          (c.identifiers || []).map((id) => "<code>" + esc(id) + "</code>").join(" · ") +
          "</dd></div>" +
          "<div><dt>قراردادها</dt><dd>" +
          (c.contracts || []).map((id) => "<code>" + esc(id) + "</code>").join(" · ") +
          "</dd></div>" +
          "<div><dt>مصرف‌کننده / کاربرد</dt><dd>" +
          esc(c.consumerFa) +
          "</dd></div>" +
          "<div><dt>محدودیت‌ها و قواعد</dt><dd>" +
          esc(c.constraintsFa) +
          "</dd></div>" +
          "</dl>" +
          '<details class="detail-block"><summary>عملیات مرتبط (' +
          faNumber(ids.length) +
          ")</summary>" +
          (ids.length
            ? '<div class="node-op-list">' + opLinks + "</div>"
            : '<div class="notice">در منابع فعلی عملیاتی به این مفهوم متصل نشده است.</div>') +
          "</details>" +
          (events.length
            ? '<details class="detail-block"><summary>رویدادهای مرتبط (' +
              faNumber(events.length) +
              ")</summary>" +
              '<p class="small muted">' +
              (c.id === "webhookEvent"
                ? "همه رویدادهای تایپ‌شده Registry وب‌هوک."
                : "نگاشت بر پایه گروه manifest رویداد؛ رویداد مستقل از عملیات فراخوانی می‌شود.") +
              '</p><div class="field-table">' +
              events
                .map(
                  (e) =>
                    '<div class="field-row"><div class="field-row__head"><span class="field-name mono">' +
                    esc(e.id) +
                    '</span><span class="badge badge--event">' +
                    esc(e.labelFa) +
                    "</span></div>" +
                    '<p class="field-desc">' +
                    esc(e.summaryEn || "") +
                    "</p></div>"
                )
                .join("") +
              "</div></details>"
            : "") +
          "</article>"
        );
      })
      .join("");

    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "داده و مبدأ" }]) +
      '<header class="page-head"><h1>مدل داده و مبدأ مفاهیم مشترک</h1>' +
      '<p class="lede">برای هر مفهوم مشترک، یک تعریف واحد وجود دارد: منبع، شناسه‌ها، قرارداد داده، جهت جریان، مصرف‌کننده، عملیات مرتبط و محدودیت‌ها. همه مدارهای بخش و عملیات به همین مفاهیم ارجاع می‌دهند.</p></header>' +
      '<div class="concept-grid">' +
      cards +
      "</div>" +
      '<div class="btn-row"><a class="btn btn--primary" href="#/master">مدار کل</a><a class="btn" href="#/sections">بخش‌ها</a><a class="btn" href="#/decisions">پرسش‌های باز</a></div>';

    if (targetConcept) {
      requestAnimationFrame(function () {
        const el = document.getElementById("concept-" + targetConcept.id);
        if (el) el.scrollIntoView({ block: "start" });
      });
    }
  }

  /* ---------------- Decisions ---------------- */

  const PRIORITY_INFO = {
    P0: { labelFa: "اولویت ۰ — پیش از انتخاب رفتار اصلی", cls: "badge--p0" },
    P1: { labelFa: "اولویت ۱ — پیش از طراحی تفصیلی", cls: "badge--p1" },
    P2: { labelFa: "اولویت ۲ — هنگام گسترش دامنه", cls: "badge--p2" },
  };

  function renderDecisions() {
    setTitle("پرسش‌های باز");
    const priorities = ["P0", "P1", "P2"];
    const html = priorities
      .map((p) => {
        const items = D.decisions.filter((d) => d.priority === p);
        if (!items.length) return "";
        const info = PRIORITY_INFO[p] || { labelFa: p, cls: "" };
        return (
          '<section><div class="section-heading"><h2>' +
          esc(info.labelFa) +
          ' <span class="badge">' +
          faNumber(items.length) +
          '</span></h2></div><div class="decision-list">' +
          items
            .map(
              (d) =>
                '<article class="decision-card" id="' +
                esc(d.id) +
                '"><div class="decision-head"><span class="badge ' +
                esc(info.cls) +
                '">' +
                esc(d.priority) +
                "</span><h3>" +
                esc(d.id) +
                " · " +
                esc(d.titleFa) +
                "</h3></div>" +
                '<p><strong>پرسش باز مالک:</strong> ' +
                esc(d.questionFa) +
                "</p>" +
                '<p class="small muted"><strong>چرا این پرسش از نقشه بیرون آمد:</strong> ' +
                esc(d.whyFa) +
                "</p>" +
                '<div class="chips"><span class="small dim">گروه‌های مرتبط:</span>' +
                (d.areas || []).map((a) => areaLink(a, true)).join("") +
                "</div>" +
                '<details class="detail-block"><summary>عملیات مرتبط (' +
                faNumber((d.operationIds || []).length) +
                ")</summary>" +
                '<div class="node-op-list">' +
                (d.operationIds || []).map((id) => opLink(id)).join("") +
                "</div></details>" +
                commentSectionHtml("decision", d.id) +
                "</article>"
            )
            .join("") +
          "</div></section>"
        );
      })
      .join("");

    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "پرسش‌های باز" }]) +
      '<header class="page-head"><h1>پرسش‌های باز محصول</h1>' +
      '<p class="lede">این فهرست تصمیم‌هایی است که خود نقشه از قرارداد بیرون کشیده و پاسخشان در قرارداد یا اسناد محصول تعیین نشده است. نقشه هیچ گزینه‌ای را انتخاب یا پیشنهاد نهایی نمی‌کند؛ تصمیم با مالک محصول است.</p></header>' +
      '<div class="notice notice--warn">این پرسش‌ها به‌ترتیب اولویت برای فاز بعد آمده‌اند. هر تصمیم می‌تواند دامنه کنش، نمایش، ذخیره‌سازی یا کنترل را تغییر دهد و باید پیش از معماری نهایی روشن شود.</div>' +
      html +
      '<div class="btn-row"><a class="btn btn--primary" href="#/master">بازگشت به مدار کل</a><a class="btn" href="#/sections">بخش‌ها</a><a class="btn" href="#/ops">عملیات‌ها</a></div>';
  }

  /* ---------------- Not found / recovery ---------------- */

  function renderNotFound(detail) {
    setTitle("صفحه پیدا نشد");
    viewRoot.innerHTML =
      crumb([{ label: "مدار کل", href: "#/master" }, { label: "صفحه پیدا نشد" }]) +
      '<div class="panel"><h1>این نشانی در نقشه پیدا نشد</h1>' +
      "<p>" +
      esc(detail || "نشانی واردشده با هیچ بخش یا عملیات این نقشه تطبیق ندارد.") +
      "</p>" +
      '<p class="small muted">می‌توانید از مدار کل شروع کنید یا عملیات موردنظر را در فهرست جستجو کنید.</p>' +
      '<div class="btn-row"><a class="btn btn--primary" href="#/master">مدار کل</a><a class="btn" href="#/sections">بخش‌ها</a><a class="btn" href="#/ops">فهرست عملیات‌ها</a><a class="btn" href="#/decisions">پرسش‌های باز</a></div></div>';
  }

  /* ---------------- Router / shell ---------------- */

  function parseHash() {
    const raw = location.hash.replace(/^#\/?/, "");
    const splitAt = raw.indexOf("?");
    const pathPart = splitAt >= 0 ? raw.slice(0, splitAt) : raw;
    const queryPart = splitAt >= 0 ? raw.slice(splitAt + 1) : "";
    const parts = pathPart
      .split("/")
      .filter(Boolean)
      .map(function (p) {
        try {
          return decodeURIComponent(p);
        } catch {
          return p;
        }
      });
    let query;
    try {
      query = new URLSearchParams(queryPart);
    } catch {
      query = new URLSearchParams("");
    }
    return { parts: parts, query: query };
  }

  function closeMenu() {
    if (!menuToggle || !primaryNav) return;
    menuToggle.setAttribute("aria-expanded", "false");
    primaryNav.classList.remove("is-open");
  }

  function setActiveNav(route) {
    let key = route;
    if (route === "section" || route === "sections" || route === "event") key = "sections";
    if (route === "op" || route === "ops") key = "ops";
    document.querySelectorAll("[data-nav]").forEach(function (link) {
      if (link.dataset.nav === key) {
        link.setAttribute("aria-current", "page");
      } else {
        link.removeAttribute("aria-current");
      }
    });
  }

  function renderRoute() {
    renderSeq += 1;
    const route = parseHash();
    const first = route.parts[0] || "master";
    closeMenu();
    let navKey = first;
    if (first === "master" || route.parts.length === 0) {
      renderMaster();
    } else if (first === "sections") {
      renderSections();
    } else if (first === "flows") {
      renderFlows();
    } else if (first === "section") {
      if (route.parts[1]) renderSection(route.parts[1]);
      else renderSections();
    } else if (first === "ops") {
      renderOps(route.query);
    } else if (first === "op") {
      if (route.parts[1]) renderOp(route.parts[1]);
      else renderNotFound("شناسه عملیات در نشانی نیامده است.");
    } else if (first === "event") {
      if (route.parts[1]) renderEvent(route.parts[1]);
      else renderNotFound("شناسه رویداد در نشانی نیامده است.");
    } else if (first === "lineage") {
      renderLineage(route.query);
    } else if (first === "decisions") {
      renderDecisions();
    } else {
      renderNotFound("");
    }
    setActiveNav(first === "section" || first === "event" ? "sections" : first === "op" ? "ops" : navKey);
    attachGlobalWireListeners();
    wireAll();
    mountComments(viewRoot, renderSeq);
    try {
      window.scrollTo({ top: 0, left: 0, behavior: "auto" });
    } catch {
      window.scrollTo(0, 0);
    }
    try {
      viewRoot.focus({ preventScroll: true });
    } catch {
      /* focus is an accessibility improvement only */
    }
  }

  function initShell() {
    const skipLink = document.querySelector(".skip-link");
    if (skipLink) {
      skipLink.addEventListener("click", function (event) {
        event.preventDefault();
        try {
          viewRoot.focus({ preventScroll: true });
        } catch {
          viewRoot.focus();
        }
      });
    }
    if (menuToggle && primaryNav) {
      menuToggle.addEventListener("click", function () {
        const next = menuToggle.getAttribute("aria-expanded") !== "true";
        menuToggle.setAttribute("aria-expanded", next ? "true" : "false");
        primaryNav.classList.toggle("is-open", next);
      });
      primaryNav.addEventListener("click", function (event) {
        if (event.target && event.target.closest && event.target.closest("a")) closeMenu();
      });
      document.addEventListener("keydown", function (event) {
        if (event.key === "Escape" && primaryNav.classList.contains("is-open")) {
          closeMenu();
          menuToggle.focus();
        }
      });
      document.addEventListener("click", function (event) {
        if (!primaryNav.classList.contains("is-open")) return;
        if (primaryNav.contains(event.target) || menuToggle.contains(event.target)) return;
        closeMenu();
      });
    }
    const footer = document.getElementById("footer-meta");
    if (footer) {
      const hashes = D.meta.sourceHashes || {};
      const hashLine = Object.keys(hashes)
        .map(function (name) {
          return "<code>" + esc(name) + "</code>: <code>" + esc(String(hashes[name]).slice(0, 16)) + "…</code>";
        })
        .join(" · ");
      footer.innerHTML =
        "<span>مدل واحد قابلیت‌های Zernio برای Instagram — " +
        faNumber(D.meta.operationCount) +
        " عملیات، " +
        faNumber(D.meta.areaCount) +
        " گروه، " +
        faNumber(D.meta.typedEventCount) +
        " رویداد تایپ‌شده.</span>" +
        '<span class="small dim">مبنا: manifest عملیات، OpenAPI پین‌شده، projection تایپ‌شده، capability matrix و Registry وب‌هوک. ' +
        (hashLine ? "هش منابع: " + hashLine : "") +
        "</span>";
    }
  }

  initShell();
  window.addEventListener("hashchange", renderRoute);
  if (document.fonts && document.fonts.ready && document.fonts.ready.then) {
    document.fonts.ready.then(function () {
      document.querySelectorAll(".circuit[data-circuit]").forEach(scheduleWire);
    });
  }
  renderRoute();
})();
