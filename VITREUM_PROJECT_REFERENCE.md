# Vitreum Project Reference
## Product Constitution, Onboarding & System Definition

**Version:** 1.1.14
**Date:** 2026-12-19
**Status:** **CANONICAL PROJECT REFERENCE**
**Audience:** owner, product/design, engineering, AI agents, operators, reviewers
**Scope:** product intent -> operating concept -> requirements -> semantic architecture -> quality/safety -> current capability state -> controlled change

---

# 0. چرا این سند وجود دارد؟

این سند مرجع اصلی برای فهمیدن **Vitreum چیست، چرا ساخته می‌شود، چه چیزی باید حفظ شود، چه چیزهایی هنوز باز هستند، چه مرزهایی نباید ناخواسته شکسته شوند و هر تصمیم فنی چگونه باید به نیت محصول متصل بماند** است.

هدف این سند «منجمد کردن محصول» نیست. هدف آن جلوگیری از **semantic drift** است: حالتی که implementation، framework، provider، task یا یک آزمایش موقت کم‌کم جای معنی اصلی محصول را می‌گیرد.

قاعدهٔ مرکزی:

> **جزئیات implementation باید قابل‌تعویض باشند؛ نیت محصول، نیازهای کاربر، مرزهای اختیار و semantics فقط با تغییر آگاهانه و ثبت‌شده تغییر می‌کنند.**

این سند برای onboarding کامل طراحی شده است. یک عضو جدید تیم یا Agent باید بتواند با خواندن آن از سطح مأموریت و محصول به سطح capability، سناریو، requirement، source-of-truth، معماری منطقی، کیفیت و سپس وضعیت فعلی برسد، بدون اینکه مجبور شود از روی کد یا اسناد تاریخی معنی محصول را حدس بزند.

---

# 1. قرارداد سند و مبنای استانداردی

## 1.1 آیا استاندارد واحدی برای «حفظ نیت محصول» وجود دارد؟

خیر. استاندارد بین‌المللی واحدی با عنوان Product Constitution وجود ندارد که به‌تنهایی تمام این نیاز را پوشش دهد.

Vitreum این مرجع را به‌صورت یک **tailored composite information item** می‌سازد: چند نوع اطلاعات مهندسی که استانداردها معمولاً جدا می‌بینند، برای نیاز واقعی پروژه در یک مرجع لایه‌ای ترکیب شده‌اند.

این tailoring با روح ISO/IEC/IEEE 15289 سازگار است: information itemها می‌توانند متناسب با life-cycle model پروژه ترکیب یا تفکیک شوند.

**این سند ادعای formal ISO conformance/certification ندارد.** از استانداردها برای ساختار، completeness و discipline استفاده می‌شود.

## 1.2 استانداردها و چارچوب‌های مبنا

### ISO/IEC/IEEE 15289:2019 — Life-cycle information items

کاربرد در Vitreum:
- تعریف purpose و content موردنیاز برای documentation؛
- تفکیک description/specification/plan/record؛
- اجازهٔ tailoring و ترکیب information itemها؛
- نگهداری سند به‌عنوان artifact چرخهٔ عمر، نه نوشتهٔ یک‌باره.

Official: https://www.iso.org/standard/74909.html

### ISO/IEC/IEEE 29148:2018 — Requirements Engineering

کاربرد در Vitreum:
- تبدیل stakeholder need به requirement قابل‌ردگیری؛
- جدا کردن need، requirement، architecture و implementation؛
- ثبت rationale و verification evidence؛
- جلوگیری از تبدیل فرضیه به requirement بدون تصمیم.

Official: https://www.iso.org/standard/72089.html

### ISO/IEC/IEEE 42010:2022 — Architecture Description

کاربرد در Vitreum:
- entity/system of interest؛
- stakeholder و concern؛
- viewpoint و model؛
- architecture decision و correspondence؛
- تفکیک architecture از architecture description؛
- جلوگیری از یکی‌گرفتن product module با service/process/package.

Official: https://www.iso.org/standard/74393.html

### ISO/IEC/IEEE 15288:2023 — System life-cycle processes

کاربرد در Vitreum:
- stakeholder needs، system definition، architecture، verification، validation، operation و evolution؛
- اجرای iterative/concurrent به‌جای waterfall اجباری؛
- اجازهٔ بازگشت به تعریف سیستم وقتی evidence جدید فرض قبلی را رد می‌کند.

Official: https://www.iso.org/standard/81702.html

### ISO 9241-210:2019 — Human-centred design

کاربرد در Vitreum:
- UX بخشی از product definition است، نه polish نهایی؛
- context of use، user needs، prototype/evaluation و iteration؛
- مخصوصاً برای onboarding، official connect، second login، approval، escalation و recovery.

Official: https://www.iso.org/standard/77520.html

### ISO/IEC 25010:2023 — Product quality model

کاربرد در Vitreum:
- requirement فقط feature نیست؛
- reliability، security، compatibility، performance، interaction capability، maintainability/flexibility و safety به acceptance مرتبط‌اند؛

### اصول اجباری interaction و external surfaces در کل پروژه

این قواعد **REQUIRED** و cross-project هستند، نه مخصوص Instagram:

- business/domain state باید از signal پایدار و semantic مثل authenticated session، provider/platform identity، server contract یا explicit state machine استنتاج شود؛ وقتی چنین signalی وجود دارد، text، CSS، DOM link، screen copy یا layout نباید مبنای success/failure/identity باشد.
- هر surface تعاملی متعلق به provider/site باید رفتار طبیعی همان source را حفظ کند: focus، keyboard، touch، scroll، selection، native form controls و source-owned affordanceهایی مثل password reveal نباید با overlay یا policy مصنوعی Vitreum از بین بروند مگر یک الزام صریح product/safety آن را ضروری کند.
- product chrome نباید viewport حیاتی provider را بی‌دلیل بپوشاند یا کوچک کند؛ mobile acceptance باید usable viewport و safe-area واقعی را بررسی کند.
- بعد از success معتبر در یک handoff خارجی، interaction خارجی باید فوراً متوقف شود، visual context حفظ شود، confirmation کوتاه و outcome-based خود Vitreum با next step روشن نمایش داده شود، و viewer خارجی حذف شود؛ provider post-login onboarding نامرتبط نباید به journey مشتری نشت کند.
- default یا limitation ابزار ثالث که با این اصول تعارض دارد باید در adapter boundary به‌شکل generic و قابل‌جایگزینی configure/patch شود؛ DOM hack یا provider-specific workaround مجاز نیست.
- secret می‌تواند فقط به‌اندازه لازم برای رفتار native source در channel خصوصی و کوتاه‌عمر عبور کند؛ logging، persistence، analytics یا واردکردن آن به model/telemetry ممنوع است.
- motion فقط برای حفظ context و توضیح state transition مجاز است: کوتاه، restrained، بدون افزودن waiting و با احترام به reduced-motion.
- quality attribute باید جایی که مهم است measurable شود.

Official: https://www.iso.org/standard/78176.html

### NIST AI RMF 1.0 + Generative AI Profile

کاربرد در Vitreum:
- Govern / Map / Measure / Manage برای قابلیت‌های AI؛
- evaluation قبل و همراه implementation؛
- prompt injection، tenant isolation، tool authorization، model/provider failure و human control جزو design هستند.

Official:
- https://www.nist.gov/itl/ai-risk-management-framework
- https://www.nist.gov/publications/artificial-intelligence-risk-management-framework-generative-artificial-intelligence

## 1.3 برچسب‌های semantic/evidence

این سند از برچسب‌های زیر استفاده می‌کند:

- **[INVARIANT]** اصل با ثبات بالا. تغییر ممکن است، اما فقط با تصمیم صریح مالک و ثبت rationale/change impact.
- **[DECIDED]** تصمیم فعلی و صریح محصول/مالک.
- **[REQUIRED]** requirement معتبر فعلی.
- **[HYPOTHESIS]** فرضیهٔ معقول که باید با evidence سنجیده شود.
- **[OPEN]** تصمیم عمداً باز؛ implementation حق ندارد آن را با فرض پنهان ببندد.
- **[ACCEPTED]** capability/implementation دارای evidence پذیرفته‌شده.
- **[PROVEN-LEGACY]** evidence تاریخی مفید؛ قرارداد rewrite نیست.
- **[DEFERRED]** عمداً تا اولین consumer/evidence لازم عقب افتاده است.
- **[SUPERSEDED]** تصمیم/تعریف قدیمی که دیگر authority ندارد.

---

# 2. مدل ثبات: چه چیزی باید سخت‌تر یا آسان‌تر تغییر کند؟

Vitreum پنج لایهٔ ثبات دارد.

| Layer | محتوا | سرعت تغییر مجاز | authority/change mechanism |
|---|---|---:|---|
| **L0 — Product Intent** | مسئله، مخاطب، outcome، اصول بنیادی | بسیار آهسته | owner decision + update همین سند + rationale |
| **L1 — Product Concept** | capabilityها، operating scenarios، boundaries، semantics | آهسته/کنترل‌شده | evidence/owner decision + همین سند |
| **L2 — Requirements & Quality** | requirementها، UX needs، acceptance/quality attributes | iterative | requirement/change record + همین سند/ADR در صورت ساختاری بودن |
| **L3 — Architecture Contracts** | source-of-truth، interfaces، provider boundaries، ADRها | قابل‌تکامل | ADR/architecture evidence؛ نباید L0/L1 را تغییر دهد |
| **L4 — Implementation & Runtime** | package/framework/model/provider version/task/code/deploy | سریع | Shrimp/code/CI/Handoff؛ نباید semantic authority ایجاد کند |

**قانون جهت تغییر:**

```text
L0/L1  -> constrain -> L2 -> constrain -> L3 -> constrain -> L4
```

هیچ task، framework، provider یا implementation detail حق ندارد جهت این زنجیره را برعکس کند.

مثال ممنوع:

```text
"Zernio workflow این‌طور کار می‌کند"
=> پس Vitreum باید Business Truth را همان‌طور مدل کند
```

مثال درست:

```text
Vitreum requirement / policy
=> narrow capability contract
=> Zernio adapter اگر مناسب بود
```

---

# 3. کنترل تغییر و جلوگیری از انحراف محصول

## 3.1 تغییر L0/L1

اگر تعریف محصول، مخاطب، outcome، capability boundary یا operating model واقعاً عوض شود:

1. تصمیم باید صریح باشد؛
2. بخش مربوط در همین سند در همان checkpoint به‌روز شود؛
3. rationale و impact ثبت شود؛
4. downstream docs/tasks بررسی شوند؛
5. تصمیم قدیمی در صورت اهمیت به‌عنوان superseded قابل‌ردگیری بماند.

کد یا Shrimp به‌تنهایی نمی‌تواند product definition را تغییر دهد.

## 3.2 تغییر L2/L3

اگر requirement، source-of-truth، interface یا architecture مهم عوض شود:

