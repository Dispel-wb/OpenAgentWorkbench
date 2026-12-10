const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
(async()=>{const out=process.env.CLAUDE_UI_OUTPUT_DIR;fs.mkdirSync(out,{recursive:true});
const browser=await chromium.launch({headless:true,channel:'chrome'});
try{const page=await browser.newPage({extraHTTPHeaders:{'X-Desktop-Secret':process.env.CLAUDE_UI_SECRET,'X-Workbench-Protocol':'2'}});
const errors=[];page.on('pageerror',e=>errors.push(e.message));await page.goto(process.env.CLAUDE_UI_BASE_URL);await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');let cases=0;
for(const theme of ['light','dark'])for(const width of [1440,980,700])for(const running of [false,true]){
 await page.setViewportSize({width,height:1000});
 await page.evaluate(({theme,running})=>{const a=document.querySelector('#app')._vnode.component.proxy;a.settings.theme=theme;a.applyAppearance();a.view='chat';a.messages=[{id:'fixture-user',role:'user',text:'检查工作区中的启动路径，并解释你的判断。'},{id:'fixture-answer',role:'assistant',streaming:running,text:running?'':'已核对启动路径，工作区与后台服务使用同一份配置。',finalText:running?'':'已核对启动路径，工作区与后台服务使用同一份配置。',terminalAnswer:!running,stopReason:running?'tool_use':'end_turn',workflow:[{id:'thought-one',kind:'narrative',state:running?'running':'done',title:'核对启动配置',detail:'**先确认工作区路径**\n读取入口与本地配置，避免启动其他客户端。\n\n**随后检查服务状态**\n'+('保留完整思考文本。'.repeat(180))},{id:'tool-one',kind:'command',state:'done',title:'检查配置',detail:'读取本地启动配置，无网络请求。'}]}];},{theme,running});
 const summary=page.locator('.process-summary');assert.equal(await summary.getAttribute('aria-expanded'),'false');await summary.click();
 const toggle=page.locator('.reasoning-toggle');assert.equal(await toggle.getAttribute('aria-expanded'),'false');assert.equal(await page.locator('.reasoning-body').count(),0);
 assert(!(await page.locator('.reasoning-preview').innerText()).includes('**'));
 await toggle.focus();await page.keyboard.press('Enter');assert.equal(await toggle.getAttribute('aria-expanded'),'true');assert((await page.locator('.reasoning-body').innerText()).length>1100);
 assert.equal(await page.locator('.workflow-summary').getAttribute('aria-expanded'),'false');
 if(width===1440&&!running)await page.screenshot({path:path.join(out,theme+'-expanded.png')});
 await page.keyboard.press('Space');assert.equal(await toggle.getAttribute('aria-expanded'),'false');assert.equal(await page.locator('.reasoning-body').count(),0);
 await summary.click();assert.equal(await summary.getAttribute('aria-expanded'),'false');
 if(width===1440&&!running)await page.screenshot({path:path.join(out,theme+'-collapsed.png')});cases++;
}
assert.deepEqual(errors,[]);fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify({state:'passed',cases,defaultCollapsed:true,fullText:true,keyboard:true,toolDisclosureIndependent:true,errors}));console.log('PASS '+cases+' disclosure/theme/viewport/streaming combinations');
}finally{await browser.close();}})().catch(e=>{console.error(e);process.exit(1)});
