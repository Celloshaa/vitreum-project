from __future__ import annotations

from html import escape

from provider_catalog import CATALOG_SNAPSHOT, OPERATOR_CAPABILITY_GROUPS


def render_provider_control_center() -> str:
    cards = []
    for group in OPERATOR_CAPABILITY_GROUPS:
        mode = "Mutation-capable" if group.get("mutating") else "Read-only/diagnostic"
        cards.append(
            '<article class="cap">'
            f'<div class="capTop"><h3>{escape(str(group["label"]))}</h3>'
            f'<span class="badge">{escape(mode)}</span></div>'
            f'<p>{escape(str(group["description"]))}</p>'
            f'<code>{escape(str(group["id"]))}</code>'
            "</article>"
        )

    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Vitreum · Provider Control Center</title>
<style>
:root{{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f7f7f8}}
*{{box-sizing:border-box}}body{{margin:0}}.shell{{max-width:1320px;margin:0 auto;padding:34px 26px 60px}}
.head{{display:flex;justify-content:space-between;gap:24px;align-items:flex-end;margin-bottom:24px}}h1{{margin:0;font-size:28px}}.sub{{color:#6f747d;max-width:760px;line-height:1.55;margin-top:8px}}
.status{{border:1px solid #dedee8;background:#fff;border-radius:12px;padding:11px 13px;font-size:12px;color:#62666f}}
.notice{{border:1px solid #eedba5;background:#fff8e5;border-radius:14px;padding:14px 16px;margin-bottom:20px;color:#66531e;font-size:13px;line-height:1.5}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(270px,1fr));gap:12px}}
.cap{{background:#fff;border:1px solid #e7e7ea;border-radius:15px;padding:16px;min-height:154px}}
.capTop{{display:flex;justify-content:space-between;gap:10px;align-items:flex-start}}h3{{font-size:14px;margin:0}}.badge{{font-size:10px;border:1px solid #e1e1e6;border-radius:999px;padding:4px 7px;color:#70747d;white-space:nowrap}}
.cap p{{font-size:12px;color:#666b73;line-height:1.5;margin:12px 0}}code{{font-size:10.5px;color:#5550a8;background:#f4f3ff;border-radius:6px;padding:4px 6px}}
</style>
</head>
<body>
<main class="shell">
  <div class="head">
    <div>
      <h1>Provider Control Center</h1>
      <div class="sub">Owner/operator capability map for Zernio. This view is generated from Vitreum's typed provider catalog; it is not a raw shell and never exposes provider secrets.</div>
    </div>
    <div class="status">Catalog snapshot · {escape(CATALOG_SNAPSHOT)}</div>
  </div>
  <div class="notice"><b>Access gate not mounted yet.</b> The view is intentionally not routed by the public FastAPI app until Vitreum owner RBAC, step-up authentication and destructive-action approval policy are finalized. Direct Zernio CLI remains break-glass operator tooling, not the normal web control plane.</div>
  <section class="grid">{''.join(cards)}</section>
</main>
</body>
</html>"""