- reference در صورت تغییر semantics به‌روز می‌شود؛
- تصمیم فنی مهم با ADR ثبت می‌شود؛
- acceptance criteria باید با requirement جدید traceable باشد.

## 3.3 تغییر L4

framework، package، model provider، database technology، queue، browser implementation و deployment detail می‌توانند بدون تغییر این سند عوض شوند **اگر product semantics و architecture contract حفظ شوند**.

## 3.4 اصل «OPEN means OPEN»

موضوعی که `[OPEN]` است نباید برای راحتی implementation به تصمیم پنهانی تبدیل شود.

اگر task به تصمیم باز وابسته شد:
- یا evidence spike انجام می‌شود؛
- یا contract حداقلی ساخته می‌شود که تصمیم را به تعویق می‌اندازد؛
- یا task متوقف/بازطراحی می‌شود.

## 3.5 latest owner decision

تصمیم صریح جدید مالک می‌تواند این سند را supersede کند، اما باید در همان checkpoint به سند برگردانده شود. Chat history به‌تنهایی source of record پایدار نیست.

---

# 4. Authority Map — برای هر سؤال کجا را بخوانیم؟

یک hierarchy خطی برای همهٔ انواع حقیقت اشتباه است. authority بر اساس **نوع سؤال** تعیین می‌شود:

| سؤال | authority |
|---|---|
| Vitreum چیست/چرا/برای چه کسی؟ | **این سند** |
| capability/boundary/operating scenario معتبر چیست؟ | **این سند** |
| موضوعی DECIDED یا OPEN است؟ | **این سند** + latest explicit owner decision |
| architecture decision فنی پذیرفته‌شده چیست؟ | این سند -> architecture lock/ADR/supporting architecture |
| الان دقیقاً چه taskی فعال است؟ | Shrimp + `HANDOFF_CURRENT.md` |
| چه چیزی واقعاً implement شده؟ | source code + migration + generated contract |
| چه چیزی verify/accept شده؟ | exact SHA + GitHub-hosted CI/live acceptance receipt |
| چه چیزی historical evidence است؟ | `docs/evidence/` و legacy/research docs |
| provider فعلی چه capabilityهایی دارد؟ | provider operating model + live provider docs/evidence |
| onboarding یکپارچه، نقشهٔ پیاده‌سازی/معماری، نقشهٔ source و protocol ادامهٔ session کجاست؟ | **`VITREUM_PRODUCT_ONBOARDING.md`** (verified onboarding entrypoint/map؛ معنای محصول همچنان در همین سند است) |
| وضعیت عملیاتی/تحویل جاری (baseline، release، CI، artifact، next action) کجاست؟ | **`HANDOFF_CURRENT.md`** + live Git/CI/runtime evidence (تاریخچهٔ handoff در `docs/evidence/handoffs/`) |
| چه تصمیم/تغییر AI/Knowledge در Gate-B معتبر است؟ | این سند + `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md` (اصلاح‌شده 2026-12-19) + `research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md` + `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md` |

**در conflict:** implementation truth می‌تواند بگوید محصول هنوز چیزی را ندارد؛ نمی‌تواند بگوید محصول باید معنای دیگری داشته باشد.

---

# 5. Vitreum در یک نگاه

## 5.1 تعریف یک‌جمله‌ای

**[INVARIANT]** Vitreum یک پلتفرم چندمستاجری برای کمک به کسب‌وکارها در **ادارهٔ مجاز حضور اجتماعی، اجرای عملیات رشد/رابطه/محتوا و تبدیل آن فعالیت‌ها به outcome قابل‌اندازه‌گیری** است؛ هوش AI و providerها ابزارهای قابل‌تعویض این هدف‌اند، نه خود محصول.

## 5.2 مسئله‌ای که حل می‌کنیم

یک کسب‌وکار کوچک/متوسط معمولاً چند مسئلهٔ جدا اما مرتبط دارد:

- حساب اجتماعی دارد ولی عملیات روزمره پراکنده و دستی است؛
- نمی‌داند چه interaction/content/action واقعاً به هدف کسب‌وکار کمک می‌کند؛
- پیام، comment، lead، booking و follow-up از هم جدا می‌مانند؛
- محتوا به strategy و outcome وصل نیست؛
- ابزارهای automation معمولاً execution را ارائه می‌دهند ولی business context/learning محدود است؛
- ابزارهای AI ممکن است پیشنهاد تولید کنند ولی اختیار، state، safety و attribution قابل‌اعتماد ندارند.

Vitreum قرار است این شکاف را به‌صورت یک سیستم منسجم کاهش دهد.

## 5.3 North Star محصول

**[INVARIANT]**

> **Business intent -> authorized social operation -> observable outcome -> learning**

یا به زبان عملیاتی:

```text
Understand the business
  -> observe relevant reality
  -> decide/propose
  -> authorize
  -> execute through the right capability
  -> measure
  -> learn/revise
```

این loop جهت محصول است؛ schema یا AI architecture نهایی نیست.

## 5.4 Vitreum چه چیزی نیست؟

Vitreum به‌تنهایی هیچ‌کدام از این‌ها نیست:

- Zernio wrapper؛
- Instagram bot؛
- DM chatbot؛
- scheduler ساده؛
- agent swarm؛
- RAG demo؛
- CapCut clone؛
- video generator؛
- analytics dashboard؛
- browser automation framework.

این‌ها ممکن است capability/substrate/provider باشند، اما product identity را تعریف نمی‌کنند.

---


# 5A. Business context & commercial hypotheses

این بخش context کسب‌وکار را از onboarding قبلی حفظ می‌کند، اما هیچ package/module definition قدیمی را دوباره authoritative نمی‌کند. مگر جایی که صریحاً `[DECIDED]` آمده، این بخش **فرضیهٔ قابل‌آزمون** است.

## 5A.1 مخاطب و مرز بازار

**[DECIDED]** Vitreum برای کسب‌وکارهایی است که می‌خواهند فعالیت اجتماعی‌شان به نتیجهٔ واقعی کسب‌وکار متصل شود؛ محصول به یک صنعت واحد محدود نشده است.

**[HYPOTHESIS]** مشتری اولیهٔ مناسب احتمالاً کسب‌وکار کوچک/متوسطی است که:
- ارتباط مستقیم با lead/customer دارد؛
- Instagram/social channel برای acquisition/relationship مهم است؛
- owner/team ظرفیت عملیات دستی محدود دارد؛
- رزرو، فروش، consultation یا service conversion برایش outcome معنادار است.

**[OPEN]** ICP دقیق، صنعت، جغرافیا، توان پرداخت، acquisition channel و segmentation نهایی.

تفکیک actorها:
- paying customer = کسب‌وکار؛
- Vitreum user = مالک/عضو تیم؛
- end customer/lead = فردی که با کسب‌وکار تعامل می‌کند؛
- external provider = Meta/Zernio/AI/storage/booking و سایر سرویس‌ها.

## 5A.2 Value Proposition — فرضیهٔ فعلی

| Dimension | Current hypothesis |
|---|---|
| Customer jobs | ادارهٔ حضور اجتماعی، پاسخ/پیگیری، انتشار، تعامل رشد، کاهش کار تکراری، اتصال فعالیت به outcome |
| Pains | ابزارهای پراکنده، context گم‌شده، automation بدون business understanding، AI غیرقابل‌اعتماد، محتوای بدون هدف، دشواری سنجش اثر |
| Desired gains | کنترل واحد، عملیات سریع‌تر، human oversight، اقدام قابل‌ردگیری، content/interaction هدفمند، outcome visibility |
| Product relievers | product-owned truth/state، provider adapters، deterministic authorization، durable execution، escalation/recovery، audit |
| Differentiation hypothesis | اتصال business intent + account operation + future intelligence + measurable outcome در یک product system |

**[OPEN]** شدت pain، willingness-to-pay و مزیت رقابتی باید با مشتری واقعی اثبات شود. Architecture به‌تنهایی product-market fit نیست.

## 5A.3 Outcome hierarchy

جهت اندازه‌گیری:

```text
Business outcome
  <- conversion
  <- relationship / qualified lead
  <- qualified audience / reach
  <- content & interaction
  <- operational activity
```

like/view/follower/post count به‌تنهایی business success نیستند؛ signal هستند.

## 5A.4 Business Model Canvas — hypothesis level

| Component | Current direction | Status |
|---|---|---|
| Customer Segments | social-dependent SMB/service/business teams | broad direction DECIDED; ICP OPEN |
| Value Proposition | authorized social operation + intelligence + measurable outcomes | HYPOTHESIS |
| Channels | sales/demo/referral/product onboarding | OPEN |
| Customer Relationship | setup, trust/knowledge onboarding, owner control, support | REQUIRED direction; operating model OPEN |
| Revenue | business subscription/usage/entitlement model | OPEN |
| Key Activities | product engineering, provider operation, quality/evaluation, support, measurement | REQUIRED |
| Key Resources | customer-authorized data/state, software, provider access, AI/compute/storage, team | REQUIRED categories |
| Key Partners | Meta/Instagram, Zernio, AI/compute/storage/booking providers as needed | Zernio current; rest capability-driven |
| Cost Structure | social/API, inference, media compute/storage/transfer, browser/network, operations/support | categories known; numbers OPEN |

## 5A.5 Unit economics & scale hypotheses

برای هر tenant باید در آینده قابل‌اندازه‌گیری باشد:
- social/API usage؛
- AI/inference cost؛
- media processing/storage/transfer؛
- browser/network route cost؛
- support/operational burden؛
- error/retry cost؛
- revenue/entitlement.

Gross-margin-like view:

```text
periodic customer revenue - attributable variable service cost
```

CAC، payback، churn، ARPA، activation و conversion فقط بعد از customer evidence معتبر می‌شوند.

**[HISTORICAL OWNER TARGET / still useful planning envelope]** early planning used approximately 10 active businesses and then 50 as calibration/scale checkpoints. این عدد architecture requirement دائمی نیست؛ برای جلوگیری از speculative scale استفاده می‌شود تا اندازه‌گیری قبل از infrastructure expansion انجام شود.

---

# 6. Product Kernel فعلی — چیزی که قبل از هوش بالاتر باید اثبات شود

**[DECIDED — current foundation strategy]** قبل از freeze کردن تعریف نهایی Coach/Admin/Content، Vitreum باید نشان دهد که **Account Operating Plane** واقعی دارد.

## 6.1 Vitreum Product Identity

کاربر ابتدا در خود Vitreum هویت و session مستقل دارد.

**[REQUIRED]**
- product user/tenant/session از social provider مستقل است؛
- disconnect اجتماعی نباید product identity را حذف کند؛
- tenant boundary در تمام stateهای writable حفظ می‌شود.

## 6.2 Official Social Control Plane

Provider رسمی فعلی: **Zernio**.

