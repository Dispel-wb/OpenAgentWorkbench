// Genuine DSH 0.2.x SDK against a loopback Anthropic Messages fixture.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http'),{spawn}=require('node:child_process');
const [host,entry]=process.argv.slice(2);if(!host||!entry)throw new Error('Usage: node dsh-02-core-offline-smoke.js <workbench.exe> <dsh-entry>');
const root=fs.mkdtempSync(path.join(os.tmpdir(),'dsh02-core-'));let calls=0,child,stdout='',stderr='',toolNames=[],readVerified=false;
const filePath=path.join(root,'中文 文件.txt'),evidence='dsh02-read-evidence-452';fs.writeFileSync(filePath,evidence);
const server=http.createServer((req,res)=>{let body='';req.on('data',chunk=>body+=chunk);req.on('end',()=>{
  if(req.method!=='POST'||req.url!=='/v1/messages'){res.writeHead(404);res.end('missing route '+req.url);return;}
  const data=JSON.parse(body);calls++;toolNames=(data.tools||[]).map(x=>x.name);if(!JSON.stringify(data.messages).includes('中文')){res.writeHead(400);res.end('missing unicode');return;}
  if(calls===2)readVerified=JSON.stringify(data.messages).includes(evidence);
  res.writeHead(200,{'content-type':'text/event-stream'});
  const send=(name,value)=>res.write(`event: ${name}\ndata: ${JSON.stringify(value)}\n\n`);
  send('message_start',{type:'message_start',message:{id:'msg_fixture',type:'message',role:'assistant',model:data.model,content:[],stop_reason:null,stop_sequence:null,usage:{input_tokens:11,output_tokens:0}}});
  if(calls===1){
    send('content_block_start',{type:'content_block_start',index:0,content_block:{type:'tool_use',id:'tool-read-1',name:'read',input:{}}});
    send('content_block_delta',{type:'content_block_delta',index:0,delta:{type:'input_json_delta',partial_json:JSON.stringify({file_path:filePath})}});
  }else{
    send('content_block_start',{type:'content_block_start',index:0,content_block:{type:'text',text:''}});
    send('content_block_delta',{type:'content_block_delta',index:0,delta:{type:'text_delta',text:'DSH 0.2 中文链路正常。'}});
  }
  send('content_block_stop',{type:'content_block_stop',index:0});
  send('message_delta',{type:'message_delta',delta:{stop_reason:calls===1?'tool_use':'end_turn',stop_sequence:null},usage:{output_tokens:7}});
  send('message_stop',{type:'message_stop'});res.end();
});});
(async()=>{await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const patch=path.join(root,'privacy.patch.json'),config=path.join(root,'bridge.json');
  fs.writeFileSync(patch,JSON.stringify(['session-telemetry-otel','session-log-deepseek','plugin-package-inventory-deepseek'].map(id=>({id,disabled:true}))));
  fs.writeFileSync(config,JSON.stringify({harness:'dsh',executable:process.execPath,entry:path.resolve(entry),profile:'sdk',patchPath:patch,home:path.join(root,'home'),workspace:root,model:'deepseek-v4-flash',permissionMode:'readonly',sessionId:'fixture-dsh02',maxTurns:10}));
  child=spawn(path.resolve(host),['--agent-worker-bridge',config],{windowsHide:true,cwd:root,env:{...process.env,DEEPSEEK_API_KEY:'fixture',DEEPSEEK_BASE_URL:`http://127.0.0.1:${server.address().port}`,DSH_TELEMETRY_DISABLED:'1'}});
  child.stdout.setEncoding('utf8');child.stderr.setEncoding('utf8');child.stdout.on('data',v=>stdout+=v);child.stderr.on('data',v=>stderr=(stderr+v).slice(-12000));
  const prompt=JSON.stringify({type:'user',message:{role:'user',content:[{type:'text',text:'中文测试，读取 '+filePath}]}})+'\n';child.stdin.end(prompt+prompt);
  const timer=setTimeout(()=>child.kill(),60000);const code=await new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',resolve)});clearTimeout(timer);
  const results=stdout.trim().split(/\r?\n/).filter(Boolean).map(JSON.parse).filter(x=>x.type==='result');
  if(code!==0||calls!==3||results.length!==2||results.some(x=>x.is_error||!x.result.includes('DSH 0.2'))||!readVerified)throw new Error(JSON.stringify({code,calls,readVerified,results,stderr}));
  console.log(JSON.stringify({dsh02Core:'PASS',calls,turns:2,fileRead:readVerified,paidApiCalls:0,toolNames}));
})().catch(error=>{console.error(error);process.exitCode=1}).finally(()=>{server.close();if(child&&!child.killed)child.kill();fs.rmSync(root,{recursive:true,force:true})});
