const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
(async()=>{const out=process.env.CLAUDE_UI_OUTPUT_DIR;fs.mkdirSync(out,{recursive:true});const browser=await chromium.launch({headless:true,channel:'chrome'});try{
const page=await browser.newPage({extraHTTPHeaders:{'X-Desktop-Secret':process.env.CLAUDE_UI_SECRET,'X-Workbench-Protocol':'2'}});await page.goto(process.env.CLAUDE_UI_BASE_URL);await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');let cases=0;
for(const theme of ['light','dark'])for(const skin of ['claude','codex','compatible'])for(const width of [1440,980,700])for(const state of ['done','running','failed']){
await page.setViewportSize({width,height:1000});await page.evaluate(({theme,skin,state})=>{const a=document.querySelector('#app')._vnode.component.proxy;a.settings.theme=theme;a.applyAppearance();document.documentElement.dataset.skin=skin;a.view='chat';a.messages=[{id:'user',role:'user',text:'检查折叠区域的层次与间距。'},{id:'answer',role:'assistant',text:'已经整理成轻量列表，输出内容按需展开。',finalText:'已经整理成轻量列表，输出内容按需展开。',terminalAnswer:true,stopReason:'end_turn',workflow:[{id:'think',kind:'narrative',state:'done',title:'检查样式',detail:'先检查折叠区域的样式。\n\n外层只负责布局，正文和工具记录保持独立。'},{id:'cmd',kind:'command',state,title:'读取工作区配置',detail:'inspect-config\n\n执行输出\nworkspace: local\nstatus: ready\nNo files modified.'}]}];},{theme,skin,state});
await page.locator('.process-summary').click();await page.locator('.reasoning-toggle').click();await page.locator('.workflow-summary').click();
for(const selector of ['.activity-stack','.workflow','.workflow-narrative','.tool-output-card','.reasoning-body','.flow-icon']){
 const style=await page.locator(selector).evaluate(el=>{const s=getComputedStyle(el);return [s.backgroundColor,s.borderTopWidth,s.borderLeftWidth,s.boxShadow]});assert.deepEqual(style,['rgba(0, 0, 0, 0)','0px','0px','none'],selector+' '+theme+' '+skin);
}
assert.equal(await page.locator('.tool-output-card>header').isVisible(),false);assert(await page.locator('.tool-output-card>pre').isVisible());assert((await page.locator('.tool-output-card>pre').innerText()).includes('status: ready'));
if(skin==='claude'&&width===1440&&state==='done')await page.screenshot({path:path.join(out,theme+'-expanded.png')});
await page.locator('.reasoning-toggle').click();await page.locator('.workflow-summary').click();assert.equal(await page.locator('.reasoning-body').count(),0);assert.equal(await page.locator('.tool-output-card').isVisible(),false);
if(skin==='claude'&&width===1440&&state==='done')await page.screenshot({path:path.join(out,theme+'-rows.png')});
await page.locator('.process-summary').click();assert.equal(await page.locator('.activity-stack').isVisible(),false);cases++;
}fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify({state:'passed',cases,transparentWrappers:true,noNestedFrames:true,independentDisclosure:true}));console.log('PASS '+cases+' flat disclosure combinations');
}finally{await browser.close()}})().catch(e=>{console.error(e);process.exit(1)});
