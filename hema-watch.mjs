// Reapply local platform compatibility patches when a supported JS context is recreated.
// No account tokens are read. Existing consent is handled by each mini-program's own methods.
import WebSocket from 'ws';
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { TARGETS, isSupportedApp, getTargetStrategy } from './hema-targets.mjs';

const statePath = fileURLToPath(new URL('./hema-watch-status.json', import.meta.url));
let ws, sequence = 0, generation = 0, initializing = false;
const pending = new Map(), scripts = new Map(), breakpoints = new Map(), seen = new Set();
let busy = false, enabled = true;
function status(state, extra = {}) {
  writeFileSync(statePath, JSON.stringify({ pid: process.pid, state, at: new Date().toISOString(), ...extra }, null, 2));
  console.log('[hema-watch]', state);
}
function call(method, params = {}) {
  return new Promise((resolve, reject) => {
    if (ws?.readyState !== WebSocket.OPEN) return reject(Error('Disconnected'));
    const id = ++sequence;
    const timer = setTimeout(() => { pending.delete(id); reject(Error('Timeout')); }, 4000);
    pending.set(id, { resolve, reject, timer });
    ws.send(JSON.stringify({ id, method, params }));
  });
}
function value(r) { if (r.exceptionDetails) throw Error('Evaluation failed'); return r.result.value; }
async function initialize() {
  if (initializing) return;
  initializing = true; generation++; scripts.clear(); breakpoints.clear(); seen.clear();
  try {
    await call('Runtime.disable'); await call('Runtime.enable');
    await call('Debugger.disable'); await call('Debugger.enable');
    status('waiting_for_hema');
  } catch { status('waiting_for_miniapp'); }
  finally { initializing = false; }
}
const patchExpression = appid => `(()=>{
  if(wx.getAccountInfoSync().miniProgram.appId!==${JSON.stringify(appid)})throw Error('Wrong miniapp');
  if(globalThis.__HEMA_DESKTOP_DIAG__)return 'already_patched';
  const manager=e,popup=l.GI;
  if(typeof manager.isBannedPlatform!=='function'||typeof popup.clear!=='function'||typeof manager.prepareQueue!=='function')throw Error('Signature changed');
  const app=typeof getApp==='function'?getApp():null;
  const originalGlobalZIndex=app?app.globalZIndex:undefined;
  const resetZIndex=()=>{if(app&&typeof app.globalZIndex==='number'&&app.globalZIndex>=9999999)app.globalZIndex=1000;};
  let zIndexTimer=null;
  globalThis.__HEMA_DESKTOP_DIAG__={manager,popup,originalCheck:manager.isBannedPlatform,originalCache:manager.bannedPlatformCache,originalGlobalZIndex,
    restore(){if(zIndexTimer){clearTimeout(zIndexTimer);zIndexTimer=null;}manager.isBannedPlatform=this.originalCheck;manager.bannedPlatformCache=this.originalCache;popup.clear();manager.isOpen=false;delete globalThis.__HEMA_DESKTOP_DIAG__;return 'restored';}};
  manager.isBannedPlatform=function(){return false};manager.bannedPlatformCache=false;popup.clear();manager.isOpen=false;
  resetZIndex();
  zIndexTimer=setTimeout(()=>{zIndexTimer=null;resetZIndex();},50);
  manager.prepareQueue(()=>{if(manager.callbackQueue.length)manager.requestQueue()});
  return 'patched';
})()`;
const samsPatchExpression = appid => `(()=>{
  if(wx.getAccountInfoSync().miniProgram.appId!==${JSON.stringify(appid)})throw Error('Wrong miniapp');
  if(globalThis.__HEMA_DESKTOP_DIAG__)return 'already_patched';
  if(typeof require!=='function')return 'retry';
  let pg,onlineCfg;
  try{pg=require('utils/platformGuard.js');}catch{return 'retry';}
  if(!pg||typeof pg.shouldGuardPlatform!=='function'||typeof pg.redirectIfPC!=='function'||typeof pg.isPCBlocked!=='function')return 'unsupported_module_signature';
  try{onlineCfg=require('common/onlineConfig/index.js')?.default;}catch{}
  const orig={
    isPCBlocked:pg.isPCBlocked,
    shouldGuardPlatform:pg.shouldGuardPlatform,
    redirectIfPC:pg.redirectIfPC,
    generateNewConfig:onlineCfg?.generateNewConfig,
  };
  pg.isPCBlocked=function(){return false};
  pg.shouldGuardPlatform=function(){return false};
  pg.redirectIfPC=function(){return Promise.resolve(false)};
  if(onlineCfg&&typeof orig.generateNewConfig==='function'){
    onlineCfg.generateNewConfig=function(e){
      const res=orig.generateNewConfig.call(this,e);
      if(res&&typeof res==='object'){
        res.enabledConfig=Object.assign({},res.enabledConfig,{allowComputerAccess:true});
      }
      return res;
    };
    if(onlineCfg.config&&typeof onlineCfg.config==='object'){
      onlineCfg.config.enabledConfig=Object.assign({},onlineCfg.config.enabledConfig,{allowComputerAccess:true});
    }
  }
  const diag={
    kind:'sams',
    pg,
    onlineCfg,
    orig,
    _recovered:false,
    restore(){
      pg.isPCBlocked=orig.isPCBlocked;
      pg.shouldGuardPlatform=orig.shouldGuardPlatform;
      pg.redirectIfPC=orig.redirectIfPC;
      if(onlineCfg&&orig.generateNewConfig){
        onlineCfg.generateNewConfig=orig.generateNewConfig;
        if(onlineCfg.config&&onlineCfg.config.enabledConfig)delete onlineCfg.config.enabledConfig.allowComputerAccess;
      }
      delete globalThis.__HEMA_DESKTOP_DIAG__;
      return 'restored';
    },
  };
  globalThis.__HEMA_DESKTOP_DIAG__=diag;
  const recover=(allowSkipCheck)=>{
    if(diag._recovered)return;
    const app=typeof getApp==='function'?getApp():null;
    const pages=typeof getCurrentPages==='function'?getCurrentPages():[];
    const onGuide=pages.some(p=>(p?.route||'').replace(/^\\//,'')==='pages/pcGuide/index');
    const launchSkipped=allowSkipCheck&&app&&app.globalData&&!(app.globalData.sceneCode&&typeof app.globalData.sceneCode.getCode==='function');
    if(!onGuide&&!launchSkipped)return;
    diag._recovered=true;
    const launchOpts=typeof wx.getLaunchOptionsSync==='function'?wx.getLaunchOptionsSync():{scene:1001,query:{}};
    const enterOpts=typeof wx.getEnterOptionsSync==='function'?wx.getEnterOptionsSync():launchOpts;
    if(onGuide){try{wx.reLaunch({url:'/pages/membership/index'})}catch{}}
    if(app&&app.globalData&&!(app.globalData.sceneCode&&typeof app.globalData.sceneCode.getCode==='function')&&typeof app.onLaunch==='function'){
      Promise.resolve(app.onLaunch(launchOpts)).then(()=>{
        if(typeof app.onShow==='function')app.onShow(enterOpts);
      }).catch(()=>{});
    }
  };
  recover(false);
  setTimeout(()=>recover(true),600);
  return 'patched';
})()`;
async function inspectScripts() {
  if (busy || initializing || !enabled) return;
  busy = true;
  const current = generation;
  try {
    for (const s of scripts.values()) {
      if (seen.has(s.scriptId)) continue;
      let id;
      try { id = value(await call('Runtime.evaluate', { contextId: s.executionContextId, expression: "typeof wx!=='undefined'&&wx.getAccountInfoSync?wx.getAccountInfoSync().miniProgram.appId:''", returnByValue: true })); }
      catch { continue; }
      if (!isSupportedApp(id)) continue;
      if (current !== generation) return;
      const already = value(await call('Runtime.evaluate', { contextId: s.executionContextId, expression: '!!globalThis.__HEMA_DESKTOP_DIAG__', returnByValue: true }));
      if (already) { seen.add(s.scriptId); status('patched', { appid: id, name: TARGETS[id] }); continue; }
      const strategy = getTargetStrategy(id);
      if (strategy === 'sams') {
        const outcome = value(await call('Runtime.evaluate', { contextId: s.executionContextId, expression: samsPatchExpression(id), returnByValue: true }));
        if (outcome === 'retry') continue;
        seen.add(s.scriptId);
        if (outcome === 'patched' || outcome === 'already_patched') status('patched', { appid: id, name: TARGETS[id] });
        else if (outcome === 'unsupported_module_signature') status('unsupported_module_signature', { appid: id, name: TARGETS[id] });
        else status('unexpected_result', { appid: id, name: TARGETS[id] });
        continue;
      }
      const { scriptSource: source } = await call('Debugger.getScriptSource', { scriptId: s.scriptId });
      const marker = 'this.openModal=function(){';
      const index = source.indexOf(marker);
      if (index < 0 || source.indexOf(marker, index + 1) >= 0) { seen.add(s.scriptId); status('unsupported_module_signature', { appid: id, name: TARGETS[id] }); continue; }
      const pos = index + marker.length, before = source.slice(0, pos);
      const { breakpointId } = await call('Debugger.setBreakpoint', { location: { scriptId: s.scriptId, lineNumber: before.split('\n').length - 1, columnNumber: pos - before.lastIndexOf('\n') - 1 } });
      breakpoints.set(breakpointId, { contextId: s.executionContextId, appid: id }); seen.add(s.scriptId);
      status('waiting_for_platform_check', { appid: id, name: TARGETS[id] });
    }
  } catch { status('waiting_for_context'); }
  finally { busy = false; }
}
async function handlePause(params) {
  const own = (params.hitBreakpoints || []).filter(id => breakpoints.has(id));
  if (!own.length) return;
  const target = breakpoints.get(own[0]);
  try {
    const r = await call('Debugger.evaluateOnCallFrame', { callFrameId: params.callFrames[0].callFrameId, expression: patchExpression(target.appid), returnByValue: true });
    const outcome = value(r);
    status(outcome === 'patched' || outcome === 'already_patched' ? 'patched' : 'unexpected_result', { appid: target.appid, name: TARGETS[target.appid] });
  } catch { status('patch_failed'); }
  finally {
    for (const id of own) { await call('Debugger.removeBreakpoint', { breakpointId: id }).catch(() => {}); breakpoints.delete(id); }
    await call('Debugger.resume').catch(() => {});
  }
}
function connect() {
  if (!enabled) return;
  ws = new WebSocket('ws://127.0.0.1:62000');
  ws.on('open', initialize);
  ws.on('error', () => {});
  ws.on('close', () => { status('waiting_for_debugger'); setTimeout(connect, 1500); });
  ws.on('message', data => {
    let m; try { m = JSON.parse(data.toString()); } catch { return; }
    if (pending.has(m.id)) { const p = pending.get(m.id); pending.delete(m.id); clearTimeout(p.timer); m.error ? p.reject(Error('CDP error')) : p.resolve(m.result); }
    else if (m.method === 'WMPF.sessionConnected') initialize();
    else if (m.method === 'WMPF.sessionDisconnected') { generation++; scripts.clear(); seen.clear(); breakpoints.clear(); status('waiting_for_miniapp'); }
    else if (m.method === 'Debugger.scriptParsed' && m.params.url === 'https://usr/app-service.js') { scripts.set(m.params.scriptId, m.params); inspectScripts(); }
    else if (m.method === 'Debugger.paused') handlePause(m.params);
  });
}
process.on('SIGINT', () => { enabled = false; ws?.close(); process.exit(0); });
status('starting'); connect(); setInterval(inspectScripts, 1200);