نقش:
- official account authorization/token lifecycle؛
- provider account identity/health؛
- signed events؛
- provider-supported publishing/inbox/comments/analytics/automation؛
- delivery/error/rate/billing metadata در حدی که Vitreum مصرف می‌کند.

**[INVARIANT]** Zernio product brain نیست.

**[INVARIANT]** Vitreum نباید کورکورانه تمام Zernio API را mirror کند؛ مرز implementation، surface مرتبط با Instagram/Vitreum است. اما داخل این مرز، classification/catalog/schema به‌تنهایی implementation محسوب نمی‌شود: هر operation مرتبط و مفید برای Vitreum باید در surface مناسب customer یا Owner/Operator واقعاً `implemented_consumable` باشد، یا همان operation با دلیل و provider evidence به‌صورت صریح توسط owner exclude شود. Agent حق ندارد `optional`، `provider_operator` یا `catalog_only` را مترادف «لازم نیست پیاده شود» بگیرد یا exclusion را خودش معادل completeness approve کند.

**[REQUIRED] Existing-connection recovery / reconciliation:**
- اگر provider connection معتبر از قبل در Zernio وجود دارد ولی canonical binding محلی Vitreum گم/قدیمی/جابجا شده است، Vitreum باید بتواند همان connection را بدون ساخت duplicate provider state دوباره adopt/reconcile کند؛
- recovery باید account/profile را server-side از خود provider دوباره بخواند و health + stable Instagram `platformUserId` را verify کند؛ username، ترتیب list یا browser state به‌تنهایی authority نیست؛
- recovery نباید stable platform identity یک tenant را silently با identity دیگری جایگزین کند و provider account/platform identity نباید بین tenantها دوباره bind شود؛
- صرفاً برای بازسازی local canonical binding نباید provider disconnect/reconnect/delete/move اجرا شود؛
- break-glass/operator adoption از customer-facing Connect/Reconnect جداست و باید با authorization سروری محدود و audit/evidence قابل‌ردگیری انجام شود.

## 6.3 Instagram Coaching Plane

برخی interactionها ممکن است در official API موجود، کافی یا مناسب نباشند. برای این دسته، Vitreum یک browser-session capability جدا دارد.

**[DECIDED]** customer-facing flow دو اتصال جدا دارد:

1. official Instagram connection از مسیر Zernio؛
2. فقط در صورت فعال‌سازی Instagram Coaching، login دوم داخل durable browser profile مشتری.

**[DECIDED]** runtime مربوط به Vitreum Browser plane یک **Vitreum Browser اختصاصی** است: یک runtime استاندارد Chromium-compatible تحت کنترل Vitreum با یک active runtime slot در Phase 1 و یک profile durable برای هر customer. Developer Browser دیگر runtime هدف محصول نیست. exact browser distribution یک implementation detail قابل‌تعویض پشت `RuntimeBackend` است.

**[REQUIRED]** browser safety/normality:
- رفتار پایهٔ مرورگر استاندارد و پایدار Chromium-compatible حفظ می‌شود؛
- profile/fingerprint عمداً randomize/spoof نمی‌شود؛
- anti-detect/stealth/CAPTCHA-bypass/platform-detection-evasion معماری پیش‌فرض نیست؛
- inactive customer profile نیازمند browser process دائماً فعال نیست؛
- Phase 1 فقط یک logical active browser runtime slot می‌خواهد؛
- profile هر customer باید علاوه بر working `user-data-dir` یک artifact مستقل از runtime/server داشته باشد که روی host/path سازگار دیگر restore شود؛ route/proxy identity از profile identity جدا می‌ماند؛
- checkpoint/restore profile نباید برای customerهای inactive نیازمند browser process دائماً فعال باشد؛
- zero-ban guarantee ادعا نمی‌شود و risk با stop-on-challenge/restriction و calibration تجربی مدیریت می‌شود.

**[REQUIRED]** login دوم / recovery:
- در اولین activation یا فقط وقتی Instagram واقعاً re-auth/recovery لازم دارد، Vitreum یک handoff کوتاه‌مدت از real `instagram.com` داخل همان durable customer profile نشان می‌دهد؛
- Phase 1 این handoff را فقط برای mobile view و به‌صورت full-screen/near-edge-to-edge با **همان معماری قبلی FloeBrowser `DOMBrowserView`: live semantic DOM projection پیوسته/event-driven از همان tab واقعی Instagram** و interaction طبیعی touch/keyboard ارائه می‌دهد؛ این presentation architecture برای Advanced Second Login قفل است. whole-page screenshot/MJPEG/video/WebRTC/CDP screencast/full-page canvas/VNC یا هر remote-desktop/raster transport برای browser surface ممنوع است، حتی به‌عنوان fallback؛
- کاربر credential/challenge را مستقیماً در Instagram وارد می‌کند؛
- Vitreum username/password/OTP form جعلی نمی‌سازد و credential/challenge را در state/log خود ذخیره نمی‌کند؛
- exact expected Instagram identity بعد از login verify می‌شود؛
- بعد از login موفق viewer بسته و runtime interactive آزاد می‌شود، اما profile/session durable باقی می‌ماند؛ routine product use نباید دوباره login بخواهد مگر Instagram واقعاً re-authentication لازم کند؛
- routine restart/profile switch/server replacement نباید به‌تنهایی login را از بین ببرد؛ cross-host restore باید با همان portable profile artifact قابل اثبات باشد؛
- سه لایهٔ **Dedicated Vitreum Browser runtime**، **network route** و **presentation/projection** مستقل‌اند: Xray/Psiphon/Flame یا هر route بعدی فقط network adapter موقت/قابل‌تعویض است و نه بخشی از browser identity است نه presentation؛ تغییر یا خرابی route حق تغییر FloeBrowser/DOM projection را ایجاد نمی‌کند؛
- هیچ Agent/Codex حق ندارد FloeBrowser را صرفاً به‌خاطر defect، deadline یا integration difficulty جایگزین کند. ترتیب مجاز: current upstream FloeBrowser + `DOMBrowserView` → fix integration/config → smallest maintainable FloeBrowser patch/fork. اگر بعد از evidence هنوز invariant حل نشد، Agent باید stop کند و تصمیم معماری بعدی را از owner بگیرد؛ ابزار هم‌کلاس یا implementation دستی فقط با owner decision صریح مجاز است.

## 6.4 چرا دو plane داریم؟

```text
Official Plane (Zernio/API)
    +
Advanced Plane (authorized customer browser session)
    =
Account Operating Plane
```

هر operation باید از مناسب‌ترین و امن‌ترین plane عبور کند.

**[OPEN]** دقیقاً کدام future actions از کدام plane استفاده خواهند کرد، capability-by-capability و بر اساس provider/platform evidence تعیین می‌شود.

## 6.5 automation safety

وجود browser session مساوی «امن بودن هر automation» نیست.

**[REQUIRED]** Advanced actions باید:
- owner/customer authorized باشند؛
- exact account/profile/network context را قبل از write اثبات کنند؛
- fail-closed باشند؛
- restriction/challenge را detect و توقف کنند؛
- cooldown/eligibility/policy قابل‌اندازه‌گیری داشته باشند؛
- outcome/read-back و audit داشته باشند.

**[OPEN]** sustainable rate/risk envelope برای like/comment/follow و actionهای مشابه باید با calibration واقعی تعیین شود؛ zero-ban guarantee ممکن نیست.

---

# 7. Intelligence/Product Areas — نام‌ها شناخته‌شده‌اند، تعریف نهایی هنوز OPEN است

در اسناد تاریخی و طراحی از سه نام **Admin / Coach / Content** استفاده شده است. این نام‌ها برای continuity مفیدند اما در این مرحله **تعریف محصولی نهایی محسوب نمی‌شوند**.

## 7.1 Admin — working label

**[OPEN]** تعریف نهایی، UX، autonomy و contract.

Working intent:
- عملیات رابطه/حضور روزمرهٔ کسب‌وکار؛
- conversation/lead/comment/booking/escalation در صورت نیاز؛
- استفاده از Business Truth و policy؛
- اجرای action فقط از deterministic authorized boundary.

نباید از نام Admin نتیجه گرفت که:
- صرفاً DM bot است؛
- coordinator کل Vitreum است؛
- حتماً یک AI agent واحد دارد.

## 7.2 Coach — working label

**[OPEN]** تعریف نهایی job، output contract، model/runtime و UX.

Working intent:
- observe evidence/trends/context؛
- تشخیص فرصت/مسئله؛
- پیشنهاد اینکه چه کاری، چرا، چه زمانی و با چه targetی انجام شود؛
- تعریف hypothesis/measurement/review/stop criteria؛
- تولید directive قابل‌بررسی، نه اجرای مستقیم credentialed action.

نباید از نام Coach نتیجه گرفت که:
- multi-agent لازم است؛
- growth advice فعلی final است؛
- action quota یا playbook تاریخی requirement محصول است.

## 7.3 Content — working label

**[OPEN]** تعریف نهایی breadth، UX و generation/editing stack.

Working intent:
- تبدیل brief/assets/business intent به publishable content؛
- professional photo/video editing؛
- generation فقط جایی که value/quality/cost توجیه دارد؛
- QC/approval/provenance/rights؛
- اتصال به publishing و measurement.

Current product direction می‌تواند **CapCut-class capability floor برای workflowهای Instagram** را benchmark کند، اما «feature parity با کل CapCut» requirement پذیرفته‌شده نیست.

## 7.4 قانون فعلی

**[DECIDED]** تا پایان capability foundation، implementation نباید تعریف دقیق این سه area را از روی convenience فنی freeze کند.

---

# 8. Stakeholders و actor model

| Actor | Need / concern | authority |
|---|---|---|
| Business Owner / Customer | کنترل، outcome، امنیت، سادگی، قابلیت مداخله | business facts، goals، permissions، approvals |
| End customer / lead | پاسخ صحیح، احترام به privacy، تجربهٔ قابل‌اعتماد | منبع تعامل خارجی؛ authority روی truth کسب‌وکار ندارد |
| Vitreum Owner/Operator | سلامت سرویس، policy، cost، incident/recovery | operator control plane طبق RBAC |
| Social Provider | transport/platform capability | token/session/provider execution truth فقط |
| Browser Runtime | اجرای session واقعی Advanced | runtime state؛ product truth نیست |
| AI Model/Provider | reasoning/classification/drafting | هیچ durable authority ذاتی ندارد |
| Human owner/team | escalation/approval/correction | تصمیم انسانی در scope مجاز |

---

# 9. Customer operating scenarios

این سناریوها product completeness را می‌سنجند. implementation ممکن است تغییر کند، ولی حذف سناریو نیازمند product decision است.

## S01 — Vitreum signup/login

