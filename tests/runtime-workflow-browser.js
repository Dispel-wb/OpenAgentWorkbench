const fs=require('fs'),path=require('path'),assert=require('assert/strict');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
(async()=>{
 const out=process.env.CLAUDE_UI_OUTPUT_DIR;fs.mkdirSync(out,{recursive:true});
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
  const page=await browser.newPage({extraHTTPHeaders:{'X-Desktop-Secret':process.env.CLAUDE_UI_SECRET,'X-Workbench-Protocol':'2'}});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto(process.env.CLAUDE_UI_BASE_URL);await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
  await page.evaluate(async()=>{const a=document.querySelector('#app')._vnode.component.proxy;await a.loadAgentRuntimes(false);a.openSettings('runtime');});
  await page.locator('select[aria-label="执行核心"]').waitFor();
  const labels=await page.locator('select[aria-label="执行核心"] option').allTextContents();
  assert(labels.some(s=>s.includes('API')));assert(labels.some(s=>s.includes('Antigravity')));
  assert(!labels.some(s=>/\b(SDK|RPC|ACP)\b/.test(s)),'Protocols leaked into primary choices');
  assert.equal(await page.locator('.runtime-details').getAttribute('open'),null);
  await page.locator('.runtime-setup > summary').click();await page.locator('.runtime-install-row').first().waitFor();
  assert(await page.locator('.runtime-install-row').count()>=10);
  let cases=0;
  for(const language of ['zh-CN','zh-TW','en','ja','ko','de','fr','es','pt','ru','ar']){
   for(const width of [1280,540]){
    await page.setViewportSize({width,height:1000});
    await page.evaluate(async language=>{const a=document.querySelector('#app')._vnode.component.proxy;await a.setLanguage(language);a.settings.workerHarness='api';a.settings.theme='light';a.applyAppearance();},language);
    await page.waitForTimeout(80);
    assert.equal(await page.locator('html').getAttribute('dir'),language==='ar'?'rtl':'ltr');
    const metrics=await page.locator('.workspace-settings-pane').evaluate(el=>({scroll:el.scrollWidth,width:el.clientWidth}));
    if(metrics.scroll>metrics.width+2){await page.screenshot({path:path.join(out,'overflow-'+language+'-'+width+'.png')});const offenders=await page.locator('.workspace-settings-pane').evaluate(el=>{const root=el.getBoundingClientRect();return [...el.querySelectorAll('*')].filter(x=>x.getBoundingClientRect().right>root.right+2||x.getBoundingClientRect().left<root.left-2).slice(0,12).map(x=>({tag:x.tagName,cls:x.className,text:x.textContent.slice(0,80),width:x.getBoundingClientRect().width}));});fs.writeFileSync(path.join(out,'overflow.json'),JSON.stringify({language,width,metrics,offenders}));}assert(metrics.scroll<=metrics.width+2,`${language}/${width}: runtime controls overflow`);
    const missing=await page.evaluate(()=>{const a=document.querySelector('#app')._vnode.component.proxy;return ['executionCore','runtimeCenter','directApi','taskImages','installNotice'].filter(k=>a.t(k)===k);});assert.deepEqual(missing,[]);
    if((language==='zh-CN'||language==='ar')&&width===540)await page.screenshot({path:path.join(out,`runtime-${language}-${width}.png`)});
    cases++;
   }
  }
  await page.setViewportSize({width:1280,height:1000});
  await page.evaluate(async()=>{
   const a=document.querySelector('#app')._vnode.component.proxy;await a.setLanguage('zh-CN');a.providerModal=false;a.view='chat';
   a.settings.workerHarness='api';a.settings.permissionMode='edit';a.settings.providerId='workflow-fixture';a.settings.model='fixture-text';a.settings.imageModel='fixture-image';a.settings.imageLimit=1;
   await a.newSession();a.prompt='生成一张图片并继续制作项目网页';await a.sendPrompt();
  });
  await page.waitForFunction(()=>{const a=document.querySelector('#app')._vnode.component.proxy;return !a.busy&&a.messages.some(m=>m.role==='assistant'&&String(m.text).includes('WORKFLOW_COMPLETE'));},{timeout:45000});
  const state=await page.evaluate(()=>{const a=document.querySelector('#app')._vnode.component.proxy;return {view:a.view,users:a.messages.filter(m=>m.role==='user').map(m=>m.text),messages:a.messages.length};});
  assert.equal(state.view,'chat');assert.equal(state.users.length,1);assert.equal(state.users[0],'生成一张图片并继续制作项目网页');
  await page.waitForFunction(()=>document.querySelector('.workflow-images img')?.naturalWidth>0);assert.equal(await page.locator('.workflow-images img').count(),1);for(const width of [1280,760,540]){await page.setViewportSize({width,height:1000});await page.waitForTimeout(80);const m=await page.locator('.composer').evaluate(el=>({width:el.clientWidth,scroll:el.scrollWidth}));assert(m.scroll<=m.width+2,`Image composer overflows at ${width}`);if(width===540)await page.screenshot({path:path.join(out,'chat-image-workflow-540.png')});}await page.setViewportSize({width:1280,height:1000});await page.screenshot({path:path.join(out,'chat-image-workflow.png')});await page.reload();await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');await page.waitForFunction(()=>document.querySelector('.workflow-images img')?.naturalWidth>0);assert.deepEqual(errors,[]);
  fs.writeFileSync(path.join(out,'browser-summary.json'),JSON.stringify({state:'passed',languageViewportCases:cases,noProtocolsInSelector:true,advancedPathsCollapsed:true,runtimePlansVisible:true,chatRemainsChat:true,singleUserMessage:true,errors},null,2));
  console.log('PASS runtime setup, 11 languages x 2 widths and real UI image workflow continuation');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1)});
