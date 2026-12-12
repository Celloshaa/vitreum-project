COMMUNITY_BROWSER_INJECTION = r"""
<style>
.communityShell{margin-top:24px;padding:0;overflow:hidden}
.communityHero{padding:22px;background:linear-gradient(135deg,#fbfbff 0%,#f7f5ff 55%,#fff 100%);border-bottom:1px solid var(--line)}
.communityHeroTop{display:flex;align-items:flex-start;justify-content:space-between;gap:18px}
.communityEyebrow{font-size:10.5px;font-weight:850;letter-spacing:.08em;text-transform:uppercase;color:#6b67b6;margin-bottom:7px}
.communityHero h3{margin:0;font-size:18px;letter-spacing:-.015em}
.communityHero p{margin:7px 0 0;color:var(--muted);font-size:12.8px;line-height:1.55;max-width:650px}
.communityBadge{white-space:nowrap;border:1px solid #dedcf8;background:#fff;color:#5651a6;border-radius:999px;padding:7px 10px;font-size:10.5px;font-weight:800}
.communityBody{padding:22px}
.communityPrivacy{display:flex;gap:9px;align-items:flex-start;margin-top:15px;padding:11px 12px;border-radius:11px;background:#f8f8fa;color:#686d76;font-size:11.5px;line-height:1.48}
.communityPrivacy strong{color:#444851}
.communityForm{display:grid;gap:11px;max-width:440px;margin-top:18px}
.communityLabel{display:grid;gap:6px;font-size:11.5px;font-weight:750;color:#4e535b}
.communityInput{width:100%;border:1px solid #dedee3;border-radius:11px;padding:11px 12px;font:inherit;background:#fff;color:var(--ink);outline:none;transition:.15s border-color,.15s box-shadow}
.communityInput:focus{border-color:#9692e8;box-shadow:0 0 0 3px #eeeeff}
.communityActions{display:flex;gap:9px;align-items:center;flex-wrap:wrap;margin-top:3px}
.communityInstagramCopy{white-space:pre-line;padding:13px 14px;border:1px solid #e1e0eb;border-radius:12px;background:#fbfbfd;font-size:12.5px;line-height:1.55;color:#454952;margin:13px 0}
.communitySuccess{display:grid;grid-template-columns:auto 1fr;gap:14px;align-items:start}
.communityCheck{width:42px;height:42px;border-radius:50%;display:grid;place-items:center;background:#eaf8ef;color:#258148;font-weight:900;font-size:22px;box-shadow:inset 0 0 0 1px #ccebd8}
.communitySuccess h4{font-size:16px;margin:1px 0 5px}.communitySuccess p{font-size:12.5px;line-height:1.5;color:var(--muted);margin:0}
.communityStats{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px;margin-top:18px}
.communityStat{border:1px solid var(--line);background:#fafafa;border-radius:12px;padding:12px}
.communityStat b{display:block;font-size:18px}.communityStat span{font-size:10.5px;color:var(--muted)}
.communityFoot{display:flex;justify-content:space-between;gap:12px;align-items:center;margin-top:15px;padding-top:14px;border-top:1px solid var(--line);font-size:10.8px;color:var(--muted)}
.communityPaused{padding:13px 14px;border-radius:12px;border:1px solid #f0dfb2;background:#fff8e9;color:#6d5a25;font-size:12px;line-height:1.5}
.communityError{margin-top:10px;color:#8a3c3c;font-size:11.8px;white-space:pre-line}
.communitySpinner{width:22px;height:22px;border:3px solid #e7e7ef;border-top-color:var(--accent);border-radius:50%;animation:vitreumSpin .8s linear infinite}
@media(max-width:620px){.communityHeroTop{display:block}.communityBadge{display:inline-block;margin-top:12px}.communityBody,.communityHero{padding:17px}.communityStats{grid-template-columns:repeat(2,1fr)}}
</style>
<div id="communityBrowserPanel" class="card communityShell hidden"></div>
<script>
(function(){
  const panel=document.getElementById("communityBrowserPanel");
  const view=document.getElementById("view");
  if(view&&panel)view.insertAdjacentElement("afterend",panel);
  let pollTimer=null;

  function e(v){return String(v??"").replace(/&/g,"&amp;").replace(/</g,"&lt;").replace(/>/g,"&gt;").replace(/"/g,"&quot;");}
  function clearPoll(){if(pollTimer){clearTimeout(pollTimer);pollTimer=null;}}
  function later(ms=1400){clearPoll();pollTimer=setTimeout(refresh,ms);}
  function detailMessage(j,fallback){
    if(j&&typeof j.detail==="string")return j.detail;
    if(j&&j.detail&&j.detail.message)return j.detail.message;
    return fallback;
  }
  async function post(path,body){
    const options={method:"POST",headers:{"Accept":"application/json"}};
    if(body!==undefined){
      options.headers["Content-Type"]="application/json";
      options.body=JSON.stringify(body);
    }
    const r=await fetch(path,options);
    const j=await r.json().catch(()=>({}));
    if(!r.ok)throw new Error(detailMessage(j,"Social engagement request failed."));
    return j;
  }
  function shell(content,badge="Additional connection"){
    return '<div class="communityHero"><div class="communityHeroTop"><div><div class="communityEyebrow">Social engagement</div><h3>Engagement features</h3><p>Keep a signed-in Instagram session for features that need the real Instagram experience, such as social interactions. This connection is separate from the official Zernio connection above.</p></div><span class="communityBadge">'+e(badge)+'</span></div></div><div class="communityBody">'+content+'</div>';
  }
  function privacy(){
    return '<div class="communityPrivacy"><span>◈</span><div><strong>Your Instagram password and verification codes are not stored.</strong><br>They are used only to complete this sign-in. Vitreum keeps the signed-in browser session so you do not have to log in again for routine activity.</div></div>';
  }
  function loginMarkup(j){
    const busy=j.runtimeBusy?'<div class="communityPaused">The browser slot is currently busy with another customer. Try again after that session finishes.</div>':'';
    return shell(
      '<div><b style="font-size:14px">Sign in to Instagram</b><p style="margin:6px 0 0;color:var(--muted);font-size:12.5px;line-height:1.5">You are not signed in for Social engagement yet. Enter your Instagram username and password to continue.</p></div>'+
      busy+
      '<form id="communityLoginForm" class="communityForm">'+
        '<label class="communityLabel">Instagram username<input class="communityInput" id="communityUsername" autocomplete="off" autocapitalize="none" spellcheck="false" required></label>'+
        '<label class="communityLabel">Instagram password<input class="communityInput" id="communityPassword" type="password" autocomplete="off" required></label>'+
        '<div class="communityActions"><button class="primaryBtn" type="submit" '+(j.runtimeBusy?'disabled':'')+'>Continue with Instagram</button></div>'+
      '</form>'+privacy()+
      '<div id="communityInlineError" class="communityError hidden"></div>'
    );
  }
  function codeMarkup(j){
    const instagramText=(j.instagramText||"").trim();
    return shell(
      '<div><b style="font-size:14px">Verify your Instagram login</b><p style="margin:6px 0 0;color:var(--muted);font-size:12.5px;line-height:1.5">Instagram asked for a verification code. Enter the code you received to finish connecting Social engagement.</p></div>'+
      (instagramText?'<div class="communityInstagramCopy">'+e(instagramText)+'</div>':'')+
      '<form id="communityCodeForm" class="communityForm">'+
        '<label class="communityLabel">Verification code<input class="communityInput" id="communityCode" inputmode="numeric" autocomplete="one-time-code" required></label>'+
        '<div class="communityActions"><button class="primaryBtn" type="submit">Verify</button><button class="secondaryBtn" type="button" id="communityCancel">Cancel</button></div>'+
      '</form>'+privacy()+
      '<div id="communityInlineError" class="communityError hidden"></div>',
      'Instagram verification'
    );
  }
  function waitingMarkup(j){
    return shell(
      '<div style="display:flex;gap:12px;align-items:center"><div class="communitySpinner"></div><div><b style="font-size:13px">Checking Instagram…</b><div style="font-size:11.8px;color:var(--muted);margin-top:4px">Reading the real Instagram sign-in state.</div></div></div>'+
      (j.feedbackText?'<div class="communityInstagramCopy">'+e(j.feedbackText)+'</div>':''),
      'Connecting'
    );
  }
  function pausedMarkup(j){
    const text=(j.instagramText||j.feedbackText||"Instagram needs an additional verification step that Vitreum cannot safely complete automatically.").trim();
    return shell(
      '<div class="communityPaused"><b>Instagram needs your attention.</b><br>'+e(text)+'</div>'+
      '<div class="communityActions"><button class="secondaryBtn" id="communityCancel" type="button">Cancel this attempt</button></div>'+
      privacy(),
      'Paused safely'
    );
  }
  function successMarkup(j){
    const a=j.activity||{};
    const last=j.lastVerifiedAt?new Date(j.lastVerifiedAt).toLocaleString():"Just now";
    return shell(
      '<div class="communitySuccess"><div class="communityCheck">✓</div><div><h4>Your account is ready for Social engagement</h4><p>The signed-in Instagram session was saved successfully. Routine activity can reuse this session without asking for your username or password again.</p></div></div>'+
      '<div class="communityStats">'+
        '<div class="communityStat"><b>'+e(a.likes??0)+'</b><span>Likes</span></div>'+
        '<div class="communityStat"><b>'+e(a.follows??0)+'</b><span>Follows</span></div>'+
        '<div class="communityStat"><b>'+e(a.comments??0)+'</b><span>Comments</span></div>'+
        '<div class="communityStat"><b>'+e(a.total??0)+'</b><span>Total actions</span></div>'+
      '</div>'+
      '<div class="communityFoot"><span>Last session verification: '+e(last)+'</span><button class="secondaryBtn" id="communityDisconnect" type="button">Disconnect Social engagement</button></div>',
      'Connected'
    );
  }
  function officialRequired(){
    return shell('<div><b style="font-size:14px">Connect Instagram first</b><p style="margin:6px 0 0;color:var(--muted);font-size:12.5px;line-height:1.5">Complete the official Instagram connection above before enabling Social engagement.</p></div>','Step 2');
  }
  function showInline(message){
    const el=document.getElementById("communityInlineError");
    if(el){el.textContent=message||"Unable to continue.";el.classList.remove("hidden");}
    else if(typeof showError==="function")showError(message||"Unable to continue.");
  }
  async function submitLogin(ev){
    ev.preventDefault();
    const usernameInput=document.getElementById("communityUsername");
    const passwordInput=document.getElementById("communityPassword");
    let username=usernameInput?usernameInput.value.trim():"";
    let password=passwordInput?passwordInput.value:"";
    if(!username||!password){showInline("Enter your Instagram username and password.");return;}
    const payload={username,password};
    if(passwordInput)passwordInput.value="";
    try{
      panel.innerHTML=shell('<div style="display:flex;gap:12px;align-items:center"><div class="communitySpinner"></div><div><b style="font-size:13px">Signing in to Instagram…</b><div style="font-size:11.8px;color:var(--muted);margin-top:4px">This can take a few seconds.</div></div></div>','Connecting');
      await post("/api/admin/community-browser/login",payload);
      payload.username="";payload.password="";username="";password="";
      await refresh();
    }catch(err){
      payload.username="";payload.password="";username="";password="";
      await refresh();
      showInline(err.message);
    }
  }
  async function submitCodeForm(ev){
    ev.preventDefault();
    const input=document.getElementById("communityCode");
    let code=input?input.value.trim():"";
    if(!code){showInline("Enter the verification code from Instagram.");return;}
    if(input)input.value="";
    try{
      panel.innerHTML=shell('<div style="display:flex;gap:12px;align-items:center"><div class="communitySpinner"></div><div><b style="font-size:13px">Verifying with Instagram…</b></div></div>','Verifying');
      await post("/api/admin/community-browser/verify",{code});
      code="";
      await refresh();
    }catch(err){code="";await refresh();showInline(err.message);}
  }
  function bind(j){
    const login=document.getElementById("communityLoginForm");
    if(login)login.addEventListener("submit",submitLogin);
    const code=document.getElementById("communityCodeForm");
    if(code)code.addEventListener("submit",submitCodeForm);
    const cancel=document.getElementById("communityCancel");
    if(cancel)cancel.onclick=async()=>{try{await post("/api/admin/community-browser/cancel");await refresh();}catch(err){showInline(err.message);}};
    const disconnect=document.getElementById("communityDisconnect");
    if(disconnect)disconnect.onclick=async()=>{
      if(!window.confirm("Disconnect Social engagement and delete the saved Instagram browser session?"))return;
      try{await post("/api/admin/community-browser/disconnect");await refresh();}catch(err){showInline(err.message);}
    };
  }
  async function refresh(){
    clearPoll();
    try{
      const official=await fetch("/api/admin/instagram/status",{cache:"no-store"});
      if(official.status===401){panel.classList.add("hidden");return;}
      const officialState=await official.json().catch(()=>({}));
      if(!official.ok){panel.classList.add("hidden");return;}
      panel.classList.remove("hidden");
      if(officialState.status!=="connected"){panel.innerHTML=officialRequired();return;}

      const r=await fetch("/api/admin/community-browser/status",{cache:"no-store"});
      const j=await r.json().catch(()=>({}));
      if(!r.ok)throw new Error(detailMessage(j,"Unable to read Social engagement state."));

      if(j.status==="connected"||(!j.runtimeActive&&j.authState==="connected"))panel.innerHTML=successMarkup(j);
      else if(j.authState==="code_required")panel.innerHTML=codeMarkup(j);
      else if(j.authState==="challenge_required")panel.innerHTML=pausedMarkup(j);
      else if(j.authState==="unknown"&&j.runtimeActive){panel.innerHTML=waitingMarkup(j);later();}
      else panel.innerHTML=loginMarkup(j);
      bind(j);
    }catch(err){
      panel.classList.remove("hidden");
      panel.innerHTML=shell('<div class="communityPaused">'+e(err.message||"Unable to load Social engagement.")+'</div>','Unavailable');
    }
  }

  window.addEventListener("vitreum:auth-changed",refresh);
  const originalLoad=window.load;
  if(typeof originalLoad==="function"){
    window.load=async function(){const result=await originalLoad.apply(this,arguments);await refresh();return result;};
  }
  const originalBootstrap=window.bootstrapApplication;
  if(typeof originalBootstrap==="function"){
    window.bootstrapApplication=async function(){const result=await originalBootstrap.apply(this,arguments);await refresh();return result;};
  }
  const originalLogout=window.logoutVitreum;
  if(typeof originalLogout==="function"){
    window.logoutVitreum=async function(){const result=await originalLogout.apply(this,arguments);clearPoll();await refresh();return result;};
  }
  refresh();
})();
</script>
"""