کاربر می‌تواند با **Google Sign-In/Sign-Up (OIDC با subject تأییدشده)** یا با **username + password متعلق به Vitreum** وارد شود؛ این credentialها با Instagram/provider اجتماعی یکی نیستند. مسیر Google که در task مجاز مالک (2026-12-11/12) پیاده شد، در اولین ورود معتبر Google برای subject جدید user/tenant می‌سازد؛ مسیر username/password برای accountهای provisionشده است و self-registration عمومی با password وجود ندارد. login موفق همان Vitreum user/tenant موجود را resolve می‌کند و session امن را شروع می‌کند. Google Calendar scopes بخشی از sign-in عادی نیستند و Calendar runtime هنوز پیاده نشده است.

## S02 — Initial Instagram connect

بعد از login، تجربه اصلی و متمرکز کاربر یک onboarding ساده برای **Connect your Instagram account** است. provider authorization و verification در لایه فنی انجام می‌شود، اما نام provider، profile/account id، binding، API و اصطلاحات فنی نباید در UI مشتری دیده شوند. بعد از موفقیت، Vitreum اتصال حساب را به زبان بیزینسی و قابل‌فهم نشان می‌دهد.

## S03 — Provider event ingress

signed event می‌رسد، قبل از side effect verify می‌شود، account->tenant route، durable identity/dedupe/replay و correlation ایجاد می‌شود.

## S04 — Enable Instagram Coaching

Instagram Coaching یک feature/page جداست و **فقط بعد از اتصال اولیه سالم Instagram** در منوی همبرگری دیده/فعال می‌شود. Dashboard نباید Advanced را به‌عنوان card هم‌سطح اتصال اولیه نمایش دهد. زبان مشتری باید outcome-based باشد؛ مثال مناسب: **Activate Instagram Coaching**. اصطلاحاتی مثل second login، durable profile، provider، browser slot یا binding فقط implementation language هستند و نباید copy اصلی UI باشند.

## S05 — Second Instagram login

Vitreum live view کوتاه‌مدت از real Instagram session در durable customer browser profile ارائه می‌دهد؛ credentials مستقیماً به Instagram می‌روند؛ identity mismatch fail-closed است.

## S06 — Read-only Advanced automation

system می‌تواند profile/session/network درست را فعال کند و read-only state را repeatably مشاهده کند، بدون leak بین customerها.

## S07 — Controlled Advanced write

با authorization صریح، فقط یک action موردنظر اجرا می‌شود، read-back/audit دارد و failure typed است.

## S08 — Inbound relationship workflow

**[OPEN final behavior]** provider event به future relationship/conversation capability تحویل می‌شود، knowledge/policy/human control در صورت نیاز وارد می‌شود و external write deterministic باقی می‌ماند.

## S09 — Unknown answer / human escalation

**[OPEN design]** سیستم باید بتواند «نمی‌دانم/نیاز به مالک» را به‌عنوان مسیر سالم اجرا کند و بعد از پاسخ انسانی resume شود.

## S10 — Content creation/publish

**[OPEN final product]** brief/assets -> edit/generate -> QC -> approval -> publish package -> official publish -> publish identity/outcome.

## S11 — Growth decision/intervention

**[OPEN final product]** evidence -> hypothesis/recommendation -> scoped directive -> authorization/execution -> measurement/review.

## S12 — Failure/restart/provider outage

system باید durable state را از model/process memory جدا نگه دارد؛ retry/replay نباید duplicate external action بسازد.

## S13 — Tenant isolation and exit

هیچ customer state نباید به tenant دیگر leak کند؛ retention/export/deletion باید product policy مشخص داشته باشد.

---

# 10. Capability map — semantic ownership، نه microservice map

۱۲ bounded context فعلی همچنان ابزار مفیدی برای ownership هستند. آن‌ها service topology نهایی نیستند.

1. **Customer / Business Control Plane**
2. **Knowledge Studio / Business Knowledge**
3. **Conversation & Relationship**
4. **Booking / Commerce**
5. **Strategy / Growth Decision**
6. **Plan Compilation / Orchestration**
7. **Social Execution**
8. **Community / Advanced Growth Interaction**
9. **Content System**
10. **Human / Owner Escalation**
11. **Measure / Attribution**
12. **AI Runtime / Model Gateway**

**[INVARIANT]** bounded context یعنی semantic ownership؛ نه الزام به network service، microservice، process یا database جدا.

---

# 11. Source-of-truth rules

این قواعد برای جلوگیری از product drift مهم‌تر از framework هستند.

| Concept | Product-owned truth / authority | نباید authoritative شود |
|---|---|---|
| Vitreum user/session/tenant | Vitreum Identity/Customer state | Zernio/browser/model |
| Business facts/rules | approved Business Knowledge | model memory/provider notes |
| Official social token/session | official provider | Vitreum plaintext secret store |
| Canonical account binding | Vitreum Social mapping validated against provider | username mutable alone |
| Vitreum Browser login | durable customer browser profile | global machine browser state |
| Inbound provider event identity | Vitreum durable event store | process memory/log only |
| Conversation state | future Vitreum Conversation owner | LLM chat history alone |
| Booking/commerce truth | configured deterministic booking/commerce source | model guess |
| Content provenance/rights | future product asset/provenance record | generation model metadata alone |
| Metrics/outcomes | normalized measurement + source lineage | Coach/model narrative |
| External action authorization | deterministic Vitreum policy/application service | model confidence/text |
| AI reasoning result | proposal/evidence artifact as needed | durable business truth by default |

---

# 12. Cross-domain semantic contracts

این نام‌ها schema نهایی نیستند؛ هدفشان جلوگیری از مخلوط‌شدن semantics است.

## 12.1 Business Fact / Knowledge Item

ویژگی‌های لازم در هر representation نهایی:
- tenant ownership؛
- provenance/source؛
- version/effective/update time؛
- approval/confidence policy؛
- visibility؛
- optional relationships.

## 12.2 Social Event

حداقل semantics:
- provider event identity؛
- tenant/account route؛
- event type؛
- observed/received time؛
- payload integrity/hash؛
- correlation/replay identity.

## 12.3 Proposed Directive

future intelligence می‌تواند پیشنهاد typed تولید کند، اما proposal برابر authorization نیست.

## 12.4 Action Intent / Authorized Command

external write فقط بعد از:
- tenant authorization؛
- policy/capability validation؛
- idempotency/correlation؛
- deterministic dispatch.

## 12.5 Outcome / Evidence

result باید به action/content/conversation/plan قابل‌ردگیری باشد و missing evidence صریح بماند.

---

# 13. Provider strategy

## 13.1 Zernio امروز

**[DECIDED]** Zernio provider رسمی فعلی social transport/control است.

## 13.2 Replaceability

**[INVARIANT]** provider-specific SDK/types نباید در product domain semantics پخش شوند.

الگوی مطلوب:

```text
Product use case
  -> narrow capability port
  -> provider adapter
  -> Zernio today / another provider later
```

## 13.3 عدم lowest-common-denominator abstraction

یک interface عظیم `ISocialProvider` که همه providerها را مصنوعی یکسان فرض کند هدف نیست.

بهتر:
- AccountLifecycle capability؛
- EventIngress capability؛
- Publishing capability؛
- Messaging capability؛
- Comments/Engagement capability؛
- Insights capability؛
- provider-specific capability descriptor در صورت نیاز.

## 13.4 consumer-backed wiring

وجود endpoint در provider requirement ساخت آن در Vitreum نیست.

یک capability زمانی wire می‌شود که:
- current product journey آن را مصرف کند؛ یا
- evidence spike برای تصمیم مشخص لازم باشد.

---

# 14. AI boundary

**[INVARIANT]** AI infrastructure replaceable است.

Model ممکن است:
- interpret؛
- classify؛
- rank؛
- draft؛
- plan/propose؛
- extract/transform؛
- tool proposal تولید کند.

Model به‌تنهایی مالک این‌ها نیست:
- auth/tenant permission؛
- provider/browser credential؛
- Business Truth؛
- durable conversation state؛
- idempotency؛
- scheduling/cooldown/rate guard؛
- external action dispatch؛
- irreversible state transition؛
- billing/accounting truth.

**[OPEN]** model providers، model allocation، RAG، embeddings، memory، agent framework و orchestration stack.

---

# 15. UX principles

## 15.1 Human-centred flow

UXهای پرریسک باید همزمان با feasibility ساخته و ارزیابی شوند، نه بعد از backend completion.

## 15.2 Progressive disclosure

customer نباید مجبور باشد تفاوت‌های داخلی provider/runtime را بداند، اما باید state مهم را بفهمد:
- official connection connected/needs reconnect/disconnected؛
- Advanced enabled/needs login/healthy/restricted؛
- action requires approval/was executed/failed؛
- human intervention needed.

## 15.3 Credentials

Vitreum credential UI برای Instagram clone نمی‌کند.

## 15.4 Failure UX

success تنها journey نیست. design باید حداقل این حالت‌ها را پوشش دهد:
- identity mismatch؛
- reconnect؛
- provider failure؛
- browser session expired؛
- challenge/restriction؛
- insufficient business knowledge؛
- human approval/escalation؛
- action failed/unknown outcome.

## 15.5 Phase-1 customer surface — mobile only

**[DECIDED]** در Phase 1، customer-facing Vitreum یک **mobile-view product** است. desktop-view یک surface یا acceptance target مستقل نیست.

**[REQUIRED]** signup/login، official Instagram connect، Dashboard، Instagram Coaching و second-login UX باید mobile-first طراحی و با viewport/touch موبایل ارزیابی شوند. معیار طراحی، بهترین تجربهٔ کاربری موبایل است، نه سازگار کردن یک desktop layout با صفحهٔ کوچک.

**[REQUIRED]** desktop browser می‌تواند برای توسعه/اپراتوری rendering داشته باشد، اما نباید requirement، layout target یا UX compromise جدیدی به Phase 1 تحمیل کند.

**[DECIDED — 2026-12-13 OWNER REAFFIRMATION]** UX نهایی Phase 1 برای second login یک **mobile-only full-screen/near-edge-to-edge real-Instagram handoff** روی همان Dedicated Vitreum Browser/profile و با **FloeBrowser `DOMBrowserView` live DOM projection** است. کاربر باید همان حس طبیعی implementation قبلی را داشته باشد و متوجه remote/cast layer نشود. whole-page screenshot/MJPEG/video/WebRTC/CDP screencast/full-page canvas/VNC یا هر raster/remote-desktop browser surface ممنوع است و حتی runtime fallback هم نیست. viewer فقط برای first auth یا re-auth/recovery واقعی باز می‌شود؛ بعد از authentication موفق، Advanced به‌عنوان Active دیده می‌شود و routine use login UI ندارد. resource model همان یک logical active runtime slot است و customerهای inactive فقط profile artifact durable دارند، نه browser process دائمی. هر replacement از FloeBrowser—حتی با ابزار هم‌کلاس—نیازمند evidence و تصمیم معماری صریح owner است.

---

# 16. Quality & safety requirements

این فهرست exhaustive نیست؛ quality model با رشد محصول تکمیل می‌شود.

