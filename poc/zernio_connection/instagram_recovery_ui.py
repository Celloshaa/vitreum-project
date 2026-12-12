INSTAGRAM_RECOVERY_INJECTION = r"""
<style>
.recoveryDivider{display:flex;align-items:center;gap:10px;margin:18px auto 4px;max-width:420px;color:#9a9da4;font-size:10.5px;text-transform:uppercase;letter-spacing:.06em}
.recoveryDivider:before,.recoveryDivider:after{content:"";height:1px;background:var(--line);flex:1}
.recoveryBox{max-width:420px;margin:14px auto 0;padding:15px;border:1px solid #e2e2e8;border-radius:13px;background:#fafafa;text-align:left}
.recoveryBox b{display:block;font-size:12.5px;color:#34363d}.recoveryBox p{margin:5px 0 11px;font-size:11.5px;line-height:1.5;color:var(--muted)}
.recoveryBox .authForm{margin:0;max-width:none}.recoveryBox .authFormActions{justify-content:flex-start}
.officialConnectHint{max-width:520px;margin:0 auto 14px;color:var(--muted);font-size:12px;line-height:1.5}
</style>
<script>
(function(){
  const baseRenderLoggedOut=renderLoggedOut;

  renderLoggedOut=function(){
    document.getElementById("workspaceName").textContent="Vitreum";
    document.getElementById("topConnect").classList.add("hidden");
    return '<div class="empty">'+
      '<div class="igMark">V</div>'+
      '<h3>Connect Instagram</h3>'+
      '<p>Connect your professional Instagram account through the official Instagram authorization flow. After verification, Vitreum shows your account data and signs you in.</p>'+
      '<div class="officialConnectHint">Use this for a new Instagram connection.</div>'+
      '<button class="primaryBtn" type="button" onclick="startConnect()">Connect with Instagram</button>'+
      '<div class="recoveryBox">'+
        '<b>Already connected this Instagram before?</b>'+
        '<p>If this Instagram account was previously connected to Vitreum, enter its Instagram username. We will reopen the official authorization for that same account; the username alone never signs you in.</p>'+
        '<form class="authForm" onsubmit="recoverExistingInstagram(event)">'+
          '<input id="recoveryInstagramUsername" name="instagramUsername" autocomplete="username" autocapitalize="none" spellcheck="false" required placeholder="Instagram username" aria-label="Instagram username">'+
          '<div class="authFormActions"><button class="secondaryBtn" type="submit">Reconnect existing Instagram</button></div>'+
        '</form>'+
      '</div>'+
      '<div class="recoveryDivider">or</div>'+
      '<div class="recoveryBox">'+
        '<b>Already have a Vitreum login?</b>'+
        '<p>Use your separate Vitreum username and password. This does not use your Instagram password.</p>'+
        '<form class="authForm" onsubmit="loginWithPassword(event)">'+
          '<input id="loginUsername" name="username" autocomplete="username" required placeholder="Vitreum username" aria-label="Vitreum username">'+
          '<input id="loginPassword" name="password" type="password" autocomplete="current-password" required placeholder="Vitreum password" aria-label="Vitreum password">'+
          '<div class="authFormActions"><button class="secondaryBtn" type="submit">Sign in to Vitreum</button></div>'+
        '</form>'+
      '</div>'+
    '</div>';
  };

  window.recoverExistingInstagram=async function(ev){
    ev.preventDefault();
    connectCancelling=false;
    clearError();

    const input=document.getElementById("recoveryInstagramUsername");
    let username=(input?.value||"").trim();
    if(!username){showError("Enter the Instagram username that was previously connected.");return;}

    if(connectPending){
      if(connectWindow&&!connectWindow.closed){try{connectWindow.focus();}catch(_e){}}
      else await reconcileConnection(true);
      username="";
      return;
    }

    const w=window.open("/instagram/connect/holding","vitreumInstagramConnect","popup,width=560,height=760");
    if(!w){
      username="";
      showError("Instagram authorization could not open. Allow this site to open the authorization tab and try again.");
      return;
    }

    connectWindow=w;
    connectPending=true;
    sessionStorage.setItem("vitreumInstagramConnectPending","1");
    setConnecting("Preparing the official Instagram reconnection.");

    const payload={username};
    try{
      const r=await fetch("/api/admin/instagram/connect/recover",{
        method:"POST",
        headers:{"Content-Type":"application/json","Accept":"application/json"},
        body:JSON.stringify(payload)
      });
      const j=await r.json().catch(()=>({}));
      if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to recover this Instagram connection."));

      if(j.attemptId){
        connectAttempt=j.attemptId;
        sessionStorage.setItem("vitreumInstagramConnectAttempt",j.attemptId);
      }
      if(j.status==="in_progress"){
        closeConnectWindow();
        setConnecting("Instagram authorization is already in progress. Complete it in the other tab, then choose Check connection.");
        return;
      }
      if(j.status!=="ready"||!j.launchUrl)throw new Error("Instagram authorization could not be prepared.");

      w.location.assign(j.launchUrl);
      setConnecting("Complete official authorization in the Instagram window. Vitreum will verify that it is the expected account.");
    }catch(err){
      clearPending();
      closeConnectWindow();
      document.getElementById("view").innerHTML=renderLoggedOut();
      showError(err.message||"Unable to recover this Instagram connection.");
    }finally{
      payload.username="";
      username="";
      if(input)input.value="";
    }
  };

  function refreshLoggedOutRecovery(){
    try{
      if(!currentAuth.authenticated){
        document.getElementById("view").innerHTML=renderLoggedOut();
      }
    }catch(_e){}
  }
  setTimeout(refreshLoggedOutRecovery,0);
  setTimeout(refreshLoggedOutRecovery,250);
})();
</script>
"""
