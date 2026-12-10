(function(){
  const trackedText=new WeakMap();
  const trackedAttributes=new WeakMap();
  const protectedContent='script,style,code,pre,[contenteditable],.markdown-body,.terminal-output,.file-preview,.workflow-command-output,.session-title,.archive-message p,.archive-row b,.workspace-select b,.catalog-item b';
  let currentLanguage='zh-CN';
  let observer;
  let queued=false;
  const changed=new Set();
  const manualSource=window.WorkbenchI18n?.strings?.['zh-CN']||{};
  const manualKeyBySource=Object.fromEntries(Object.entries(manualSource).map(([key,value])=>[value,key]));
  let templates=[];
  const normalize=value=>value.replace(/\s+/g,' ').trim();
  const escapeRegex=value=>value.replace(/[.*+?^${}()|[\]\\]/g,'\\$&').replace(/\s+/g,'\\s+');
  function prepareTemplates(){
    templates=[];
    const pack=window.WorkbenchLocalePacks?.[currentLanguage]||{};
    for(const [source,translation] of Object.entries(pack)){
      const parts=source.split(/\{(\d+)\}/);
      if(parts.length===1||!/[\u3400-\u9fff].*[\u3400-\u9fff]/.test(source))continue;
      const slots=[],pattern=parts.map((part,index)=>{
        if(index%2){slots.push(part);return '([\\s\\S]*?)';}
        return escapeRegex(part);
      }).join('');
      templates.push({pattern:new RegExp('^'+pattern+'$'),slots,translation,weight:source.replace(/\{\d+\}/g,'').length});
    }
    // A backend error may contain an opaque path or vendor detail. Translate
    // the known label and retain that detail verbatim.
    for(const [source,translation] of Object.entries(pack)){
      if(/[:：]$/.test(source)&&!source.includes('{')){
        templates.push({pattern:new RegExp('^'+escapeRegex(source)+'([\\s\\S]+)$'),slots:['0'],translation:translation+'{0}',weight:source.length});
      }
    }
    templates.sort((a,b)=>b.weight-a.weight);
  }
  function localized(source){
    if(currentLanguage==='zh-CN')return source;
    const match=source.match(/^(\s*)([\s\S]*?)(\s*)$/);
    if(!match)return source;
    const value=match[2];
    const canonical=normalize(value);
    const manualKey=manualKeyBySource[canonical];
    let translated=(manualKey?window.WorkbenchI18n?.strings?.[currentLanguage]?.[manualKey]:null)||window.WorkbenchLocalePacks?.[currentLanguage]?.[canonical];
    if(!translated&&/[\u3400-\u9fff]/.test(value)){
      for(const template of templates){
        const captured=value.match(template.pattern);
        if(!captured)continue;
        const values=Object.fromEntries(template.slots.map((slot,index)=>[slot,captured[index+1]]));
        translated=template.translation.replace(/\{(\d+)\}/g,(token,slot)=>values[slot]??token);
        break;
      }
    }
    translated=translated??value;
    return match[1]+translated+match[3];
  }
  function skipped(element){return !element||!!element.closest(protectedContent+',input,textarea');}
  function textNode(node){
    if(skipped(node.parentElement))return;
    const raw=node.nodeValue||'';
    let state=trackedText.get(node);
    if(!state||raw!==state.source&&raw!==state.output){state={source:raw,output:raw};trackedText.set(node,state);}
    const output=localized(state.source);
    state.output=output;
    if(raw!==output)node.nodeValue=output;
  }
  function elementNode(element){
    if(!element||element.closest(protectedContent))return;
    const names=['title','aria-label','placeholder','alt'];
    let values=trackedAttributes.get(element);
    if(!values){values={};trackedAttributes.set(element,values);}
    for(const name of names){
      if(!element.hasAttribute(name))continue;
      const raw=element.getAttribute(name)||'';
      let state=values[name];
      if(!state||raw!==state.source&&raw!==state.output){state={source:raw,output:raw};values[name]=state;}
      const output=localized(state.source);
      state.output=output;
      if(raw!==output)element.setAttribute(name,output);
    }
  }
  function visit(root){
    if(root.nodeType===3){textNode(root);return;}
    if(root.nodeType!==1||root.closest(protectedContent))return;
    elementNode(root);
    const walker=document.createTreeWalker(root,NodeFilter.SHOW_ELEMENT|NodeFilter.SHOW_TEXT);
    while(walker.nextNode()){
      const node=walker.currentNode;
      if(node.nodeType===3)textNode(node);
      else elementNode(node);
    }
  }
  function flush(){
    queued=false;
    const roots=[...changed];changed.clear();
    if(roots.some(root=>root===document.body||root.id==='app')){visit(document.getElementById('app')||document.body);return;}
    for(const root of roots){if(root.isConnected)visit(root);}
  }
  function enqueue(root){changed.add(root);if(!queued){queued=true;queueMicrotask(flush);}}
  function refresh(){changed.clear();enqueue(document.getElementById('app')||document.body);}
  window.WorkbenchUiLocale={
    translate(source){return localized(String(source??''));},
    setLanguage(code){currentLanguage=code;prepareTemplates();refresh();},
    start(code){currentLanguage=code;prepareTemplates();refresh();if(observer)return;observer=new MutationObserver(mutations=>{for(const mutation of mutations){if(mutation.type==='childList'){for(const node of mutation.addedNodes)enqueue(node);}else enqueue(mutation.target);}});observer.observe(document.getElementById('app')||document.body,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['title','aria-label','placeholder','alt']});},
    stop(){observer?.disconnect();observer=null;}
  };
})();