## 16.1 Security

- tenant isolation؛
- least privilege؛
- no secret leakage in logs/UI/artifacts؛
- provider/browser secret boundaries؛
- signed event verification؛
- prompt/tool injection controls وقتی AI وارد flow شود.

## 16.2 Reliability

- durable state پیش از side effectهای مهم؛
- external writes idempotent/correlated؛
- restart/replay safe؛
- typed failure؛
- no silent success؛
- SLOها بعد از observable real journeys تعریف می‌شوند.

## 16.3 Compatibility/Replaceability

- provider/model/runtime پشت product-owned contract؛
- current modular monolith اجازهٔ split آینده را بدون semantics migration می‌دهد.

## 16.4 Performance efficiency

- latency/cost بر اساس journey واقعی اندازه‌گیری می‌شود؛
- complexity صرفاً برای hypothetical scale اضافه نمی‌شود.

## 16.5 Interaction capability / usability

- customer journey قابل‌فهم؛
- state/action/permission واضح؛
- recovery قابل‌فهم؛
- sensitive actions دارای confirmation/approval مناسب.

- Phase-1 customer UX باید روی viewportهای رایج موبایل و touch interaction سنجیده شود؛ desktop UX معیار پذیرش Phase 1 نیست.
## 16.6 Maintainability/Flexibility

- single source of product truth؛
- narrow contracts؛
- ADR برای تصمیم‌های ساختاری؛
- dead future API ممنوع؛
- duplicate implementation ممنوع.

## 16.7 Safety

- automation باید fail-closed باشد؛
- restriction/challenge و uncertainty به رفتار aggressive تبدیل نمی‌شود؛
- human control مسیر first-class است.

---

# 17. Environment / delivery invariants

این‌ها product meaning نیستند، اما repository/runtime policy پذیرفته‌شده‌اند.

## 17.1 Branch/environment

- `dev` = تنها branch فعال توسعهٔ روزمره (direct-to-dev) در canonical checkout؛ feature branchهای موجود/worktreeها حفظ می‌شوند و task branch پیش‌فرض ساخته نمی‌شود؛
- `main` = Production source branch و فقط با promotion صریح مالک از `dev` پذیرفته می‌شود؛
- Development/Test endpoint فعلی: `https://vitreum-dev.7x0.ir`؛
- کل دامنه/hostnameهای Vitreum زیر `7x0.ir` فعلاً فقط برای Development/Test هستند و هویت یا دامنهٔ Production محصول محسوب نمی‌شوند؛
- دامنهٔ Production هنوز تعیین نشده و هنگام Production با دامنهٔ دیگری جایگزین می‌شود؛
- public base URL، OAuth origin/callback، homepage/privacy/terms و domain verification باید environment/provider configuration باشند و نباید به‌عنوان مقدار دائمی محصول hard-code شوند؛
- staging environment نداریم.

## 17.2 Writable state separation

Dev/Prod writable DB/session/browser/event/callback state جداست.

## 17.3 Verification

Executable restore/build/typecheck/test/package روی GitHub-hosted CI انجام می‌شود؛ target/Developer Runner محل build پروژه نیست.

## 17.4 Browser runtime

**[DECIDED]** Vitreum Browser runtime مسیر فعلی محصول، **Dedicated Vitreum Browser** است. Vitreum یک normal Chromium-compatible runtime را پشت `RuntimeBackend` کنترل می‌کند؛ customer profile/session logic runtime-independent باقی می‌ماند.

Phase 1 یک active logical runtime slot دارد و customer profileهای durable را در همان slot switch می‌کند. Browser pool، anti-detect stack، fingerprint spoofing و host-global proxy requirement فعلی نیستند. Developer Browser investigation فقط evidence تاریخی برای رد مسیر قبلیِ **customer runtime** است و dependency جاری آن مسیر نیست.

**[DECIDED / SCOPE CLARIFICATION]** کنار گذاشتن Developer Browser فقط به runtime داخلی Vitreum Browser logins مربوط است. Developer Browser همچنان ابزار عمومی Developer/model برای web/operator workflows است: navigation، استفاده از sessionهای مجاز و لاگین‌شده، provider/admin dashboard، گرفتن API key در صورت مجاز بودن، و سایر کارهای وب پروژه. Dedicated Vitreum Browser جایگزین Developer Browser برای این کارهای عمومی نیست.

---

# 18. Current accepted capability snapshot — 2026-12-19

**این بخش snapshot عملیاتی است؛ برای جزئیات جاری `HANDOFF_CURRENT.md`، live Shrimp و exact Git/CI/runtime evidence مقدم‌اند. نقشهٔ کامل و قابل‌ردیابی محصول/معماری/source در `VITREUM_PRODUCT_ONBOARDING.md` است.**

| Capability checkpoint | State (2026-12-19) | Evidence / authority |
|---|---|---|
| Canonical development baseline | `dev` @ `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0` == `origin/dev` | Git + hosted CI run `50394320467` success; canonical artifact `vitreum-f8feda9...`, 267,355,580 bytes, digest `sha256:b153c9bd5243dfefaf7277b06edd1813bb784fd587aa2d8f39eaa22966e01cad` |
| Development deployment | active / live baseline `f8feda9...` | host `current`/`ready.json`/manifest SHA match; `vitreum-development.service` active; `https://vitreum-dev.7x0.ir/health/ready` 200 `Healthy` |
| Production source branch | `main` @ `14482dd02bc9875a75480ef4f753deacaa0d784e` | untouched; explicit owner promotion only |
| Identity/session/tenant + official Zernio plane | implemented/deployed baseline; broader account workflows partial | source/migrations/OpenAPI + hosted CI on deployed SHA |
| Canonical Social event ingress (ADR-0002) | implemented/deployed baseline; organic inbound controlled acceptance pending | ADR-0002; hosted product/backend verification; Shrimp task remains `in_progress` for acceptance criteria |
| Vitreum Browser / Advanced Coaching DOM projection | deployed; §7 authenticated live acceptance flows not fully executed for `f8feda9` | ADR-0001; Browser Product Rules; hosted product verification; no `f8feda9` acceptance directory under `/var/lib/developer/runtime/vitreum-development/acceptance/` |
| Admin/RAG foundation (dev) | partial foundation on `dev`: Knowledge/AI/Admin modules + Admin Instagram read/write surfaces; full Admin Core P1-04 pending | source map in onboarding; preserved Dashboard owner-console branch unmerged; Shrimp pending tasks |
| AI/Knowledge Gate-B authority | reconciled 2026-12-19 (P1-03.3): authoritative Gate-A SHA `7b2af66...`; purchased external APIs; provider/model/reseller/runtime/vector/embedding/fallback OPEN/deferred | `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md`; `research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md`; `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md` |
| Preserved unmerged branches | Dashboard/Owner Console, Content Studio + legacy Admin prototype, Growth Coach, captcha fidelity, merged DOM-projection ref | untouched; exact SHAs/worktrees in `HANDOFF_CURRENT.md` |

## 18.1 آنچه اکنون واقعاً داریم

- Vitreum identity/session/tenant پایدار در PostgreSQL، official Zernio account binding/connection lifecycle، signed canonical webhook ingress با durable event identity/dedupe/replay/correlation؛
- Advanced Coaching با Dedicated Vitreum Browser، durable per-customer profile checkpoint، یک active runtime slot، FloeBrowser `0.1.28` `DOMBrowserView` live semantic projection و مسیرهای deactivate/reconnect/identity guard؛
- React 19 mobile-first customer shell (`/`, `/dashboard`, `/instagram-coaching`, Instagram/read surfaces، privacy/terms) متصل به OpenAPI-generated contracts؛
- Backend modular monolith با `Vitreum.Host` composition root و ماژول‌های Identity، Social، Admin، Knowledge، AI؛ Admin عملیات Instagram و پایهٔ conversation/knowledge/worker را دارد ولی Admin Core/RAG کامل پیاده نشده؛
- hosted CI contract/build/deploy زنجیره‌ای که artifact canonical را فقط پس از gateها می‌سازد و Development را فعال می‌کند؛
- مستندات authority/product/architecture/ADR و Shrimp task graph؛
- preserving feature branchها و worktreeهای موجود بدون merge/rebase.

## 18.2 آنچه هنوز اثبات نشده / باز است

- اجرای کامل §7 live acceptance روی SHA جاری (`f8feda9`): authenticated close-checkpoint/reopen، deactivation، fresh reconnect، wrong-account، offline-grace (`5bb3ebc` acceptance قبلی جایگزین evidence این SHA نیست)؛
- cross-host durable profile restore (P1-02.13) و controlled Advanced write/calibration؛
- پوشش کامل Instagram operations در همهٔ سطوح customer/operator؛ organic inbound acceptance؛
- Admin Core P1-04، Knowledge/Conversation/RAG production behavior و provider/model/reseller/runtime/vector/embedding/fallback انتخابی طبق owner direction (OPEN/deferred)؛
- Growth Coach، Content Studio و Measure/attribution؛
- رفع/تصمیم PostgreSQL 18 architecture lock در برابر PostgreSQL 15 portable deployment artifact (contradiction ثبت‌شده در onboarding/report؛ تغییر runtime در این pass انجام نشد)؛
- اجرای §7، provisioning/CI و هرگونه تصمیم محصولی باز دیگر در Project Reference §20 و `VITREUM_PRODUCT_GAP_REGISTER.md`.

---

# 19. Current execution principle

**[DECIDED] capability proof before product-intelligence freeze.**

ترتیب foundation فعلی:

```text
Vitreum identity
 -> official provider connection
 -> signed/durable event ingress
 -> real product shell
 -> durable Advanced browser profile
 -> second login UX
 -> read-only automation
 -> controlled authorized write
 -> multi-customer calibration
```

فقط بعد از evidence کافی، definition/technology دقیق intelligence areas بسته می‌شود.

جزئیات sequencing در `VITREUM_EXECUTION_STRATEGY_2026-12-04.md` و live Shrimp است.

---

# 20. Open decision register — سطح محصول

این‌ها عمداً باز هستند و implementation نباید از سکوت سند نتیجه بگیرد:

## 20.1 Product area definitions

- exact Admin product/job/UX/autonomy؛
- exact Coach product/job/output/UX؛
- exact Content breadth/editor/generation UX؛
- commercial packaging/composition نهایی.

## 20.2 Knowledge / conversation

- Business Knowledge representation؛
- structured vs unstructured balance؛
- RAG/hybrid retrieval؛
- embeddings/vector infrastructure؛
- knowledge approval/version policy؛
- conversation state machine؛
- long-term memory semantics؛
- owner escalation behavior.

## 20.3 AI runtime

- model providers؛
- model allocation per workload؛
- agent framework یا no-framework؛
- structured/tool runtime؛
- evaluation platform details؛
- fallback strategy.

## 20.4 Content

