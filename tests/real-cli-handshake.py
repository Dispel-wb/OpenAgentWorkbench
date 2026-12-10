"""No prompt, authentication, model call or tool execution: probe an installed CLI's ACP initialization."""
import argparse
import hashlib
import json
import os
import queue
import re
import subprocess
import tempfile
import threading
import time
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('--entry', required=True)
parser.add_argument('--family', required=True, choices=['gemini', 'qwen', 'opencode', 'grok', 'kimi', 'trae'])
parser.add_argument('--output', required=True)
args = parser.parse_args()
entry = Path(args.entry).resolve()
home = Path(tempfile.mkdtemp(prefix='openagent-real-acp-'))
env = {key: value for key, value in os.environ.items()
       if not re.search(r'TOKEN|API.?KEY|SECRET|PASSWORD|CREDENTIAL|^GOOGLE_|^GEMINI_|^QWEN_|^OPENAI_', key, re.I)}
env.update({'HOME': str(home), 'USERPROFILE': str(home), 'APPDATA': str(home/'AppData/Roaming'),
            'LOCALAPPDATA': str(home/'AppData/Local'), 'DO_NOT_TRACK': '1',
            'GEMINI_TELEMETRY_ENABLED': 'false', 'QWEN_TELEMETRY_ENABLED': 'false', 'CI': '1',
            'XDG_CONFIG_HOME':str(home/'config'),'XDG_DATA_HOME':str(home/'data'),
            'OPENCODE_CONFIG_CONTENT':'{"autoupdate":false,"plugin":[],"mcp":{}}','OPENCODE_DISABLE_DEFAULT_PLUGINS':'true'})
Path(env['APPDATA']).mkdir(parents=True); Path(env['LOCALAPPDATA']).mkdir(parents=True)
command = ['node',str(entry)] if entry.suffix in ['.js','.mjs'] else [str(entry)]
version_probe = subprocess.run([*command, '--version'], cwd=home, env=env, capture_output=True, timeout=15)
version = (version_probe.stdout+version_probe.stderr).decode('utf-8','replace').strip()
help_probe = subprocess.run([*command, '--help'], cwd=home, env=env, capture_output=True, timeout=15)
help_text = (help_probe.stdout+help_probe.stderr).decode('utf-8','replace')
if not re.search(r'\bacp\b' if args.family!='grok' else r'\bagent\b',help_text):
    raise SystemExit('Installed CLI does not declare the selected ACP entry: '+help_text[-1200:])
acp = ['agent','stdio'] if args.family=='grok' else ['acp','serve'] if args.family=='trae' else ['acp'] if args.family in ['opencode','kimi'] else ['--acp']
process = subprocess.Popen([*command,*acp], cwd=home, env=env,
                           stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
messages = queue.Queue()

def read_stdout():
    while True:
        line = process.stdout.readline(1024*1024+1)
        if not line: return
        if len(line)>1024*1024: messages.put({'error':'oversized stdout frame'}); return
        try: messages.put(json.loads(line))
        except (ValueError, UnicodeError): pass

def discard_stderr():
    while process.stderr.read(4096): pass

threading.Thread(target=read_stdout,daemon=True).start()
threading.Thread(target=discard_stderr,daemon=True).start()
record = {'family':args.family,'version':version,'entrySha256':hashlib.sha256(entry.read_bytes()).hexdigest(),
          'helpDeclaresAcp':True,'isolatedHome':True,'promptSent':False,'modelInferenceTested':False,
          'authenticationTested':False,'paidApiCalled':False}
try:
    request={'jsonrpc':'2.0','id':1,'method':'initialize','params':{'protocolVersion':1,'clientCapabilities':{},'clientInfo':{'name':'openagent-compatibility-probe','version':'1.0.0'}}}
    process.stdin.write((json.dumps(request)+'\n').encode());process.stdin.flush()
    deadline=time.monotonic()+15
    while time.monotonic()<deadline:
        try: response=messages.get(timeout=.2)
        except queue.Empty: continue
        if response.get('id')==1:
            result=response.get('result',{})
            record.update({'initializeSucceeded':result.get('protocolVersion')==1,
                           'protocolVersion':result.get('protocolVersion'),'agentInfo':result.get('agentInfo'),
                           'agentCapabilities':result.get('agentCapabilities'), 'jsonRpcError':response.get('error')})
            break
    else: record['initializeSucceeded']=False;record['error']='Initialize timed out without sending prompt'
finally:
    if process.poll() is None:
        subprocess.run(['taskkill','/PID',str(process.pid),'/T','/F'],capture_output=True,timeout=10)
    process.wait(timeout=10)
output=Path(args.output);output.parent.mkdir(parents=True,exist_ok=True)
output.write_text(json.dumps(record,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(record,ensure_ascii=False))
raise SystemExit(0 if record.get('initializeSucceeded') else 1)
