const assert=require('node:assert/strict');
const fs=require('node:fs');
const vm=require('node:vm');
const path=require('node:path');
const root=path.join(__dirname,'..');
const sandbox={window:{},Intl};
vm.runInNewContext(fs.readFileSync(path.join(root,'static/modules/locale-packs.js'),'utf8'),sandbox);
vm.runInNewContext(fs.readFileSync(path.join(root,'static/modules/i18n.js'),'utf8'),sandbox);
const i18n=sandbox.window.WorkbenchI18n;
assert.deepEqual(Array.from(i18n.languages,([code])=>code),['ar','de','en','es','fr','ja','ko','pt','ru','zh-CN','zh-TW']);
const keys=Object.keys(i18n.strings['zh-CN']);
for(const [code,nativeName] of i18n.languages){
  assert.equal(i18n.valid(code),true);
  assert.ok(i18n.option('zh-CN',code).endsWith(`（${nativeName}）`));
  assert.ok(i18n.option(code,code).endsWith(`（${nativeName}）`));
  for(const key of keys)assert.ok(i18n.strings[code][key],`${code}: ${key}`);
  if(code!=='zh-CN')assert.ok(Object.keys(sandbox.window.WorkbenchLocalePacks[code]||{}).length>1000,`${code}: incomplete UI phrase pack`);
}
assert.equal(i18n.valid('evil" onload="alert(1)'),false);
const inventory=Object.keys(sandbox.window.WorkbenchLocalePacks.en).map(text=>({text}));
const overrides=JSON.parse(fs.readFileSync(path.join(root,'tools/locale-overrides.json'),'utf8'));
for(const [code] of i18n.languages){
  if(code==='zh-CN')continue;
  const pack=sandbox.window.WorkbenchLocalePacks[code];
  for(const {text} of inventory){
    assert.ok(pack[text],`${code}: missing ${text}`);
    const slots=value=>Array.from(value.matchAll(/\{(\d+)\}/g),match=>match[1]).sort();
    assert.deepEqual(slots(pack[text]),slots(text),`${code}: changed interpolation slots in ${text}`);
  }
  for(const [source,translations] of Object.entries(overrides)){
    if(translations[code])assert.equal(pack[source],translations[code],`${code}: reviewed translation changed: ${source}`);
  }
}
assert.equal(sandbox.window.WorkbenchLocalePacks.en['保存'],'Save');
assert.equal(sandbox.window.WorkbenchLocalePacks.en['取消'],'Cancel');
assert.equal(sandbox.window.WorkbenchLocalePacks.en['本地自用版 · Desktop'],'Local Edition · Desktop');
assert.ok(sandbox.window.WorkbenchLocalePacks.es['Codex 专属'].includes('Codex'));
assert.ok(sandbox.window.WorkbenchLocalePacks.fr['DSHarness 核心：'].includes('DSHarness'));
assert.equal(sandbox.window.WorkbenchLocalePacks['zh-TW']['OpenAI Plugins 文档'],'OpenAI Plugins 文檔');
assert.equal(sandbox.window.WorkbenchLocalePacks['zh-TW']['ZIP · PNG + CSS + JSON 皮肤包'],'ZIP · PNG + CSS + JSON 皮膚包');
const html=fs.readFileSync(path.join(root,'static/index.html'),'utf8');
const app=fs.readFileSync(path.join(root,'static/app.js'),'utf8');
const build=fs.readFileSync(path.join(root,'build_exe.ps1'),'utf8');
assert.ok(html.includes('modules/i18n.js'));
assert.ok(html.includes('settings.language'));
assert.ok(html.includes("settingsTab==='language'"));
assert.ok(html.includes("openSettings('language')"));
assert.ok(html.includes('language-choice-list'));
assert.ok(html.includes('modules/locale-packs.js'));
assert.ok(html.includes('modules/localize-ui.js'));
assert.ok(app.includes('await this.saveSettings()'));
assert.ok(app.includes('window.confirm(this.uiText(value))'));
assert.ok(app.includes('window.alert(this.uiText(value))'));
assert.ok(app.includes('window.prompt(this.uiText(value),defaultValue)'));
assert.ok(build.includes('static\\modules\\i18n.js'));
assert.ok(build.includes('static\\modules\\locale-packs.js'));
assert.ok(build.includes('static\\modules\\localize-ui.js'));
console.log(JSON.stringify({languageSettings:'PASS',localeCount:i18n.languages.length,translatedKeys:keys.length,sourcePhrases:inventory.length,reviewedSources:Object.keys(overrides).length,selectionFormat:'current name（native name）'}));