- exact editing/generation stack؛
- large-media ingest architecture؛
- object storage/provider؛
- asset library schema؛
- rights/provenance policy؛
- CapCut-class benchmark scope.

## 20.5 Growth/Advanced

- sustainable like/comment/follow automation policy؛
- target selection/eligibility؛
- cooldown/risk envelope؛
- exact interaction mix؛
- network/proxy scaling policy.

## 20.6 Business/measurement

- booking source of truth؛
- outcome/attribution model؛
- cost/packaging؛
- SLO targets؛
- retention/deletion/export specifics.

تفصیل و evidence requirement در `VITREUM_PRODUCT_GAP_REGISTER.md` نگهداری می‌شود.

---

# 21. Research discipline

Research فقط وقتی انجام می‌شود که تصمیم یا acceptance را تغییر دهد.

هر research/evidence spike باید داشته باشد:

1. decision question؛
2. current constraints؛
3. candidate options؛
4. representative Vitreum workload/dataset؛
5. measurable quality/cost/latency/reliability/safety evidence؛
6. decision یا explicit deferral؛
7. ADR/result؛
8. supersession trigger؛
9. downstream consequence.

«مطالعه کردیم» Definition of Done نیست.

---

# 22. Implementation discipline

هر implementation checkpoint باید پاسخ دهد:

- چه capability واقعی را اثبات می‌کند؟
- consumer فعلی چیست؟
- به کدام requirement/operating scenario وصل است؟
- چه failure/negative cases مهم‌اند؟
- چه state باید durable باشد؟
- external side effect چگونه idempotent/correlated است؟
- tenant isolation چگونه prove می‌شود؟
- acceptance evidence کجاست؟

**Dead future abstraction/API بدون consumer پذیرفته نیست.**

---

# 23. Onboarding protocol — برای هر Agent/عضو جدید

Onboarding در Vitreum یک **gate اجرایی** است، نه صرفاً خواندن یک سند. مرجع canonical لازم است، اما هیچ Agent/عضوی فقط با خواندن Project Reference، Handoff یا prompt «onboard» محسوب نمی‌شود.

## 23.1 Mandatory authority read order

1. **`VITREUM_PROJECT_REFERENCE.md` — همین سند**
2. `.developer/PROJECT_POLICY.md` + injected GitRules
3. `HANDOFF_CURRENT.md` — وضعیت عملیاتی جاری
4. live Shrimp current task + dependencies/acceptance
5. relevant architecture lock/ADR/supporting doc برای task جاری
6. current Git status/diff + hosted/live evidence مرتبط
7. external research فقط جایی که current decision نیاز دارد

## 23.2 Mandatory personal codebase onboarding

قبل از اولین mutation معنی‌دار، Agent باید **شخصاً current codebase را inspect کند** و از روی source/tests/configuration، نه صرفاً از روی اسناد، یک mental model قابل‌دفاع بسازد.

حداقل evidence لازم:

- repository/module map و entrypointهای واقعی؛
- call/data/control flow مرتبط با task؛
- bounded context و source-of-truth هر state/authorization مهم؛
- schema/type/API/event contractهای درگیر؛
- persistence/durable state و lifecycle؛
- external provider/runtime boundaries؛
- test/fixture/eval coverage موجود؛
- configuration/secrets boundary؛
- CI/build/deploy path و exact verification surface؛
- source-overlap/dependency با taskهای موازی؛
- مهم‌ترین failure/recovery/tenant-isolation paths.

خواندن تک‌تک فایل‌های repository line-by-line لازم نیست، اما **docs-only onboarding، prompt-only onboarding و فرض‌کردن اینکه code با سند یکی است ممنوع است**. Agent باید به‌اندازه‌ای source واقعی را بررسی کند که بتواند کلیت محصول و جای task خودش را در سیستم توضیح دهد و blast radius تصمیمش را بفهمد.

برای taskهای graph-sensitive باید از code graph/LSP/source references موجود برای trace کردن dependency و flow استفاده شود؛ برای taskهای localized نیز inspection مستقیم source/tests الزامی است.

## 23.3 Standards and completeness lenses for onboarding

این‌ها certification claim نیستند؛ lensهای اجباری برای completeness هستند:

- **ISO/IEC/IEEE 15288:2023** — system life-cycle، concept/operation context، verification/validation/evolution؛
- **ISO/IEC/IEEE 29148:2018** — stakeholder need، requirement، traceability، ConOps؛
- **ISO/IEC/IEEE 42010:2022** — stakeholder/concern/viewpoint/model/architecture decision؛
- **ISO/IEC 25010:2023** — reliability، security، performance، interaction capability، maintainability/flexibility، safety؛
- **ISO 9241-210:2019** — context of use، user need، human-centred interaction و UX؛
- **NIST AI RMF 1.0 + Generative AI Profile** — Govern/Map/Measure/Manage، evaluation، human control، prompt/tool risk؛
- **Domain-Driven Design strategic design** — bounded context، ubiquitous language، context boundary و ownership of truth؛
- **arc42** و **C4-style views** — context/container/component/runtime/code orientation؛
- **Diátaxis** — تفکیک tutorial/how-to/reference/explanation در documentation؛
- **Business Model Canvas / Value Proposition / outcome hierarchy** — فهم business/customer/value/economics در taskهایی که به product/business decision وصل‌اند.

برای whole-product/interface work، lensهای موجود در این مرجع مثل N² interface analysis، Service Blueprinting و nominal/off-nominal scenarios نیز به‌کار می‌روند.

## 23.4 قبل از coding/mutation این سؤال‌ها باید از evidence پاسخ داده شوند

1. این task کدام business/customer outcome را خدمت می‌کند؟
2. محصول در این task چه capabilityی می‌خواهد و به کدام operating scenario وصل است؟
3. requirement `[DECIDED/REQUIRED]` است یا `[OPEN/HYPOTHESIS]`؟
4. source of truth/state/authorization متعلق به کدام bounded context است؟
5. current code path و data/control flow واقعی چیست؟
6. dependency و source-overlap واقعی با taskهای دیگر چیست؟
7. آیا technology/provider دارد product semantics را دیکته می‌کند؟
8. minimal real consumer چیست؟
9. quality/security/failure requirements مهم چیست؟
10. acceptance evidence و hosted/live gate چیست؟
11. چه تصمیمی هنوز OPEN است و نباید silently freeze شود؟

اگر Agent نتواند این‌ها را از evidence پاسخ دهد، هنوز onboard نیست و باید inspection را ادامه دهد، نه اینکه source را تغییر دهد.

## 23.5 Onboarding checkpoint in every new worker Turn

اولین review معنی‌دار هر worker/coordinator باید بتواند به‌صورت کوتاه ثبت کند:

- business/product context فهمیده‌شده؛
- domain/bounded-context ownership؛
- code path/source map مرتبط؛
- current Shrimp scope/dependencies؛
- quality/safety constraints؛
- acceptance/verification plan؛
- OPEN decisions که عمداً freeze نمی‌شوند.

این checkpoint task tracker جدید نیست؛ evidence onboarding همان Turn است.

## 23.6 Drift check

قبل از commit معنی‌دار:

- آیا این تغییر معنای محصول را عوض می‌کند؟
- اگر بله، آیا همین سند به‌روز شده؟
- آیا یک موضوع OPEN ناخواسته freeze شده؟
- آیا implementation-specific concept وارد domain شده؟
- آیا duplicate source of truth ساخته شده؟
- آیا تصمیم جدید با codebase واقعی و authority فعلی reconcile شده یا فقط از روی document assumption گرفته شده؟

---

# 24. Documentation architecture

## 24.1 Canonical

### `VITREUM_PROJECT_REFERENCE.md`

تنها مرجع canonical برای:
- product intent؛
- product concept؛
- operating scenarios؛
- semantic boundaries؛
- product requirements/quality principles؛
- open-vs-decided classification؛
- onboarding protocol؛
- current capability snapshot.

### `VITREUM_PRODUCT_ONBOARDING.md`

Verified onboarding entrypoint و map (subordinate به Project Reference): خلاصهٔ product/domain، standards applicability، architecture/component model، source/implementation map، decision reconciliation، documentation authority، future-session protocol و continuation prompt. جدیدترین product meaning را تعریف نمی‌کند؛ به مرجع canonical لینک می‌دهد.

## 24.2 Current operational

### `HANDOFF_CURRENT.md`

فقط current operational status، exact baseline/release/CI/artifact evidence، dirty/worktree state، pending work، blockers/constraints و next action. Handoffهای تاریخی به `docs/evidence/handoffs/` منتقل شده‌اند.

### `docs/operations/ONBOARDING_CONSISTENCY_REPORT_2026-12-19.md`

Dated verification report برای Stage 1 onboarding/knowledge consolidation: link/path/claim checks، contradictions resolved/flagged، Shrimp/memory/handoff reconciliation.

### Shrimp

task/dependency/acceptance authority.

## 24.3 Supporting architecture / research

### `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`

جزئیات معماری، hypotheses و historical design analysis. اگر با این مرجع conflict داشت، این مرجع برای product semantics مقدم است.

### `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`

تحقیق و evidence برای operating model؛ نه authority مستقل.

### `VITREUM_PRODUCT_GAP_REGISTER.md`

فهرست uncertainty و research questions؛ gap نمی‌تواند silently به product requirement تبدیل شود.

### `VITREUM_EXECUTION_STRATEGY_2026-12-04.md`

روش sequencing/risk/evidence؛ product meaning را تغییر نمی‌دهد.

### `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`

provider-specific capability/operating reference؛ زیر product semantics.

## 24.4 Historical evidence

`docs/evidence/` و اسناد superseded/legacy برای provenance و reuse evidence هستند؛ onboarding authority نیستند.

## 24.5 ADRs

تصمیم‌های ساختاری مهم باید به‌صورت versioned ADR قابل‌ردگیری باشند. ADR نمی‌تواند L0/L1 را بدون update این سند تغییر دهد.

---


# 24A. Glossary / زبان مشترک

