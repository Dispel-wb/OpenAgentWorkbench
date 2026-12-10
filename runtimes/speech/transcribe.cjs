// Workbench-owned local recognizer. Uses the public sherpa-onnx API and standard model weights.
const fs=require('node:fs'),path=require('node:path');
let input='';process.stdin.setEncoding('utf8');process.stdin.on('data',chunk=>{input+=chunk;if(input.length>2700000)process.exit(2)});
process.stdin.on('end',()=>{try{
 const request=JSON.parse(input),wav=Buffer.from(request.audio||'','base64');
 if(wav.length<46||wav.length>1920044||wav.toString('ascii',0,4)!=='RIFF'||wav.toString('ascii',8,12)!=='WAVE'||wav.toString('ascii',12,16)!=='fmt '||wav.readUInt32LE(16)!==16||wav.readUInt16LE(20)!==1||wav.readUInt16LE(22)!==1||wav.readUInt32LE(24)!==16000||wav.readUInt16LE(34)!==16||wav.toString('ascii',36,40)!=='data'||wav.readUInt32LE(40)!==wav.length-44||(wav.length-44)%2)throw Error('需要 16 kHz 单声道 PCM16 WAV，最长 60 秒');
 const samples=new Float32Array((wav.length-44)/2);let energy=0;for(let i=0;i<samples.length;i++){samples[i]=wav.readInt16LE(44+2*i)/32768;energy+=samples[i]*samples[i]}
 if(Math.sqrt(energy/samples.length)<0.0005){process.stdout.write(JSON.stringify({text:'',audioSeconds:samples.length/16000}));return}
 const root=path.join(__dirname,'models'),sherpa=require('sherpa-onnx-node');
 const recognizer=new sherpa.OfflineRecognizer({featConfig:{sampleRate:16000,featureDim:80},modelConfig:{senseVoice:{model:path.join(root,'model.int8.onnx'),language:'auto',useInverseTextNormalization:1},tokens:path.join(root,'tokens.txt'),numThreads:2,provider:'cpu',debug:0}});
 const stream=recognizer.createStream();stream.acceptWaveform({samples,sampleRate:16000});recognizer.decode(stream);
 process.stdout.write(JSON.stringify({text:recognizer.getResult(stream).text.replace(/<\|[^>]*\|>/g,'').trim(),audioSeconds:samples.length/16000}));
}catch(error){process.stderr.write(String(error.message));process.exitCode=1}});
