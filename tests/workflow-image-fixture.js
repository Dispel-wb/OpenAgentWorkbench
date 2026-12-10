const http=require('http'),fs=require('fs');
let images=0,turns=0;
const png=process.argv[3];
const server=http.createServer(async(req,res)=>{
 try{
  if(req.url==='/stats'){res.end(JSON.stringify({images,turns}));return;}
  let raw='';for await(const chunk of req)raw+=chunk;
  const body=JSON.parse(raw||'{}');res.setHeader('Content-Type','application/json');
  if(req.url.endsWith('/images/generations')){if(req.headers.authorization!=='Bearer fixture-image-token'){res.statusCode=401;res.end('{}');return;}images++;if(String(body.prompt).includes('SLOW_IMAGE')){setTimeout(()=>res.end(JSON.stringify({data:[{b64_json:png}]})),2000);return;}res.end(JSON.stringify({data:[{b64_json:png}]}));return;}
  if(req.url.endsWith('/chat/completions')){
   turns++;const messages=body.messages||[];
   if(messages.some(m=>m.role==='user'&&String(m.content).includes('HOLD_FIXTURE')))return;
   const tools=messages.filter(m=>m.role==='tool');let message;
   const special=messages.find(m=>m.role==='user'&&/ESCAPE_FIXTURE|READONLY_FIXTURE|IMAGE_DENIED_FIXTURE/.test(String(m.content)));
   if(special){const key=String(special.content);message=tools.length?{role:'assistant',content:'POLICY_DENIED_EXPECTED'}:{role:'assistant',content:null,tool_calls:[{id:'policy_test',type:'function',function:{name:key.includes('IMAGE_DENIED')?'generate_image':'write_file',arguments:JSON.stringify(key.includes('IMAGE_DENIED')?{prompt:'must not generate',requestId:'denied'}:{path:key.includes('ESCAPE')?'../escape-outside.txt':'readonly-denied.txt',content:'must not write'})}}]};res.end(JSON.stringify({choices:[{message,finish_reason:message.tool_calls?'tool_calls':'stop'}]}));return;}

   if(!tools.length)message={role:'assistant',content:null,tool_calls:[{id:'image_once',type:'function',function:{name:'generate_image',arguments:JSON.stringify({prompt:'A green test square',size:'1024x1024',requestId:'image_once'})}}]};
   else if(tools.length===1){const image=JSON.parse(tools[0].content);message={role:'assistant',content:null,tool_calls:[{id:'write_page',type:'function',function:{name:'write_file',arguments:JSON.stringify({path:'workflow-result.html',content:'<!doctype html><h1>WORKFLOW_COMPLETE</h1><img src="'+image.relativePath+'">'})}}]};}
   else message={role:'assistant',content:'WORKFLOW_COMPLETE: generated the image and saved workflow-result.html.'};
   res.end(JSON.stringify({id:'fixture',choices:[{message,finish_reason:message.tool_calls?'tool_calls':'stop'}],usage:{prompt_tokens:10,completion_tokens:10}}));return;
  }
  res.statusCode=404;res.end('{}');
 }catch(e){res.statusCode=500;res.end(JSON.stringify({error:e.message}));}
});server.listen(0,'127.0.0.1',()=>fs.writeFileSync(process.argv[2],String(server.address().port)));
