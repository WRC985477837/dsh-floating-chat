import { spawn } from 'node:child_process';
import { randomBytes, timingSafeEqual } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import { homedir } from 'node:os';
import { createInterface } from 'node:readline';

export const name = 'dsh-floating-chat';
export const inject = ['webServer'];
const route = '/dsh-floating-chat/v1/window';
const actions = new Set(['enter','restore','prefs','defaults','layout','capture','drag-start','drag-stop','hide']);
const settingsFile = join(process.env.LOCALAPPDATA || homedir(), 'dsh-floating-chat', 'settings.json');

function nativeBridge() {
  let child = null, nextId = 1, closed = false;
  const pending = new Map();
  const rejectAll = error => {
    for (const v of pending.values()) { clearTimeout(v.timer); v.reject(error); }
    pending.clear();
  };
  function start() {
    if (closed) throw new Error('Plugin unloaded');
    if (process.platform !== 'win32') throw new Error('Requires Windows desktop');
    if (child && child.exitCode === null && !child.killed && !child.stdin.destroyed) return child;
    const script = fileURLToPath(new URL('./window.ps1', import.meta.url));
    const exe = join(process.env.SystemRoot || 'C:\\Windows', 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe');
    const p = spawn(exe, ['-NoLogo','-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass',
      '-File',script,'-HostProcessId',String(process.pid),'-StatePath',settingsFile],
      {windowsHide:true, shell:false, stdio:['pipe','pipe','pipe']});
    child = p;
    let lastError = '';
    p.stderr.setEncoding('utf8');
    p.stderr.on('data', s => { lastError = (lastError+s).slice(-1800); });
    p.stdin.on('error', e => { if (child===p) rejectAll(e); });
    const lines = createInterface({input:p.stdout,crlfDelay:Infinity});
    lines.on('line', line => {
      try {
        const r = JSON.parse(line.replace(/^\uFEFF/,''));
        const v = pending.get(r.id);
        if (!v) return;
        clearTimeout(v.timer); pending.delete(r.id);
        v.resolve(r);
      } catch { /* PowerShell diagnostic output is not a protocol message. */ }
    });
    const ended = err => {
      if (child!==p) return;
      child=null; lines.close();
      rejectAll(new Error((err?.message || 'Windows helper stopped')+(lastError ? ': '+lastError : '')));
    };
    p.once('error', ended);
    p.once('exit', () => ended());
    return p;
  }
  return {
    call(body) {
      return new Promise((resolve,reject) => {
        let p;
        try { p=start(); } catch(e) { reject(e); return; }
        const id=nextId++;
        const timer=setTimeout(()=>{
          pending.delete(id);
          reject(new Error('Windows helper timed out; retry or restart DSH.'));
          // EOF asks the helper to restore the native window before exiting.
          if (child===p) { child=null; p.stdin.end(); rejectAll(new Error('Helper restarting')); }
        },15000);
        pending.set(id,{resolve,reject,timer});
        p.stdin.write(JSON.stringify({...body,id})+'\n','utf8',err=>{
          if (!err) return;
          const v=pending.get(id); if (!v) return;
          clearTimeout(v.timer); pending.delete(id); reject(err);
        });
      });
    },
    close() {
      closed=true;
      rejectAll(new Error('Plugin unloaded'));
      if (child) { child.stdin.end(); child=null; }
    }
  };
}

function reply(res, code, value) {
  res.statusCode=code;
  res.setHeader('Content-Type','application/json; charset=utf-8');
  res.setHeader('Cache-Control','no-store');
  res.setHeader('X-Content-Type-Options','nosniff');
  res.end(JSON.stringify(value));
}
function local(req) {
  // The managed Electron shell proxies to a loopback web host. Do not expose
  // native-window control to remote peers, even if the host is public.
  const ip=req.socket?.remoteAddress;
  return ip==='127.0.0.1'||ip==='::1'||ip==='::ffff:127.0.0.1';
}
async function readBody(req) {
  let n=0; const parts=[];
  for await (const part of req) {
    const b=Buffer.isBuffer(part)?part:Buffer.from(part);
    n+=b.length; if(n>8192) throw new Error('Request too large');
    parts.push(b);
  }
  const obj=JSON.parse(Buffer.concat(parts).toString('utf8'));
  if (!obj || Array.isArray(obj) || typeof obj!=='object') throw new Error('Bad request');
  return obj;
}
export function apply(ctx) {
  const bridge=nativeBridge();
  const nonce=randomBytes(32).toString('hex');
  const authorized=req=>{
    const v=req.headers['x-dsh-floating-token'];
    return typeof v==='string' && /^[0-9a-f]{64}$/.test(v) &&
      timingSafeEqual(Buffer.from(v,'utf8'),Buffer.from(nonce,'utf8'));
  };
  ctx.effect(()=>ctx.webServer.register({
    kind:'exact',path:route,
    handler:async(req,res)=>{
      if (process.platform!=='win32'||!local(req)) {
        reply(res,200,{ok:false,supported:false,error:'仅支持本机 Windows 桌面客户端。'}); return;
      }
      try {
        if(req.method==='GET') {
          const state=await bridge.call({action:'status'});
          reply(res,200,{...state,supported:true,token:nonce}); return;
        }
        if(req.method!=='POST') { reply(res,405,{ok:false,error:'Method not allowed'}); return; }
        if(!authorized(req)||!String(req.headers['content-type']||'').startsWith('application/json')) {
          reply(res,403,{ok:false,error:'Local request token required'}); return;
        }
        const body=await readBody(req);
        if(!actions.has(body.action)) { reply(res,400,{ok:false,error:'Unknown action'}); return; }
        // Whitelist the protocol; no PID, executable, shell command or arbitrary HWND is accepted.
        const safe={action:body.action};
        if(body.action==='prefs') safe.prefs=body.prefs;
        if(body.action==='layout') safe.ready=body.ready===true;
        if(body.action==='capture') safe.active=body.active===true;
        if(body.action==='drag-start') safe.edge=body.edge;
        const state=await bridge.call(safe);
        reply(res,200,{...state,supported:true});
      } catch(e) { reply(res,500,{ok:false,supported:true,error:String(e?.message||e)}); }
    }
  }), 'floating-chat:route');
  ctx.effect(()=>()=>bridge.close(),'floating-chat:helper');
}
