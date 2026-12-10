const fs=require('node:fs');
const path=require('node:path');
const assert=require('node:assert/strict');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');
const base=process.env.CLAUDE_UI_BASE_URL,secret=process.env.CLAUDE_UI_SECRET,out=process.env.CLAUDE_UI_OUTPUT_DIR;
if(!base||!secret||!out)throw new Error('Language visual environment is incomplete');
fs.mkdirSync(out,{recursive:true});
(async()=>{
  const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});
  try{
    const context=await browser.newContext({viewport:{width:1440,height:900},extraHTTPHeaders:{'X-Desktop-Secret':secret,'X-Workbench-Protocol':'2'}});
    const page=await context.newPage();
    const errors=[],externalRequests=[];page.on('pageerror',error=>errors.push(error.message));
    page.on('request',request=>{if(/^https?:/.test(request.url())&&new URL(request.url()).origin!==new URL(base).origin)externalRequests.push(request.url());});
    await page.route('**/*',route=>/^https?:/.test(route.request().url())&&new URL(route.request().url()).origin!==new URL(base).origin?route.abort():route.continue());
    await page.goto(base,{waitUntil:'domcontentloaded'});
    await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
    await page.locator('.footer-menu-trigger').waitFor({timeout:30000});
    await page.locator('.footer-menu-trigger').click();
    await page.locator('.footer-menu-popover button').filter({hasText:'语言'}).click();
    await page.locator('.language-choice-list button').first().waitFor();
    assert.equal(await page.locator('.language-choice-list button').count(),11);
    assert.equal(await page.locator('.settings-nav button.active').textContent().then(s=>s.trim()),'语言');
    assert.ok(await page.locator('.settings-page .modal-close').evaluate(button=>parseFloat(getComputedStyle(button).fontSize)>0),'Return-to-workbench label must be visible');
    await page.screenshot({path:path.join(out,'settings-language-zh-CN.png'),fullPage:true});
    const locales=['ar','de','en','es','fr','ja','ko','pt','ru','zh-TW','zh-CN'];
    const settleUi=()=>page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
    async function selectLanguage(code){
      const saved=page.waitForResponse(response=>response.url().endsWith('/api/settings')&&response.request().method()==='POST'&&response.ok());
      await page.locator(`.language-choice-list button[data-language="${code}"]`).click();
      await saved;
      await page.waitForFunction(locale=>document.documentElement.lang===locale,code);
      await settleUi();
    }
    const stats=[];
    for(const code of locales){
      await selectLanguage(code);
      const result=await page.evaluate(()=>({lang:document.documentElement.lang,dir:document.documentElement.dir,nav:[...document.querySelectorAll('.settings-nav button')].map(button=>button.innerText.trim()),heading:document.querySelector('.language-pane h3')?.innerText,choices:document.querySelectorAll('.language-choice-list button').length,overflow:document.documentElement.scrollWidth-innerWidth}));
      assert.equal(result.lang,code);assert.equal(result.dir,code==='ar'?'rtl':'ltr');assert.equal(result.choices,11);assert.ok(result.overflow<2,`${code}: horizontal overflow ${result.overflow}`);
      stats.push(result);
      if(['ar','en','zh-TW'].includes(code))await page.screenshot({path:path.join(out,`settings-language-${code}.png`),fullPage:true});
    }
    await selectLanguage('en');
    await page.waitForFunction(()=>document.documentElement.lang==='en');
    const translationChecks=await page.evaluate(()=>({
      error:window.WorkbenchUiLocale.translate('保存失败：中文路径.txt'),
      template:window.WorkbenchUiLocale.translate('任务控制失败：中文路径.txt'),
      permission:window.WorkbenchUiLocale.translate('允许一次'),
      inputPlaceholders:[...document.querySelectorAll('input[placeholder],textarea[placeholder]')].filter(element=>!element.closest('.markdown-body,.terminal-output,.file-preview')).map(element=>element.getAttribute('placeholder')).filter(value=>/[\u3400-\u9fff]/.test(value))
    }));
    assert.equal(translationChecks.error,'Save failed: 中文路径.txt');
    assert.ok(!translationChecks.template.startsWith('任务控制失败'));
    assert.equal(translationChecks.permission,'Allow once');
    assert.deepEqual(translationChecks.inputPlaceholders,[],'Untranslated input placeholders');
    const settingsLeaks={};
    for(const [index,tab] of ['workspace','appearance','language','api','archive'].entries()){
      await page.locator('.settings-nav button').nth(index).click();
      await settleUi();
      settingsLeaks[tab]=await page.evaluate(()=>[...new Set((document.querySelector('.settings-content')?.innerText||'').split('\n').map(s=>s.trim()).filter(s=>/[\u3400-\u9fff]/.test(s)))].slice(0,100));
    }
    await page.locator('.settings-nav button').nth(3).click();
    await page.locator('.api-library-title>.primary').click();
    await settleUi();
    settingsLeaks.apiAdd=await page.evaluate(()=>[...new Set((document.querySelector('.settings-content')?.innerText||'').split('\n').map(s=>s.trim()).filter(s=>/[\u3400-\u9fff]/.test(s)))].slice(0,100));
    fs.writeFileSync(path.join(out,'settings-language-leaks.json'),JSON.stringify(settingsLeaks,null,2));
    await page.locator('.settings-page .modal-close').click();
    const pageLeaks={};
    for(const [view,selector] of [['chat','.main'],['schedule','.schedule-page'],['plugins','.plugins-page']]){
      if(view!=='chat')await page.locator(`.sidebar-primary-nav button`).nth(view==='schedule'?0:1).click();
      await settleUi();
      pageLeaks[view]=await page.evaluate(()=>[...new Set((document.querySelector('.app-shell')?.innerText||'').split('\n').map(s=>s.trim()).filter(s=>/[\u3400-\u9fff]/.test(s)))].slice(0,120));
    }
    fs.writeFileSync(path.join(out,'pages-language-leaks.json'),JSON.stringify(pageLeaks,null,2));
    await page.locator('.footer-menu-trigger').click();
    await page.locator('.footer-menu-popover button').first().click();
    const inspectorLeaks={};
    for(const tab of ['runs','files','git','search','memory','extensions','usage','checkpoints','schedule','health']){
      await page.locator(`.inspector nav button[data-tab="${tab}"]`).click();
      await settleUi();
      inspectorLeaks[tab]=await page.evaluate(()=>[...new Set((document.querySelector('.inspector')?.innerText||'').split('\n').map(s=>s.trim()).filter(s=>/[\u3400-\u9fff]/.test(s)))].slice(0,120));
    }
    fs.writeFileSync(path.join(out,'inspector-language-leaks.json'),JSON.stringify(inspectorLeaks,null,2));
    // Workspace names/paths and native language names are user content.
    for(const [name,leaks] of Object.entries(settingsLeaks)){
      if(name!=='workspace'&&name!=='language')assert.deepEqual(leaks,[],`Untranslated settings: ${name}`);
    }
    for(const [name,leaks] of Object.entries(pageLeaks))assert.deepEqual(leaks,[],`Untranslated page: ${name}`);
    for(const [name,leaks] of Object.entries(inspectorLeaks))assert.deepEqual(leaks,[],`Untranslated inspector: ${name}`);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
    await page.locator('.footer-menu-trigger').waitFor();
    assert.equal(await page.evaluate(()=>document.documentElement.lang),'en');
    // A rejected save must restore both the UI locale and persisted setting.
    await page.locator('.footer-menu-trigger').click();
    await page.locator('.footer-menu-popover button').filter({hasText:'Language'}).click();
    let rejectedSaves=0;
    await page.route('**/api/settings',route=>{
      if(route.request().method()!=='POST')return route.continue();
      rejectedSaves++;
      return route.fulfill({status:500,contentType:'application/json',body:JSON.stringify({error:'Test save rejected'})});
    });
    await page.locator('.language-choice-list button[data-language="de"]').click();
    await page.waitForFunction(()=>document.documentElement.lang==='en');
    assert.equal(rejectedSaves,1,'Exercise the rejected-save path');
    await page.unroute('**/api/settings');
    await page.reload({waitUntil:'domcontentloaded'});
    await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
    await page.locator('.footer-menu-trigger').waitFor();
    assert.equal(await page.evaluate(()=>document.documentElement.lang),'en');
    assert.equal(errors.length,0,errors.join('; '));
    assert.deepEqual(externalRequests,[],'Interface translation must not use a remote service at runtime');
    const summary={languageVisual:'PASS',locales:stats.map(x=>x.lang),persisted:'en',shots:4,englishNav:stats[2].nav,arabicNav:stats[0].nav,settingsLeaks:Object.fromEntries(Object.entries(settingsLeaks).map(([key,value])=>[key,value.length])),pageLeaks:Object.fromEntries(Object.entries(pageLeaks).map(([key,value])=>[key,value.length])),inspectorLeaks:Object.fromEntries(Object.entries(inspectorLeaks).map(([key,value])=>[key,value.length])),saveFailureRollback:true,inputPlaceholders:true,runtimeOffline:true};
    fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify(summary,null,2));
    console.log(JSON.stringify(summary));
    await context.close();
  }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
