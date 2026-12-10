const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const assert = require('node:assert/strict');
const { chromium } = require('../.locale-tools-js/node_modules/playwright-core');

let pictureSamples, requestPrompt, requests = 0, finishRequest;
const upstream = http.createServer((request, response) => {
  let text = '';
  request.on('data', chunk => { text += chunk; });
  request.on('end', () => {
    requests++;
    requestPrompt = JSON.parse(text).prompt;
    finishRequest = () => {
      response.setHeader('Content-Type', 'application/json');
      response.end(JSON.stringify({ model: 'fixture-actual', model_version: '2', data: [
        { b64_json: pictureSamples[0], revised_prompt: 'revised prompt' }, { b64_json: pictureSamples[1] }
      ] }));
    };
  });
});

(async () => {
  await new Promise(resolve => upstream.listen(0, '127.0.0.1', resolve));
  const browser = await chromium.launch({ headless: true, channel: 'chrome' });
  try {
    const out = process.env.CLAUDE_UI_OUTPUT_DIR;
    fs.mkdirSync(out, { recursive: true });
    const page = await browser.newPage({viewport:{width:1440,height:900}, extraHTTPHeaders:{
      'X-Desktop-Secret':process.env.CLAUDE_UI_SECRET, 'X-Workbench-Protocol':'2'
    }});
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    let confirm = true;
    page.on('dialog', dialog => confirm ? dialog.accept() : dialog.dismiss());
    await page.goto(process.env.CLAUDE_UI_BASE_URL);
    await page.waitForFunction(() => document.documentElement.dataset.interfaceReady==='true');
    pictureSamples = await page.evaluate(() => [
      ['#132942','#a9dffc','#ffffff'],['#eae1d2','#715867','#273045']
    ].map(colors => {
      const c=document.createElement('canvas');c.width=512;c.height=512;
      const g=c.getContext('2d');g.fillStyle=colors[0];g.fillRect(0,0,512,512);
      g.fillStyle=colors[1];g.beginPath();g.arc(320,190,90,0,Math.PI*2);g.fill();
      g.fillStyle=colors[2];g.beginPath();g.moveTo(0,420);g.lineTo(192,245);g.lineTo(512,430);g.lineTo(512,512);g.lineTo(0,512);g.fill();
      return c.toDataURL('image/png').split(',')[1];
    }));
    const chatId = await page.evaluate(async port => {
      const a = document.querySelector('#app')._vnode.component.proxy;
      const provider = {id:'image-fixture',name:'Local fixture',token:'fixture-local-only',authStyle:'bearer',
        text:{enabled:false},image:{enabled:true,protocol:'openai-images',models:['fixture-image'],baseUrl:'http://127.0.0.1:'+port+'/v1'}};
      await a.api('/api/providers',{method:'POST',body:provider});
      const boot = await a.api('/api/bootstrap?startup=1');
      a.providers=boot.providers;
      a.settings.providerId=provider.id;
      a.ensureModels();
      await a.saveSettings();
      const chat={id:crypto.randomUUID(),kind:'chat',title:'已有对话',workspace:a.workspaceRoot,workspaceRoot:a.workspaceRoot,started:true,queue:[]};
      a.sessions.push(chat);
      await a.saveSessions();
      return chat.id;
    }, upstream.address().port);
    await page.locator('.session-item').filter({hasText:'已有对话'}).click();
    await page.waitForFunction(id=>document.querySelector('#app')._vnode.component.proxy.activeSessionId===id,chatId);
    await page.getByRole('button',{name:/新建绘图任务/}).first().click();
    await page.locator('.image-studio').waitFor();
    const unused = await page.evaluate(async () => {
      const a=document.querySelector('#app')._vnode.component.proxy;
      return { id:a.activeSessionId, saved:(await a.api('/api/bootstrap?startup=1')).sessions.map(row=>row.id) };
    });
    assert(!unused.saved.includes(unused.id));
    assert.equal(await page.locator('.session-item').filter({hasText:'新的绘图任务'}).count(), 0);
    await page.getByRole('button',{name:'返回对话',exact:true}).click();
    await page.locator('.conversation').waitFor();
    assert.equal(await page.evaluate(() => document.querySelector('#app')._vnode.component.proxy.activeSessionId),chatId);
    await page.getByRole('button',{name:/新建绘图任务/}).first().click();
    await page.locator('.image-studio textarea').fill('  三层线环测试  ');
    confirm = false;
    await page.getByRole('button',{name:'开始生成',exact:true}).click();
    assert.equal(requests,0);
    confirm = true;
    await page.getByRole('button',{name:'开始生成',exact:true}).click();
    await page.waitForFunction(() => !!document.querySelector('#app')._vnode.component.proxy.imageJob);
    const imageSession = await page.evaluate(() => document.querySelector('#app')._vnode.component.proxy.activeSessionId);
    await page.getByRole('button',{name:/新建绘图任务/}).last().click();
    await page.waitForFunction(id => document.querySelector('#app')._vnode.component.proxy.activeSessionId!==id,imageSession);
    assert.equal(await page.locator('.image-studio textarea').inputValue(),'');
    await page.locator('.session-item').filter({hasText:'已有对话'}).click();
    await page.locator('.conversation').waitFor();
    while (!finishRequest) await new Promise(resolve=>setTimeout(resolve,20));
    finishRequest();
    await page.waitForFunction(id=>!document.querySelector('#app')._vnode.component.proxy.imageRuns[id]?.busy,imageSession);
    assert.equal(requestPrompt,'三层线环测试');
    await page.locator('.session-item').filter({hasText:'三层线环测试'}).click();
    await page.waitForFunction(()=>document.querySelectorAll('.image-history-list button').length===2);
    assert.equal(await page.locator('.image-studio textarea').inputValue(),'  三层线环测试  ');
    await page.reload();
    await page.waitForFunction(()=>document.documentElement.dataset.interfaceReady==='true');
    await page.locator('.session-item').filter({hasText:'三层线环测试'}).click();
    await page.waitForFunction(()=>document.querySelectorAll('.image-history-list button').length===2);
    await page.getByRole('button',{name:'图库',exact:true}).first().click();
    await page.waitForFunction(()=>document.querySelector('.gallery-card img')?.naturalWidth===320);
    assert.deepEqual(await page.locator('.gallery-filters select').first().locator('option').allTextContents(),['全部 API','Local fixture']);
    await page.locator('.gallery-filters select').first().selectOption({label:'Local fixture'});
    assert.equal(await page.locator('.gallery-grid .gallery-card').count(),2);
    await page.locator('.gallery-grid .gallery-card').first().click();
    await page.waitForFunction(()=>document.querySelector('.gallery-original')?.naturalWidth===512);
    assert.match(await page.locator('.gallery-detail').innerText(),/fixture-actual/);
    await page.getByRole('button',{name:'收藏',exact:true}).click();
    await page.getByRole('button',{name:'取消收藏',exact:true}).waitFor();
    const download = await Promise.all([page.waitForEvent('download'),page.getByRole('link',{name:'下载原图'}).click()]);
    assert.match(download[0].suggestedFilename(),/\.png$/);
    await page.getByRole('button',{name:'返回图库',exact:true}).click();
    await page.getByLabel('搜索',{exact:true}).fill('fixture-actual');
    await page.getByLabel('仅收藏').check();
    assert.equal(await page.locator('.gallery-grid .gallery-card').count(),1);
    await page.getByLabel('仅收藏').uncheck();
    await page.getByLabel('搜索',{exact:true}).fill('');
    await page.screenshot({path:path.join(out,'gallery.png')});
    await page.locator('.gallery-grid .gallery-card').first().click();
    await page.getByRole('button',{name:'用于新绘图',exact:true}).click();
    await page.locator('.image-studio').waitFor();
    assert.equal(await page.locator('.image-studio textarea').inputValue(),'  三层线环测试  ');
    const kept = await page.evaluate(async id=>{
      const a=document.querySelector('#app')._vnode.component.proxy;
      await a.api('/api/sessions/'+id,{method:'DELETE',body:{workspace:a.workspaceRoot,transcriptIds:[]}});
      return a.api('/api/image/gallery?sessionId='+id);
    },imageSession);
    assert.equal(kept.length,2);
    assert(kept.some(item=>item.favorite));
    await page.getByRole('button',{name:'图库',exact:true}).first().click();
    await page.locator('.gallery-grid .gallery-card').first().click();
    await page.getByRole('button',{name:'删除图片',exact:true}).click();
    await page.waitForFunction(()=>document.querySelectorAll('.gallery-grid .gallery-card').length===1);
    assert.deepEqual(errors,[]);
    fs.writeFileSync(path.join(out,'summary.json'),JSON.stringify({state:'passed',images:2,draftHidden:true,modeNavigation:true,historyAfterReload:true,download:true,favorite:true,promptReuse:true,deleteTaskKeepsImages:true,individualDelete:true,errors}));
    console.log('PASS image drafts, switching, persistence, gallery, download and task deletion');
  } finally {
    await browser.close();
    upstream.closeAllConnections();
    upstream.close();
  }
})().catch(error => { console.error(error); process.exit(1); });
