const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
const base=process.env.CLAUDE_UI_BASE_URL,secret=process.env.CLAUDE_UI_SECRET,out=process.env.CLAUDE_UI_OUTPUT_DIR;
if(!base||!secret||!out)throw new Error('Missing isolated browser test environment');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});
 try{
  fs.mkdirSync(out,{recursive:true});
  const page=await browser.newPage({viewport:{width:1440,height:1000},extraHTTPHeaders:{'X-Desktop-Secret':secret,'X-Workbench-Protocol':'2'}});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',route=>/^https?:/.test(route.request().url())&&new URL(route.request().url()).origin!==new URL(base).origin?route.abort():route.continue());
  await page.goto(base);await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
  const result=await page.evaluate(async()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;
   if(!app)throw new Error('Vue proxy unavailable');
   const id=crypto.randomUUID(),session={id,claudeSessionId:crypto.randomUUID(),title:'Synthetic lifecycle fixture',workspace:app.workspace,started:true,createdAt:new Date().toISOString(),updatedAt:new Date().toISOString(),queue:[]};
   app.sessions.push(session);await app.saveSessions();await app.api(`/api/sessions/${id}/messages`,{method:'POST',body:[{id:crypto.randomUUID(),role:'user',text:'synthetic fixture'}]});
   const target=app.sessions.find(s=>s.id===id);target.archived=true;await app.saveSessions();
   let hidden=false;try{await app.api(`/api/sessions/${id}/messages`);}catch(error){hidden=true;}
   const preview=await app.api(`/api/sessions/${id}/messages?includeArchived=true`);
   await app.restoreArchivedSession(id);const restored=await app.api(`/api/sessions/${id}/messages`);
   target.archived=true;await app.saveSessions();await app.api(`/api/sessions/${id}`,{method:'DELETE',body:{workspace:app.workspace}});
   let deleted=false;try{await app.api(`/api/sessions/${id}/messages?includeArchived=true`);}catch(error){deleted=true;}
   await app.api('/api/sessions',{method:'POST',body:[session]});
   const bootstrap=await app.api('/api/bootstrap');const staleBlocked=!(bootstrap.sessions||[]).some(s=>s.id===id);
   app.sessions=app.sessions.filter(s=>s.id!==id);await app.saveSessions();
   app.openSettings('workspace');await app.loadStorage();await app.scanDesktopAgents();
   const cleanup=await app.api('/api/workbench/workspaces/cleanup',{method:'POST',body:{}});
   return{hidden,preview:preview.length,restored:restored.length,deleted,staleBlocked,storage:!!app.storage.data,environmentOverride:app.storage.environmentOverride,desktopCount:app.desktopAgents.items.length,desktopUsableOnly:app.desktopAgents.items.every(item=>item.usable),cleanupArray:Array.isArray(cleanup.candidates)};
  });
  for(const key of ['hidden','deleted','staleBlocked','storage','cleanupArray'])assert.equal(result[key],true,key);
  assert.equal(result.preview,1);assert.equal(result.restored,1);assert.ok(result.desktopCount>=0);assert.equal(result.desktopUsableOnly,true);
  await page.evaluate(async()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;
   app.settings.workerHarness='qwen';app.settings.permissionMode='agent';app.settings.disallowedTools='';
   // Keep the UI's default scoped-tool preference populated: it is inactive in Agent mode.
   app.settings.allowedTools='Read,Glob,Grep,WebSearch,WebFetch,Skill';await app.saveSettings();
   await app.loadAgentRuntimes(true);await app.newSession();app.prompt='Synthetic ACP browser roundtrip';await app.sendPrompt();
  });
  await page.waitForFunction(()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;
   return !app.busy&&app.messages.some(message=>message.role==='assistant'&&message.text.includes('ACP 中文结果'));
  },{timeout:30000});
  result.nativeCliBrowserRoundtrip='PASS';
  await page.evaluate(async()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;
   app.settings.maxConcurrentWorkers=1;await app.saveSettings();
   const id=crypto.randomUUID();await app.api('/api/chat/start',{method:'POST',body:{workspace:app.workspace,prompt:'capacity-hold-fixture',sessionId:id,claudeSessionId:id,workerHarness:'qwen',permissionMode:'agent',attachments:[],allowedTools:[],disallowedTools:[]}});
   const answer=[...app.messages].reverse().find(message=>message.role==='assistant');await app.regenerateMessage(answer);
   if(!answer.queuedRegeneration)throw new Error('Capacity-limited regeneration did not enter the persistent queue');
  });
  await page.waitForFunction(()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;
   const answer=app.messages.find(message=>message.role==='assistant'&&message.variants?.length===2);
   return !app.busy&&answer?.activeVariant===1&&answer.variants[1].state==='completed'&&!answer.queuedRegeneration;
  },null,{timeout:30000});
  assert.equal(await page.evaluate(()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;return app.messages.filter(message=>message.role==='assistant').length;
  }),1,'Queued regeneration must replace a variant instead of appending a second answer');
  result.queuedRegeneration='PASS';
  await page.evaluate(()=>{
   const root=document.querySelector('#app'),app=root.__vueParentComponent?.proxy||root._vnode?.component?.proxy||root.__vue_app__?._container?._vnode?.component?.proxy;app.openSettings('workspace');
  });
  await page.screenshot({path:path.join(out,'remediation-workspace.png'),fullPage:true});
  await page.setViewportSize({width:980,height:760});await page.screenshot({path:path.join(out,'remediation-workspace-narrow.png'),fullPage:true});
  assert.equal(await page.locator('input[type=checkbox][v-model="updateConfig.allowUnsignedPreview"]').count(),0);
  assert.deepEqual(errors,[]);
  const summary={remediationBrowser:'PASS',...result,errors};fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify(summary,null,2));console.log(JSON.stringify(summary));
 }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
