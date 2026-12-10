// Isolated genuine Claude Code 1.x stream-json check against a local Messages fixture.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),http=require('node:http'),{spawn}=require('node:child_process');
const [entry]=process.argv.slice(2);if(!entry)throw new Error('Usage: node claude-v1-core-offline-smoke.js <cli.js>');
const root=fs.mkdtempSync(path.join(os.tmpdir(),'claude-v1-core-'));let calls=0,child,stdout='',stderr='';
const server=http.createServer((req,res)=>{let body='';req.on('data',v=>body+=v);req.on('end',()=>{
  if(req.method!=='POST'||!new URL(req.url,'http://localhost').pathname.endsWith('/messages')){res.writeHead(404);res.end('missing route '+req.url);return;}
  const data=JSON.parse(body);calls++;if(!JSON.stringify(data.messages).includes('中文')){res.writeHead(400);res.end('missing unicode');return;}
  res.writeHead(200,{'content-type':'text/event-stream'});const send=(name,value)=>res.write(`event: ${name}\ndata: ${JSON.stringify(value)}\n\n`);
  send('message_start',{type:'message_start',message:{id:'msg_fixture',type:'message',role:'assistant',model:data.model,content:[],stop_reason:null,stop_sequence:null,usage:{input_tokens:11,output_tokens:0}}});
  send('content_block_start',{type:'content_block_start',index:0,content_block:{type:'text',text:''}});
  send('content_block_delta',{type:'content_block_delta',index:0,delta:{type:'text_delta',text:'Claude 1 中文链路正常。'}});
  send('content_block_stop',{type:'content_block_stop',index:0});send('message_delta',{type:'message_delta',delta:{stop_reason:'end_turn',stop_sequence:null},usage:{output_tokens:7}});
  send('message_stop',{type:'message_stop'});res.end();
});});
(async()=>{await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const env={...process.env,ANTHROPIC_API_KEY:'fixture-offline',ANTHROPIC_BASE_URL:`http://127.0.0.1:${server.address().port}`,CLAUDE_CONFIG_DIR:path.join(root,'config'),DISABLE_TELEMETRY:'1',DISABLE_ERROR_REPORTING:'1'};
  child=spawn(process.execPath,[path.resolve(entry),'-p','--input-format','stream-json','--output-format','stream-json','--include-partial-messages','--replay-user-messages','--verbose','--model','claude-sonnet-4-20250514','--permission-mode','plan'],{windowsHide:true,cwd:root,env});
  child.stdout.setEncoding('utf8');child.stderr.setEncoding('utf8');child.stdout.on('data',v=>stdout+=v);child.stderr.on('data',v=>stderr=(stderr+v).slice(-10000));
  child.stdin.end(JSON.stringify({type:'user',message:{role:'user',content:[{type:'text',text:'中文测试'}]}})+'\n');
  const timer=setTimeout(()=>child.kill(),30000);const code=await new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',resolve)});clearTimeout(timer);
  const lines=stdout.trim().split(/\r?\n/).filter(Boolean);let events=[];for(const line of lines){try{events.push(JSON.parse(line))}catch{}}
  const results=events.filter(x=>x.type==='result');if(code!==0||calls<1||!results.some(x=>String(x.result||'').includes('Claude 1 中文链路正常')))throw new Error(JSON.stringify({code,calls,results,stderr,stdout:stdout.slice(-5000)}));
  console.log(JSON.stringify({claudeV1Core:'PASS',calls,turns:1,paidApiCalls:0}));
})().catch(error=>{console.error(error);process.exitCode=1}).finally(()=>{server.close();if(child&&!child.killed)child.kill();try{fs.rmSync(root,{recursive:true,force:true})}catch{}});
