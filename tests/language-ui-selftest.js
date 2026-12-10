const assert=require('node:assert/strict');
const path=require('node:path');
const {chromium}=require('../.locale-tools-js/node_modules/playwright-core');

(async()=>{
  const root=path.join(__dirname,'..');
  const browser=await chromium.launch({headless:true,executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});
  try{
    const page=await browser.newPage();
    await page.setContent('<main id="app"><button id="ui" title="磁盘文件未改动">磁盘文件未改动</button><div class="markdown-body" id="content">磁盘文件未改动</div><input id="input" placeholder="磁盘文件未改动" value="磁盘文件未改动"><textarea id="draft" placeholder="磁盘文件未改动">磁盘文件未改动</textarea><div contenteditable id="edit">磁盘文件未改动</div><div class="workflow-narrative"><div class="markdown-body" id="thinking">磁盘文件未改动</div><button id="expand">展开本段</button></div><p id="count">已选择第 2 个文件：中文文件名.txt</p></main>');
    await page.addScriptTag({path:path.join(root,'static/modules/locale-packs.js')});
    await page.addScriptTag({path:path.join(root,'static/modules/i18n.js')});
    await page.addScriptTag({path:path.join(root,'static/modules/localize-ui.js')});
    await page.evaluate(()=>{
      Object.assign(window.WorkbenchLocalePacks.en,{'磁盘文件未改动':'Disk file unchanged','展开本段':'Expand section','已选择第 {0} 个文件：{1}':'Selected file {0}: {1}','任务控制失败：{0}':'Task control failed: {0}'});
      window.WorkbenchLocalePacks.ar={'磁盘文件未改动':'ملف القرص لم يتغير'};
      window.WorkbenchUiLocale.start('en');
    });
    await page.waitForFunction(()=>document.querySelector('#ui').textContent==='Disk file unchanged');
    assert.equal(await page.locator('#ui').getAttribute('title'),'Disk file unchanged');
    assert.equal(await page.locator('#content').textContent(),'磁盘文件未改动');
    await page.waitForFunction(()=>document.querySelector('#count').textContent==='Selected file 2: 中文文件名.txt');
    assert.equal(await page.locator('#input').getAttribute('placeholder'),'Disk file unchanged');
    assert.equal(await page.locator('#input').inputValue(),'磁盘文件未改动');
    assert.equal(await page.locator('#draft').getAttribute('placeholder'),'Disk file unchanged');
    assert.equal(await page.locator('#draft').inputValue(),'磁盘文件未改动');
    assert.equal(await page.locator('#edit').textContent(),'磁盘文件未改动');
    assert.equal(await page.locator('#thinking').textContent(),'磁盘文件未改动');
    assert.equal(await page.locator('#expand').textContent(),'Expand section');
    assert.equal(await page.evaluate(()=>window.WorkbenchUiLocale.translate('任务控制失败：C:\\中文目录\\file.txt $& {1}')),'Task control failed: C:\\中文目录\\file.txt $& {1}');
    await page.evaluate(()=>document.querySelector('#count').textContent='已选择第 13 个文件：保存.txt');
    await page.waitForFunction(()=>document.querySelector('#count').textContent==='Selected file 13: 保存.txt');
    await page.evaluate(()=>window.WorkbenchUiLocale.setLanguage('ar'));
    await page.waitForFunction(()=>document.querySelector('#ui').textContent==='ملف القرص لم يتغير');
    await page.evaluate(()=>window.WorkbenchUiLocale.setLanguage('zh-CN'));
    await page.waitForFunction(()=>document.querySelector('#ui').textContent==='磁盘文件未改动');
    assert.equal(await page.locator('#input').getAttribute('placeholder'),'磁盘文件未改动');
    assert.equal(await page.locator('#count').textContent(),'已选择第 13 个文件：保存.txt');
    await page.evaluate(()=>{const element=document.createElement('button');element.id='dynamic';element.textContent='磁盘文件未改动';document.querySelector('#app').append(element);window.WorkbenchUiLocale.setLanguage('en');});
    await page.waitForFunction(()=>document.querySelector('#dynamic').textContent==='Disk file unchanged');
    await page.evaluate(()=>{window.Vue={createApp(options){window.testWorkbenchOptions=options;return{config:{},mount(){}};},nextTick:()=>Promise.resolve()};});
    await page.addScriptTag({path:path.join(root,'static/app.js')});
    const dialogs=await page.evaluate(()=>{
      const calls=[];window.confirm=text=>{calls.push(['confirm',text]);return false;};window.alert=text=>calls.push(['alert',text]);window.prompt=(text,value)=>{calls.push(['prompt',text,value]);return '原样用户输入';};
      const methods=window.testWorkbenchOptions.methods,context={uiText:window.WorkbenchUiLocale.translate};
      const approved=methods.confirmUi.call(context,'任务控制失败：中文文件名');
      methods.alertUi.call(context,'任务控制失败：中文文件名');
      const input=methods.promptUi.call(context,'磁盘文件未改动','保存');
      return{calls,approved,input};
    });
    assert.deepEqual(dialogs,{calls:[['confirm','Task control failed: 中文文件名'],['alert','Task control failed: 中文文件名'],['prompt','Disk file unchanged','保存']],approved:false,input:'原样用户输入'});
    console.log(JSON.stringify({languageUi:'PASS',switchBack:true,dynamicNodes:true,contentProtected:true,inputMetadata:true,templates:true,dialogs:true}));
  }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