- **Vitreum Customer:** کسب‌وکار خریدار/استفاده‌کنندهٔ سرویس.
- **Tenant / Workspace:** مرز مالکیت داده، authorization و عملیات یک customer.
- **Vitreum User:** فرد دارای هویت محصول در tenant.
- **Instagram/Social Account:** هویت اجتماعی کسب‌وکار نزد پلتفرم؛ مستقل از Vitreum user.
- **Zernio Profile:** container/provider concept برای connection/operations؛ معادل tenant نیست.
- **Official Social Connection:** provider authorization + canonical Vitreum binding؛ مستقل از Advanced second login.
- **Instagram Coaching:** capability family برای interactionهایی که از customer browser session استفاده می‌کنند؛ definition/action set نهایی هنوز OPEN است.
- **Account Operating Plane:** ترکیب official provider plane و Vitreum Browser plane برای عملیات مجاز حساب.
- **Business Truth / Business Knowledge:** facts/rules تأییدشدهٔ کسب‌وکار؛ model output به‌تنهایی truth نیست.
- **Hypothesis:** گزارهٔ قابل‌آزمون؛ نه fact.
- **Directive / Proposed Directive:** پیشنهاد scoped برای اقدام؛ برابر authorization نیست.
- **Authorized Command / Action Intent:** فرمانی که deterministic policy/authorization/idempotency را گذرانده است.
- **Conversation State:** durable relationship/workflow state؛ مستقل از model chat memory.
- **Approval:** مجوز صریح لازم برای تصمیم/action مشخص.
- **Idempotency:** retry نباید side effect تکراری بسازد.
- **Provider Event:** event خارجی با provider identity/signature.
- **Ingress Identity:** Vitreum-owned durable identity برای event پذیرفته‌شده/replay.
- **Legacy Proven / PROVEN-LEGACY:** evidence رفتار قبلی؛ claim برای rewrite جدید نیست.
- **Accepted / REWRITE ACCEPTED:** implementation با exact source و hosted acceptance؛ لزوماً به معنی production deployment یا UX نهایی نیست.
- **Owner Decision:** تصمیم صریح مالک که باید در Project Reference reconcile شود.
- **ADR:** Architecture Decision Record؛ تصمیم ساختاری قابل‌ردگیری که نمی‌تواند بدون update مرجع، product semantics را تغییر دهد.
- **Capability:** توانایی سیستم برای انجام outcome/operation مشخص؛ معادل feature UI، module تجاری یا service نیست.
- **Bounded Context:** semantic ownership boundary؛ الزام به microservice نیست.

---

# 25. Change classification و versioning این سند

## MAJOR

تغییر در:
- mission/problem/audience؛
- North Star؛
- product kernel؛
- operating plane concept؛
- major authority/source-of-truth principle؛
- module/capability semantics عمده.

نیازمند owner decision و impact review.

## MINOR

تغییر در:
- requirement/operating scenario؛
- semantic contract؛
- quality requirement؛
- تصمیم OPEN -> DECIDED؛
- architecture boundary که product semantics را دقیق‌تر می‌کند.

## PATCH

- current capability snapshot؛
- evidence receipt؛
- link/reference؛
- wording clarification بدون تغییر معنی.

---

# 26. Maintenance protocol

این سند living reference است؛ تغییرپذیر اما کنترل‌شده.

## Triggerهای اجباری update

- explicit owner product decision؛
- accepted evidence که hypothesis مهم را رد/تأیید می‌کند؛
- architecture change که semantic boundary را عوض می‌کند؛
- new product capability/operating scenario؛
- product area definition freeze؛
- source-of-truth change؛
- major provider/AI/runtime choice اگر product-facing consequence دارد؛
- release milestone مهم.

## Triggerهایی که معمولاً update لازم ندارند

- package version؛
- refactor داخلی؛
- test implementation؛
- provider SDK method rename؛
- deployment script detail؛
- task status معمولی، مگر snapshot section عمداً refresh شود.

## Review discipline

در هر release/milestone:
- stale `[DECIDED]`ها بررسی شوند؛
- `[OPEN]`ها با Gap Register reconcile شوند؛
- current snapshot refresh شود؛
- supporting docs اگر conflict دارند subordinate/superseded علامت بخورند.

---

# 27. Change log

## 1.1.14 — 2026-12-19

- Stage 1 onboarding/knowledge consolidation: `VITREUM_PRODUCT_ONBOARDING.md` is now the verified onboarding entrypoint/map (product/domain summary, standards applicability, architecture/component model, source map, decision reconciliation, documentation authority, future-session protocol and Stage 2 continuation prompt); product meaning remains canonical in this Project Reference;
- current capability snapshot §18 refreshed to the 2026-12-19 deployed baseline `f8feda9...`, hosted verification/artifact and live runtime evidence;
- documentation authority structure updated: current operational handoff is `HANDOFF_CURRENT.md`, historical handoffs archived in `docs/evidence/handoffs/`, dated consistency report in `docs/operations/ONBOARDING_CONSISTENCY_REPORT_2026-12-19.md`;
- AI/Knowledge Gate-B authority reconciled (P1-03.3): authoritative Gate-A SHA `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`; purchased external AI APIs, local/self-hosted out of scope; provider/model/reseller/AI Runtime topology/vector-store topology/embedding provider-dimension/cross-provider fallback OPEN/deferred; unrelated decisions unchanged;
- S01 login requirement aligned with the owner-authorized 2026-12-11/12 Google Sign-In/Sign-Up implementation (verified OIDC subject; first verified Google login provisions user/tenant) plus pre-provisioned username/password login; no public password self-registration, no Google Calendar runtime/scopes in normal sign-in;
- recorded contradictions flagged: architecture lock PostgreSQL 18 vs canonical packaged PostgreSQL 15; stale `frontend/src/shared/appStore.ts` claim (Zustand dependency exists but no store on `dev`); stale handoff/phase-1 baseline workflow claims; `Vitreum_1`-only/exclusive-account wording superseded by owner-intent policy;
- no product implementation, feature-branch integration, benchmark, service restart or deployment change in this documentation/Shrimp consolidation pass.

## 1.1.13 — 2026-12-18

- owner-intent alignment: the Vitreum project belongs to the owner; project documents preserve and implement owner decisions and must not override or misrepresent them, subject only to higher-priority/security/external constraints;
- explicit owner authorization covers the accounts, test credentials, and resources the owner provides for their intended Vitreum development, testing, and verification purposes; the historical three-account QA list and prior `vitreum_1`-only allocation are not exclusive allowlists, while credential secrecy, expected-identity fail-closed verification, no Instagram writes without separate authorization, and human-only challenge stop conditions remain in force;
- current account authorization and identity authority is `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`; credential/security rules remain in `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md` and `VITREUM_PROJECT_WORKING_RULES.md` §5.1 and §10;
- evidence-backed token-efficiency and harness audit deliverables are recorded in `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md`.

## 1.1.12 — 2026-12-09

- owner onboarding decision: Project Reference/Handoff/task prompt are necessary but never sufficient by themselves; every new Agent/worker must personally inspect the current codebase, tests, configuration, task flow and delivery path before meaningful mutation;
- onboarding is now an explicit execution gate with evidence covering business/product context, bounded-context/source-of-truth ownership, real code/data/control flow, dependencies/source overlap, quality/security/failure requirements, OPEN decisions and acceptance gates;
- completeness lenses are explicitly named: ISO/IEC/IEEE 15288, 29148, 42010, ISO/IEC 25010, ISO 9241-210, NIST AI RMF + GenAI Profile, DDD strategic design, arc42, C4-style views, Diátaxis, and business/outcome frameworks where relevant;
- docs-only/prompt-only onboarding and assuming documentation matches source without inspection are prohibited.

## 1.1.11 — 2026-12-07

- explicit owner presentation decision: Advanced login/challenge/recovery باید همان tab واقعی و profile/session تحت مالکیت Vitreum را از طریق یک semantic DOM projection کوتاه‌مدت داخل surface برند Vitreum نشان دهد؛ whole-page screenshot/MJPEG/video/WebRTC و remote-desktop برای این customer journey superseded هستند؛
- projection فقط transport/presentation موقت است و browser/profile/proxy/session/target ownership را از Vitreum نمی‌گیرد؛ بعد از authentication موفق یا close باید حذف شود و post-login automation هیچ viewer دائمی ندارد؛
- UX همچنان mobile-only، full-screen/near-edge-to-edge، business-facing و بدون browser chrome، provider/runtime jargon یا Vitreum-owned Instagram credential/challenge form است؛

## 1.1.10 — 2026-12-07

- explicit owner UX decision: Phase 1 remains **mobile-view only** and the current 700ms screenshot/card second-login viewer is superseded as a working baseline by a full-screen/near-edge-to-edge streamed handoff of the real Instagram page؛
- explicit owner session decision/reaffirmation: successful Advanced login is **login-once** product state; routine Vitreum use, browser restart, profile switching or server replacement must not ask for login again unless Instagram itself genuinely requires re-auth/recovery؛
- inactive customers keep no browser process; one logical active runtime slot remains the Phase-1 resource model؛
- durable customer browser state must have a runtime/server-independent portable artifact so the same profile can be restored on a clean compatible target with route binding reapplied independently؛
- broader security hardening remains a later dedicated pass, but tenant/profile isolation, no credential/OTP/challenge persistence/logging, exact identity verification and fail-closed challenge/wrong-account behavior remain required invariants.
## 1.1.9 — 2026-12-06

- explicit owner UX decision: Phase-1 website access is a real pre-provisioned **username + password** login for Vitreum; website credentials are distinct from Instagram credentials and public signup remains out of scope for this checkpoint؛
- after login, the primary customer experience is a centered **Connect your Instagram account** onboarding; customer-facing copy must hide provider names, APIs, profile/account ids, bindings and other implementation terminology؛
- after the initial Instagram connection succeeds, the hamburger menu becomes the discovery surface for the separate **Instagram Coaching** page; Advanced must not appear as a peer dashboard card or be available before the initial connection is healthy؛
- Instagram Coaching copy must be outcome/business oriented (for example **Activate Instagram Coaching**) while preserving the existing safe real-Instagram viewer transport behind the UI؛
- live first-connect diagnosis on Development proved that the current third-account failure is the test provider entitlement limit (`social.provider_billing_required`), not a general callback/provider outage; customer UI must translate that into an actionable Instagram-connection message without naming the provider.

## 1.1.8 — 2026-12-05

- explicit owner decision: an already-valid Zernio social connection must be recoverable/adoptable into Vitreum canonical state without creating duplicate provider accounts or requiring unnecessary provider reauthorization؛
- recovery authority is server-side provider re-verification of exact profile/account health plus stable Instagram `platformUserId`; mutable username, provider list ordering and browser state are not identity authority؛
- recovery must preserve cross-tenant uniqueness and must not disconnect/delete/move provider state merely to rebuild a missing/stale local binding؛
- legacy/migration/break-glass adoption is distinct from customer-facing Connect/Reconnect and requires protected server authorization plus auditable evidence.

## 1.1.7 — 2026-12-05

- explicit owner product decision: Phase 1 customer-facing Vitreum is **mobile-view only**; desktop-view is not a Phase-1 UX/design/acceptance target؛
- mobile-first quality requirement added for signup/login, official connect, Dashboard, Instagram Coaching and second-login journeys; current second-login implementation is a working baseline that must be reassessed after live Development deployment before real Instagram acceptance؛
- owner changed acceptance order so P1-02.12 Development deployment precedes final P1-02.11 real second-login acceptance; task graph was updated accordingly؛
- current deployment gap was confirmed: `vitreum-dev.7x0.ir` still served the legacy uvicorn/Zernio runtime on origin port 8787, while the modern .NET/React product had only component/browser and hosted-CI evidence؛
- canonical artifact path was extended to a self-contained Linux x64 backend, exact static frontend, packaged Vitreum Browser runtime, portable PostgreSQL 15 Debian-12 runtime, target Caddy config, activation helper and runtime manifest; the deployment server must not restore/build/test/package source؛
- Development runtime state is isolated under `/var/lib/developer/runtime/vitreum-development`; Product/Developer infrastructure ports remain separate and Production remains governed by `main` after Development acceptance.

