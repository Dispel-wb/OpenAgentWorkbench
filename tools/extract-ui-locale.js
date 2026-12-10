// Extract candidate interface copy. The generated inventory is reviewed before translation.
const fs=require('node:fs'),path=require('node:path');
const root=path.resolve(__dirname,'..');
const {parse}=require('../.locale-tools-js/node_modules/@vue/compiler-dom');
const acorn=require('../.locale-tools-js/node_modules/acorn');
const han=/[\u3400-\u9fff]/;
const values=new Map();
function add(value,origin){
  const text=String(value||'').replace(/\s+/g,' ').trim();
  if(!han.test(text)||text.length>320||text.length<2)return;
  if(!values.has(text))values.set(text,new Set());values.get(text).add(origin);
}
function scanAst(node,origin){
  if(!node||typeof node!=='object')return;
  if(node.type==='TemplateLiteral')add(node.quasis.map((part,index)=>(part.value.cooked||'')+(index<node.expressions.length?`{${index}}`:'' )).join(''),origin+':template');
  if(node.type==='BinaryExpression'&&node.operator==='+'){
    const parts=[];let slot=0;
    function flatten(value){
      if(value.type==='BinaryExpression'&&value.operator==='+'){flatten(value.left);flatten(value.right);}
      else if(value.type==='Literal'&&typeof value.value==='string')parts.push(value.value);
      else parts.push(`{${slot++}}`);
    }
    flatten(node);if(slot)add(parts.join(''),origin+':template');
  }
  if(node.type==='Literal'&&typeof node.value==='string')add(node.value,origin);
  if(node.type==='TemplateElement')add(node.value.cooked,origin);
  for(const [key,value] of Object.entries(node)){
    if(key==='parent'||key==='loc'||key==='start'||key==='end')continue;
    if(Array.isArray(value))value.forEach(child=>scanAst(child,origin));
    else if(value&&typeof value==='object')scanAst(value,origin);
  }
}
function expression(source,origin){
  try{scanAst(acorn.parse('('+source+')',{ecmaVersion:'latest'}),origin);}catch(_){
    // Vue allows expressions and statements; still retain quoted visible fragments.
    for(const match of source.matchAll(/(['"`])([^'"`]*[\u3400-\u9fff][^'"`]*)\1/g))add(match[2],origin);
  }
}
const html=parse(fs.readFileSync(path.join(root,'static/index.html'),'utf8'),{comments:false});
function walk(node){
  if(node.type===2)add(node.content,'html:text');
  if(node.type===5)expression(node.content.content,'html:interpolation');
  for(const prop of node.props||[]){
    if(prop.type===6)add(prop.value?.content,`html:attribute:${prop.name}`);
    if(prop.type===7&&prop.exp)expression(prop.exp.content,`html:binding:${prop.name}`);
  }
  for(const child of node.children||[])walk(child);
  for(const branch of node.branches||[])walk(branch);
}
walk(html);
for(const file of ['static/app.js','static/modules/document-ui.js','static/modules/workflow-ui.js','static/modules/ui-store.js','static/modules/provider-catalog.js']){
  const code=fs.readFileSync(path.join(root,file),'utf8');
  try{scanAst(acorn.parse(code,{ecmaVersion:'latest',sourceType:'script'}),file);}catch(error){console.error(`${file}: ${error.message}`);process.exitCode=1;}
}
// Backend error text is displayed in status banners and dialogs; it remains
// unchanged in the API and is translated only when rendered as interface copy.
for(const file of fs.readdirSync(path.join(root,'native')).filter(file=>file.endsWith('.cs'))){
  const code=fs.readFileSync(path.join(root,'native',file),'utf8');
  for(const match of code.matchAll(/"((?:[^"\\]|\\.)*)"/g)){
    const value=match[1].replace(/\\n/g,'\n').replace(/\\r/g,'\r').replace(/\\t/g,'\t').replace(/\\"/g,'"').replace(/\\\\/g,'\\');
    add(value,`native/${file}`);
  }
}
const inventory=[...values].sort(([a],[b])=>a.localeCompare(b,'zh-CN')).map(([text,origin])=>({text,origin:[...origin]}));
const output=path.join(root,'build/locale-inventory.json');fs.mkdirSync(path.dirname(output),{recursive:true});fs.writeFileSync(output,JSON.stringify(inventory,null,2)+'\n');
console.log(JSON.stringify({candidateCount:inventory.length,sourceCharacters:inventory.reduce((n,item)=>n+item.text.length,0),output}));
