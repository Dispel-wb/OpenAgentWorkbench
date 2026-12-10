const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
(async()=>{const base=process.env.CLAUDE_UI_BASE_URL,out=process.env.CLAUDE_UI_OUTPUT_DIR,root=process.env.CLAUDE_GUI_WORKSPACE;fs.mkdirSync(out,{recursive:true});
for(const [name,text] of Object.entries({'bike-riding-pelican.svg':'<svg xmlns="http://www.w3.org/2000/svg" width="300" height="100"><rect width="300" height="100" fill="coral"/><text x="20" y="60">SVG preview</text></svg>','sample.html':'<h1>HTML preview</h1><script>parent.alert(1)</script>','sample.md':'# Markdown preview\n\n**bold**','sample.css':'body { color: coral; }','sample.py':'# comment\nvalue = "<script>"\nreturn 42'}))fs.writeFileSync(path.join(root,name),text);
const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});try{const page=await browser.newPage({viewport:{width:1600,height:1000},extraHTTPHeaders:{'X-Desktop-Secret':process.env.CLAUDE_UI_SECRET,'X-Workbench-Protocol':'2'}});const errors=[];page.on('pageerror',e=>errors.push(e.message));await page.goto(base);await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
const evaluate=fn=>page.evaluate(fn);
assert((await page.request.get(base+'/api/ping')).ok());
await evaluate(async()=>{const a=document.querySelector('#app')._vnode.component.proxy;a.messages=[{id:'artifact',role:'assistant',text:'画好了：`bike-riding-pelican.svg`'}];a.view='chat';});
await page.locator('[data-local-path]').filter({hasText:'bike-riding-pelican.svg'}).first().click();await page.waitForFunction(()=>document.querySelector('.artifact-panel iframe'));
assert(await page.locator('.artifact-panel').isVisible());assert.equal(await page.locator('.app-shell').getAttribute('inert'),null);
await page.getByRole('button',{name:'代码',exact:true}).click();assert((await page.locator('.artifact-code').innerText()).includes('<svg'));assert(await page.locator('.syntax-tag').count()>0);
await page.getByRole('button',{name:'预览',exact:true}).click();await page.screenshot({path:path.join(out,'artifact-svg.png')});
for(const name of ['sample.html','sample.md','sample.css','sample.py']){await page.evaluate(async name=>{const a=document.querySelector('#app')._vnode.component.proxy;await a.openLocalFile(name);},name);await page.waitForFunction(()=>!document.querySelector('#app')._vnode.component.proxy.documentPreview.loading);assert.equal(await page.locator('.document-error').count(),0);}
assert(await page.locator('.syntax-string').count()>0);assert.equal(await page.locator('.artifact-code script').count(),0);
for(const width of [1000,680,1600]){await page.setViewportSize({width,height:900});await page.screenshot({path:path.join(out,'artifact-'+width+'.png')});assert(await page.locator('.artifact-panel').isVisible());}
await page.getByRole('button',{name:'关闭预览',exact:true}).click();assert.equal(await page.locator('.artifact-panel').count(),0);assert.deepEqual(errors,[]);fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify({artifactPreview:'PASS',relativeSvg:true,highlight:true,sandbox:true,nonmodal:true,responsive:[1600,1000,680],ping:true,errors}));console.log('PASS artifact preview');
}finally{await browser.close();}})().catch(e=>{console.error(e);process.exit(1)});