## 1.1.6 — 2026-12-05

- finalized the new-chat handoff on executable SHA `60f7e77c81b55ab20e175ddbc591ed48e4b3783c`; targeted frontend run `47507955653` and final full Verify Vitreum run `47508023955` both succeeded on that exact SHA؛
- aligned the owner-facing `/dashboard` Advanced entry with the already-implemented `/advanced` real Instagram second-login flow, removing stale copy that still described the viewer as deferred؛
- synchronized the recoverable Flame route source `private/credentials/flame_trial_premium.json` and encrypted route-only bundle `poc/instagram_connection/test_credentials/instagram_test_accounts.enc` / route id `flame_trial_premium` to the same Premium Residential US Sticky **30-minute** credential without rotating the existing test password؛
- reaffirmed the three QA account credential authorities (`vitreum_1`, `vitreum_2`, `vitreum_customer`) and their Developer mirrors; continuation must use `vitreum_1` only and must not ask the owner to resend available test credentials؛
- made the new-chat first owner-facing action explicit: show `/dashboard` -> `/advanced`, explain the official-binding + real-page second-login flow and profile persistence, then perform the final neutral route check before any Instagram contact؛
- clarified durability truth: Chrome `user-data-dir` persistence across ordinary viewer/runtime stop/start is implemented/proven, while machine/server-independent restore remains pending `P1-02.13` and must not be overclaimed؛
- last fully qualified short-test exit remains `104.138.225.199`, but because the route is Sticky 30-minute it is not a permanent guarantee; if expired, neutrally qualify the new exit before Instagram and never rotate after account contact/challenge/restriction؛
- P1-02.11 remains IN_PROGRESS because real Instagram login/viewer acceptance is still pending; P1-02.12 remains not started؛
- no L0/L1 product mission/kernel semantics changed.
## 1.1.5 — 2026-12-05

- owner explicitly authorized FlameProxies **Premium Residential / US / Sticky / Standard** for the current short-term P1-02.11 acceptance instead of purchasing Static ISP now; dedicated Static ISP remains the preferred later long-lived route class, so this does not redefine the long-term product route decision؛
- live provider evidence rejected the originally generated `time-500` sticky setting after direct-upstream neutral tests reproduced repeated HTTP 502, including with a fresh session ID; a fresh **30-minute** sticky session recovered immediately and became the verified operating setting for the short test؛
- browser/network hardening reached executable SHA `9e001c01476cf87f1dc75b548499b3b955441ea7`: official Chromium `disable_non_proxied_udp` profile policy plus command-line defense-in-depth, provider-scoped 20s Flame timeout, fail-closed expected-network-error handling, Linux WebGL parity, and current bash.ws DNS-result parsing؛
- targeted legacy runs `47504391766`, `47505046909`, `47505870382` succeeded, followed by full Verify Vitreum run `47506158228` on the exact final SHA with legacy/backend/frontend all successful؛
- final neutral dedicated-runtime qualification passed: stable browser exit `104.138.225.199` (US / Charter Communications AS11426), separate stable host egress `13.140.199.254`, profile/fingerprint continuity, WebGL/WebGL2 available, DNS not leaking, no host IPv6/WebRTC exposure, and fail-closed route loss without direct fallback؛
- browser JavaScript timezone remains UTC while the current exit geolocates to an `America/New_York` region; Vitreum does **not** auto-spoof timezone to proxy geo. Any future product timezone behavior must come from explicit real customer/account context rather than IP-driven fingerprint manipulation؛
- P1-02.11 remains IN_PROGRESS because real Instagram login/viewer acceptance is still pending; no Instagram credential/challenge value or social action was involved in this route qualification. P1-02.12 is not started؛
- no L0/L1 product mission/kernel semantics changed.
## 1.1.4 — 2026-12-04

- authenticated FlameProxies account state was rechecked after owner-completed Cloudflare verification: both original free packages remain listed Active in purchase history, but Premium Residential and Residential each have **0.00 GB remaining**; the authenticated account is not offered a repeat free trial؛
- corrected the route continuation: `owner_vless_test_route_1` was a temporary qualified QA route, not the final stable-account route decision; the owner-confirmed direction is a dedicated Static ISP for persistent Instagram account work؛
- current authenticated FlameProxies evidence shows `USA Monthly` Static ISP at **$0.99/IP for 1 month**, unlimited bandwidth, dedicated/never shared, static for the full term, renewable monthly, with **8 IPs in stock**; no checkout or purchase was started؛
- P1-02.11 remains IN_PROGRESS; after explicit owner authorization, purchase one Static ISP, qualify its actual assigned exit plus browser-local/host-separate/fail-closed routing, then resume the existing live-view/login acceptance without redoing hosted CI. P1-02.12 is not started؛
- no L0/L1 product mission/kernel semantics changed.
## 1.1.3 — 2026-12-04

- P1-02.11 implementation is fully hosted-green on code SHA `5ae827e630bc2dfb10e9ab458f10ee9d3e6d9231`; frontend targeted run `47466534567`, failure-localized legacy rerun `47466823464`, and final full run `47466956765` all succeeded؛
- one real dedicated-browser live attempt proved the `vitreum_1` viewer can start/stop on the single runtime slot and preserve its durable profile, but navigation stopped before Instagram authentication because the stored Flame trial route now returns upstream HTTP 403; no Instagram credential/challenge value was entered and no social action occurred؛
- current checkpoint remains P1-02.11 IN_PROGRESS. Resume only after recovering the previously qualified `owner_vless_test_route_1` material and confirming exact exit `104.28.219.196`, or after explicit owner authorization for a different route. P1-02.12 is not started؛
- no L0/L1 product mission/kernel semantics changed.

## 1.1.2 — 2026-12-04

- P1-02.10 accepted on code SHA `e3b4b0001b4c3a25edba41a6cf44f4015e6f5d82` with targeted hosted run `47461308302` and final full hosted run `47461406880` both successful؛
- current implementation checkpoint advanced to P1-02.11 as pending/not started; starting it requires explicit owner instruction and P1-02.10 itself made no Instagram contact؛
- no L0/L1 product mission/kernel semantics changed.

## 1.1.1 — 2026-12-04

- clarified that Developer Browser is superseded only for Vitreum's product-owned Advanced customer runtime؛
- explicitly retained Developer Browser for general Developer/model web/operator workflows, including authorized dashboard access and API-key retrieval؛
- no product/runtime architecture semantics changed beyond this scope clarification.

## 1.1.0 — 2026-12-04

- owner architecture decision: Developer Browser path superseded by a dedicated Vitreum Browser runtime؛
- P1-02.10 unblocked and retargeted to a normal Chromium-compatible Vitreum-owned backend؛
- Phase-1 resource policy fixed at one logical active browser runtime slot with durable per-customer profiles؛
- browser/account-safety policy explicitly rejects anti-detect, fingerprint spoofing/randomization, stealth patches, CAPTCHA/challenge bypass and platform-detection evasion as default architecture؛
- existing hosted-green route/profile lifecycle evidence `099562d...` / run `47454493439` retained؛
- no L0/L1 product mission/kernel semantics changed.

## 1.0.2 — 2026-12-04

- latest full-green executable checkpoint updated to `099562d40afc4fa27baf660a5d65604ff237ca5d` / run `47454493439`؛
- P1-02.10 recorded as IN_PROGRESS/BLOCKED rather than falsely accepted؛
- hosted-green Vitreum-side profile/route lifecycle evidence recorded؛
- current Developer Browser runtime capability boundary and required upstream application-facing contract recorded؛
- no L0/L1 product semantics changed.

## 1.0.1 — 2026-12-04

- current capability snapshot through P1-02.09 accepted؛
- accepted executable baseline updated to `9945525098b854b9eefedf5796bcf8804561780e` / run `47452088375`؛
- P1-02.10 marked as the next foundation checkpoint؛
- no L0/L1 product semantics changed.

## 1.0.0 — 2026-12-04

- مرجع `VITREUM_PRODUCT_ONBOARDING.md` به Project Reference ارتقا و یکپارچه شد؛
- governance/product-constitution layer اضافه شد؛
- استانداردهای 15289/29148/42010/15288/9241-210/25010 به‌صورت tailored crosswalk وارد شدند؛
- stability layers و change-control تعریف شد؛
- Account Operating Plane به‌عنوان kernel فعلی capability proof ثبت شد؛
- exact definitions مربوط به Admin/Coach/Content عمداً OPEN شد؛
- accepted P1-02.08 capability snapshot وارد شد؛
- onboarding protocol و drift check برای Agentها/تیم تعریف شد.

---

# 28. خلاصهٔ یک‌صفحه‌ای برای onboarding سریع

اگر فقط چند دقیقه وقت داری:

1. **Vitreum هدفش ادارهٔ مجاز حضور اجتماعی کسب‌وکار و تبدیل operation به outcome قابل‌اندازه‌گیری است.**
2. product kernel فعلی: **Vitreum identity + official Zernio plane + optional Advanced browser plane**.
3. official و Advanced دو session/identity متفاوت‌اند و نباید merge شوند.
4. user Instagram credential در Vitreum ذخیره نمی‌شود.
5. provider/model/browser ابزار هستند؛ Business Truth، authorization و durable product state متعلق به Vitreum است.
6. Admin/Coach/Content اسم‌های working هستند؛ definition نهایی فعلاً OPEN است.
7. اول capabilityهای واقعی account operation را prove می‌کنیم، بعد intelligence را freeze می‌کنیم.
8. bounded contextها semantic ownership هستند، نه الزام microservice.
9. OPEN را حدس نزن؛ evidence spike یا defer کن.
10. current implementation truth را از Handoff/Shrimp/code/CI بگیر؛ product meaning را از همین سند.
11. هر تغییر product-level باید به همین سند برگردد؛ implementation حق ندارد product را silently redefine کند.
12. current checkpoint (2026-12-19): deployed Development baseline is `dev` exact SHA `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0` (hosted run `50394320467` green; canonical artifact verified/activated; public health `Healthy`). §7 authenticated/deactivation/offline-grace live flows for this SHA remain unexecuted; current operational state and next actions are in `HANDOFF_CURRENT.md`; the verified onboarding/source map is `VITREUM_PRODUCT_ONBOARDING.md`. Production remains `main` at `14482dd02bc9875a75480ef4f753deacaa0d784e`; Feature branches remain preserved untouched.

---

**End of canonical Vitreum Project Reference — Version 1.1.14 — 2026-12-19**
