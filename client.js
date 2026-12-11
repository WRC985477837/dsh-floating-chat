/* DSH client contribution. Reuse the actual conversation, never copy messages
   or intercept the native composer / approvals. */
(window.__ModuleLoader__ || window.ModuleLoader).load({
  id:'dsh-floating-chat',
  factory(require) {
    const React=require('react');
    const h=React.createElement;
    const {useEffect,useState,useRef,useSyncExternalStore}=React;
    const PATH='/dsh-floating-chat/v1/window';
    const ROOT_ATTR='data-dsh-floating-chat';
    const DEFAULTS={opacity:85,alwaysOnTop:true,remember:true,shortcut:'Ctrl+Shift+Space',
      modeShortcut:'Ctrl+Alt+Shift+F11',rescueShortcut:'Ctrl+Alt+Shift+F10'};
    const zh=()=>!(document.documentElement.lang||navigator.language||'zh').toLowerCase().startsWith('en');
    const tr=(cn,en)=>zh()?cn:en;
    const frameSelector='div:has(> [data-shell-overlay])';
    const centerSelector=':scope > div[class*="centerCol"]';
    let token='', inFlight=0, chain=Promise.resolve();
    let state={mode:'normal',prefs:{...DEFAULTS},supported:null,ready:false,error:'',warning:''};
    let signature=JSON.stringify(state);
    const subscribers=new Set();
    const subscribe=fn=>{subscribers.add(fn);return ()=>subscribers.delete(fn);};
    const snapshot=()=>state;
    const publish=patch=>{
      const next={...state,...patch};
      const sig=JSON.stringify(next);
      if(sig===signature)return;
      state=next;signature=sig;
      for(const fn of subscribers)fn();
    };
    const useStatus=()=>useSyncExternalStore(subscribe,snapshot,snapshot);
    const marked=new Set(), composerMarks=new Map();
    function syncLayout(){
      const root=document.documentElement;
      if(state.mode==='floating'){
        if(!root.hasAttribute(ROOT_ATTR))root.setAttribute(ROOT_ATTR,'');
        markChrome();markComposer();
      }else{
        root.removeAttribute(ROOT_ATTR);
        for(const el of marked)el.removeAttribute('data-dfc-hide');
        marked.clear();clearComposer();
      }
    }
    function markChrome(){
      const center=findFrame()?.querySelector(centerSelector);
      const scroll=center?.querySelector('[data-conversation-scroll]');
      if(!center||!scroll)return;
      // Conversation shell header is *outside* the Conversation content factory.
      // Walk from the real scroll host up to centerCol and hide its preceding
      // sibling chrome, not the scroll host, composer, or overlay itself.
      const next=new Set();
      for(let node=scroll;node&&node!==center;node=node.parentElement){
        for(let sib=node.previousElementSibling;sib;sib=sib.previousElementSibling){
          if(sib.matches('style,script,[data-shell-overlay],.dfc-ui')||
             sib.querySelector('[data-shell-overlay],[data-conversation-scroll],[data-composer-seat],.dfc-ui'))continue;
          next.add(sib);
        }
      }
      for(const el of marked)if(!next.has(el))el.removeAttribute('data-dfc-hide');
      marked.clear();
      for(const el of next){if(!el.hasAttribute('data-dfc-hide'))el.setAttribute('data-dfc-hide','');marked.add(el);}
    }
    function clearComposer(){
      for(const [el,attrs] of composerMarks)for(const attr of attrs)el.removeAttribute(attr);
      composerMarks.clear();
    }
    function markComposer(){
      const center=findFrame()?.querySelector(centerSelector);
      const card=center?.querySelector('[data-composer-card]');
      const editor=card?.querySelector('[data-composer-input]');
      const next=new Map();
      const mark=(el,attr)=>{
        if(!el)return;
        if(!next.has(el))next.set(el,new Set());
        next.get(el).add(attr);
        if(!el.hasAttribute(attr))el.setAttribute(attr,'');
      };
      if(card&&editor){
        const seat=card.closest('[data-composer-seat]');
        if(seat){
          // The card can be compact while a native sticky footer and its
          // stack still reserve the original 36px fade / dock spacing.
          // Only annotate the ancestry within this composer seat.
          for(let el=card.parentElement;el&&el!==seat;el=el.parentElement)
            mark(el,'data-dfc-composer-shell-path');
        }
        mark(editor,'data-dfc-editor');
        for(let el=editor.parentElement;el&&el!==card;el=el.parentElement)
          mark(el,'data-dfc-editor-path');
        const controls=Array.from(card.querySelectorAll('button')).filter(b=>{
          const style=typeof getComputedStyle==='function'?getComputedStyle(b):null;
          return !b.closest('[role="menu"],[role="dialog"],[role="listbox"]')&&
            (!style||style.display!=='none'&&style.visibility!=='hidden')&&
            (typeof b.getClientRects!=='function'||b.getClientRects().length>0);
        });
        const actionPattern=/send( message)?|submit|stop|cancel.*(response|generation)|abort|发送|提交|停止|取消生成|中止/i;
        let action=controls.find(b=>[b.getAttribute('aria-label'),b.getAttribute('title'),b.getAttribute('data-testid')].some(v=>actionPattern.test(v||'')));
        // During streaming the primary action is the square Stop control;
        // in some DSH builds it has no accessible label. In the composer card
        // the final visible button is the submit/stop affordance. Reflow its
        // existing toolbar as a group, without deleting or recreating controls.
        if(!action&&controls.length)action=controls[controls.length-1];
        if(action){
          mark(action,'data-dfc-submit');
          let common=editor.parentElement;
          while(common&&common!==card&&!common.contains(action))common=common.parentElement;
          if(common&&common.contains(action)){
            const branch=(el)=>{while(el&&el.parentElement!==common)el=el.parentElement;return el;};
            const inputBranch=branch(editor),actionBranch=branch(action);
            if(inputBranch&&actionBranch&&inputBranch!==actionBranch){
              mark(common,'data-dfc-composer-row');
              mark(inputBranch,'data-dfc-input-col');
              mark(actionBranch,'data-dfc-action-col');
              // The outer action column can already be horizontal while a
              // nested native toolbar still stacks its buttons vertically.
              // Reflow only the wrapper paths to the existing + and Send/Stop
              // buttons; never move/clone them or touch their click handlers.
              const peers=controls.filter(b=>b!==action&&actionBranch.contains(b));
              const attachmentPattern=/attach|add.file|upload|添加文件|添加附件|上传文件|附件|^添加$|^add$/i;
              const attach=peers.find(b=>[b.getAttribute('aria-label'),b.getAttribute('title'),b.getAttribute('data-testid')]
                .some(v=>attachmentPattern.test(v||'')))||(peers.length===1?peers[0]:null);
              if(attach){
                mark(attach,'data-dfc-attach');
                let shared=attach.parentElement;
                while(shared&&shared!==actionBranch&&!shared.contains(action))shared=shared.parentElement;
                if(shared&&shared.contains(action)){
                  // Only ancestors of these controls get row styling. A menu
                  // or a file preview remains in its own native component.
                  for(const button of [attach,action]){
                    for(let el=button.parentElement;el&&actionBranch.contains(el);el=el.parentElement){
                      mark(el,'data-dfc-toolbar-path');
                      if(el===actionBranch)break;
                    }
                  }
                  let left=attach,right=action;
                  while(left.parentElement!==shared)left=left.parentElement;
                  while(right.parentElement!==shared)right=right.parentElement;
                  if(left!==right){
                    mark(left,'data-dfc-toolbar-left');
                    mark(right,'data-dfc-toolbar-right');
                  }
                }
              }
            }
          }
        }
      }
      for(const [el,attrs] of composerMarks)for(const attr of attrs)
        if(!next.get(el)?.has(attr))el.removeAttribute(attr);
      composerMarks.clear();
      for(const [el,attrs] of next)composerMarks.set(el,attrs);
    }
    function ingest(result,fromStatus=false){
      if(typeof result.token==='string')token=result.token;
      const {token:ignored,id,...rest}=result;
      const patch={ready:true};
      for(const key of ['mode','prefs','supported','anchor','hidden','hotkeyRegistered','modeHotkeyRegistered','rescueHotkeyRegistered','layoutReady','capturing','bounds','warning'])
        if(key in rest)patch[key]=rest[key];
      if(result.ok===false)patch.error=result.error||'Request failed';
      else if(!fromStatus)patch.error='';
      publish(patch);syncLayout();
    }
    async function request(body) {
      const options={cache:'no-store',credentials:'same-origin',headers:{accept:'application/json'}};
      if(body){
        options.method='POST';options.headers['content-type']='application/json';
        options.headers['x-dsh-floating-token']=token;options.body=JSON.stringify(body);
      }
      const response=await fetch(PATH,options);
      if(!response.headers.get('content-type')?.includes('application/json'))throw new Error('DSH window service not loaded.');
      return response.json();
    }
    async function refresh() {
      if(inFlight>0)return;
      inFlight++;
      try{
        const r=await request();ingest(r,true);
        if(r.supported&&r.ok&&token){
          const ready=chatReady();
          if(r.layoutReady!==ready){
            const layout=await request({action:'layout',ready});
            ingest(layout,true);
          }
        }
      }
      catch(e){publish({ready:true,error:String(e.message||e)});}
      finally{inFlight--;}
    }
    function command(action,extra={}) {
      inFlight++;
      const task=chain.then(async()=>{
        try{
          if(!token){const r=await request();ingest(r);if(!token)throw new Error(r.error||'Window service unavailable');}
          const result=await request({action,...extra});
          ingest(result,action==='layout');
          // Profile restart may rotate the token.
          if(result.error==='Local request token required')token='';
          return result;
        }catch(e){publish({error:String(e.message||e),ready:true});return {ok:false,error:String(e.message||e)};}
        finally{inFlight--;}
      });
      chain=task.catch(()=>{});
      return task;
    }
    function findFrame(){
      const frames=Array.from(document.querySelectorAll(frameSelector)).filter(el=>el.querySelector(centerSelector));
      return frames.find(el=>el.querySelector(centerSelector)?.querySelector('[data-conversation-scroll]'))||frames[0];
    }
    function chatReady(){
      const center=findFrame()?.querySelector(centerSelector);
      if(!center?.querySelector('[data-conversation-scroll]'))return false;
      const selected=Array.from(center.querySelectorAll('[role="tab"][aria-selected="true"]'));
      // Fail closed if a recognized non-chat view is open; don't hide its navigation.
      if(selected.some(el=>/^(轨迹|上下文|Trajectory|Context)$/i.test(el.textContent.trim())))return false;
      return true;
    }
    async function toggle(){
      if(state.mode==='floating')return command('restore');
      if(!chatReady()){
        publish({error:tr('请先打开普通「对话」页面再进入悬浮模式。','Open the Chat view before entering floating mode.')});
        return {ok:false};
      }
      const ready=await command('layout',{ready:true});
      if(ready?.ok===false)return ready;
      return command('enter');
    }
    const css=`
      html[${ROOT_ATTR}]{
        --dsh-windows-titlebar-height:0px!important;
        --dsh-frame-leading-clearance:0px!important;
        --dsh-frame-top-clearance:0px!important;
        --dsh-windows-menu-start:0px!important;
        overflow:hidden!important;
      }
      html[${ROOT_ATTR}],html[${ROOT_ATTR}] body{
        min-width:0!important;min-height:0!important;
      }
      /* Native Electron drag zones can trigger the shell's min-size path.
         The plugin uses its own mouse tracking; turn those zones off. */
      html[${ROOT_ATTR}] [data-window-drag],
      html[${ROOT_ATTR}] [data-window-drag-controls],
      html[${ROOT_ATTR}] body{
        -webkit-app-region:no-drag!important;app-region:no-drag!important;
      }
      html[${ROOT_ATTR}] [data-windows-menu],
      html[${ROOT_ATTR}] [data-dfc-hide],
      html[${ROOT_ATTR}] [data-windows-titlebar]:not(html),
      html[${ROOT_ATTR}] ${frameSelector}>div[class*="sidebarCol"],
      html[${ROOT_ATTR}] ${frameSelector}>div[class*="rightbarCol"]{
        display:none!important;
      }
      html[${ROOT_ATTR}] ${frameSelector}{
        grid-template-columns:0 minmax(0,1fr) 0!important;
        min-width:0!important;min-height:0!important;
        padding-top:0!important;margin-top:0!important;
      }
      html[${ROOT_ATTR}] ${frameSelector}>div[class*="centerCol"]{
        grid-column:2!important;min-width:0!important;min-height:0!important;
        max-width:100%!important;box-sizing:border-box!important;
        padding-top:28px!important;padding-bottom:28px!important;
      }
      html[${ROOT_ATTR}] [data-conversation-scroll]{
        min-height:0!important;min-width:0!important;overscroll-behavior:contain!important;
      }
      /* Only presentation is hidden: no task, token accounting, tool
         permission, stop handler, or chat history is removed. */
      html[${ROOT_ATTR}] [data-conversation-scroll] [data-chat-running]{
        display:none!important;
        margin:0!important;padding:0!important;
      }
      html[${ROOT_ATTR}] [data-composer-seat] :is([data-composer-stats],[data-composer-stat]):not([data-approval-key],[data-question-key],[data-plan-review-key]):not(:has([data-approval-key],[data-question-key],[data-plan-review-key],[data-composer-input])),
      html[${ROOT_ATTR}] [data-composer-seat] :is([data-composer-dock],[data-slot="conversation.composer.dock"]):not([data-composer-card],[data-approval-key],[data-question-key],[data-plan-review-key]):not(:has([data-composer-card],[data-composer-input],[data-approval-key],[data-question-key],[data-plan-review-key],[role="dialog"],[role="menu"])){
        display:none!important;
        margin:0!important;padding:0!important;min-height:0!important;
      }
      html[${ROOT_ATTR}] [data-composer-seat]{
        --dsh-composer-stack-gap:3px!important;
        --dsh-composer-dock-inset:0px!important;
        --dsh-composer-side-clearance:8px!important;
        --dsh-composer-text-max-height:min(110px,34vh)!important;
        --dfc-action-rail:88px!important;
        --dfc-action-gap:6px!important;
        min-width:0!important;min-height:0!important;gap:3px!important;
        padding-block:3px 4px!important;margin-bottom:0!important;
        background:var(--dsw-alias-bg-base,Canvas)!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-shell-path]{
        min-height:0!important;height:auto!important;gap:3px!important;
        margin-block:0!important;padding-block:0!important;
      }
      html[${ROOT_ATTR}] [data-composer-seat] [data-composer-card]{
        flex:0 0 auto!important;align-self:stretch!important;
      }
      html[${ROOT_ATTR}] [data-composer-card]{
        padding:5px 8px!important;margin-block:0!important;border-radius:12px!important;box-shadow:none!important;
        height:auto!important;min-height:0!important;
      }
      /* Lexical contenteditable expands naturally on wrapping and newline.
         Do not reset editor state or intercept Enter/composition events. */
      html[${ROOT_ATTR}] [data-dfc-editor-path]{
        display:block!important;flex:0 1 auto!important;align-self:stretch!important;
        min-width:0!important;min-height:0!important;height:auto!important;
        max-height:min(110px,34vh)!important;
      }
      html[${ROOT_ATTR}] [data-composer-card] [data-input-scroll]{
        min-height:0!important;height:auto!important;max-height:min(110px,34vh)!important;
        overflow-y:auto!important;overscroll-behavior:contain!important;
      }
      html[${ROOT_ATTR}] [data-composer-input]{
        display:block!important;box-sizing:border-box!important;
        height:auto!important;min-height:22px!important;max-height:min(110px,34vh)!important;
        line-height:22px!important;font-size:13px!important;
        padding-block:0!important;margin-block:0!important;
        overflow-y:auto!important;white-space:pre-wrap!important;overflow-wrap:anywhere!important;
      }
      html[${ROOT_ATTR}] [data-input-scroll] [data-composer-input]{
        max-height:none!important;overflow-y:visible!important;
      }
      html[${ROOT_ATTR}] textarea[data-composer-input]{
        field-sizing:content!important;resize:none!important;max-height:min(110px,34vh)!important;
      }
      html[${ROOT_ATTR}] [data-composer-input] p{
        margin-block:0!important;min-height:22px!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row]{
        display:grid!important;
        grid-template-columns:minmax(0,1fr) minmax(var(--dfc-action-rail),max-content)!important;
        column-gap:var(--dfc-action-gap)!important;row-gap:3px!important;
        align-items:end!important;min-height:0!important;
        box-sizing:border-box!important;width:100%!important;max-width:100%!important;
        height:auto!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] > :not([data-dfc-input-col]):not([data-dfc-action-col]){
        grid-column:1/-1!important;
      }
      html[${ROOT_ATTR}] [data-dfc-input-col]{
        grid-column:1!important;min-width:0!important;min-height:0!important;
        box-sizing:border-box!important;position:relative!important;inset:auto!important;
        width:100%!important;max-width:100%!important;overflow:hidden!important;
        margin-inline:0!important;
        height:auto!important;align-self:center!important;
      }
      html[${ROOT_ATTR}] [data-dfc-action-col]{
        grid-column:2!important;justify-self:end!important;align-self:end!important;
        display:flex!important;flex:0 0 auto!important;flex-direction:row!important;
        align-items:center!important;justify-content:flex-end!important;gap:4px!important;
        position:relative!important;inset:auto!important;transform:none!important;
        box-sizing:border-box!important;width:max-content!important;min-width:var(--dfc-action-rail)!important;max-width:none!important;
        min-height:0!important;height:auto!important;margin:0!important;padding:0!important;
        overflow:visible!important;
      }
      html[${ROOT_ATTR}] [data-dfc-action-col] > *{
        flex:0 0 auto!important;min-width:0!important;height:auto!important;
      }
      /* Compact the nested native action stack, not just its outer column. */
      html[${ROOT_ATTR}] [data-dfc-toolbar-path]{
        display:flex!important;flex-direction:row!important;flex-wrap:nowrap!important;
        align-items:center!important;justify-content:flex-end!important;
        flex:0 0 auto!important;gap:4px!important;
        position:relative!important;inset:auto!important;transform:none!important;
        min-width:0!important;width:max-content!important;max-width:none!important;
        min-height:0!important;height:auto!important;
        margin:0!important;padding:0!important;
      }
      html[${ROOT_ATTR}] [data-dfc-toolbar-path] > [data-dfc-toolbar-path],
      html[${ROOT_ATTR}] [data-dfc-toolbar-left],
      html[${ROOT_ATTR}] [data-dfc-toolbar-right]{
        flex:0 0 auto!important;align-self:center!important;
        position:relative!important;inset:auto!important;transform:none!important;
        min-width:0!important;margin:0!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] :is([data-dfc-attach],[data-dfc-submit]){
        position:relative!important;inset:auto!important;transform:none!important;
        flex:0 0 auto!important;margin-inline:0!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-dfc-action-col][data-dfc-toolbar-path]{
        min-width:var(--dfc-action-rail)!important;
      }
      html[${ROOT_ATTR}] [data-dfc-toolbar-left]{order:0!important;}
      html[${ROOT_ATTR}] [data-dfc-toolbar-right]{order:1!important;}
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-dfc-input-col] > [data-dfc-editor-path],
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-dfc-editor-path],
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-input-scroll],
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-composer-input]{
        box-sizing:border-box!important;position:relative!important;inset:auto!important;
        transform:none!important;
        min-width:0!important;min-height:0!important;
        width:100%!important;max-width:100%!important;
        margin-inline:0!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-dfc-editor-path]:not([data-input-scroll]){
        overflow-x:clip!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-input-scroll]{
        overflow-x:hidden!important;overflow-y:auto!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-composer-input]{
        padding-right:2px!important;
        white-space:pre-wrap!important;overflow-wrap:anywhere!important;word-break:break-word!important;
      }
      html[${ROOT_ATTR}] [data-dfc-composer-row] [data-composer-input] :is(p,pre,code,span){
        max-width:100%!important;white-space:pre-wrap!important;overflow-wrap:anywhere!important;
      }
      /* Only known optional controls are hidden. Never broadly hide transcript
         buttons or unknown composer actions (send/stop/retry/approval). */
      html[${ROOT_ATTR}] [data-composer-card] [data-composer-model],
      html[${ROOT_ATTR}] [data-composer-card] [data-composer-permission],
      html[${ROOT_ATTR}] [data-composer-card] [data-composer-plan],
      html[${ROOT_ATTR}] [data-composer-card] button[aria-label*="模型"],
      html[${ROOT_ATTR}] [data-composer-card] button[aria-label*="权限"],
      html[${ROOT_ATTR}] [data-composer-card] button[aria-label*="model" i],
      html[${ROOT_ATTR}] [data-composer-card] button[aria-label*="permission" i]{
        display:none!important;
      }
      .dfc-ui{font:inherit;box-sizing:border-box;color:var(--dsw-alias-label-primary,CanvasText);}
      .dfc-ui *,.dfc-entry{-webkit-app-region:no-drag;app-region:no-drag;box-sizing:border-box;}
      .dfc-btn,.dfc-entry{
        font:inherit;font-size:12px;line-height:1.3;cursor:pointer;white-space:nowrap;color:inherit;
        border:1px solid var(--dsw-alias-border-secondary,#80808044);border-radius:7px;
        padding:5px 8px;background:transparent;flex-shrink:0;
      }
      .dfc-btn:hover,.dfc-entry:hover{background:var(--dsw-alias-bg-layer-2,#80808025);}
      .dfc-btn:focus-visible,.dfc-entry:focus-visible{outline:2px solid #6e9ef6;outline-offset:1px;}
      .dfc-btn[disabled],.dfc-entry[disabled]{opacity:.45;cursor:not-allowed;}
      .dfc-entry{display:inline-flex;align-items:center;gap:4px;padding:3px 6px;height:26px;}
      .dfc-dock{
        position:fixed;bottom:0;left:0;right:0;height:28px;display:flex;align-items:center;justify-content:flex-end;
        gap:5px;padding:2px 30px 3px 12px;
        background:var(--dsw-alias-bg-base,Canvas);color:var(--dsw-alias-label-primary,CanvasText);
        pointer-events:auto;z-index:2147482000;-webkit-app-region:no-drag;app-region:no-drag;
      }
      .dfc-grab{
        position:fixed;top:12px;left:32px;right:32px;height:16px;cursor:grab;touch-action:none;user-select:none;
        display:flex;align-items:center;justify-content:center;pointer-events:auto;
        z-index:2147482000;-webkit-app-region:no-drag!important;app-region:no-drag!important;
      }
      .dfc-grab:active{cursor:grabbing;}
      .dfc-grab:before{content:"";width:32px;height:3px;border-radius:4px;background:currentColor;opacity:.18;}
      .dfc-grab:hover:before{opacity:.6;}
      .dfc-iconbtn{height:24px;width:28px;padding:0;display:grid;place-items:center;border:0;border-radius:6px;}
      .dfc-popup{
        position:fixed;right:8px;bottom:34px;max-width:calc(100vw - 16px);width:340px;
        max-height:calc(100vh - 43px);overflow:auto;overscroll-behavior:contain;
        z-index:2147482100;pointer-events:auto;color:var(--dsw-alias-label-primary,CanvasText);
        background:var(--dsw-alias-bg-base,Canvas);border:1px solid var(--dsw-alias-border-secondary,#8887);
        border-radius:12px;box-shadow:0 8px 30px #0002;padding:12px;
      }
      .dfc-settings{font-size:13px;display:flex;flex-direction:column;gap:13px;max-width:630px;}
      .dfc-settings h3{margin:0;font-size:16px;}
      .dfc-settings h4{margin:0;font-size:13px;border-top:1px solid #8883;padding-top:10px;}
      .dfc-row{display:flex;justify-content:space-between;gap:10px;align-items:center;}
      .dfc-row input[type=checkbox]{accent-color:#5784de;width:16px;height:16px;flex:none;}
      .dfc-range{width:100%;accent-color:#5784de;margin:6px 0 0;}
      .dfc-keyrow{display:flex;flex-direction:column;gap:5px;}
      .dfc-keyfield{display:flex;gap:4px;align-items:center;}
      .dfc-keyfield input{
        min-width:0;flex:1;font:inherit;font-size:12px;color:inherit;background:transparent;
        padding:7px;border:1px solid #8885;border-radius:6px;
      }
      .dfc-muted{font-size:11px;opacity:.72;line-height:1.5;}
      .dfc-error{font-size:12px;line-height:1.5;color:#d97745;overflow-wrap:anywhere;}
      .dfc-handle{position:fixed;pointer-events:auto;touch-action:none;z-index:2147482200;
        -webkit-app-region:no-drag;app-region:no-drag;background:transparent;}
      .dfc-handle:hover{background:#719ffc30;}
      .dfc-status{position:fixed;left:10px;right:10px;bottom:34px;padding:7px 9px;
        pointer-events:none;z-index:2147482050;border-radius:7px;
        background:var(--dsw-alias-bg-base,Canvas);box-shadow:0 3px 10px #0002;}
    `;
    const Icon=()=>h('svg',{width:15,height:15,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',strokeWidth:1.7,'aria-hidden':true},
      h('rect',{x:3,y:4,width:18,height:16,rx:2}),h('rect',{x:11,y:11,width:8,height:7,rx:1}));
    const Button=({children,className='',...props})=>h('button',{type:'button',className:'dfc-btn '+className,...props},children);
    const Glyph=({kind})=>h('svg',{width:16,height:16,viewBox:'0 0 24 24',fill:'none',stroke:'currentColor',strokeWidth:1.6,strokeLinecap:'round',strokeLinejoin:'round','aria-hidden':true},
      kind==='settings'?h(React.Fragment,null,
        h('circle',{cx:12,cy:12,r:3}),h('path',{d:'M12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10 2 2M5 19l2-2M17 7l2-2'}),h('circle',{cx:12,cy:12,r:7.5})):
        h(React.Fragment,null,h('rect',{x:3,y:3,width:15,height:15,rx:2}),h('path',{d:'M10 14h11v7H10zM14 10l6-6m-5 0h5v5'})));
    function Entry(){
      const s=useStatus(),[busy,setBusy]=useState(false);
      const title=s.error||tr('切换 Windows 系统级悬浮模式','Toggle Windows floating mode');
      if(s.mode==='floating')return null;
      return h('button',{type:'button',className:'dfc-entry',title,
        disabled:busy||s.supported===false,
        onClick:async()=>{setBusy(true);try{const result=await toggle();if(result?.ok===false&&state.error)window.alert(state.error);}finally{setBusy(false);}}},
        h(Icon),busy?'…':s.mode==='floating'?tr('恢复','Restore'):tr('悬浮','Float'));
    }
    function Range({label,name,min,max,unit,value,disabled}){
      const [draft,setDraft]=useState(value);
      useEffect(()=>setDraft(value),[value]);
      const last=useRef(value);
      useEffect(()=>{last.current=value;},[value]);
      const commit=v=>{
        const n=Number(v);if(n===last.current)return;
        last.current=n;command('prefs',{prefs:{[name]:n}});
      };
      return h('label',null,
        h('div',{className:'dfc-row'},h('span',null,label),h('strong',null,draft+unit)),
        h('input',{className:'dfc-range',type:'range',min,max,step:1,value:draft,disabled,
          onChange:e=>setDraft(Number(e.target.value)),
          onPointerUp:e=>commit(e.currentTarget.value),onKeyUp:e=>commit(e.currentTarget.value),
          onBlur:e=>commit(e.currentTarget.value)}));
    }
    function Toggle({label,name,value}){
      return h('label',{className:'dfc-row'},h('span',null,label),
        h('input',{type:'checkbox',checked:!!value,onChange:e=>command('prefs',{prefs:{[name]:e.target.checked}})}));
    }
    function shortcutFromEvent(e){
      const mods=[];
      if(e.ctrlKey)mods.push('Ctrl');if(e.altKey)mods.push('Alt');
      if(e.shiftKey)mods.push('Shift');if(e.metaKey)mods.push('Win');
      if(!e.ctrlKey&&!e.altKey&&!e.metaKey)return '';
      const code=e.code||'';
      let key='';
      if(/^Key[A-Z]$/.test(code))key=code.slice(3);
      else if(/^Digit[0-9]$/.test(code))key=code.slice(5);
      else if(/^Numpad[0-9]$/.test(code))key='Num'+code.slice(6);
      else if(/^F([1-9]|1[0-9]|2[0-4])$/.test(code)&&code!=='F12')key=code;
      else if(/^Arrow(Left|Right|Up|Down)$/.test(code))key=code.slice(5);
      else if(['Space','Tab','Enter','Escape','Backspace','Home','End','PageUp','PageDown','Insert','Delete',
        'Semicolon','Equal','Comma','Minus','Period','Slash','Backquote','BracketLeft','Backslash','BracketRight','Quote'].includes(code))key=code;
      else if(/^Numpad(Add|Subtract|Multiply|Divide|Decimal)$/.test(code))key='Num'+code.slice(6);
      if(!key)return '';
      return [...mods,key].join('+');
    }
    function ShortcutEditor({label,name,value,registered}){
      const [draft,setDraft]=useState(value),[recording,setRecording]=useState(false),[busy,setBusy]=useState(false);
      const [message,setMessage]=useState(''),input=useRef(null),active=useRef(false);
      useEffect(()=>setDraft(value),[value]);
      useEffect(()=>{
        return ()=>{if(active.current){active.current=false;command('capture',{active:false});}};
      },[]);
      useEffect(()=>{
        if(!recording)return;
        const timer=setTimeout(()=>{if(active.current){active.current=false;setRecording(false);command('capture',{active:false});}},14000);
        return ()=>clearTimeout(timer);
      },[recording]);
      async function cancel(){
        active.current=false;setRecording(false);await command('capture',{active:false});
      }
      async function save(v){
        setBusy(true);setMessage('');
        if(active.current){active.current=false;setRecording(false);}
        const result=await command('prefs',{prefs:{[name]:v.trim().replace(/\s*\+\s*/g,'+')}});
        if(!result?.ok){
          const detail=result?.error||'';
          const message=/unavailable|used by another/i.test(detail)?tr('快捷键被占用或系统保留，原快捷键已保留。','Shortcut unavailable; previous shortcut retained.'):
            /different/i.test(detail)?tr('三个快捷键不能重复。','Shortcuts must be different.'):
            /unsupported shortcut/i.test(detail)?tr('请选择 Ctrl、Alt 或 Win 加有效按键（F12 及部分系统键保留）。','Use Ctrl, Alt or Win plus a supported key; F12 is reserved.'):detail;
          setMessage(message||tr('保存失败，原快捷键保留','Save failed; previous shortcut retained'));setDraft(value);
        }
        else {setMessage(tr('已保存','Saved'));setDraft(result.prefs?.[name]||v);}
        setBusy(false);
      }
      async function record(){
        if(recording){await cancel();return;}
        const result=await command('capture',{active:true});
        if(!result?.ok)return;
        active.current=true;setRecording(true);setMessage('');input.current?.focus();
      }
      return h('div',{className:'dfc-keyrow'},
        h('div',{className:'dfc-row'},h('span',null,label),
          h('span',{className:registered?'dfc-muted':'dfc-error'},registered?tr('已注册','Registered'):tr('未注册','Unavailable'))),
        h('div',{className:'dfc-keyfield'},
          h('input',{ref:input,value:recording?'':draft,placeholder:recording?tr('按下组合键…','Press shortcut…'):'Ctrl+Alt+K',
            readOnly:recording,spellCheck:false,'aria-label':label,
            onChange:e=>setDraft(e.currentTarget.value),
            onKeyDown:e=>{
              if(!recording)return;
              e.preventDefault();e.stopPropagation();e.nativeEvent?.stopImmediatePropagation?.();
              if(e.key==='Escape'&&!e.ctrlKey&&!e.altKey&&!e.shiftKey&&!e.metaKey){cancel();return;}
              const key=shortcutFromEvent(e);
              if(key){setDraft(key);save(key);}
            }}),
          h(Button,{disabled:busy,onClick:record},recording?tr('取消','Cancel'):tr('录制','Record')),
          h(Button,{disabled:busy||recording,onClick:()=>save(draft)},tr('保存','Save'))),
        message?h('div',{className:message===tr('已保存','Saved')?'dfc-muted':'dfc-error'},message):null);
    }
    function Settings({compact=false}){
      const s=useStatus(),p={...DEFAULTS,...s.prefs};
      return h('div',{className:'dfc-ui dfc-settings'},
        h('h3',null,tr('悬浮窗口','Floating window')),
        s.error?h('div',{className:'dfc-error',role:'alert'},s.error):null,
        s.warning?h('div',{className:'dfc-error'},s.warning):null,
        s.supported===false?null:h(React.Fragment,null,
          h(Range,{label:tr('窗口不透明度','Window opacity'),name:'opacity',min:20,max:100,unit:'%',value:p.opacity}),
          h(Toggle,{label:tr('始终置顶','Always on top'),name:'alwaysOnTop',value:p.alwaysOnTop}),
          h(Toggle,{label:tr('记忆位置和大小','Remember bounds'),name:'remember',value:p.remember}),
          h('h4',null,tr('快捷键','Shortcuts')),
          h(ShortcutEditor,{label:tr('隐藏 / 显示','Hide / show'),name:'shortcut',value:p.shortcut,registered:s.hotkeyRegistered}),
          h(ShortcutEditor,{label:tr('悬浮 / 正常界面切换','Toggle floating / normal'),name:'modeShortcut',value:p.modeShortcut,registered:s.modeHotkeyRegistered}),
          h(ShortcutEditor,{label:tr('紧急恢复正常界面','Emergency restore'),name:'rescueShortcut',value:p.rescueShortcut,registered:s.rescueHotkeyRegistered}),
          h('div',{className:'dfc-muted'},tr('点「录制」后按组合键，或直接填写 Ctrl+Alt+K 等组合。注册失败会保留原快捷键。','Record a combination or type Ctrl+Alt+K, then save. Conflicts keep the previous shortcut.')),
          h(Button,{onClick:()=>command('defaults')},tr('恢复默认设置','Reset defaults'))));
    }
    const edges=[
      ['n',{top:0,left:25,right:25,height:12,cursor:'ns-resize'}],
      ['s',{bottom:0,left:24,right:95,height:12,cursor:'ns-resize'}],
      ['w',{left:0,top:27,bottom:27,width:17,cursor:'ew-resize'}],
      ['e',{right:0,top:27,bottom:27,width:17,cursor:'ew-resize'}],
      ['nw',{top:0,left:0,width:25,height:25,cursor:'nwse-resize'}],
      ['ne',{top:0,right:0,width:25,height:25,cursor:'nesw-resize'}],
      ['sw',{bottom:0,left:0,width:25,height:25,cursor:'nesw-resize'}],
      ['se',{bottom:0,right:0,width:25,height:25,cursor:'nwse-resize'}]
    ];
    function gesture(edge){
      return {
        onPointerDown:e=>{
          if(e.button!==0||e.pointerType==='touch')return;
          e.preventDefault();e.stopPropagation();
          // Do not use pointer capture: it can be lost when the host window
          // moves, and a delayed stop can cancel the next resize gesture.
          command('drag-start',{edge});
        }
      };
    }
    function Overlay(){
      const s=useStatus(),[open,setOpen]=useState(false),[busy,setBusy]=useState(false);
      useEffect(()=>{
        refresh();
        const timer=setInterval(refresh,750);
        const resume=()=>{if(!document.hidden)refresh();};
        document.addEventListener('visibilitychange',resume);
        return ()=>{clearInterval(timer);document.removeEventListener('visibilitychange',resume);
          document.documentElement.removeAttribute(ROOT_ATTR);
          for(const el of marked)el.removeAttribute('data-dfc-hide');marked.clear();clearComposer();};
      },[]);
      useEffect(()=>{
        if(s.mode!=='floating'){setOpen(false);return;}
        syncLayout();
        let queued=false;
        const observer=new MutationObserver(()=>{
          if(queued)return;queued=true;
          requestAnimationFrame(()=>{queued=false;if(state.mode==='floating'){markChrome();markComposer();}});
        });
        const frame=findFrame();if(frame)observer.observe(frame,{childList:true,subtree:true,attributes:true,attributeFilter:['aria-label','title','type','data-composer-submit']});
        return ()=>observer.disconnect();
      },[s.mode]);
      useEffect(()=>{
        if(!open)return;
        const key=e=>{
          if(e.key==='Escape'&&!e.isComposing&&!state.capturing){e.stopPropagation();setOpen(false);}
        };
        document.addEventListener('keydown',key,true);
        return ()=>document.removeEventListener('keydown',key,true);
      },[open]);
      const restore=async()=>{setBusy(true);try{await command('restore');}finally{setBusy(false);}};
      return h(React.Fragment,null,h('style',null,css),
        s.mode==='floating'?h(React.Fragment,null,
          h('div',{className:'dfc-ui dfc-grab',title:tr('按住顶部拖动窗口','Drag from the top strip'),...gesture('move')}),
          h('div',{className:'dfc-ui dfc-dock'},
            h(Button,{className:'dfc-iconbtn',title:tr('设置','Settings'),'aria-label':tr('设置','Settings'),
              'aria-expanded':open,onClick:()=>setOpen(!open)},h(Glyph,{kind:'settings'})),
            h(Button,{className:'dfc-iconbtn',title:tr('恢复正常界面','Restore normal UI'),'aria-label':tr('恢复正常界面','Restore normal UI'),
              disabled:busy,onClick:restore},busy?'…':h(Glyph,{kind:'restore'}))),
          open?h('div',{className:'dfc-ui dfc-popup'},h(Settings,{compact:true})):null,
          edges.map(([edge,style])=>h('div',{key:edge,style,className:'dfc-handle','aria-hidden':true,...gesture(edge)})),
          (s.error||s.warning)&&!open?h('div',{className:'dfc-ui dfc-status dfc-error',role:'status'},s.error||s.warning):null
        ):null);
    }
    return {
      inject:['slots'],
      apply(ctx){
        ctx.slots.inject('conversation.input.right',()=>ctx.slots.register(
          {name:'conversation.input.right',id:'dsh-floating-chat',order:25},Entry));
        ctx.slots.inject('shell.overlay',()=>ctx.slots.register(
          {name:'shell.overlay',id:'dsh-floating-chat-controls',order:71},Overlay));
        ctx.slots.inject('settings.section',()=>ctx.slots.register(
          {name:'settings.section',id:'dsh-floating-chat',order:720,label:()=>tr('悬浮窗口','Floating window')},Settings));
        ctx.effect(()=>()=>{document.documentElement.removeAttribute(ROOT_ATTR);for(const el of marked)el.removeAttribute('data-dfc-hide');marked.clear();clearComposer();},'floating-chat:layout-cleanup');
      }
    };
  }
});
