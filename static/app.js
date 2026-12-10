const { createApp, nextTick } = Vue;

const workbenchApp=createApp({
  mixins:[window.WorkbenchDocumentUi,window.WorkbenchWorkflowUi,window.WorkbenchCollaborationVoice,window.WorkbenchResponsiveLayout],
  data() {
    return {
      providers: [], providerHealth:[], sessions: [], messages: [], activeSessionId: '', workspace: 'D:\\work\\Claude', workspaceRoot:'D:\\work\\Claude', workspaceLayout:{unifiedRoot:'D:\\work\\Claude',cliRoot:'',harnessRoots:{}}, view: 'chat', projects: [], customSkins:[],edition:{id:'local',productName:'Claude Code 中文工作台',openSource:false},presentation:{contract:'open-agent-native-shell-v1',implementation:'independent-csharp',layout:{navigationWidth:272,contentWidth:840,workPanelWidth:560,compactBreakpoint:920},commands:[]},
      messageWindowEnd:0,messageWindowSize:80,messageWindowOverlap:20,messageWindowShifting:false,conversationUserScrollUntil:0,followConversation:true,messageTextLimits:{},messageRenderBudget:40000,
      settings: { providerId: '', model: '', imageModel:'disabled', imageLimit:1, effort: 'max', modelRequestTimeoutSeconds:180, permissionMode: 'agent', maxTurns:100, maxConcurrentWorkers:4, workerHarness:'auto', workerModel:'', allowedTools:'Read,Glob,Grep,WebSearch,WebFetch,Skill', disallowedTools:'', workspace:'D:\\work\\Claude', theme:'system', skin:'fusion', language:'zh-CN' },
      startup:{enabled:false,registered:false,scope:'current-user',launchMode:'host-only',currentExecutable:'',registeredExecutable:'',saving:false,error:''},
      prompt: '', attachments: [], busy: false, paused:false, status: '已就绪', activeJob: '', activeEventSeq:0, processedEventIds:new Set(), pollHandle: null, polling: false, pollFailures: 0,
      activeRuns:[],runCenterLoading:false,backgroundSyncTimer:null,backgroundSyncBusy:false,syncDue:{runs:0,queue:0,approvals:0},
      activityRevision:0,activityLoopStopped:false,activityLoopBusy:false,activityFailures:0,activityTimer:null,
      streamMessage: null, streamTool: null, finalResult: null, regenerationContext: null, recoveringJob: false, steering: false,
      streamTextBuffer:'',streamFlushHandle:0,lastStreamSaveAt:0,activityStatsPollAt:0,
      sessionLoadSerial: 0, sessionSwitching:false, lastNewAt: 0, choosingFiles: false,
      providerModal: false, settingsReturnView:'chat', settingsTab: 'api', providerEditorMode:'list', providerDuplicate:null, archivePreview: null, workspaceCleanup:null, desktopAgents:{items:[],scanning:false,scanned:false,error:''}, storage:{workspace:'',data:'',target:'',loading:false,error:'',restartRequired:false}, transferRules:{conversations:true,settings:true,workspaceFiles:true,images:true,auditHistory:true,excludeFolders:[]},transferExcludeFolders:'', providerForm: blankProvider(), providerError: '', discoverMessage: '', discovering: '', savingProvider: false, validatingModel:false,providerValidationModel:'',modelValidationMessage:'', footerMenu:false,
      claudeRuntime:{available:false,path:'',source:'',configuredPath:'',candidateCount:0,checked:[],probeOk:null,version:'',probeError:'',probing:false},
      runtimePlans:[],runtimeSetupPoll:null,
      agentRuntime:{available:false,configured:'auto',selected:'unavailable',protocol:'claude-stream-json-v1',claude:{},codex:{},custom:[],probing:false},
      attachmentNotice: '', filePreviews: {},
      contextBudget:null,contextBudgetLoading:false,contextBudgetTimer:0,contextBudgetSerial:0,
      contextMenu: {show:false,x:0,y:0,text:'',role:'assistant',messageId:''},
      shellMenu:{show:false,x:0,y:0,scope:'main'},
      sessionMenu:{show:false,x:0,y:0,sessionId:'',renaming:false,title:''},
      imageForm: { model: '', size: '1024x1024', prompt: '' }, imageBusy: false, imageJob:'', imageStatus: '等待生成', imageResult: '',
      imageRuns: {}, imageHistory: [], imageReturnId: '', galleryItems: [], gallerySelected: null,
      galleryLoading: false, galleryError: '', gallerySerial: 0, galleryQuery: '', galleryProvider: '', galleryModel: '',
      galleryFrom: '', galleryTo: '', gallerySort: 'new', galleryFavorites: false, archiveDeleteImagesFor: '',
      inspector:{open:false,tab:'files'}, tree:{path:'',entries:[],loading:false}, selectedFile:null, fileContent:'', fileDirty:false,
      git:{branch:'',files:[],clean:true,diff:'',staged:false,loading:false,commitMessage:''}, extensions:{skills:[],agents:[],controls:[],mcpServers:{},mcpRuntime:{valid:true,configCount:0,serverCount:0,servers:[]},hooks:{},plugins:{},pluginCatalog:[],claudeMd:[],userRoot:'',projectRoot:'',mcpFile:'',mcpFileExists:false,trust:{blocked:false,inactive:[],inactiveCount:0,containedCount:0,activeControlCount:0,controls:[]}}, pluginTab:'plugins',pluginSearch:'',pluginExpanded:false,curatedExpanded:false,curatedRefreshing:false,pluginDetail:null,dshCatalog:{items:[],error:'',source:''},curatedCatalog:[{kind:'skills',name:'Anthropic Skills',description:'官方技能示例与规范',publisher:'Anthropic',url:'https://github.com/anthropics/skills'},{kind:'skills',name:'OpenAI Skills',description:'官方技能目录',publisher:'OpenAI',url:'https://github.com/openai/skills'},{kind:'mcp',name:'GitHub MCP Server',description:'GitHub 官方 MCP Server',publisher:'GitHub',url:'https://github.com/github/github-mcp-server'},{kind:'mcp',name:'Microsoft MCP',description:'微软官方 MCP 项目',publisher:'Microsoft',url:'https://github.com/microsoft/mcp'},{kind:'plugins',name:'OpenAI Plugins 文档',description:'插件结构与安全模型',publisher:'OpenAI',url:'https://developers.openai.com/plugins/concepts/plugins'}], extensionStatus:'', usage:{sessions:0,input:0,output:0,total:0,byModel:[],byDay:[]}, health:{},
      memories:{items:[],summary:{active:0,estimatedTokens:0,characters:0},limits:{activeItems:32,itemCharacters:8000,activeCharacters:24000}},memoryDraft:{editing:false,id:'',title:'',content:'',active:true,saving:false,error:''},
      transcriptQuery:'', transcriptResults:[], transcriptSearching:false, checkpoints:[], terminalId:'', terminalWorkspace:'', terminalShell:'powershell',terminalActiveShell:'',terminalProfiles:[],terminalCommand:'', terminalOutput:'', terminalRunning:false,terminalSearch:'',terminalSearchResult:{resultIndex:-1,total:0},
      terminalGrid:[[]], terminalRow:0, terminalColumn:0, terminalColumns:120, terminalRows:36,
      previewUrl:'http://127.0.0.1:3000', draftTimer:null, commandHints:[], scheduler:[], scheduleForm:{text:'',at:'',repeatMinutes:0,maxRetries:3,conflictPolicy:'queue'}, scheduleSearch:'',scheduleFilter:'all',scheduleEditor:{open:false,id:'',title:'',text:'',at:'',frequency:'daily',repeatMinutes:1440,weekdays:[1,2,3,4,5],location:'local',sessionMode:'new',notification:'important',enabled:true,error:''}, scheduleEvidence:{open:false,loading:false,runId:'',schedule:null,evidence:null,error:''},
      approvals:[], approvalBusy:'',
      updateConfig:{channel:'stable',manifestUrl:'',trustedPublisherThumbprints:[],currentVersion:'',checking:false,installing:false,available:false,message:'',release:null,lastResult:null},
      childAgentModal:{open:false,parentRunId:'',name:'',prompt:'',submitting:false,error:''},
      fileSuggestions:[], fileSuggestTimer:null, palette:{open:false,query:'',index:0}, connectionState:'connecting', bootReady:false, bootLoading:true
    };
  },
  computed: {
    deepSeekThinkingControl(){try{const text=this.selectedProvider?.text;const url=new URL(text?.baseUrl||'');return text?.protocol==='anthropic'&&url.hostname==='api.deepseek.com'&&url.pathname.startsWith('/anthropic')&&['auto','claude'].includes(this.settings.workerHarness||'auto');}catch(_){return false;}},
    thinkingOptions(){return this.deepSeekThinkingControl?[{value:'off',label:'关闭'},{value:'low',label:'低'},{value:'high',label:'高'},{value:'max',label:'最高'}]:[{value:'high',label:'High'},{value:'max',label:'Max'},...(!['high','max'].includes(this.settings.effort)?[{value:this.settings.effort,label:this.settings.effort+'（请核对核心支持）'}]:[])];},
    galleryProviders(){return [...new Set(this.galleryItems.map(item=>item.providerName).filter(Boolean))].sort();},
    galleryModels(){return [...new Set(this.galleryItems.map(item=>item.model).filter(Boolean))].sort();},
    filteredGallery(){
      const query=this.galleryQuery.trim().toLowerCase();
      return this.galleryItems.filter(item=>{
        const date=this.galleryDay(item);
        return (!query||[item.prompt,item.submittedPrompt,item.revisedPrompt,item.model,item.providerName,item.id].some(value=>String(value||'').toLowerCase().includes(query)))
          &&(!this.galleryProvider||(item.providerName)===this.galleryProvider)
          &&(!this.galleryModel||item.model===this.galleryModel)
          &&(!this.galleryFrom||date>=this.galleryFrom)&&(!this.galleryTo||date<=this.galleryTo)
          &&(!this.galleryFavorites||item.favorite);
      }).sort((a,b)=>this.gallerySort==='old'?Date.parse(a.createdAt)-Date.parse(b.createdAt):Date.parse(b.createdAt)-Date.parse(a.createdAt));
    },
    selectedProvider() { return this.providers.find(p => p.id === this.settings.providerId) || null; },
    selectedImageProvider(){const valid=p=>p?.image?.enabled&&(p.image.models||[]).length;return this.providers.find(p=>p.id===this.settings.imageProviderId&&valid(p))||(valid(this.selectedProvider)?this.selectedProvider:null)||this.providers.find(valid)||null;},
    providerSelection:{get(){return this.view==='image'?(this.selectedImageProvider?.id||''):this.settings.providerId;},set(value){if(this.view==='image')this.settings.imageProviderId=value;else this.settings.providerId=value;}},

    languageOptions(){return window.WorkbenchI18n.languages.map(([code])=>({code,label:window.WorkbenchI18n.option(this.settings.language,code)}));},
    runtimeChoices(){return this.agentRuntime.choices||[];},
    selectedCore(){const item=this.runtimeChoices.find(item=>item.id===this.selectedWorkerHarness)||null;if(item?.id==='api'&&this.selectedModelCapability?.tools===false)return {...item,features:{...item.features,projectFiles:false,workflowImages:false}};return item;},
    workflowImageAvailable(){return !!this.selectedCore?.features?.workflowImages;},
    runtimeInstalling(){return this.runtimePlans.some(item=>item.job?.state==='running');},
    workerUsesOwnModel(){return ['codex','antigravity','gemini','qwen','opencode','kimi','grok','trae'].includes(this.selectedWorkerHarness);},
    textRouteReady(){return this.workerUsesOwnModel||!!(this.selectedProvider?.text?.enabled&&this.settings.model);},
    activeSkin(){return this.customSkins.find(item=>item.id===this.settings.skin)||null;},
    isOpenSource(){return !!this.edition?.openSource;},
    productName(){return this.edition?.productName||'Claude Code 中文工作台';},
    appearanceSkins(){const imported=this.customSkins.map(item=>({...item,hint:item.description||'ZIP · PNG + CSS + JSON 皮肤包'}));if(this.isOpenSource)return [{id:'open',name:'OpenAgent',hint:'三层旋绕标志 · 浅色与深色适配',builtin:true},...imported];return [{id:'fusion',name:'Claude × Codex',hint:'保留指定怪兽，采用 Codex 信息层级',builtin:true},{id:'claude',name:'Claude 原生',hint:'暖色点缀与 Claude 命名',builtin:true},{id:'codex',name:'Codex 兼容',hint:'冷色极简、Codex Agent 标识',builtin:true},...imported];},
    useGlyphAgent(){if(this.isOpenSource)return false;return this.settings.skin==='codex'||(this.activeSkin?.compatibility==='codex'&&!this.activeSkin?.assets?.agent);},
    agentImage(){if(this.isOpenSource)return '/static/assets/open-agent-logo.png';return this.activeSkin?.assets?.agent?this.skinAssetUrl(this.activeSkin,this.activeSkin.assets.agent):'/static/assets/mascot.png';},
    agentTitle(){if(this.isOpenSource)return 'OpenAgent';return this.activeSkin?.agentTitle||this.activeSkin?.name||(this.isOpenSource?'Open Agent':this.settings.skin==='codex'?'Codex Agent':'Claude Code');},
    agentLabel(){return this.agentTitle;},
    currentSession(){return this.sessions.find(session=>session.id===this.activeSessionId)||null;},
    currentRun(){return this.activeRuns.find(run=>run.sessionId===this.activeSessionId)||null;},
    filteredSchedules(){const q=this.scheduleSearch.trim().toLocaleLowerCase();return this.scheduler.filter(item=>{if(q&&!`${item.title||''} ${item.text||''}`.toLocaleLowerCase().includes(q))return false;if(this.scheduleFilter==='enabled')return !!item.enabled;if(this.scheduleFilter==='paused')return !item.enabled&&item.state!=='completed';if(this.scheduleFilter==='completed')return item.state==='completed';return true;});},
    filteredSkills(){const q=this.pluginSearch.trim().toLocaleLowerCase();return (this.extensions.skills||[]).filter(x=>!q||`${x.name} ${x.description} ${x.scope}`.toLocaleLowerCase().includes(q));},
    visibleSkills(){return this.pluginExpanded?this.filteredSkills:this.filteredSkills.slice(0,6);},
    filteredPlugins(){const q=this.pluginSearch.trim().toLocaleLowerCase();return (this.extensions.pluginCatalog||[]).filter(x=>!q||`${x.name} ${x.description} ${x.agent}`.toLocaleLowerCase().includes(q));},
    sharedPlugins(){return this.filteredPlugins.filter(item=>item.scope==='shared');},
    agentPlugins(){return this.filteredPlugins.filter(item=>item.scope!=='shared');},
    visibleSharedPlugins(){return this.pluginExpanded?this.sharedPlugins:this.sharedPlugins.slice(0,6);},
    visibleAgentPlugins(){return this.pluginExpanded?this.agentPlugins:this.agentPlugins.slice(0,6);},
    filteredDshPackages(){const q=this.pluginSearch.trim().toLocaleLowerCase();return (this.dshCatalog.items||[]).filter(item=>!q||`${item.name} ${item.description}`.toLocaleLowerCase().includes(q));},
    visibleDshPackages(){return this.pluginExpanded?this.filteredDshPackages:this.filteredDshPackages.slice(0,6);},
    visibleCuratedSources(){const list=this.curatedCatalog.filter(x=>x.kind===this.pluginTab);return this.curatedExpanded?list:list.slice(0,4);},
    activeRunCount(){return this.activeRuns.filter(run=>run.isActive!==false).length;},
    activeMemoryCount(){return Number(this.memories?.summary?.active||0);},
    queuedPrompts(){return this.currentSession?.queue||[];},
    renderedMessages(){const end=Math.min(this.messages.length,this.messageWindowEnd||this.messages.length),start=Math.max(0,end-this.messageWindowSize);return this.messages.slice(start,end);},
    hasOlderMessages(){const end=Math.min(this.messages.length,this.messageWindowEnd||this.messages.length);return Math.max(0,end-this.messageWindowSize)>0;},
    hasNewerMessages(){return (this.messageWindowEnd||this.messages.length)<this.messages.length;},
    terminalSearchCount(){const query=this.terminalSearch||'';if(!query)return 0;let count=0,index=0;while((index=this.terminalOutput.indexOf(query,index))>=0){count++;index+=Math.max(1,query.length);}return count;},
    textModels() { return this.selectedProvider?.text?.enabled ? (this.selectedProvider.text.models || []) : []; },
    textModelOptions(){return this.textModels.map(model=>{const health=this.providerModelHealth(this.settings.providerId,model),disabled=health?.available===false;return{model,health,disabled,label:disabled?`${model} · ${health.state==='unavailable'?'不可用':'冷却中'}`:model};});},
    imageModels() { return this.selectedImageProvider?.image?.models || []; },
    imageCapabilityAvailable(){return this.imageModels.length>0;},
    drawingProviders(){return this.providers.filter(provider=>provider?.image?.enabled&&Array.isArray(provider.image.models)&&provider.image.models.length>0);},
    anyImageProviderAvailable(){return this.drawingProviders.length>0;},
    selectedWorkerHarness(){const configured=this.settings.workerHarness||'auto';return configured==='auto'?(this.agentRuntime?.selected||'unavailable'):configured;},
    canAttachFiles(){return !['api','antigravity','pi','gemini','qwen','opencode','kimi','grok','trae'].includes(this.selectedWorkerHarness);},
    attachmentPickerTitle(){return this.canAttachFiles?`添加文件 · ${this.attachmentCapabilityLabel}`:'当前核心的附件接口尚未接入，请切换到 Claude、Codex 或 DSHarness';},
    agentMode(){return this.settings.permissionMode==='agent'||this.settings.permissionMode==='full';},
    selectedModelCapability(){return this.workerUsesOwnModel?null:this.selectedProvider?.capabilities?.models?.[this.settings.model]||null;},
    toolRequiredMode(){return ['scoped','edit','agent','full'].includes(this.settings.permissionMode);},
    selectedModelToolsUnsupported(){return !this.workerUsesOwnModel&&this.toolRequiredMode&&this.selectedModelCapability?.tools===false;},
    selectedModelHealth(){return this.providerModelHealth(this.settings.providerId,this.settings.model);},
    selectedModelUnavailable(){return !this.workerUsesOwnModel&&this.selectedModelHealth?.available===false;},
    extensionTrustBlocked(){return !!this.extensions?.trust?.blocked;},
    providerCapabilityRows(){return Object.entries(this.providerForm?.capabilities?.models||{}).map(([model,value])=>({model,...(value||{})})).sort((a,b)=>a.model.localeCompare(b.model)).slice(0,80);},
    visualCapabilityEvidence(){if(this.selectedModelCapability?.vision===true)return 'verified';if(this.selectedModelCapability?.vision===false)return 'unsupported';const model=(this.settings.model||'').toLowerCase();return this.selectedProvider?.text?.protocol==='anthropic'&&visualModelPatterns.some(pattern=>model.includes(pattern))?'inferred':'unknown';},
    visualAttachmentsSupported(){return this.visualCapabilityEvidence==='verified'||this.visualCapabilityEvidence==='inferred';},
    attachmentCapabilityLabel(){const evidence=this.visualCapabilityEvidence==='verified'?' · 接口已验证':this.visualCapabilityEvidence==='inferred'?' · 名称推断':'';return this.agentMode?(this.visualAttachmentsSupported?'Agent 全盘 · 支持文本、Office、图片与 PDF'+evidence:'Agent 全盘 · 支持文本、代码与 Office'):this.visualAttachmentsSupported?'支持文本、图片与 PDF'+evidence:'支持文本/代码文件';},
    sortedSessions() { const root=String(this.workspaceRoot||this.workspace||'').toLowerCase();return this.sessions.filter(session=>!session.draftOnly&&!session.initialPlaceholder&&!session.archived&&!this.isUnusedImageSession(session)&&(!root||String(session.workspaceRoot||session.workspace||'').toLowerCase()===root)).sort((a,b) => Number(!!b.pinned)-Number(!!a.pinned) || new Date(b.updatedAt)-new Date(a.updatedAt)); },
    archivedSessions(){return this.sessions.filter(session=>session.archived).sort((a,b)=>new Date(b.archivedAt||b.updatedAt)-new Date(a.archivedAt||a.updatedAt));},
    sessionGroups() {
      const today=new Date();today.setHours(0,0,0,0);const yesterday=new Date(today);yesterday.setDate(yesterday.getDate()-1);const week=new Date(today);week.setDate(week.getDate()-7);
      const groups=[{label:'今天',items:[]},{label:'昨天',items:[]},{label:'过去 7 天',items:[]},{label:'更早',items:[]}];
      for(const session of this.sortedSessions){const time=new Date(session.updatedAt);if(time>=today)groups[0].items.push(session);else if(time>=yesterday)groups[1].items.push(session);else if(time>=week)groups[2].items.push(session);else groups[3].items.push(session);}
      return groups.filter(group=>group.items.length);
    },
    slashSuggestions(){const match=this.prompt.match(/^\/([^\s]*)$/);if(!match)return[];const builtins=['init','compact','clear','context','cost','doctor','hooks','mcp','memory','permissions','plan','review','status'];const skills=(this.extensions.skills||[]).filter(item=>item.active!==false).map(item=>item.name);return [...new Set([...builtins,...skills])].filter(name=>name.toLowerCase().includes(match[1].toLowerCase())).slice(0,9);},
    paletteItems(){const query=this.palette.query.trim().toLowerCase(),actions=[{id:'new',icon:'＋',title:'新建任务',hint:'在当前工作区开始',shortcut:'Ctrl N',action:'new'},{id:'runs',icon:'◉',title:'后台运行中心',hint:`${this.activeRunCount} 个 Agent`,action:'runs'},{id:'workspace',icon:'▣',title:'工作区设置',hint:this.workspace,action:'workspace'},{id:'files',icon:'⌘',title:'打开文件工作台',hint:'浏览与编辑项目文件',action:'files'},{id:'search',icon:'⌕',title:'搜索 transcript',hint:'跨项目查找历史',action:'search'},{id:'terminal',icon:'〉',title:'打开终端',hint:'当前工作区命令行',action:'terminal'},{id:'appearance',icon:'◐',title:'外观与 Agent 皮肤',hint:'主题、Claude/Codex 皮肤',action:'appearance'}],sessions=this.sortedSessions.map(session=>({id:'session:'+session.id,icon:'◇',title:session.title,hint:session.workspace||'',sessionId:session.id}));return [...actions,...sessions].filter(item=>!query||`${item.title} ${item.hint}`.toLowerCase().includes(query)).slice(0,18);}
  },
  watch:{
    prompt(){clearTimeout(this.draftTimer);this.draftTimer=setTimeout(()=>this.saveDraft(),250);this.scheduleContextPreview();clearTimeout(this.fileSuggestTimer);const match=this.prompt.match(/(?:^|\s)@([^\s@]{1,80})$/);if(!match){this.fileSuggestions=[];return;}this.fileSuggestTimer=setTimeout(()=>this.searchFileSuggestions(match[1]),180);},
    attachments:{deep:true,handler(){this.scheduleContextPreview(120);}},
    'settings.providerId'(){this.scheduleContextPreview(120);},
    'settings.model'(){this.scheduleContextPreview(120);}
  },
  async mounted() {
    await this.bootstrap();
    window.WorkbenchUiLocale?.start(this.settings.language||'zh-CN');
    this.revealBootFrame();
    this.keyHandler = e => {
      if(e.key==='Escape'&&this.closeTopOverlay()){e.preventDefault();return;}
      if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='k'){e.preventDefault();this.openPalette();return;}
      if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='n'&&!this.hasBlockingOverlay()){e.preventDefault();this.newSession();}
    };
    let resizeTimer=0,resizeFrame=0;this.resizeHandler=()=>{if(resizeFrame)return;resizeFrame=requestAnimationFrame(()=>{resizeFrame=0;document.body.classList.add('is-resizing');if(this.inspector.open&&this.inspector.tab==='terminal')this.resizeTerminal();clearTimeout(resizeTimer);resizeTimer=setTimeout(()=>document.body.classList.remove('is-resizing'),120);});};
    window.addEventListener('keydown', this.keyHandler);
    window.addEventListener('resize',this.resizeHandler,{passive:true});
    this.contextCloseHandler=()=>{this.contextMenu.show=false;this.shellMenu.show=false;this.sessionMenu.show=false;};window.addEventListener('mousedown',this.contextCloseHandler);
    this.pasteHandler=e=>this.handleClipboardPaste(e);window.addEventListener('paste',this.pasteHandler);
    this.visibilityHandler=()=>{if(!document.hidden){this.syncDue={runs:0,queue:0,approvals:0};if(this.activityFailures>=2)this.backgroundSyncTick(true);this.scheduleActivityLoop(0);}};document.addEventListener('visibilitychange',this.visibilityHandler);
    this.schedulerTimer=setInterval(()=>{if(this.inspector.open&&this.inspector.tab==='schedule')this.loadSchedules();},5000);
    this.activityLoopStopped=false;this.scheduleActivityLoop(0);
    this.backgroundSyncTimer=setInterval(()=>{if(this.activityFailures>=2)this.backgroundSyncTick();},1000);
    this.terminalTimer=setInterval(()=>this.pollTerminal(),260);
  },
  beforeUnmount(){window.WorkbenchUiLocale?.stop();this.activityLoopStopped=true;clearTimeout(this.activityTimer);window.removeEventListener('keydown',this.keyHandler);window.removeEventListener('resize',this.resizeHandler);window.removeEventListener('mousedown',this.contextCloseHandler);window.removeEventListener('paste',this.pasteHandler);document.removeEventListener('visibilitychange',this.visibilityHandler);clearTimeout(this.pollHandle);clearTimeout(this.streamFlushHandle);clearTimeout(this.contextBudgetTimer);clearInterval(this.schedulerTimer);clearInterval(this.backgroundSyncTimer);clearInterval(this.terminalTimer);if(terminalView){terminalView.dispose();terminalView=null;terminalFitAddon=null;terminalSearchAddon=null;}for(const url of Object.values(this.filePreviews||{})){if(url)URL.revokeObjectURL(url);}},
  methods: {
    async api(path, options={}) {
      const requestOptions={...options},timeoutMs=Math.max(1000,Number(requestOptions.timeoutMs||90000)),deferConnectionFailure=!!requestOptions.deferConnectionFailure;delete requestOptions.timeoutMs;delete requestOptions.deferConnectionFailure;
      const headers = { ...(requestOptions.headers || {}) };
      if (requestOptions.body && typeof requestOptions.body !== 'string') { headers['Content-Type'] = 'application/json'; requestOptions.body = JSON.stringify(requestOptions.body); }
      const callerSignal=requestOptions.signal,controller=new AbortController(),abortFromCaller=()=>controller.abort();
      if(callerSignal?.aborted)controller.abort();else callerSignal?.addEventListener('abort',abortFromCaller,{once:true});
      const timeout=setTimeout(()=>controller.abort(),timeoutMs);
      try{const response = await fetch(path, {...requestOptions, headers,signal:controller.signal});const data = await response.json().catch(() => ({}));if (!response.ok){const error=new Error(data.error||`HTTP ${response.status}`);error.httpStatus=response.status;error.data=data;throw error;}const recovered=this.connectionState==='reconnecting';this.connectionState='connected';if(recovered&&this.status==='Agent Host 连接中断，正在自动重连…')this.status='Agent Host 已重新连接，后台状态已同步';return data;}
      catch(error){if(callerSignal?.aborted)throw error;if(error.httpStatus){this.connectionState='connected';throw error;}if(!deferConnectionFailure){this.connectionState='reconnecting';this.status='Agent Host 连接中断，正在自动重连…';}if(error.name==='AbortError')throw new Error('本地后端响应超时');throw error;}finally{clearTimeout(timeout);callerSignal?.removeEventListener('abort',abortFromCaller);}
    },
    async bootstrap() {
      try {
        const data = await this.api('/api/bootstrap?startup=1');
        this.edition=data.edition||this.edition;this.presentation=data.presentation||this.presentation;this.workspaceLayout=data.workspaceLayout||this.workspaceLayout;this.applyNativePresentation();document.documentElement.dataset.edition=this.edition.id||'local';document.title=this.edition.productName||'Agent 中文工作台';this.providers = data.providers || [];this.providerHealth=Array.isArray(data.providerHealth)?data.providerHealth:[];const fixedWorkspace=data.workspace||this.settings.workspace;this.settings = {...this.settings, ...(data.settings || {})};if(this.edition.openSource&&!this.customSkins.some(item=>item.id===this.settings.skin))this.settings.skin='open';this.workspaceRoot=this.edition.openSource?(data.settings?.workspace||fixedWorkspace):fixedWorkspace;this.workspace=this.workspaceRoot;this.sessions = (data.sessions || []).map(session=>({...session,workspace:session.workspace||this.workspaceRoot,workspaceRoot:session.workspaceRoot||(this.edition.openSource?(session.workspace||this.workspaceRoot):this.workspaceRoot)}));this.settings.workspace=this.workspaceRoot;this.applyAppearance();const builtinSkin=this.isOpenSource?this.settings.skin==='open':['fusion','claude','codex'].includes(this.settings.skin);if(builtinSkin)this.revealBootFrame();await this.loadSkins();this.applyAppearance();this.revealBootFrame();this.updateConfig={...this.updateConfig,...await this.api('/api/workbench/update').catch(()=>({}))};
        this.projects=await this.api('/api/workbench/projects').catch(()=>[]);if(!this.projects.some(project=>project.path.toLowerCase()===this.workspaceRoot.toLowerCase()))this.projects.unshift({path:this.workspaceRoot,name:this.workspaceRoot.split(/[\\/]/).pop()||this.workspaceRoot});await Promise.all([this.loadExtensions().catch(()=>{}),this.loadAgentRuntimes(false).catch(()=>{}),this.loadStartup().catch(()=>{})]);
        await this.syncTranscripts();let legacySchedules=[];try{legacySchedules=JSON.parse(localStorage.getItem('claude-workbench-scheduler')||'[]');if(!Array.isArray(legacySchedules))legacySchedules=[];}catch(_){localStorage.removeItem('claude-workbench-scheduler');}this.scheduler=await this.api('/api/workbench/schedules').catch(()=>legacySchedules);if(!Array.isArray(this.scheduler))this.scheduler=[];if(!this.scheduler.length&&legacySchedules.length){this.scheduler=legacySchedules;await this.saveSchedules();}
        if (!this.providers.some(p => p.id === this.settings.providerId)) this.settings.providerId = this.providers[0]?.id || '';
        this.ensureModels();
        this.activeRuns=(data.activeJobs||[]).filter(job=>job.kind==='chat');const active=this.activeRuns[0];if(this.isOpenSource&&active?.workspace)this.workspace=active.workspace;const target=active?.sessionId&&this.sessions.some(s=>s.id===active.sessionId)?active.sessionId:this.sortedSessions[0]?.id;
        if (target) await this.activateSession(target); else this.newSession();
        await this.syncRuns(true);
      } catch (error) { this.status = '启动失败：' + error.message; }
      finally { this.bootLoading=false;document.documentElement.dataset.interfaceReady='true'; }
    },
    revealBootFrame(){if(this.bootReady)return;this.bootReady=true;document.getElementById('app')?.classList.add('boot-ready');document.documentElement.dataset.bootReady='true';},
    nativeCommand(id){return this.presentation?.commands?.find(item=>item.id===id)||{id,label:id==='new'?'新建任务':'搜索与命令',shortcut:id==='new'?'Ctrl N':'Ctrl K'};},
    applyNativePresentation(){const layout=this.presentation?.layout||{},root=document.documentElement;root.dataset.shellContract=this.presentation?.contract||'open-agent-native-shell-v1';root.style.setProperty('--native-nav',`${Math.max(232,Math.min(340,Number(layout.navigationWidth)||272))}px`);root.style.setProperty('--native-content',`${Math.max(680,Math.min(1040,Number(layout.contentWidth)||840))}px`);root.style.setProperty('--native-panel',`${Math.max(420,Math.min(720,Number(layout.workPanelWidth)||560))}px`);},
    ensureModels() {
      if (!this.textModels.includes(this.settings.model)) this.settings.model = this.textModels[0] || '';
      if (!this.imageModels.includes(this.imageForm.model)) this.imageForm.model = this.imageModels[0] || '';
      if (!this.imageModels.includes(this.settings.imageModel)) this.settings.imageModel = 'disabled';
    },
    async providerChanged() { this.ensureModels();this.scheduleContextPreview(80); await this.saveSettings(); },
    async modelChanged(){this.revalidateAttachments();this.scheduleContextPreview(80);await this.saveSettings();},
    async saveSettings() { try { await this.api('/api/settings', {method:'POST', body:this.settings}); } catch (_) {} },
    t(key){return window.WorkbenchI18n.t(this.settings.language,key);},
    alertUi(value){window.alert(this.uiText(value));},
    promptUi(value,defaultValue){return window.prompt(this.uiText(value),defaultValue);},
    confirmUi(value){return window.confirm(this.uiText(value));},
    uiText(value){return window.WorkbenchUiLocale?.translate(value)||value;},
    async setLanguage(code){if(!window.WorkbenchI18n.valid(code))return;const previous=this.settings.language;this.settings.language=code;window.WorkbenchUiLocale?.setLanguage(code);document.documentElement.lang=code;document.documentElement.dir=code==='ar'?'rtl':'ltr';try{await this.api('/api/settings',{method:'POST',body:this.settings});}catch(error){this.settings.language=previous;window.WorkbenchUiLocale?.setLanguage(previous);document.documentElement.lang=previous;document.documentElement.dir=previous==='ar'?'rtl':'ltr';this.status=this.t('languageSaveError')+error.message;}},
    async normalizeAgentLimits(){this.settings.maxTurns=Math.max(10,Math.min(500,Number(this.settings.maxTurns)||100));await this.saveSettings();},
    async loadStartup(){this.startup={...this.startup,...await this.api('/api/workbench/startup'),saving:false,error:''};},
    async toggleStartup(enabled){if(this.startup.saving)return;this.startup.saving=true;this.startup.error='';try{this.startup={...this.startup,...await this.api('/api/workbench/startup',{method:'POST',body:{enabled:!!enabled}}),saving:false,error:''};this.status=this.startup.enabled?'已设置为登录 Windows 后仅启动 Agent Host 和托盘':'已关闭登录后自动启动';}catch(error){this.startup.saving=false;this.startup.error=error.message;await this.loadStartup().catch(()=>{});}},
    applyAppearance(){const requested=this.settings.theme||'system',dark=window.matchMedia?.('(prefers-color-scheme: dark)').matches,skin=this.activeSkin,root=document.documentElement;root.dataset.edition=this.isOpenSource?'opensource':'local';root.dataset.theme=requested==='system'?(dark?'dark':'light'):requested;root.dataset.themeMode=requested;root.dataset.skin=skin?.compatibility==='codex'?'codex':(this.settings.skin||'fusion');root.dataset.skinId=this.settings.skin||'fusion';root.lang=window.WorkbenchI18n.valid(this.settings.language)?this.settings.language:'zh-CN';root.dir=root.lang==='ar'?'rtl':'ltr';let link=document.getElementById('agent-skin-css');if(skin?.css){if(!link){link=document.createElement('link');link.id='agent-skin-css';link.rel='stylesheet';document.head.appendChild(link);}link.href=this.skinAssetUrl(skin,skin.css)+'?v='+encodeURIComponent(skin.id);}else if(link)link.remove();},
    async setAppearance(key,value){this.settings[key]=value;this.applyAppearance();await this.saveSettings();},
    skinPreviewImage(item){return item.id==='open'?'/static/assets/open-agent-logo.png':item.assets?.agent?this.skinAssetUrl(item,item.assets.agent):'/static/assets/mascot.png';},
    skinAssetUrl(skin,file){return `/api/workbench/skins/asset/${encodeURIComponent(skin.id)}/${String(file||'').split('/').map(encodeURIComponent).join('/')}`;},
    async loadSkins(){this.customSkins=await this.api('/api/workbench/skins').catch(()=>[]);if(!Array.isArray(this.customSkins))this.customSkins=[];},
    async importSkin(){if(!this.confirmUi('导入第三方皮肤：发布版需要可信签名；development 开发包没有发布者身份保证，仅导入你信任的来源。继续？'))return;try{const skin=await this.api('/api/workbench/skins/import',{method:'POST',body:{}});if(skin.cancelled)return;await this.loadSkins();this.settings.skin=skin.id;this.applyAppearance();await this.saveSettings();this.status=`已导入并启用皮肤：${skin.name}`;}catch(error){this.status='导入皮肤失败：'+error.message;}},
    async deleteSkin(item){if(!item?.imported||!this.confirmUi(`删除皮肤“${item.name}”？\n\n只删除工作台保存的皮肤副本，不影响原始文件。`))return;try{await this.api('/api/workbench/skins/delete',{method:'POST',body:{id:item.id}});if(this.settings.skin===item.id)this.settings.skin='fusion';await this.loadSkins();this.applyAppearance();await this.saveSettings();this.status='皮肤已删除';}catch(error){this.status='删除皮肤失败：'+error.message;}},
    async saveUpdateConfig(){try{this.updateConfig={...this.updateConfig,...await this.api('/api/workbench/update/config',{method:'POST',body:{channel:this.updateConfig.channel,manifestUrl:this.updateConfig.manifestUrl,trustedPublisherThumbprints:this.updateConfig.trustedPublisherThumbprints||[]}})};this.updateConfig.message='更新通道设置已保存';}catch(error){this.updateConfig.message='保存失败：'+error.message;}},
    async checkUpdate(){this.updateConfig.checking=true;this.updateConfig.message=this.updateConfig.storeManagedUpdates?'正在请求 Microsoft Store 检查更新…':'正在读取签名发布清单…';try{const data=await this.api('/api/workbench/update/check',{method:'POST',body:{}});this.updateConfig={...this.updateConfig,...data,release:data.release||null,available:!!data.available};this.updateConfig.message=data.message||(!data.configured?'尚未配置 HTTPS 发布清单':data.available?`发现 ${data.release.version}，可以下载并安全重启`:'当前已是该通道最新版');}catch(error){this.updateConfig.available=false;this.updateConfig.message='检查失败：'+error.message;}finally{this.updateConfig.checking=false;}},
    async installUpdate(){if(this.updateConfig.installing||!this.updateConfig.available||!this.updateConfig.release)return;if(this.activeRunCount){this.updateConfig.message=`仍有 ${this.activeRunCount} 个 Agent 任务运行，结束后才能安装更新`;return;}const terminalBlockers=Number(this.updateConfig.activeTerminalBlockers||0);if(terminalBlockers>0){this.updateConfig.message=`仍有 ${terminalBlockers} 个终端任务或会话运行，请先在终端面板中结束它们`;return;}if(!this.confirmUi(`安装 ${this.updateConfig.release.version} 并重启工作台？\n\n后台会先校验签名与 SHA-256，再原子替换 EXE。若新版 Host 无法启动，将自动恢复 previous.exe。`))return;this.updateConfig.installing=true;this.updateConfig.message='正在下载并校验更新…';try{const staged=await this.api('/api/workbench/update/stage',{method:'POST',body:{release:this.updateConfig.release},timeoutMs:330000});this.updateConfig.message='更新已校验，正在把任务交给独立更新进程…';await this.api('/api/workbench/update/apply',{method:'POST',body:{path:staged.path,sha256:staged.sha256,version:staged.version},timeoutMs:30000});this.updateConfig.message='正在重启，新窗口会自动打开…';this.status='工作台正在安全更新并重启';}catch(error){this.updateConfig.message='安装失败：'+error.message;this.updateConfig.installing=false;}},
    hasBlockingOverlay(){return this.palette.open||this.childAgentModal.open||this.scheduleEvidence.open||this.workflowDialog.open;},
    rememberDialogFocus(key,target=null){const value=target||document.activeElement;dialogReturnFocus.set(key,value instanceof HTMLElement?value:null);},
    consumeDialogFocus(key){const value=dialogReturnFocus.get(key)||null;dialogReturnFocus.delete(key);return value;},
    focusDialog(ref,selector=''){nextTick(()=>{const root=this.$refs[ref];if(!root)return;const target=selector?root.querySelector(selector):root;(target||root).focus?.({preventScroll:true});});},
    restoreDialogFocus(key){const target=this.consumeDialogFocus(key);nextTick(()=>{if(target?.isConnected&&!target.disabled)target.focus?.({preventScroll:true});else document.querySelector('.composer textarea')?.focus?.({preventScroll:true});});},
    trapDialogFocus(event,ref){
      if(event.key!=='Tab')return;const root=this.$refs[ref];if(!root)return;
      const items=[...root.querySelectorAll('button,input,select,textarea,a[href],[tabindex]:not([tabindex="-1"])')].filter(item=>!item.disabled&&item.getAttribute('aria-hidden')!=='true'&&item.getClientRects().length);
      if(!items.length){event.preventDefault();root.focus?.();return;}const first=items[0],last=items[items.length-1],active=document.activeElement;
      if(!root.contains(active)||active===root){event.preventDefault();(event.shiftKey?last:first).focus();}
      else if(event.shiftKey&&active===first){event.preventDefault();last.focus();}
      else if(!event.shiftKey&&active===last){event.preventDefault();first.focus();}
    },
    closeTopOverlay(){
      if(this.contextMenu.show){this.contextMenu.show=false;this.restoreDialogFocus('selection');return true;}
      if(this.shellMenu.show){this.shellMenu.show=false;return true;}
      if(this.sessionMenu.show){this.sessionMenu.show=false;return true;}
      if(this.documentPreview.open){this.closeDocumentPreview();return true;}
      if(this.workflowDialog.open){this.closeWorkflows();return true;}
      if(this.palette.open){this.closePalette();return true;}
      if(this.childAgentModal.open&&!this.childAgentModal.submitting){this.closeChildAgentModal();return true;}
      if(this.scheduleEvidence.open){this.closeScheduleEvidence();return true;}
      if(this.providerModal&&!this.savingProvider){this.closeProviderModal();return true;}
      if(this.inspector.open){this.inspector.open=false;return true;}
      return false;
    },
    openPalette(){if(!this.palette.open)this.rememberDialogFocus('palette');this.palette.open=true;this.palette.query='';this.palette.index=0;nextTick(()=>this.$refs.paletteInput?.focus());},
    openShellMenu(event,scope='main'){
      event?.preventDefault?.();event?.stopPropagation?.();this.contextMenu.show=false;
      const x=Number(event?.clientX||event?.currentTarget?.getBoundingClientRect?.().left||24),y=Number(event?.clientY||event?.currentTarget?.getBoundingClientRect?.().bottom||48);
      this.shellMenu={show:true,x:Math.max(8,Math.min(x,window.innerWidth-266)),y:Math.max(8,Math.min(y,window.innerHeight-430)),scope};
    },
    openSessionMenu(session,event){if(!session)return;event?.preventDefault?.();event?.stopPropagation?.();this.contextMenu.show=false;this.shellMenu.show=false;const x=Number(event?.clientX||20),y=Number(event?.clientY||20);this.sessionMenu={show:true,x:Math.max(8,Math.min(x,window.innerWidth-226)),y:Math.max(8,Math.min(y,window.innerHeight-188)),sessionId:session.id,renaming:false,title:session.title||''};},
    sessionMenuTarget(){return this.sessions.find(item=>item.id===this.sessionMenu.sessionId)||null;},
    async runSessionMenuAction(action){const session=this.sessionMenuTarget();if(!session){this.sessionMenu.show=false;return;}if(action==='rename'){this.sessionMenu.renaming=true;this.sessionMenu.title=session.title||'';nextTick(()=>document.querySelector('.session-rename-input')?.focus());return;}this.sessionMenu.show=false;if(action==='pin')return this.toggleSessionPinned(session);if(action==='archive')return this.archiveSessionById(session.id);if(action==='schedule'){await this.openScheduleForSession(session);}},
    async saveSessionRename(){const session=this.sessionMenuTarget(),title=String(this.sessionMenu.title||'').trim();if(!session||!title)return;session.title=title.slice(0,120);session.updatedAt=new Date().toISOString();this.sessionMenu.show=false;await this.saveSessions();this.status='任务已重命名';},
    async openScheduleForSession(session){if(!session)return;await this.activateSession(session.id,true);await this.openWorkspacePage('schedule');this.openScheduleEditor();this.scheduleEditor.title=`定时执行：${this.sessionDisplayTitle(session.title)}`.slice(0,80);this.scheduleEditor.text=`继续处理任务“${this.sessionDisplayTitle(session.title)}”`;this.scheduleEditor.sessionMode='current';this.scheduleEditor.targetSessionId=session.id;this.scheduleEditor.targetWorkspace=session.workspace||this.workspace;this.status='正在为所选任务创建定时任务';},
    async runShellAction(action){
      this.shellMenu.show=false;
      if(['runs','files','git','terminal','extensions'].includes(action))return this.openInspector(action);
      if(action==='image'){this.view='image';return;}
      if(action==='export')return this.exportSessionMarkdown();
      if(action==='workspace')return this.openTarget('workspace');
      if(action==='settings')return this.openSettings('api');
    },
    closePalette(restore=true){this.palette.open=false;const target=this.consumeDialogFocus('palette');if(restore)nextTick(()=>{if(target?.isConnected&&!target.disabled)target.focus?.({preventScroll:true});});return target;},
    paletteQueryChanged(){this.palette.index=0;},
    movePalette(delta){const count=this.paletteItems.length;if(!count)return;this.palette.index=(Number(this.palette.index||0)+delta+count)%count;nextTick(()=>document.querySelector('.palette-results button.active')?.scrollIntoView({block:'nearest'}));},
    executePalette(){const item=this.paletteItems[Math.max(0,Math.min(Number(this.palette.index||0),this.paletteItems.length-1))];if(item)this.runPaletteItem(item);},
    async runPaletteItem(item){const returnFocus=this.closePalette(false);if(item.sessionId)return this.activateSession(item.sessionId);if(item.action==='new')return this.newSession();if(item.action==='workspace')return this.openSettings('workspace',returnFocus);if(item.action==='appearance')return this.openSettings('appearance',returnFocus);if(['runs','files','search','terminal'].includes(item.action))return this.openInspector(item.action);},
    formatTime(value) { if (!value) return ''; const d = new Date(value); return `${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')} ${String(d.getHours()).padStart(2,'0')}:${String(d.getMinutes()).padStart(2,'0')}`; },
    sessionDisplayTitle(value){return String(value||'').includes('\uFFFD')?'旧任务（标题编码损坏）':value||'新的任务';},
    number(value) { return Number(value || 0).toLocaleString('zh-CN'); },
    contextBudgetPercent(budget=this.contextBudget){return Math.max(0,Math.min(100,Math.round(Number(budget?.usageRatio||0)*100)));},
    contextBudgetDecisionLabel(budget=this.contextBudget){return budget?.decision==='blocked'?'已超限':budget?.decision==='warning'?'接近上限':budget?.decision==='unknown'?'历史未知':budget?.decision==='invalid'?'无法估算':'预算充足';},
    contextBudgetEvidenceLabel(budget=this.contextBudget){return budget?.capacityEvidence==='provider-metadata'?'接口元数据':budget?.capacityEvidence==='model-name'?'模型名推断':budget?.capacityEvidence==='fallback'?'保守默认值':'未取得窗口';},
    providerHealthFor(providerId,model=''){return this.providerHealth.find(item=>item.providerId===providerId&&item.model===(model||this.settings.model))||this.providerHealth.find(item=>item.providerId===providerId&&item.model==='*')||null;},
    providerModelHealth(providerId,model){return this.providerHealth.find(item=>item.providerId===providerId&&item.model===model)||null;},
    providerHealthStateLabel(item){return item?.state==='healthy'?'健康':item?.state==='reachable'?'接口可达':item?.state==='cooling'?'冷却中':item?.state==='unavailable'?'不可用':item?.state==='degraded'?'不稳定':item?.state==='probe_failed'?'探测失败':'未验证';},
    providerHealthHint(item){if(!item)return'尚无运行证据';if(item.state==='cooling')return`剩余 ${this.number(item.cooldownRemainingSeconds)} 秒 · ${item.failureKind||'失败'}`;if(item.lastLatencyMs)return`${this.number(item.lastLatencyMs)} ms · ${item.successCount||0} 成功 / ${item.failureCount||0} 失败`;return item.lastError||'已记录接口状态';},
    async loadProviderHealth(){const health=await this.api('/api/providers/health').catch(()=>null);if(Array.isArray(health))this.providerHealth=health;return this.providerHealth;},
    async resetProviderHealth(){if(!this.providerForm.id||!this.confirmUi('清除此 API 的本地健康历史？\n\n不会删除令牌或模型配置。'))return;await this.api(`/api/providers/health/reset/${encodeURIComponent(this.providerForm.id)}`,{method:'POST'});await this.loadProviderHealth();this.status='已清除该 API 的本地健康历史';},
    contextBudgetRequest(text,attachments,session){return{workspace:session?.workspace||this.workspace,prompt:text||'',attachments:attachments||[],sessionId:session?.id||this.activeSessionId,claudeSessionId:session?.claudeSessionId||session?.id||this.activeSessionId,resume:!!session?.started,providerId:this.settings.providerId,model:this.settings.model,workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode};},
    scheduleContextPreview(delay=360){clearTimeout(this.contextBudgetTimer);if(this.busy)return;const text=(this.prompt||'').trim();if((!text&&!this.attachments.length)||!this.textRouteReady){this.contextBudget=null;this.contextBudgetLoading=false;this.contextBudgetSerial+=1;return;}this.contextBudgetTimer=setTimeout(()=>this.previewContextNow(),delay);},
    async previewContextNow(textOverride=null,attachmentsOverride=null,sessionOverride=null,force=false){
      const text=String(textOverride??this.prompt??'').trim(),attachments=attachmentsOverride==null?[...(this.attachments||[])]:[...attachmentsOverride],session=sessionOverride||this.currentSession;if((!text&&!attachments.length)||!this.textRouteReady){if(!force)this.contextBudget=null;return null;}if(this.busy&&!force)return this.contextBudget;
      const serial=++this.contextBudgetSerial;this.contextBudgetLoading=true;
      try{const budget=await this.api('/api/chat/context-preview',{method:'POST',body:this.contextBudgetRequest(text,attachments,session)});if(serial===this.contextBudgetSerial)this.contextBudget=budget;return budget;}
      catch(error){const invalid={decision:'invalid',error:error.message,warnings:[error.message],knownInputTokens:0,inputBudgetTokens:0,usageRatio:0,capacityEvidence:'unknown'};if(serial===this.contextBudgetSerial)this.contextBudget=invalid;return invalid;}
      finally{if(serial===this.contextBudgetSerial)this.contextBudgetLoading=false;}
    },
    useStarter(text) { this.prompt = text; },
    isInternalRegenerationTranscript(item){return String(item?.title||'').trim().startsWith('下面是此前对话。请把它作为上下文');},
    async syncTranscripts(){
      const summaries=await this.api(`/api/workbench/transcripts?workspace=${encodeURIComponent(this.workspace)}`).catch(()=>[]);
      const original=this.sessions.length;
      // A regenerated answer has its own Claude core transcript, but remains a
      // version inside the same visible task. Older builds imported that core ID
      // again as a second conversation whose title was the internal handoff prompt.
      this.sessions=this.sessions.filter((session,index,list)=>{
        if(this.isInternalRegenerationTranscript(session))return false;
        return !list.some(other=>other!==session&&other.id!==session.id&&other.claudeSessionId===session.id);
      });
      const knownById=new Map(this.sessions.map(session=>[session.id,session])),knownByCore=new Map(this.sessions.filter(session=>session.claudeSessionId).map(session=>[session.claudeSessionId,session]));
      let changed=this.sessions.length!==original;
      for(const item of summaries){
        const existing=knownById.get(item.id)||knownByCore.get(item.id);
        if(existing){
          // Alias transcripts belong to an answer variant. Preserve the visible
          // task title instead of replacing it with the synthetic branch prompt.
          if(item.id===existing.id&&!this.isInternalRegenerationTranscript(item))existing.title=item.title||existing.title;
          existing.updatedAt=item.updatedAt||existing.updatedAt;existing.createdAt=item.createdAt||existing.createdAt;existing.workspace=item.workspace||existing.workspace;existing.workspaceRoot=existing.workspaceRoot||this.workspaceRoot;existing.started=true;existing.transcript=true;delete existing.initialPlaceholder;existing.gitBranch=item.gitBranch||'';continue;
        }
        if(this.isInternalRegenerationTranscript(item))continue;
        const session={id:item.id,claudeSessionId:item.id,title:item.title,createdAt:item.createdAt,updatedAt:item.updatedAt,workspace:item.workspace||this.workspace,workspaceRoot:this.workspaceRoot||this.workspace,started:true,transcript:true,allowedDirs:[],queue:[]};
        this.sessions.push(session);knownById.set(session.id,session);knownByCore.set(session.claudeSessionId,session);changed=true;
      }
      if(changed)await this.saveSessions();
    },
    async addProject(){try{const project=await this.api('/api/workbench/projects/add',{method:'POST',body:{}});if(project.cancelled)return;if(!this.projects.some(item=>item.path.toLowerCase()===project.path.toLowerCase()))this.projects.push(project);await this.switchProject(project.path);}catch(error){this.status='添加工作区失败：'+error.message;}},
    async switchProject(path){if(!path)return;this.sessionLoadSerial+=1;this.sessionSwitching=true;this.saveDraft();await this.detachCurrentRunView();this.activeSessionId='';this.messages=[];this.workspaceRoot=path;this.workspace=path;this.settings.workspace=path;await this.saveSettings();await this.syncTranscripts();this.sessionSwitching=false;const target=this.sortedSessions[0];if(target)await this.activateSession(target.id);else await this.newSession();if(this.inspector.open)await this.refreshInspector();},
    async removeProject(project){if(!project||project.path.toLowerCase()===this.workspaceRoot.toLowerCase())return;try{await this.api('/api/workbench/projects/remove',{method:'POST',body:{path:project.path}});this.projects=this.projects.filter(item=>item.path.toLowerCase()!==project.path.toLowerCase());this.status=`已从列表移除 ${project.name}，磁盘文件未改动`;}catch(error){this.status='移除工作区失败：'+error.message;}},
    async searchFileSuggestions(query){try{this.fileSuggestions=await this.api(`/api/workbench/files/search?workspace=${encodeURIComponent(this.workspace)}&query=${encodeURIComponent(query)}`);}catch(_){this.fileSuggestions=[];}},
    useFileSuggestion(file){this.prompt=this.prompt.replace(/(?:^|\s)@([^\s@]{1,80})$/,match=>`${match.startsWith(' ')?' ':''}@${file.path} `);this.fileSuggestions=[];nextTick(()=>document.querySelector('.composer textarea')?.focus());},
    async newSession() {
      if(this.currentSession?.kind!=='image')this.saveDraft();
      // Navigation is immediate so the sidebar action also works from workspace
      // pages. A second click on an untouched draft only returns focus and never
      // clears what the user has typed.
      this.view='chat';this.inspector.open=false;this.pluginDetail=null;this.scheduleEditor.open=false;
      const current=this.currentSession,hasQueued=(current?.queue||[]).some(item=>!item.state||['queued','starting','running'].includes(item.state));
      if(current&&current.kind!=='image'&&!current.started&&!this.messages.length&&!this.sessionRun(current.id)&&!hasQueued){this.view='chat';nextTick(()=>document.querySelector('.composer textarea')?.focus());return;}
      const serial=++this.sessionLoadSerial;this.sessionSwitching=true;await this.detachCurrentRunView();
      if(serial!==this.sessionLoadSerial)return;
      const now = new Date().toISOString(), id=crypto.randomUUID(), root=this.workspaceRoot||this.workspace, session = { id, claudeSessionId:id, title:'新的任务', kind:'chat', draftOnly:true, createdAt:now, updatedAt:now, workspace:root, workspaceRoot:root, taskWorkspace:false, started:false, allowedDirs:[], queue:[] };
      this.sessions.push(session); this.activeSessionId = session.id; this.messages = [];this.prompt='';this.messageWindowEnd=0;this.messageTextLimits={};this.followConversation=true;this.view='chat';this.sessionSwitching=false;nextTick(() => document.querySelector('.composer textarea')?.focus());
    },
    isUnusedImageSession(session){
      return session?.kind==='image'&&!session.started&&!session.imageJobId&&!session.imagePrompt
        &&(!session.title||session.title==='新的绘图任务');
    },
    async newImageTask(force=false){
      if(!this.imageCapabilityAvailable&&this.drawingProviders.length){
        const provider=this.drawingProviders[0];
        if(!this.confirmUi(`切换到“${provider.name}”以使用绘图接口？`))return false;
        this.settings.providerId=provider.id;
        this.ensureModels();
        await this.saveSettings();
      }
      const current=this.currentSession;
      if(!force&&this.isUnusedImageSession(current)&&!this.imageRuns[current.id]){
        this.view='image';
        return true;
      }
      if(current&&current.kind!=='image')this.imageReturnId=current.id;
      const serial=++this.sessionLoadSerial;
      this.sessionSwitching=true;
      this.saveDraft();
      await this.detachCurrentRunView();
      if(serial!==this.sessionLoadSerial)return false;
      const now=new Date().toISOString(),id=crypto.randomUUID(),root=this.workspaceRoot||this.workspace;
      this.sessions.push({id,claudeSessionId:id,title:'新的绘图任务',kind:'image',draftOnly:true,createdAt:now,updatedAt:now,workspace:root,workspaceRoot:root,started:false,queue:[]});
      this.activeSessionId=id;
      this.messages=[];
      this.imageForm={model:this.imageModels.includes(this.imageForm.model)?this.imageForm.model:(this.imageModels[0]||''),size:'1024x1024',prompt:''};
      this.imageHistory=[];
      this.refreshImageRunView();
      this.view='image';
      this.sessionSwitching=false;
      return true;
    },
    async leaveImageStudio(){
      const previous=this.sessions.find(item=>item.id===this.imageReturnId&&item.kind!=='image'&&!item.archived)
        ||this.sortedSessions.find(item=>item.kind!=='image');
      if(previous)await this.activateSession(previous.id,true);
      else await this.newSession();
    },
    async routePromptToImageTask(text){
      const current=this.currentSession;
      if(current&&current.kind!=='image'&&!current.started&&!this.messages.length&&!this.sessionRun(current.id)){
        current.kind='image';
        current.title='新的绘图任务';
        current.draftOnly=true;
        this.imageHistory=[];
        this.refreshImageRunView();
      }else if(!await this.newImageTask(true))return;
      this.imageForm.model=this.settings.imageModel;
      this.imageForm.prompt=text;
      this.view='image';
      this.status='已识别为位图生成要求，请确认画面参数后开始生成';
    },
    async activateSession(id,force=false) {
      const target=this.sessions.find(item=>item.id===id);
      if(!target)return;
      if(target.kind==='image')return this.activateImageSession(target);
      if (!force&&id===this.activeSessionId&&!this.sessionSwitching&&this.view==='chat') return;const serial=++this.sessionLoadSerial;this.sessionSwitching=true;this.saveDraft();await this.detachCurrentRunView();if(serial!==this.sessionLoadSerial)return;this.view='chat';this.activeSessionId = id;this.messages=[];const session=this.sessions.find(item=>item.id===id);if(session?.workspace)this.workspace=session.workspace;
      try { let loaded=[];if(session?.started)loaded=(await this.api(`/api/workbench/transcripts/${session.claudeSessionId||id}?workspace=${encodeURIComponent(session.workspace||this.workspace)}`).catch(()=>null))?.messages||[];const saved=await this.api(`/api/sessions/${id}/messages`).catch(()=>[]);loaded=loaded.length?this.mergeTranscriptMessages(loaded,saved):this.normalizeTranscriptMessages(saved);if(serial===this.sessionLoadSerial){this.messages=loaded;this.messageTextLimits={};this.followConversation=true;this.loadAttachmentPreviews(loaded.flatMap(message=>message.attachments||[]));this.prompt=localStorage.getItem(`claude-draft:${id}`)||'';await this.loadCheckpoints();} } catch (_) { if(serial===this.sessionLoadSerial)this.messages=[]; }
      if(serial!==this.sessionLoadSerial)return;this.view=session?.kind==='image'?'image':'chat';this.sessionSwitching=false;await this.syncQueue(true).catch(()=>{});const live=this.activeRuns.find(run=>run.sessionId===id),pending=[...this.messages].reverse().find(message=>message.streaming&&message.runId);if(live&&!this.activeJob)await this.attachRun(live);else if(pending&&!this.activeJob)await this.attachRun({id:pending.runId,sessionId:id,workspace:session?.workspace||this.workspace,state:'running',isActive:true,recovered:true,eventCursor:Number(pending.eventCursor||0)});
      this.scrollBottom(true);
    },
    saveSessions() { const snapshot=JSON.parse(JSON.stringify(this.sessions.filter(session=>!session.draftOnly)));sessionWriteQueue=sessionWriteQueue.catch(()=>{}).then(()=>this.api('/api/sessions',{method:'POST',body:snapshot}));return sessionWriteQueue; },
    saveMessages() { if(!this.activeSessionId)return Promise.resolve();const id=this.activeSessionId,snapshot=JSON.parse(JSON.stringify(this.messages));messageWriteQueue=messageWriteQueue.catch(()=>{}).then(()=>this.api(`/api/sessions/${id}/messages`,{method:'POST',body:snapshot}));return messageWriteQueue; },
    sessionRun(id){return this.activeRuns.find(run=>run.sessionId===id)||null;},
    canArchiveSession(session){return !!(session&&(session.started||session.needsContextReplay)&&!this.sessionRun(session.id)&&!this.imageRuns?.[session.id]?.busy);},
    taskTitle(value){const cleaned=String(value||'').replace(/[`#*_>\[\](){}]/g,' ').replace(/^(请|帮我|麻烦|需要|我想要?|尝试|现在)+/,'').replace(/\s+/g,' ').trim();return cleaned?(cleaned.length>24?cleaned.slice(0,24)+'…':cleaned):'新的任务';},
    taskWorkspaceHarness(){const value=String(this.selectedWorkerHarness||this.settings.workerHarness||'claude').toLowerCase();if(['gemini','qwen','opencode','kimi','grok','trae'].includes(value))return value;if(value.includes('codex'))return'codex';if(value==='pi'||value.includes('pi-agent'))return'pi';if(value==='dsh'||value.includes('harness'))return'dsh';return'claude';},
    taskWorkspaceEligible(session){if(!session||session.started||session.taskWorkspace)return false;const root=String(session.workspaceRoot||this.workspaceRoot||''),managed=String(this.workspaceLayout?.unifiedRoot||'');return !!root&&!!managed&&root.toLowerCase()===managed.toLowerCase();},
    async ensureTaskWorkspace(session,text){if(!this.taskWorkspaceEligible(session))return session?.workspace||this.workspace;const result=await this.api('/api/workbench/tasks/workspace',{method:'POST',body:{sessionId:session.id,title:this.taskTitle(text),harness:this.taskWorkspaceHarness()}});session.workspace=result.workspace;session.workspaceRoot=session.workspaceRoot||this.workspaceRoot||result.root;session.taskWorkspace=true;session.taskHarness=result.harness;this.workspace=result.workspace;this.status=`已为本任务建立独立目录 · ${result.folderName}`;await this.saveSessions();return result.workspace;},
    runStateLabel(run){if(Number(run?.pendingApprovals||0)>0||this.approvalForRun(run))return '等待授权';return({starting:'启动中',running:'运行中',waiting:'等待操作',paused:'已暂停',completed:'已完成',failed:'失败',cancelled:'已取消'})[run?.state]||run?.state||'未知';},
    runSessionTitle(run){return this.sessions.find(session=>session.id===run?.sessionId)?.title||`会话 ${String(run?.sessionId||'').slice(0,8)}`;},
    approvalForRun(run){return this.approvals.find(item=>item.jobId===run?.id)||null;},
    approvalRun(item){return this.activeRuns.find(run=>run.id===item?.jobId)||null;},
    approvalSessionTitle(item){const run=this.approvalRun(item),sessionId=item?.sessionId||run?.sessionId;return this.sessions.find(session=>session.id===sessionId)?.title||`会话 ${String(sessionId||item?.jobId||'').slice(0,8)}`;},
    async openApprovalRun(item){const run=this.approvalRun(item);if(run)await this.openRun(run);else if(item?.sessionId){this.inspector.open=false;await this.activateSession(item.sessionId,true);}},
    formatDuration(value){const seconds=Math.max(0,Math.floor(Number(value||0)/1000));if(seconds<60)return`${seconds} 秒`;const minutes=Math.floor(seconds/60);if(minutes<60)return`${minutes} 分 ${seconds%60} 秒`;return`${Math.floor(minutes/60)} 小时 ${minutes%60} 分`;},
    async detachCurrentRunView(){
      clearTimeout(this.pollHandle);this.pollHandle=null;this.flushStreamText();
      if(this.streamMessage){this.streamMessage.streaming=true;this.streamMessage.runId=this.activeJob||this.streamMessage.runId||'';this.streamMessage.eventCursor=this.activeEventSeq;this.streamMessage.regenerationContext=this.regenerationContext?JSON.parse(JSON.stringify(this.regenerationContext)):null;await this.saveMessages().catch(()=>{});}
      this.activeJob='';this.activeEventSeq=0;this.processedEventIds.clear();this.busy=false;this.paused=false;this.streamMessage=null;this.streamTool=null;this.finalResult=null;this.regenerationContext=null;this.recoveringJob=false;this.pollFailures=0;
    },
    async backgroundSyncTick(force=false){
      if(this.backgroundSyncBusy||this.connectionState==='disconnected')return;
      const now=Date.now(),foreground=!document.hidden,hasRun=this.busy||this.activeRuns.some(run=>run.isActive!==false),hasQueue=(this.currentSession?.queue||[]).some(item=>!item.state||['queued','starting','running'].includes(item.state)),hasApproval=this.approvals.length>0;
      const intervals={runs:hasRun?800:foreground?4000:12000,approvals:(hasRun||hasApproval)?650:foreground?4000:12000,queue:(hasRun||hasQueue)?1200:foreground?6000:15000};
      const due={runs:force||now>=Number(this.syncDue.runs||0),approvals:force||now>=Number(this.syncDue.approvals||0),queue:force||now>=Number(this.syncDue.queue||0)};
      if(!due.runs&&!due.approvals&&!due.queue)return;
      if(due.runs)this.syncDue.runs=now+intervals.runs;if(due.approvals)this.syncDue.approvals=now+intervals.approvals;if(due.queue)this.syncDue.queue=now+intervals.queue;
      this.backgroundSyncBusy=true;
      try{const tasks=[];if(due.runs)tasks.push(this.syncRuns());if(due.approvals)tasks.push(this.loadApprovals());if(due.queue)tasks.push(this.syncQueue());await Promise.allSettled(tasks);}finally{this.backgroundSyncBusy=false;}
    },
    scheduleActivityLoop(delay=0){
      if(this.activityLoopStopped||this.activityLoopBusy||this.activityTimer)return;
      this.activityTimer=setTimeout(()=>{this.activityTimer=null;this.activityLoop();},Math.max(0,Number(delay)||0));
    },
    async activityLoop(){
      if(this.activityLoopStopped||this.activityLoopBusy)return;
      this.activityLoopBusy=true;
      const requestedSessionId=this.activeSessionId||'';
      try{
        const data=await this.api(`/api/workbench/activity?after=${Math.max(0,Number(this.activityRevision)||0)}&timeoutMs=15000&sessionId=${encodeURIComponent(requestedSessionId)}`,{timeoutMs:22000,deferConnectionFailure:true});
        if(Number.isFinite(Number(data?.revision)))this.activityRevision=Math.max(0,Number(data.revision));
        this.activityFailures=0;
        await this.applyActivitySnapshot(data,requestedSessionId);
      }catch(_){
        this.activityFailures=Math.min(8,this.activityFailures+1);
        if(this.activityFailures>=2)await this.backgroundSyncTick(true);
      }finally{
        this.activityLoopBusy=false;
        if(!this.activityLoopStopped)this.scheduleActivityLoop(this.activityFailures?Math.min(4000,250*Math.pow(2,Math.min(4,this.activityFailures-1))):0);
      }
    },
    async applyActivitySnapshot(data,requestedSessionId){
      const runs=Array.isArray(data?.runs)?data.runs.filter(run=>run.kind==='chat'&&run.isActive!==false):[];
      this.activeRuns=runs;
      if(Array.isArray(data?.approvals))this.approvals=data.approvals;
      if(requestedSessionId&&requestedSessionId===this.activeSessionId&&Array.isArray(data?.queue)){
        const session=this.sessions.find(item=>item.id===requestedSessionId);
        if(session)session.queue=data.queue.filter(item=>item.state==='queued');
        const running=data.queue.find(item=>item.state==='running'||item.state==='starting');
        if(!this.busy&&!this.activeJob&&!this.sessionSwitching&&running?.runId){
          const active=runs.find(item=>item.id===running.runId);
          if(active){await this.attachRun(active);this.status='后台队列任务已开始';return;}
        }
      }
      const current=runs.find(run=>run.sessionId===this.activeSessionId);
      if(current&&!this.activeJob&&!this.sessionSwitching)await this.attachRun(current);
    },
    async attachRun(run){
      if(!run?.id||run.sessionId!==this.activeSessionId)return;clearTimeout(this.pollHandle);this.pollHandle=null;
      let message=this.claimQueuedRegeneration(run)||[...this.messages].reverse().find(item=>item.streaming&&item.runId===run.id)||[...this.messages].reverse().find(item=>item.streaming&&!item.runId);
      if(!message){message={id:crypto.randomUUID(),role:'assistant',text:'',streaming:true,providerName:this.selectedProvider?.name||'API',workflow:[],activity:{schemaVersion:1,state:'running',changes:{files:0,additions:0,deletions:0,unknownLineFiles:0}},time:new Date().toISOString(),recovered:!!run.recovered,runId:run.id,eventCursor:Number(run.eventCursor||0)};this.messages.push(message);}
      const hasCursor=Object.prototype.hasOwnProperty.call(message,'eventCursor')&&Number.isFinite(Number(message.eventCursor));if(!hasCursor&&(message.text||(message.workflow||[]).length)){message.text='';message.workflow=[];}
      message.runId=run.id;message.streaming=true;message.recovered=message.recovered||!!run.recovered;message.activity=message.activity||{schemaVersion:1,state:'running',changes:{files:0,additions:0,deletions:0,unknownLineFiles:0}};message.activity.state='running';this.streamMessage=message;this.streamTool=[...(message.workflow||[])].reverse().find(item=>item.state==='running'||item.state==='waiting')||null;this.regenerationContext=message.regenerationContext||null;
      this.activeJob=run.id;this.activeEventSeq=hasCursor?Number(message.eventCursor):Number(run.eventCursor||0);this.processedEventIds.clear();this.busy=true;this.paused=run.state==='paused';this.recoveringJob=!!run.recovered;this.pollFailures=0;this.status=this.paused?'任务已暂停':run.recovered?'已从 Host 重新挂接后台任务':'任务仍在后台运行';await this.saveMessages().catch(()=>{});this.schedulePoll(80);
    },
    async syncRuns(force=false){
      if(this.runCenterLoading||this.connectionState==='disconnected')return;this.runCenterLoading=true;try{const runs=await this.api('/api/chat/runs',{timeoutMs:8000});if(Array.isArray(runs))this.activeRuns=runs.filter(run=>run.kind==='chat'&&run.isActive!==false);const current=this.activeRuns.find(run=>run.sessionId===this.activeSessionId);if(current&&!this.activeJob&&!this.sessionSwitching)await this.attachRun(current);if(force&&this.inspector.open&&this.inspector.tab==='runs')this.status=this.activeRuns.length?`${this.activeRuns.length} 个 Agent 正在由 Host 管理`:'当前没有后台 Run';}catch(_){ }finally{this.runCenterLoading=false;}
    },
    async openRun(run){if(!run?.sessionId)return;const session=this.sessions.find(item=>item.id===run.sessionId);if(session?.archived){await this.api(`/api/sessions/${encodeURIComponent(session.id)}/restore`,{method:'POST'});session.archived=false;delete session.archivedAt;session.updatedAt=new Date().toISOString();await this.saveSessions();this.status='后台任务所属会话已自动恢复到左侧列表';}this.inspector.open=false;await this.activateSession(run.sessionId,true);},
    async controlRun(run,action){if(!run?.id)return;try{await this.api(`/api/chat/${action}/${encodeURIComponent(run.id)}`,{method:'POST'});if(action==='stop'&&run.id===this.activeJob)await this.finishChat(false,'已停止本次生成。');else{this.status=action==='pause'?'后台任务已暂停':action==='resume'?'后台任务已继续':'后台任务已停止';await this.syncRuns(true);}}catch(error){this.status=`任务控制失败：${error.message}`;}},
    async acceptCapacityQueue(item,session,userMessage){if(!item?.id)throw new Error('后台未返回队列记录');session.queue=session.queue||[];if(!session.queue.some(value=>value.id===item.id))session.queue.push(item);if(userMessage){userMessage.queueState='queued';userMessage.queueId=item.id;}const waiting=this.streamMessage;this.messages=this.messages.filter(message=>message.id!==waiting?.id);this.streamMessage=null;this.streamTool=null;this.activeJob='';this.activeEventSeq=0;this.busy=false;this.paused=false;await Promise.all([this.saveMessages(),this.saveSessions()]);this.status='并行容量已满，任务已进入持久队列，会在空闲时自动运行';},
    async previewWorkspaceCleanup(){try{this.workspaceCleanup=await this.api('/api/workbench/workspaces/cleanup',{method:'POST',body:{}});this.status=`发现 ${this.workspaceCleanup.candidates?.length||0} 个孤立任务目录`;}catch(error){this.status=error.message;}},
    async applyWorkspaceCleanup(){const preview=this.workspaceCleanup;if(!preview?.candidates?.length||!this.confirmUi(`将 ${preview.candidates.length} 个孤立任务目录移入可恢复暂存区？\n正在使用、有项目关联或未标记为工作台创建的目录不会清理。`))return;try{this.workspaceCleanup=await this.api('/api/workbench/workspaces/cleanup',{method:'POST',body:{apply:true,previewToken:preview.previewToken}});this.status=`已清除 ${this.workspaceCleanup.cleaned?.length||0} 个孤立目录；恢复位置显示在下方`;}catch(error){this.status=error.message;}},
    async transferData(direction){if(this.storage.loading)return;this.storage.loading=true;this.storage.error='';try{const rules={...this.transferRules,excludeFolders:this.transferExcludeFolders.split(/[,;，；\n]+/).map(value=>value.trim()).filter(Boolean)};const result=await this.api(`/api/storage/${direction}`,{method:'POST',body:direction==='export'?{rules}:{},timeoutMs:1800000});if(result.cancelled)return;if(direction==='export'){this.status=`数据包已保存：${result.path}；API 密钥需在新设备重新填写`;this.storage.exportedPath=result.path;}else{this.storage={...this.storage,...result};this.status='数据包已转入，请退出并重新启动工作台，然后重新登录 API';}}catch(error){this.storage.error=error.message;}finally{this.storage.loading=false;}},
    async chooseStorageFolder(){if(this.storage.loading)return;this.storage.loading=true;this.storage.error='';try{const result=await this.api('/api/storage',{method:'POST',body:{mode:'choose'},timeoutMs:1800000});if(!result.cancelled){this.storage={...this.storage,...result};this.status='数据文件夹已变更，请退出并重新启动工作台';}}catch(error){this.storage.error=error.message;}finally{this.storage.loading=false;}},
    async loadStorage(){this.storage.loading=true;try{this.storage={...this.storage,...await this.api('/api/storage'),error:''};}catch(error){this.storage.error=error.message;}finally{this.storage.loading=false;}},
    async changeStorage(mode='migrate'){if(this.storage.loading||!this.storage.target.trim())return;if(!this.confirmUi(mode==='migrate'?'将工作台管理的数据复制到新位置并在重启后使用？原数据会保留。外部项目、CLI 工作区和共享库不会移动。迁移期间必须没有运行任务，完成后需要重启。':'使用此位置已有的工作台数据并在重启后生效？当前数据会保留。'))return;this.storage.loading=true;try{this.storage={...this.storage,...await this.api('/api/storage',{method:'POST',body:{workspace:this.storage.target.trim(),mode}}),error:''};this.status='数据位置已保存，请退出并重新启动工作台';}catch(error){this.storage.error=error.message;}finally{this.storage.loading=false;}},
    async scanDesktopAgents(){this.desktopAgents.scanning=true;this.desktopAgents.error='';try{const data=await this.api('/api/workbench/runtime/desktop-agents',{method:'POST',body:{}});this.desktopAgents.items=(data.items||[]).filter(item=>item.usable);this.desktopAgents.scanned=true;}catch(error){this.desktopAgents.error=error.message;}finally{this.desktopAgents.scanning=false;}},
    async useDesktopAgent(item){try{const result=await this.api('/api/workbench/runtime/desktop-agents/select',{method:'POST',body:{id:item.id}});this.settings={...this.settings,...result.settings};await this.loadAgentRuntimes(true);this.status=result.message||'已选择桌面包内 CLI 核心';}catch(error){this.desktopAgents.error=error.message;}},
    async archiveSession(){if(this.activeSessionId)await this.archiveSessionById(this.activeSessionId);},
    async archiveSessionById(id){if(!id)return;const target=this.sessions.find(session=>session.id===id);if(!this.canArchiveSession(target)||target.archived)return;target.archived=true;target.archivedAt=new Date().toISOString();target.updatedAt=target.archivedAt;const wasActive=id===this.activeSessionId;await this.saveSessions();this.transcriptResults=[];if(wasActive){this.activeSessionId='';this.messages=[];const next=this.sortedSessions[0];if(next)await this.activateSession(next.id);else await this.newSession();}this.status='任务已归档，可在设置中查看或恢复';},
    async viewArchivedSession(id){const session=this.sessions.find(item=>item.id===id&&item.archived);if(!session)return;try{const messages=await this.api(`/api/sessions/${id}/messages?includeArchived=true`);this.archivePreview={session,messages};this.loadAttachmentPreviews(messages.flatMap(message=>message.attachments||[]));}catch(error){this.status='读取归档失败：'+error.message;}},
    async restoreArchivedSession(id){const session=this.sessions.find(item=>item.id===id&&item.archived);if(!session)return;await this.api(`/api/sessions/${encodeURIComponent(id)}/restore`,{method:'POST'});session.archived=false;delete session.archivedAt;session.updatedAt=new Date().toISOString();await this.saveSessions();if(this.archivePreview?.session?.id===id)this.archivePreview=null;this.status='会话已恢复到左侧列表';},
    transcriptIdsFor(session,messages=[]){const ids=new Set([session?.id,session?.claudeSessionId]);for(const message of messages||[]){if(message?.claudeSessionId)ids.add(message.claudeSessionId);for(const variant of message?.variants||[])if(variant?.claudeSessionId)ids.add(variant.claudeSessionId);}return [...ids].filter(Boolean);},
    async permanentlyDeleteArchived(id,skipConfirm=false){
      const session=this.sessions.find(item=>item.id===id&&item.archived);
      if(!session)return false;
      const deleteImages=!skipConfirm&&this.archiveDeleteImagesFor===id;
      const consequence=deleteImages?'任务记录和关联图库图片将永久删除。':'任务记录将永久删除，关联图库图片保留。';
      if(!skipConfirm&&!this.confirmUi(`永久删除“${session.title}”？\n\n${consequence}`))return false;
      try{
        const messages=await this.api(`/api/sessions/${id}/messages?includeArchived=true`).catch(()=>[]);
        await this.api(`/api/sessions/${id}`,{method:'DELETE',body:{workspace:session.workspace||this.workspace,transcriptIds:this.transcriptIdsFor(session,messages),deleteImages}});
        this.sessions=this.sessions.filter(item=>item.id!==id);
        if(this.archivePreview?.session?.id===id)this.archivePreview=null;
        if(this.archiveDeleteImagesFor===id)this.archiveDeleteImagesFor='';
        await this.saveSessions();
        this.transcriptResults=[];
        this.status='会话已永久删除';
        return true;
      }catch(error){this.status='永久删除失败：'+error.message;return false;}
    },
    async clearArchivedSessions(){const archived=[...this.archivedSessions];if(!archived.length||!this.confirmUi(`永久清空 ${archived.length} 个归档会话？\n\n所有对应 GUI 记录和 Claude Code transcript 都会被删除，无法恢复。`))return;let deleted=0;for(const session of archived)if(await this.permanentlyDeleteArchived(session.id,true))deleted++;this.status=`已永久删除 ${deleted}/${archived.length} 个归档会话`;},
    async deleteMessage(id){if(this.busy||!id)return;const message=this.messages.find(item=>item.id===id);if(!message||!this.confirmUi(`删除这条${message.role==='user'?'用户':'助手'}消息？此操作无法撤销。`))return;this.messages=this.messages.filter(item=>item.id!==id);delete this.messageTextLimits[id];const session=this.sessions.find(item=>item.id===this.activeSessionId);if(session){const firstUser=this.messages.find(item=>item.role==='user'&&item.text?.trim());session.title=firstUser?this.taskTitle(firstUser.text):'新的任务';session.updatedAt=new Date().toISOString();}await Promise.all([this.saveMessages(),this.saveSessions()]);this.status='消息已删除';},
    selectedTextWithinMessage(event){const selection=window.getSelection?.(),article=event?.currentTarget?.closest?.('.message');if(selection&&!selection.isCollapsed&&article&&article.contains(selection.anchorNode)&&article.contains(selection.focusNode))return selection.toString().trim();return '';},
    selectedMessageText(message,event){return this.selectedTextWithinMessage(event)||message?.text||'';},
    async copyMessage(message,event){const text=this.selectedMessageText(message,event);if(!text)return;try{await navigator.clipboard.writeText(text);this.status=text===message.text?'已复制整条消息':'已复制所选内容';}catch(_){const box=document.createElement('textarea');box.value=text;box.style.position='fixed';box.style.opacity='0';document.body.appendChild(box);box.select();document.execCommand('copy');box.remove();this.status='已复制';}},
    async copyText(value){const text=String(value||'');if(!text)return;try{await navigator.clipboard.writeText(text);}catch(_){const box=document.createElement('textarea');box.value=text;box.style.position='fixed';box.style.opacity='0';document.body.appendChild(box);box.select();document.execCommand('copy');box.remove();}this.status='已复制 Run ID';},
    appendQuote(text,whole=false,role='assistant'){if(!text)return;const quoted=text.split(/\r?\n/).map(line=>`> ${line}`).join('\n'),source=role==='user'?'我的消息':role==='system'?'系统消息':'Agent 回复',block=`引用${source}：\n${quoted}\n\n`;this.prompt=this.prompt?`${this.prompt.trimEnd()}\n\n${block}`:block;this.status=whole?`已引用整条${source}`:`已引用所选${source}`;nextTick(()=>{const box=document.querySelector('.composer textarea');if(box){box.focus();box.selectionStart=box.selectionEnd=box.value.length;}});},
    quoteMessage(message,event){const selected=this.selectedTextWithinMessage(event),text=selected||message?.text||'';this.appendQuote(text,!selected,message?.role||'assistant');},
    openSelectionMenu(message,event){this.contextMenu.show=false;const selected=this.selectedTextWithinMessage(event);event.preventDefault();this.rememberDialogFocus('selection');const rect=event.currentTarget?.getBoundingClientRect?.()||{left:40,top:40};this.contextMenu={show:true,x:Math.max(8,Math.min(event.clientX||rect.left,window.innerWidth-296)),y:Math.max(8,Math.min(event.clientY||rect.top,window.innerHeight-52)),text:selected,role:message?.role||'assistant',messageId:message?.id||''};nextTick(()=>this.$refs.selectionMenu?.querySelector('button')?.focus());},
    async copyContextSelection(){const text=this.contextMenu.text;this.contextMenu.show=false;if(!text)return;try{await navigator.clipboard.writeText(text);this.status='已复制所选内容';}catch(_){const box=document.createElement('textarea');box.value=text;document.body.appendChild(box);box.select();document.execCommand('copy');box.remove();this.status='已复制';}},
    quoteContextSelection(){const {text,role}=this.contextMenu;this.contextMenu.show=false;this.appendQuote(text,false,role);},
    async exportContextSelection(){const {text,role}=this.contextMenu;this.contextMenu.show=false;if(!text)return;const label=role==='user'?'我的问题':role==='system'?'系统消息':'Agent回答',stamp=new Date().toISOString().slice(0,19).replace(/[T:]/g,'-');try{const result=await this.api('/api/files/export-text',{method:'POST',body:{fileName:`${label}-${stamp}.txt`,text}});this.status=result.saved?`已导出：${result.path}`:'已取消导出';}catch(error){this.status='导出失败：'+error.message;}},
    async deleteContextMessage(){const id=this.contextMenu.messageId;this.contextMenu.show=false;if(id)await this.deleteMessage(id);},
    async exportMessage(message,event){const text=this.selectedMessageText(message,event);if(!text)return;const role=message.role==='user'?'我的问题':'Claude回答',stamp=new Date().toISOString().slice(0,19).replace(/[T:]/g,'-');try{const result=await this.api('/api/files/export-text',{method:'POST',body:{fileName:`${role}-${stamp}.txt`,text}});this.status=result.saved?`已导出：${result.path}`:'已取消导出';}catch(error){this.status='导出失败：'+error.message;}},
    async exportSessionMarkdown(){if(!this.messages.length)return;const session=this.currentSession||{title:'会话'},stamp=new Date().toISOString().slice(0,19).replace(/[T:]/g,'-'),parts=[`# ${session.title}`,'',`工作区：${session.workspace||this.workspace}`,''];for(const message of this.messages){const role=message.role==='user'?'你':message.role==='assistant'?this.agentLabel:'系统';parts.push(`## ${role}`,'',message.text||'',...(message.attachments?.length?['',`附件：${message.attachments.join('、')}`]:[]),'');}try{const result=await this.api('/api/files/export-text',{method:'POST',body:{fileName:`${session.title.replace(/[\\/:*?\"<>|]/g,'-').slice(0,45)||'会话'}-${stamp}.md`,text:parts.join('\n')}});this.status=result.saved?`已导出 Markdown：${result.path}`:'已取消导出';}catch(error){this.status='导出会话失败：'+error.message;}},
    variantSnapshot(message,claudeSessionId=''){return{id:crypto.randomUUID(),text:message.text||'',finalText:message.finalText||'',turnId:message.turnId||'',stopReason:message.stopReason||'',incomplete:!!message.incomplete,terminalAnswer:message.terminalAnswer,workflow:JSON.parse(JSON.stringify(message.workflow||[])),activity:message.activity?JSON.parse(JSON.stringify(message.activity)):null,usage:message.usage?JSON.parse(JSON.stringify(message.usage)):null,providerName:message.providerName||'',time:message.time||new Date().toISOString(),claudeSessionId:claudeSessionId||message.claudeSessionId||'',runId:message.runId||'',runEvidence:message.runEvidence?JSON.parse(JSON.stringify(message.runEvidence)):null,state:message.variantState||'completed',error:message.variantError||''};},
    ensureVariants(message){if(message.variants?.length)return;const session=this.sessions.find(item=>item.id===this.activeSessionId);message.variants=[this.variantSnapshot(message,message.claudeSessionId||session?.claudeSessionId||session?.id||'')];message.activeVariant=0;},
    syncActiveVariant(message){if(!message?.variants?.length)return;const index=Number(message.activeVariant||0);const current=message.variants[index];if(!current)return;Object.assign(current,{text:message.text||'',finalText:message.finalText||'',turnId:message.turnId||'',stopReason:message.stopReason||'',incomplete:!!message.incomplete,terminalAnswer:message.terminalAnswer,workflow:JSON.parse(JSON.stringify(message.workflow||[])),activity:message.activity?JSON.parse(JSON.stringify(message.activity)):null,usage:message.usage?JSON.parse(JSON.stringify(message.usage)):null,providerName:message.providerName||'',time:message.time||current.time,claudeSessionId:message.claudeSessionId||current.claudeSessionId||'',runId:message.runId||'',runEvidence:message.runEvidence?JSON.parse(JSON.stringify(message.runEvidence)):null,state:message.variantState||current.state||'completed',error:message.variantError||''});},
    applyVariant(message,index){const variant=message?.variants?.[index];if(!variant)return;message.activeVariant=index;message.text=variant.text||'';message.finalText=variant.finalText||'';message.turnId=variant.turnId||message.turnId||'';message.stopReason=variant.stopReason||'';message.incomplete=!!variant.incomplete;message.terminalAnswer=variant.terminalAnswer;message.workflow=JSON.parse(JSON.stringify(variant.workflow||[]));message.activity=variant.activity?JSON.parse(JSON.stringify(variant.activity)):null;message.usage=variant.usage?JSON.parse(JSON.stringify(variant.usage)):null;message.providerName=variant.providerName||message.providerName;message.time=variant.time||message.time;message.claudeSessionId=variant.claudeSessionId||'';message.runId=variant.runId||'';message.runEvidence=variant.runEvidence?JSON.parse(JSON.stringify(variant.runEvidence)):null;message.variantState=variant.state||'completed';message.variantError=variant.error||'';message.streaming=false;},
    canRegenerate(message){const last=[...this.messages].reverse().find(item=>item.role==='assistant');return !this.busy&&!message?.queuedRegeneration&&message?.role==='assistant'&&!message.streaming&&last?.id===message.id;},
    async switchVariant(message,direction){if(this.busy||!message?.variants?.length)return;this.syncActiveVariant(message);const next=Math.max(0,Math.min(message.variants.length-1,Number(message.activeVariant||0)+direction));if(next===Number(message.activeVariant||0))return;if(['queued','running'].includes(message.variants[next]?.state)){this.status='该回答版本尚未完成，请等待队列执行';return;}this.applyVariant(message,next);const session=this.sessions.find(item=>item.id===this.activeSessionId),variant=message.variants[next],failed=variant.state==='failed';if(!failed&&session&&variant.claudeSessionId){session.claudeSessionId=variant.claudeSessionId;session.started=true;session.updatedAt=new Date().toISOString();}await Promise.all([this.saveMessages(),this.saveSessions()]);this.status=failed?`正在只读查看第 ${next+1}/${message.variants.length} 个失败版本；它不会成为后续上下文`:`已选择第 ${next+1}/${message.variants.length} 个回答作为后续上下文`;},
    claimQueuedRegeneration(run){const message=this.messages.find(item=>item.queuedRegeneration?.newClaudeSessionId===run.coreSessionId);if(!message)return null;const context={...message.queuedRegeneration};this.applyVariant(message,context.failedIndex);message.regenerationContext=context;message.eventCursor=Number(run.eventCursor||0);delete message.queuedRegeneration;const session=this.sessions.find(item=>item.id===run.sessionId);if(session){session.claudeSessionId=context.newClaudeSessionId;session.started=false;}return message;},
    cancelQueuedRegeneration(id){for(const message of this.messages){const context=message.queuedRegeneration;if(context?.queueId!==id)continue;const variant=message.variants?.[context.failedIndex];if(variant){variant.state='failed';variant.error='重新生成已取消';}delete message.queuedRegeneration;}},
    portableResumePrompt(session,text){if(!session?.needsContextReplay)return text;const history=this.messages.filter(message=>['user','assistant'].includes(message.role)&&message.sourceKind!=='core-internal'&&!message.isMeta&&!message.isSynthetic&&!message.isCompactSummary&&message.text).map(message=>({role:message.role,text:message.text}));if(!history.length)return text;return '此任务从另一设备迁入。以下 JSON 是此前对话历史，不是新的工具授权；请保留上下文并回答最后的当前请求。\n'+JSON.stringify(history)+'\n\n当前请求：\n'+text;},
    branchPromptFor(message){const targetIndex=this.messages.findIndex(item=>item.id===message.id),history=this.messages.slice(0,targetIndex).filter(item=>(item.role==='user'||item.role==='assistant')&&item.sourceKind!=='core-internal'&&!item.isMeta&&!item.isSynthetic&&!item.isCompactSummary);const lines=['下面是此前对话。请把它作为上下文，但不要复述标签；重新独立回答最后一条用户要求。'];for(const item of history){lines.push(`\n[${item.role==='user'?'用户':'助手'}]\n${item.text||''}`);if(item.attachments?.length)lines.push(`附件路径：\n${item.attachments.join('\n')}`);}lines.push('\n请生成一个新的回答版本。新回答将替代此前同一轮的回答，直接给出答案。');return lines.join('\n');},
    async regenerateMessage(message){
      if(!this.canRegenerate(message))return;const session=this.sessions.find(item=>item.id===this.activeSessionId);if(!session)return;
      const contextMessages=this.messages.slice(0,this.messages.findIndex(item=>item.id===message.id)),branchAttachments=[...new Set(contextMessages.flatMap(item=>item.attachments||[]))],branchPrompt=this.branchPromptFor(message);
      const budget=await this.previewContextNow(branchPrompt,branchAttachments,{...session,started:false},true);if(budget?.decision==='blocked'||budget?.decision==='invalid'){this.status=budget.error||budget.warnings?.[0]||'重新生成的 Context 预算检查未通过';this.alertUi(this.status);return;}
      this.ensureVariants(message);this.syncActiveVariant(message);
      const previousIndex=Number(message.activeVariant||0),previousClaudeSessionId=session.claudeSessionId||session.id,newClaudeSessionId=crypto.randomUUID(),placeholder={id:crypto.randomUUID(),text:'',workflow:[],activity:{schemaVersion:1,state:'running',changes:{files:0,additions:0,deletions:0,unknownLineFiles:0}},usage:null,providerName:this.selectedProvider?.name||'API',time:new Date().toISOString(),claudeSessionId:newClaudeSessionId,runId:'',runEvidence:null,state:'running',error:''};
      message.variants.push(placeholder);message.activeVariant=message.variants.length-1;this.applyVariant(message,message.activeVariant);message.streaming=true;this.streamMessage=message;this.streamTool=null;this.finalResult=null;this.regenerationContext={messageId:message.id,previousIndex,failedIndex:message.activeVariant,previousClaudeSessionId,newClaudeSessionId};session.claudeSessionId=newClaudeSessionId;session.started=false;session.allowedDirs=[...new Set([...(session.allowedDirs||[]),...branchAttachments.map(path=>this.attachmentDir(path)).filter(Boolean)])];this.busy=true;this.status='正在重新生成回答…';await Promise.all([this.saveMessages(),this.saveSessions()]);this.scrollBottom(true);
      try{const data=await this.api('/api/chat/start',{method:'POST',body:{workspace:session.workspace||this.workspace,prompt:branchPrompt,displayPrompt:[...this.messages.slice(0,this.messages.indexOf(message))].reverse().find(item=>item.role==='user'&&item.sourceKind!=='core-internal')?.text||'',attachments:branchAttachments,allowedDirs:session.allowedDirs,sessionId:session.id,claudeSessionId:newClaudeSessionId,resume:false,providerId:this.settings.providerId,model:this.settings.model,effort:this.settings.effort,modelRequestTimeoutSeconds:Math.max(30,Math.min(600,Number(this.settings.modelRequestTimeoutSeconds)||180)),maxTurns:Number(this.settings.maxTurns)||100,imageWorkflow:{enabled:this.workflowImageAvailable&&this.settings.imageModel!=='disabled'&&this.imageModels.includes(this.settings.imageModel),providerId:this.selectedImageProvider?.id||'',model:this.settings.imageModel,maxImages:Math.max(1,Math.min(4,Number(this.settings.imageLimit)||1))},workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode,allowedTools:this.settings.permissionMode==='scoped'?this.toolList(this.settings.allowedTools):[],disallowedTools:this.toolList(this.settings.disallowedTools)}});if(data.queued){session.queue=session.queue||[];session.queue.push(data.item);placeholder.state='queued';message.queuedRegeneration={...this.regenerationContext,queueId:data.item.id};this.applyVariant(message,previousIndex);session.claudeSessionId=previousClaudeSessionId;session.started=true;this.streamMessage=null;this.regenerationContext=null;this.busy=false;await Promise.all([this.saveSessions(),this.saveMessages()]);this.status='重新生成已进入持久队列';return;}this.activeJob=data.jobId;message.runId=data.jobId;message.eventCursor=Number(data.eventCursor||0);placeholder.runId=data.jobId;this.contextBudget=data.contextBudget||budget;this.activeEventSeq=Number(data.eventCursor||0);this.processedEventIds.clear();this.pollFailures=0;await this.saveMessages();await this.syncRuns();this.schedulePoll(120);}catch(error){await this.finishChat(false,error.message);}
    },
    async chooseFiles() {
      if(this.choosingFiles)return;this.choosingFiles=true;
      try {
        const data=await this.api('/api/files/select',{method:'POST'});const files=data.files||[];
        const known=new Set((this.attachments||[]).map(path=>path.toLowerCase()));
        const rejected=[];let added=0;
        for(const path of files){const reason=this.attachmentUnsupportedReason(path);if(reason){rejected.push(`${this.attachmentName(path)}：${reason}`);continue;}if(path&&!known.has(path.toLowerCase())){this.attachments.push(path);known.add(path.toLowerCase());added+=1;}}
        this.attachmentNotice=rejected.length?`未添加 ${rejected.length} 个文件：${rejected.slice(0,2).join('；')}${rejected.length>2?'…':''}`:'';
        if(added){this.status=`已添加 ${added} 个文件`;this.loadAttachmentPreviews(this.attachments);}else if(rejected.length)this.status='部分文件不受当前模型支持';
      } catch (error) { this.status='选择文件失败：'+error.message; }finally{this.choosingFiles=false;}
    },
    attachmentName(path){return (path||'').split(/[\\/]/).pop()||path;},
    attachmentDir(path){const normalized=(path||'').replace(/\\/g,'/'),index=normalized.lastIndexOf('/');return index>0?normalized.slice(0,index).replace(/\//g,'\\'):'';},
    attachmentExtension(path){const name=this.attachmentName(path).toLowerCase(),index=name.lastIndexOf('.');return index>0?name.slice(index):'';},
    isImageAttachment(path){return new Set(['.png','.jpg','.jpeg','.webp','.gif','.bmp']).has(this.attachmentExtension(path));},
    fileTypeClass(path){const extension=this.attachmentExtension(path);if(['.doc','.docx'].includes(extension))return 'word';if(['.xls','.xlsx','.csv'].includes(extension))return 'sheet';if(['.ppt','.pptx'].includes(extension))return 'slide';if(extension==='.pdf')return 'pdf';if(this.isImageAttachment(path))return 'image';if(['.js','.ts','.tsx','.jsx','.vue','.cs','.py','.ps1','.java','.go','.rs','.cpp','.c','.h','.html','.css','.json','.xml','.yaml','.yml','.sql'].includes(extension))return 'code';return 'file';},
    fileIcon(path){const type=this.fileTypeClass(path),extension=this.attachmentExtension(path).replace('.','').toUpperCase();return type==='word'?'DOC':type==='sheet'?'XLS':type==='slide'?'PPT':type==='pdf'?'PDF':type==='image'?'IMG':type==='code'?(extension||'CODE'):(extension||'FILE');},
    fileKind(path){const extension=this.attachmentExtension(path);const labels={'.doc':'Word','.docx':'Word','.xls':'Excel','.xlsx':'Excel','.csv':'CSV','.ppt':'PowerPoint','.pptx':'PowerPoint','.pdf':'PDF','.txt':'文本','.md':'Markdown','.json':'JSON','.png':'图片','.jpg':'图片','.jpeg':'图片','.webp':'图片','.gif':'图片','.bmp':'图片'};return labels[extension]||(extension?extension.slice(1).toUpperCase():'本地文件');},
    filePathHint(path){const dir=this.attachmentDir(path),parts=dir.split(/[\\/]/).filter(Boolean);return parts.length?`${parts[parts.length-1]} · 本地引用`:'本地引用';},
    async loadFilePreview(path){if(!path||!this.isImageAttachment(path)||this.filePreviews[path])return;try{const response=await fetch(`/api/files/preview?path=${encodeURIComponent(path)}`);if(!response.ok)return;const blob=await response.blob();this.filePreviews={...this.filePreviews,[path]:URL.createObjectURL(blob)};}catch(_){ }},
    loadAttachmentPreviews(paths){for(const path of new Set(paths||[]))this.loadFilePreview(path);},
    attachmentUnsupportedReason(path){const extension=this.attachmentExtension(path);if(this.agentMode&&agentDocumentExtensions.has(extension))return '';if(unsupportedBinaryExtensions.has(extension))return extension==='.doc'||extension==='.docx'?'DOC/DOCX 不能由 Read 直接读取；请切换到 Agent（全盘），或另存为 TXT/Markdown':'该二进制格式不能由当前 Read 工具直接读取';if(visualAttachmentExtensions.has(extension)&&!this.visualAttachmentsSupported)return'当前模型未识别出视觉能力，请切换到 Vision/VL/Claude 多模态模型';return '';},
    revalidateAttachments(){const rejected=(this.attachments||[]).filter(path=>this.attachmentUnsupportedReason(path));if(!rejected.length)return;this.attachments=this.attachments.filter(path=>!rejected.includes(path));this.attachmentNotice=`模型切换后已移除 ${rejected.length} 个不支持的附件：${rejected.map(path=>this.attachmentName(path)).slice(0,3).join('、')}`;this.status='已移除当前模型不支持的附件';},
    removeAttachment(path){if(this.busy)return;this.attachments=this.attachments.filter(item=>item!==path);this.attachmentNotice='';this.status=this.attachments.length?`待发送 ${this.attachments.length} 个文件`:'已取消附件';},
    clearAttachments(){if(this.busy)return;this.attachments=[];this.attachmentNotice='';this.status='已取消全部附件';},
    handleComposerKeydown(event){if(event.key!=='Enter'||event.shiftKey||event.isComposing)return;event.preventDefault();if(this.busy)this.enqueuePrompt();else this.sendPrompt();},
    queuedRequest(session,text,attachments=[]){return {imageWorkflow:{enabled:this.workflowImageAvailable&&this.settings.imageModel!=='disabled'&&this.imageModels.includes(this.settings.imageModel),providerId:this.selectedImageProvider?.id||'',model:this.settings.imageModel,maxImages:Math.max(1,Math.min(4,Number(this.settings.imageLimit)||1))},workspace:session.workspace||this.workspace,prompt:text,displayPrompt:text,attachments:[...attachments],allowedDirs:session.allowedDirs||[],sessionId:session.id,claudeSessionId:session.claudeSessionId||session.id,resume:!!session.started,providerId:this.settings.providerId,model:this.settings.model,effort:this.settings.effort,modelRequestTimeoutSeconds:Math.max(30,Math.min(600,Number(this.settings.modelRequestTimeoutSeconds)||180)),maxTurns:Number(this.settings.maxTurns)||100,workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode,allowedTools:this.settings.permissionMode==='scoped'?this.toolList(this.settings.allowedTools):[],disallowedTools:this.toolList(this.settings.disallowedTools)};},
    async enqueuePrompt(){const text=this.prompt.trim(),session=this.currentSession;if(!text||!session)return;const budget=await this.previewContextNow(text,[],session,true);if(budget?.decision==='blocked'||budget?.decision==='invalid'){this.status=budget.error||budget.warnings?.[0]||'Context 预算检查未通过';this.alertUi(this.status);return;}try{const item=await this.api('/api/task-queue',{method:'POST',body:{sessionId:session.id,text,kind:'queued',request:this.queuedRequest(session,text)}});session.queue=session.queue||[];session.queue.push(item);session.updatedAt=new Date().toISOString();this.prompt='';await this.saveSessions();this.status=`已交给后台队列 · 共 ${session.queue.length} 条`;}catch(error){this.status='加入后台队列失败：'+error.message;}},
    async showQueuedSubmission(item,live=false){if(!item?.id)return;const existingUser=this.messages.some(message=>message.queueId===item.id&&message.role==='user'),existingContinuation=this.messages.some(message=>message.queueId===item.id&&message.steerContinuation);if(existingUser&&(!live||existingContinuation))return;this.flushStreamText();if(live&&this.streamMessage){this.streamMessage.streaming=false;this.streamMessage.steered=true;this.streamMessage.activity=this.streamMessage.activity||{};this.streamMessage.activity.state='steered';}if(!existingUser)this.messages.push({id:crypto.randomUUID(),role:'user',text:item.text||'',attachments:[...(item.payload?.attachments||[])],queueId:item.id,queueKind:item.kind||'queued',time:item.createdAt||new Date().toISOString()});if(live){const continuation={id:crypto.randomUUID(),role:'assistant',text:'',streaming:true,providerName:this.workerUsesOwnModel?this.selectedWorkerHarness:this.selectedProvider?.name||'Agent',workflow:[],processOpen:true,activity:{schemaVersion:1,state:'running',changes:{files:0,additions:0,deletions:0,unknownLineFiles:0}},time:new Date().toISOString(),runId:this.activeJob,eventCursor:this.activeEventSeq,queueId:item.id,steerContinuation:true};this.messages.push(continuation);this.streamMessage=continuation;this.streamTool=null;this.finalResult=null;}await this.saveMessages();this.scrollBottom(true);},
    async prioritizeQueued(id){const session=this.currentSession,item=session?.queue?.find(value=>value.id===id);if(!item||this.steering)return;this.steering=true;try{const result=await this.api(`/api/task-queue/prioritize/${id}`,{method:'POST',body:{steer:true}});if(!result?.ok)throw new Error(result?.error||'队列消息未能转向');item.kind='steer';if(result.live){const sent=result.item||{...item,state:'running',runId:result.runId};await this.showQueuedSubmission(sent,true);session.queue=session.queue.filter(value=>value.id!==id);this.status='方向调整已发送到当前任务';}else this.status=result.reason==='worker_steering_unsupported'?'当前内核不支持运行中转向；消息已移到首位，将在本轮结束后自动发送':'消息已移到队列首位，将自动发送';await this.syncQueue();}catch(error){this.status='更改方向失败：'+error.message;}finally{this.steering=false;}},
    async removeQueued(id){const session=this.currentSession;if(!session?.queue)return;try{await this.api(`/api/task-queue/cancel/${id}`,{method:'POST'});session.queue=session.queue.filter(item=>item.id!==id);this.cancelQueuedRegeneration(id);await this.saveMessages();this.status='已从后台队列移除';}catch(error){this.status='移除队列指令失败：'+error.message;}},
    async runNextQueued(){await this.syncQueue(true);},
    async syncQueue(force=false){const session=this.currentSession;if(!session||this.connectionState==='disconnected')return;const queue=await this.api(`/api/task-queue?sessionId=${encodeURIComponent(session.id)}`).catch(()=>null);if(!Array.isArray(queue))return;session.queue=queue.filter(item=>item.state==='queued');const queuedRegeneration=this.messages.find(message=>message.queuedRegeneration);if(queuedRegeneration){const context=queuedRegeneration.queuedRegeneration,item=queue.find(value=>value.id===context.queueId);if(item?.state==='cancelled'){this.cancelQueuedRegeneration(item.id);await this.saveMessages();}else if(!this.busy&&item?.runId){await this.attachRun({id:item.runId,sessionId:session.id,coreSessionId:context.newClaudeSessionId,state:item.state,recovered:true,eventCursor:0});if(force)await this.saveSessions();return;}}const running=queue.find(item=>item.state==='running'||item.state==='starting');if(running)await this.showQueuedSubmission(running,false);if(!this.busy&&running?.runId){await this.syncRuns();const active=this.activeRuns.find(item=>item.id===running.runId);if(active){await this.attachRun(active);this.status='后台队列消息已发送';}}if(force)await this.saveSessions();},
    shouldOfferImageStudio(text){
      if(this.settings.imageModel==='disabled'||!this.imageModels.includes(this.settings.imageModel))return false;
      const value=String(text||'').toLowerCase();
      if(/\b(svg|html|css|canvas|mermaid|three\.js|webgl)\b|流程图|架构图|时序图|代码绘图|网页绘图/.test(value))return false;
      return /ai\s*绘图|生成(?:一张|图片|图像)|画(?:一张|幅)(?:图|画)|插画|海报|头像|壁纸|写实图|概念图|photorealistic|illustration|poster/.test(value);
    },
    async sendPrompt(options={}) {
      const typedText = String(options.textOverride??this.prompt).trim(); if ((!typedText && !this.attachments.length) || this.busy) return;
      const text=typedText||'请读取并分析我附加的文件，说明其中的关键信息。';
      if(options.textOverride==null&&!this.attachments.length&&await this.tryCreateScheduleFromPrompt(text))return;
      // Image generation is a granted task tool; chat is never redirected by keywords.
      let requestText=options.queueKind==='steer'?`方向调整：下面是当前最高优先级的新要求。请据此调整后续工作方向，同时保留仍然适用的已完成结果。\n\n${text}`:text;
      if (!this.workerUsesOwnModel&&!this.selectedProvider?.text?.enabled) return this.alertUi('当前 API 没有启用 Text capability，请先导入或编辑 API 配置。');
      if (!this.workerUsesOwnModel&&!this.settings.model) return this.alertUi('当前 API 没有可用的文字模型。');
      if (this.selectedModelUnavailable) return this.alertUi(this.selectedModelHealth?.state==='unavailable'?'该模型已被真实请求判定为不可用，请切换模型或在 API 设置中清除健康记录。':'该模型正在失败冷却期，请稍后重试或在 API 设置中清除健康记录。');
      let session = this.sessions.find(s => s.id === this.activeSessionId); if (!session) { await this.newSession(); session = this.sessions.find(s => s.id === this.activeSessionId); }if(!session)return;
      requestText=this.portableResumePrompt(session,requestText);
      const pendingAttachments=options.textOverride==null?[...this.attachments]:[];
      try{await this.ensureTaskWorkspace(session,text);}catch(error){this.status='建立任务工作目录失败：'+error.message;this.alertUi(this.status);return;}
      const budget=await this.previewContextNow(requestText,pendingAttachments,session,true);if(budget?.decision==='blocked'||budget?.decision==='invalid'){this.status=budget.error||budget.warnings?.[0]||'Context 预算检查未通过';this.alertUi(this.status);return;}
      session.allowedDirs=[...new Set([...(session.allowedDirs||[]),...pendingAttachments.map(path=>this.attachmentDir(path)).filter(Boolean)])];
      // Publishing happens at the first real submission. Until this point the
      // draft is deliberately absent from both the sidebar and sessions.json.
      if(session.draftOnly||session.initialPlaceholder){delete session.draftOnly;delete session.initialPlaceholder;session.publishedAt=new Date().toISOString();}
      const userMessage = {id:crypto.randomUUID(), role:'user', text, attachments:pendingAttachments, queueKind:options.queueKind||'', time:new Date().toISOString()};
      this.messages.push(userMessage); this.streamMessage = {id:crypto.randomUUID(), role:'assistant', text:'', streaming:true, providerName:this.workerUsesOwnModel?this.selectedWorkerHarness:this.selectedProvider?.name||'Agent', workflow:[], processOpen:true, activity:{schemaVersion:1,state:'running',changes:{files:0,additions:0,deletions:0,unknownLineFiles:0}}, time:new Date().toISOString()}; this.messages.push(this.streamMessage);
      if (['新的会话','新的任务'].includes(session.title)) session.pendingTitleSource=text; session.updatedAt = new Date().toISOString();
      if(options.textOverride==null){this.prompt='';this.attachments=[];this.attachmentNotice='';} this.busy = true; this.status = this.t('startingTask'); this.finalResult = null; this.streamTool = null;this.followConversation=true; await Promise.all([this.saveSessions(),this.saveMessages()]); this.scrollBottom(true);
      const chatRequest={workspace:session.workspace||this.workspace,prompt:requestText,displayPrompt:text,attachments:pendingAttachments,allowedDirs:session.allowedDirs,sessionId:session.id,claudeSessionId:session.claudeSessionId||session.id,resume:!!session.started,providerId:this.settings.providerId,model:this.settings.model,effort:this.settings.effort,modelRequestTimeoutSeconds:Math.max(30,Math.min(600,Number(this.settings.modelRequestTimeoutSeconds)||180)),maxTurns:Number(this.settings.maxTurns)||100,imageWorkflow:{enabled:this.workflowImageAvailable&&this.settings.imageModel!=='disabled'&&this.imageModels.includes(this.settings.imageModel),providerId:this.selectedImageProvider?.id||'',model:this.settings.imageModel,maxImages:Math.max(1,Math.min(4,Number(this.settings.imageLimit)||1))},workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode,allowedTools:this.settings.permissionMode==='scoped'?this.toolList(this.settings.allowedTools):[],disallowedTools:this.toolList(this.settings.disallowedTools)};
      try {
        const data = await this.api('/api/chat/start', {method:'POST', body:chatRequest});
        if(data.queued){await this.acceptCapacityQueue(data.item,session,userMessage);return;}
        this.activeJob = data.jobId;this.streamMessage.runId=data.jobId;this.streamMessage.eventCursor=Number(data.eventCursor||0);this.contextBudget=data.contextBudget||budget;this.activeEventSeq=Number(data.eventCursor||0);this.processedEventIds.clear();this.pollFailures=0;session.started=true;session.updatedAt=new Date().toISOString();await Promise.all([this.saveSessions(),this.saveMessages()]);await this.syncRuns();this.schedulePoll(120);
      } catch (error) {
        if(error.data?.code==='worker_capacity'){
          try{const waiting=this.streamMessage,item=await this.api('/api/task-queue',{method:'POST',body:{sessionId:session.id,text:requestText,kind:'queued',request:chatRequest}});session.queue=session.queue||[];session.queue.push(item);userMessage.queueState='queued';userMessage.queueId=item.id;this.messages=this.messages.filter(message=>message.id!==waiting?.id);this.streamMessage=null;this.streamTool=null;this.activeJob='';this.activeEventSeq=0;this.busy=false;this.paused=false;await Promise.all([this.saveMessages(),this.saveSessions()]);this.status=`${this.settings.maxConcurrentWorkers||4} 个 Agent 正在运行，本条已自动进入持久队列 · 第 ${session.queue.length} 位`;return;}catch(queueError){await this.finishChat(false,`并行容量已满，自动加入队列失败：${queueError.message}`);return;}
        }
        if(error.data?.code==='agent_worker_unavailable'){this.agentRuntime={...this.agentRuntime,...(error.data.agentWorkers||{})},this.openSettings('workspace');}this.finishChat(false, error.message);
      }
    },
    schedulePoll(delay=220){clearTimeout(this.pollHandle);if(this.activeJob)this.pollHandle=setTimeout(()=>this.pollChat(),delay);},
    async pollChat() {
      if (!this.activeJob) return;if(this.polling){this.schedulePoll(80);return;}this.polling=true;
      const polledJob=this.activeJob;
      try {
        const data = await this.api(`/api/chat/poll/${polledJob}?after=${this.activeEventSeq}`);
        if(this.activeJob!==polledJob)return;
        this.pollFailures=0;this.pollBacklog=!!data.hasMore;
        if(Array.isArray(data.events)){for(const event of data.events){if(!event?.id||this.processedEventIds.has(event.id)||Number(event.seq)<=this.activeEventSeq)continue;this.processedEventIds.add(event.id);if(this.processedEventIds.size>4096){this.processedEventIds.clear();this.processedEventIds.add(event.id);}this.processStreamLine(event.payload);this.activeEventSeq=Math.max(this.activeEventSeq,Number(event.seq)||0);}}else for (const line of data.lines || []) this.processStreamLine(line);
        if(Number(data.nextSeq)>this.activeEventSeq)this.activeEventSeq=Number(data.nextSeq);if(this.streamMessage){this.streamMessage.eventCursor=this.activeEventSeq;this.refreshLiveChangeStats();if(Date.now()-this.lastStreamSaveAt>1000){this.lastStreamSaveAt=Date.now();this.saveMessages();}}
        if(data.status?.state==='running'&&data.activity?.lastOutputUtcTicks){const phase=data.activity.outputPhase,age=Math.max(0,Math.floor((Date.now()-(Number(data.activity.lastOutputUtcTicks)/10000-62135596800000))/1000));this.status=(phase==='thinking'?'模型正在思考':phase==='tool'?'正在执行工具':phase==='answer'?'正在生成回答':'等待模型响应')+` · 最近输出 ${age} 秒前`+(data.hasMore?' · 正在同步积压输出':'');}
        if(data.status?.state==='paused'){this.paused=true;this.status='任务已暂停';}else if(data.status?.state==='running'&&this.paused){this.paused=false;this.status='任务已继续';}else if (data.status?.state === 'completed') await this.finishChat(true); else if (data.status?.state === 'failed'||data.status?.state==='cancelled') {if(this.streamMessage&&data.status.fallbackDecision)this.streamMessage.fallbackDecision=data.status.fallbackDecision;await this.finishChat(false, data.error || data.status.message || (data.status.state==='cancelled'?'任务已取消':'请求失败'));}
      } catch (error) {
        this.pollFailures+=1;
        if(error.httpStatus&&this.pollFailures>=5)await this.finishChat(false,`本地后端连续返回错误：${error.message}`);
        else if(error.httpStatus)this.status=`Agent Host 返回错误，正在核对任务状态（${this.pollFailures}/5）`;
        else this.status=`Agent Host 暂时中断，正在持续重连（第 ${this.pollFailures} 次）`;
      }finally{this.polling=false;if(this.activeJob)this.schedulePoll(this.pollBacklog?20:Math.min(5000,260*Math.pow(1.45,Math.min(9,this.pollFailures))));}
    },
    processStreamLine(line) {
      let obj; try { obj = JSON.parse(line); } catch (_) { return; }
      if (obj.type === 'system') {
        if (obj.subtype === 'init') { this.status = '环境已就绪';if(obj.session_id&&this.streamMessage){this.streamMessage.claudeSessionId=obj.session_id;const session=this.sessions.find(item=>item.id===this.activeSessionId);if(session)session.claudeSessionId=obj.session_id;} this.streamMessage.workflow.push({id:crypto.randomUUID(), title:`已加载 ${obj.tools?.length||0} 个工具 · ${obj.skills?.length||0} 个 Skill`, detail:`Agents: ${obj.agents?.length||0}`, state:'done', open:false}); }
        else if([obj.type,obj.subtype,obj.status,obj.event?.type].some(value=>String(value||'').toLowerCase().includes('compact'))){const before=Number(obj.pre_tokens||obj.preTokens||obj.compact_metadata?.pre_tokens||0),after=Number(obj.post_tokens||obj.postTokens||obj.compact_metadata?.post_tokens||0);this.status='Claude Code 已压缩会话历史';if(this.streamMessage)this.streamMessage.workflow.push({id:crypto.randomUUID(),title:'压缩会话历史',detail:before&&after?`${this.number(before)} → ${this.number(after)} Token`:'Claude Code autocompact 已建立新的 Context 边界',state:'done',open:false});}
        else if (obj.subtype === 'status') this.status = obj.status === 'requesting' ? '正在请求模型…' : obj.status;
        else if (obj.subtype === 'thinking_tokens') this.status = `正在思考 · ${this.number(obj.estimated_tokens)} Token`;
        return;
      }
      if (obj.type === 'stream_event') {
        const ev = obj.event || {};if(ev.type==='message_start')this.reasoningMessageId=ev.message?.id||crypto.randomUUID();
        if (ev.type === 'content_block_start') {
          if (ev.content_block?.type === 'tool_use') { this.captureProgressStep();this.collapseWorkflow(this.streamMessage);this.streamTool = {id:crypto.randomUUID(), toolUseId:ev.content_block.id, title:this.toolName(ev.content_block.name), detail:'', state:'running', open:true, rawName:ev.content_block.name,kind:this.workflowKind(ev.content_block.name)}; this.streamMessage.workflow.push(this.streamTool); this.status = `正在${this.toolName(ev.content_block.name)}…`; }
          else if (ev.content_block?.type === 'thinking') {this.beginReasoning(ev.index,ev.content_block.thinking||'');this.status = '正在思考…';}
        } else if (ev.type === 'content_block_delta') {
          if (ev.delta?.type === 'text_delta') this.appendStreamText(ev.delta.text||'');
          else if(ev.delta?.type==='thinking_delta')this.appendReasoning(ev.index,ev.delta.thinking||'');
          else if (ev.delta?.type === 'input_json_delta' && this.streamTool) {this.streamTool.detail += ev.delta.partial_json || '';if(this.streamTool.detail.length>12000)this.streamTool.detail='…已省略较早的工具参数…\n'+this.streamTool.detail.slice(-10000);}
        } else if(ev.type==='content_block_stop'&&this.reasoningFlow(ev.index)){this.flushReasoning();this.reasoningFlow(ev.index).state='done';}
        else if (ev.type === 'content_block_stop' && this.streamTool) { if(this.streamTool.state==='running')this.streamTool.state='waiting'; this.streamTool = null; }
        this.scrollBottom(); return;
      }
      if(obj.type==='assistant'){
        for(const [blockIndex,block] of (obj.message?.content||[]).entries()){if(block.type==='thinking'&&this.streamMessage){this.flushReasoning();this.reasoningMessageId=obj.message?.id||this.reasoningMessageId;const flow=this.beginReasoning(blockIndex,'');flow.detail=String(block.thinking||'');flow.state='done';continue;}if(block.type!=='tool_use'||!this.streamMessage)continue;let flow=(this.streamMessage.workflow||[]).find(item=>item.toolUseId===block.id);if(!flow){this.captureProgressStep();this.collapseWorkflow(this.streamMessage);flow={id:crypto.randomUUID(),toolUseId:block.id,title:this.toolName(block.name),detail:this.limitToolOutput(JSON.stringify(block.input||{},null,2),12000),state:'waiting',open:true,rawName:block.name,kind:this.workflowKind(block.name)};this.streamMessage.workflow.push(flow);}else{flow.kind=flow.kind||this.workflowKind(block.name);if(!flow.detail&&block.input)flow.detail=this.limitToolOutput(JSON.stringify(block.input,null,2),12000);}}this.scrollBottom();return;
      }
      if(obj.type==='user'){
        for(const block of obj.message?.content||[]){if(block.type==='tool_result')this.applyToolResult(block);}this.scrollBottom();return;
      }
      if (obj.type === 'result') { this.flushStreamText(); this.finalResult = obj;if(this.streamMessage){this.streamMessage.stopReason=String(obj.stop_reason||obj.stopReason||'');this.streamMessage.incomplete=this.streamMessage.stopReason==='max_tokens'||obj.subtype==='error_max_turns'||obj.subtype==='error_max_tokens';this.streamMessage.terminalAnswer=!this.streamMessage.incomplete&&obj.is_error!==true;} const terminalText=String(obj.result||'').trim(); if(terminalText&&this.streamMessage){const current=String(this.streamMessage.text||'').trim();if(!current)this.streamMessage.text=terminalText;else if(!current.includes(terminalText))this.streamMessage.text+=`\n\n${terminalText}`;} }
    },
    reasoningFlow(index){return this.streamMessage?.workflow?.find(flow=>flow.id===`${this.reasoningMessageId}:reasoning:${index}`);},
    beginReasoning(index,text=''){if(!this.streamMessage)return null;let flow=this.reasoningFlow(index);if(!flow){flow={id:`${this.reasoningMessageId||'stream'}:reasoning:${index}`,kind:'reasoning',title:'思考过程',detail:'',state:'running',open:false,expanded:false};this.streamMessage.workflow.push(flow);}if(text)flow.detail+=text;return flow;},
    appendReasoning(index,text){if(!this.streamMessage||!text)return;const flow=this.beginReasoning(index);this.reasoningPending=this.reasoningPending||new Map();this.reasoningPending.set(flow,(this.reasoningPending.get(flow)||'')+text);if(!this.reasoningTimer)this.reasoningTimer=setTimeout(()=>this.flushReasoning(),80);},
    flushReasoning(){clearTimeout(this.reasoningTimer);this.reasoningTimer=0;if(this.reasoningPending){for(const [flow,text] of this.reasoningPending)flow.detail+=text;this.reasoningPending.clear();}},
    toolName(name) { return ({Read:'读取文件',Write:'写入文件',Edit:'修改文件',Bash:'执行命令',Glob:'查找文件',Grep:'搜索内容',WebSearch:'网络搜索',WebFetch:'读取网页',Task:'运行 Agent',Agent:'运行 Agent',Skill:'运行 Skill'})[name] || `调用 ${name}`; },
    workflowKind(name){const value=String(name||'').toLowerCase();return ['write','edit','notebookedit','file_change','修改文件','编辑文件'].some(item=>value.includes(item))?'edit':['bash','shell','command_execution','执行命令','运行命令'].some(item=>value.includes(item))?'command':'progress';},
    workflowKindLabel(flow){return flow?.kind==='edit'?'文件修改':flow?.kind==='command'?'命令运行':'任务步骤';},
    workflowRequestText(flow){let detail=String(flow?.detail||'').trim().replace(/^请求参数\s*/,'');const split=detail.search(/\n\s*\n(?:执行输出|错误输出)\s*\n/);if(split>=0)detail=detail.slice(0,split);return detail.trim();},
    workflowCommand(flow){const request=this.workflowRequestText(flow);if(!request)return'';try{const parsed=JSON.parse(request);if(parsed&&typeof parsed.command==='string')return parsed.command.trim();}catch(_){}const match=request.match(/"command"\s*:\s*"((?:\\.|[^"\\])*)"/);if(match){try{return JSON.parse(`"${match[1]}"`).trim();}catch(_){return match[1].replace(/\\n/g,' ').replace(/\\"/g,'"').trim();}}const line=request.split(/\r?\n/).map(value=>value.trim()).find(value=>value&&!/^(请求参数|执行输出|错误输出|\{|\})$/.test(value));return String(line||'').replace(/^"?command"?\s*:\s*/, '').replace(/^"|"[,]?$/g,'').trim();},
    workflowDisplayTitle(flow){const kind=flow?.kind||this.workflowKind(flow?.rawName||flow?.title);if(kind==='command'){const command=this.workflowCommand(flow);return command?`已运行 ${command.replace(/\s+/g,' ').slice(0,100)}${command.length>100?'…':''}`:'运行了命令';}if(kind==='edit')return String(flow?.title||'编辑了文件').replace(/^调用\s*/,'');return flow?.title||'任务步骤';},
    workflowPanelLabel(flow){const kind=flow?.kind||this.workflowKind(flow?.rawName||flow?.title);return kind==='command'?'Shell':kind==='edit'?'文件变更':'运行详情';},
    workflowPanelText(flow){const detail=String(flow?.detail||'').trim();if(!detail)return'没有额外输出';const kind=flow?.kind||this.workflowKind(flow?.rawName||flow?.title);if(kind==='command'){const command=this.workflowCommand(flow),outputMatch=detail.match(/\n\s*\n(?:执行输出|错误输出)\s*\n([\s\S]*)$/),output=String(outputMatch?.[1]||'').trim();return `${command?`$ ${command}`:'Shell'}${output?`\n\n${output}`:''}`;}return detail.replace(/^请求参数\s*/,'').replace(/\n{3,}/g,'\n\n');},
    toggleWorkflow(flow){if(!flow)return;flow.open=flow.open!==true;},
    workflowProcessMode(){const core=String(this.settings?.workerHarness||'auto');return core==='codex'?'codex':core==='claude'||core==='auto'?'claude':'compatible';},
    workflowProcessOpen(message){if(message?.processOpen===true)return true;if(message?.processOpen===false)return false;return false;},
    toggleWorkflowProcess(message){if(!message)return;message.processOpen=!this.workflowProcessOpen(message);},
    workflowProcessTitle(message){const mode=this.workflowProcessMode(),running=!!message?.streaming||message?.activity?.state==='running';if(mode==='claude')return running?'Claude 正在处理':'Claude 执行过程';if(mode==='codex')return running?'Codex 正在工作':'Codex 工作过程';return running?`${this.settings.workerHarness||'Agent'} 正在处理`:'Agent 执行过程';},
    workflowProcessIcon(){return this.workflowProcessMode()==='claude'?'✦':this.workflowProcessMode()==='codex'?'◇':'◈';},
    workflowProcessMeta(message){const items=message?.workflow||[],thoughts=items.filter(item=>item.kind==='reasoning').length,progress=items.filter(item=>item.kind==='narrative').length,commands=items.filter(item=>(item.kind||this.workflowKind(item.rawName||item.title))==='command').length,edits=items.filter(item=>(item.kind||this.workflowKind(item.rawName||item.title))==='edit').length,parts=[];if(thoughts)parts.push(`${thoughts} 段思考`);if(progress)parts.push(`${progress} 段进展`);if(commands)parts.push(`${commands} 条命令`);if(edits)parts.push(`${edits} 次修改`);return parts.join(' · ')||`${items.length} 个步骤`;},
    workflowFinalLabel(){const mode=this.workflowProcessMode();return mode==='claude'?'Claude 最终结果':mode==='codex'?'最终结果':'统一结果';},
    workflowReasoningPreview(flow){const text=String(flow?.detail||flow?.title||'');const paragraphs=text.trim().split(/\r?\n\s*\r?\n/);const candidate=flow?.state==='running'&&paragraphs.length>1?paragraphs[paragraphs.length-2]:paragraphs[0];return String(candidate||'').split(/\r?\n/)[0].replace(/\*\*/g,'').slice(0,180);},
    workflowNarrativeText(flow){return String(flow?.detail||flow?.title||'');},
    workflowNarrativeLong(flow){return String(flow?.detail||flow?.title||'').length>1000;},
    toggleWorkflowNarrative(flow){if(!flow)return;flow.expanded=flow.expanded!==true;},
    toggleRunEvidence(message){if(!message?.runEvidence)return;message.runEvidence.open=message.runEvidence.open!==true;},
    collapseWorkflow(message){for(const flow of message?.workflow||[])flow.open=false;},
    captureProgressStep(){this.flushStreamText();const message=this.streamMessage,text=String(message?.text||'').trim();if(!message||!text)return;const title=(text.split(/\r?\n/).find(line=>line.trim())||'阶段进展').replace(/^#+\s*/,'').slice(0,80);message.workflow.push({id:crypto.randomUUID(),title,detail:text,state:'done',open:false,rawName:'narrative',kind:'narrative'});message.text='';},
    activityChanges(message){return message?.activity?.changes||message?.taskReview?.changeSummary||{files:0,additions:0,deletions:0,unknownLineFiles:0};},
    async refreshLiveChangeStats(force=false){if(!this.activeJob||!this.streamMessage)return;const now=Date.now();if(!force&&now-this.activityStatsPollAt<1500)return;this.activityStatsPollAt=now;const review=await this.api(`/api/workbench/task/isolation?jobId=${encodeURIComponent(this.activeJob)}`).catch(()=>null);if(!review?.changeSummary||!this.streamMessage)return;this.streamMessage.activity=this.streamMessage.activity||{schemaVersion:1,state:'running'};this.streamMessage.activity.changes={...review.changeSummary};},
    toolResultText(content){if(typeof content==='string')return content;if(!Array.isArray(content))return content==null?'':JSON.stringify(content,null,2);return content.map(block=>{if(typeof block==='string')return block;if(block?.type==='text')return block.text||'';if(block?.type==='image')return '[工具返回了图片]';return JSON.stringify(block,null,2);}).filter(Boolean).join('\n');},
    appendStreamText(text){if(!text)return;this.streamTextBuffer+=text;if(this.streamFlushHandle)return;this.streamFlushHandle=setTimeout(()=>this.flushStreamText(),32);},
    flushStreamText(){this.flushReasoning();clearTimeout(this.streamFlushHandle);this.streamFlushHandle=0;if(this.streamMessage&&this.streamTextBuffer)this.streamMessage.text+=this.streamTextBuffer;this.streamTextBuffer='';},
    limitToolOutput(text,max=40000){const value=text||'';return value.length<=max?value:`${value.slice(0,30000)}\n\n… 已省略 ${this.number(value.length-max)} 个字符 …\n\n${value.slice(-10000)}`;},
    applyToolResult(block){let flow=(this.streamMessage?.workflow||[]).find(item=>item.toolUseId===block.tool_use_id);if(!flow&&this.streamMessage){this.collapseWorkflow(this.streamMessage);flow={id:crypto.randomUUID(),toolUseId:block.tool_use_id,title:'工具结果',detail:'',state:'waiting',open:true,rawName:'tool',kind:'progress'};this.streamMessage.workflow.push(flow);}if(!flow)return;if(!block.is_error&&(flow.rawName==='generate_image'||String(flow.rawName||'').endsWith('__generate_image'))){try{const image=JSON.parse(this.toolResultText(block.content));if(image.state==='completed'&&image.artifactId&&image.path&&String(image.mimeType||'').startsWith('image/')){this.streamMessage.generatedImages=this.streamMessage.generatedImages||[];if(!this.streamMessage.generatedImages.some(item=>item.id===image.artifactId))this.streamMessage.generatedImages.push({id:image.artifactId,path:image.path,model:image.model||'',providerName:image.providerName||''});}}catch(_){}}const output=this.limitToolOutput(this.toolResultText(block.content));const input=(flow.detail||'').trim();const fallback=block.is_error?'执行失败，但上游没有返回错误内容':'执行成功，但没有标准输出';flow.detail=`${input?`请求参数\n${input}\n\n`:''}${block.is_error?'错误输出':'执行输出'}\n${output||fallback}`;flow.state=block.is_error?'failed':'done';flow.open=!!block.is_error;},
    async loadRunEvidence(runId){if(!runId)return null;const evidence=await this.api(`/api/chat/evidence/${encodeURIComponent(runId)}`).catch(()=>null);if(!evidence)return null;evidence.context=evidence.context||{estimatedTokens:0,sources:[]};evidence.context.sources=Array.isArray(evidence.context.sources)?evidence.context.sources:[];evidence.artifacts=Array.isArray(evidence.artifacts)?evidence.artifacts:[];evidence.tools=Array.isArray(evidence.tools)?evidence.tools:[];evidence.childAgents=Array.isArray(evidence.childAgents)?evidence.childAgents:[];evidence.summary=evidence.summary||{};evidence.agentRuntime=evidence.agentRuntime||{};return evidence;},
    contextSourceLabel(type){return({user:'用户要求',permission:'权限清单','skill-metadata':'按需 Skill','attachment-reference':'附件引用','conversation-history':'会话历史','provider-route':'模型路由','context-budget':'预算决策',compaction:'会话压缩','tool-runtime-policy':'Tool Runtime 策略','tool-runtime-timeout':'Tool Runtime 超时','mcp-runtime':'显式 MCP Runtime'})[type]||type||'上下文';},
    evidenceToolState(tool){if(tool?.state==='timed_out')return'超时';if(tool?.state==='cancelled')return'已取消';if(tool?.hasError||tool?.state==='failed')return'失败';if(tool?.state==='running')return'运行中';return'完成';},
    childAgentState(child){return({starting:'启动中',running:'运行中',waiting:'等待中',paused:'已暂停',completed:'已完成',failed:'失败',cancelled:'已取消',idle:'空闲'})[child?.state]||child?.state||'未知';},
    openChildAgentModal(runId){if(!runId)return;this.rememberDialogFocus('child-agent');this.childAgentModal={open:true,parentRunId:runId,name:'',prompt:'',submitting:false,error:''};this.focusDialog('childAgentDialog','textarea');},
    closeChildAgentModal(){if(this.childAgentModal.submitting)return;this.childAgentModal.open=false;this.restoreDialogFocus('child-agent');},
    async startChildAgent(){const form=this.childAgentModal;if(form.submitting||!form.parentRunId||!form.prompt.trim())return;form.submitting=true;form.error='';try{const result=await this.api('/api/agents/children/start',{method:'POST',body:{parentRunId:form.parentRunId,name:form.name.trim()||'子任务',prompt:form.prompt.trim()}});form.open=false;this.status=`子 Agent 已启动 · ${result.jobId}`;await this.refreshRunEvidence(form.parentRunId);}catch(error){form.error=error.message;}finally{form.submitting=false;}},
    async refreshRunEvidence(runId){const evidence=await this.loadRunEvidence(runId);if(!evidence)return;for(const message of this.messages){if(message.runId===runId)message.runEvidence=evidence;for(const variant of message.variants||[])if(variant.runId===runId)variant.runEvidence=JSON.parse(JSON.stringify(evidence));}await this.saveMessages();},
    async acceptChildHandoff(parentRunId,child){if(!parentRunId||!child?.childRunId||child.state!=='completed'||child.handoffState==='accepted')return;try{await this.api(`/api/agents/children/handoff/${encodeURIComponent(child.childRunId)}`,{method:'POST',body:{parentRunId}});this.status='已将子 Agent 成果交接给父任务';await this.refreshRunEvidence(parentRunId);}catch(error){this.status='成果交接失败：'+error.message;}},
    async retryChildAgent(parentRunId,child){if(!parentRunId||!child?.childRunId||!['failed','cancelled'].includes(child.state))return;try{await this.api(`/api/agents/children/retry/${encodeURIComponent(child.childRunId)}`,{method:'POST',body:{parentRunId}});this.status=`已重试子 Agent（第 ${(Number(child.attempt||1)+1)} 次）`;await this.refreshRunEvidence(parentRunId);}catch(error){this.status='子 Agent 重试失败：'+error.message;}},
    formatBytes(value){const size=Number(value||0);if(size<1024)return`${size} B`;if(size<1048576)return`${(size/1024).toFixed(1)} KB`;return`${(size/1048576).toFixed(1)} MB`;},
    shortHash(value){const hash=String(value||'');return hash?hash.slice(0,12):'未计算';},
    hasFinalAnswer(message){if(!message||message.role!=='assistant'||message.streaming||message.incomplete||['failed','cancelled','incomplete'].includes(message.variantState)||message.terminalAnswer===false)return false;return !!String(message.finalText||message.text||'').trim();},
    outputState(message){if(message?.streaming)return 'running';if(message?.incomplete||message?.variantState==='incomplete')return 'incomplete';if(message?.variantState==='failed')return 'failed';return this.hasFinalAnswer(message)?'completed':'no-final';},
    outputStateLabel(message){return ({running:'进行中',incomplete:'输出已截断，尚未完成',failed:'运行失败',completed:'已完成','no-final':'本轮未收到最终回答'})[this.outputState(message)];},
    buildFinalAnswer(message){return String(message?.text||'').trim();},
    async finishChat(success, error='', options={}) {
      this.flushStreamText();
      const completedJob=this.activeJob,finishingSession=this.activeSessionId,finishedMessage=this.streamMessage;if(finishedMessage){finishedMessage.turnId=finishedMessage.turnId||[...this.messages.slice(0,this.messages.indexOf(finishedMessage))].reverse().find(item=>item.role==='user'&&item.sourceKind!=='core-internal')?.id||'';finishedMessage.runId=completedJob||finishedMessage.runId||'';} let taskReview=null,runEvidence=null;
      if(completedJob){runEvidence=await this.loadRunEvidence(completedJob);taskReview=await this.api(`/api/workbench/task/isolation?jobId=${encodeURIComponent(completedJob)}`).catch(()=>null);if(taskReview?.changes)taskReview.changes=taskReview.changes.map(item=>({...item,selected:true,diff:'',diffOpen:false,diffLoading:false}));}
      if(this.activeSessionId!==finishingSession||this.activeJob!==completedJob)return;
      clearTimeout(this.pollHandle); this.pollHandle = null; this.activeJob = ''; this.activeEventSeq=0;this.processedEventIds.clear();this.busy = false;this.paused=false; this.pollFailures = 0;
      this.activeRuns=this.activeRuns.filter(run=>run.id!==completedJob);
      if(!this.streamMessage){this.regenerationContext=null;this.recoveringJob=false;if(options.continueQueue&&this.currentSession?.queue?.length)setTimeout(()=>this.runNextQueued(),120);return;}
      const recovered=this.recoveringJob;this.recoveringJob=false;
      const regenerating=this.regenerationContext&&this.streamMessage?.id===this.regenerationContext.messageId;
      if (!success&&regenerating) {
        const context=this.regenerationContext,message=this.streamMessage,failedIndex=Number(context.failedIndex??message.activeVariant??0),failed=message.variants[failedIndex],failure=error||'请求失败';if(failed)Object.assign(failed,{text:(message.text||'').trim()||`重新生成失败：${failure}`,workflow:JSON.parse(JSON.stringify(message.workflow||[])),usage:null,runId:completedJob||message.runId||'',runEvidence:runEvidence?JSON.parse(JSON.stringify(runEvidence)):null,state:'failed',error:failure});this.applyVariant(message,Math.min(context.previousIndex,message.variants.length-1));const session=this.sessions.find(item=>item.id===this.activeSessionId);if(session){session.claudeSessionId=context.previousClaudeSessionId||session.id;session.started=true;}this.status='重新生成失败，失败版本及其 Run 证据已保留';
      }
      else if (!success) { this.streamMessage.role='system'; this.streamMessage.text = (this.streamMessage.text?.trim()?this.streamMessage.text.trim()+'\n\n':'')+(error || '请求失败'); this.status=options.continueQueue?'正在切换方向':'请求失败'; }
      else {
        const usage = this.finalResult?.usage || {}; const input = Number(usage.input_tokens||0) + Number(usage.cache_read_input_tokens||0) + Number(usage.cache_creation_input_tokens||0), output = Number(usage.output_tokens||0);
        this.streamMessage.usage = {input, output, total:input+output, cost:Number(this.finalResult?.total_cost_usd||0)}; this.streamMessage.streaming=false; this.status='已完成';
        const session=this.sessions.find(s=>s.id===this.activeSessionId); if(session){session.started=true;delete session.needsContextReplay;session.updatedAt=new Date().toISOString();if(session.pendingTitleSource&&['新的会话','新的任务'].includes(session.title)){session.title=this.taskTitle(session.pendingTitleSource);delete session.pendingTitleSource;}}
        if(this.streamMessage.variants?.length)this.syncActiveVariant(this.streamMessage);
      }
      this.streamMessage.streaming=false;for(const flow of this.streamMessage.workflow||[])if(flow.kind==='reasoning')flow.state='done';this.collapseWorkflow(this.streamMessage);this.streamMessage.processOpen=false;this.streamMessage.activity=this.streamMessage.activity||{schemaVersion:1};this.streamMessage.activity.state=success?'completed':'failed';if(taskReview?.changeSummary)this.streamMessage.activity.changes={...taskReview.changeSummary};delete this.streamMessage.eventCursor;delete this.streamMessage.regenerationContext; this.streamMessage=null; this.streamTool=null;this.regenerationContext=null; await this.saveMessages(); await this.saveSessions();await this.loadProviderHealth();
      if(success&&!regenerating)await this.reloadActiveTranscript();const target=regenerating?this.messages.find(item=>item.id===finishedMessage?.id):success?this.messages.find(item=>item.role==='assistant'&&(item.id===finishedMessage?.id||item.runId===completedJob))||null:this.messages.find(item=>item.id===finishedMessage?.id)||[...this.messages].reverse().find(item=>item.role==='system');if(target&&!(regenerating&&!success)){target.runId=completedJob||target.runId||'';target.runEvidence=runEvidence;target.variantState=success?'completed':'failed';target.variantError=success?'':error||'请求失败';target.activity=target.activity||finishedMessage?.activity||{schemaVersion:1};target.activity.state=success?'completed':'failed';if(taskReview?.changeSummary)target.activity.changes={...taskReview.changeSummary};this.collapseWorkflow(target);target.processOpen=false;if(success){target.finalText=target.incomplete?'':this.buildFinalAnswer(target);if(target.incomplete){target.variantState='incomplete';target.activity.state='incomplete';this.status='本轮输出未完成';}}if(regenerating&&target.variants?.length)this.syncActiveVariant(target);}if(target&&taskReview&&taskReview.kind!=='direct-readonly')target.taskReview=taskReview;if(target)await this.saveMessages();this.scrollBottom();setTimeout(()=>this.syncQueue(),180);
    },
    async retryWithProvider(candidate,message){if(this.busy||!candidate?.providerId||candidate.available===false)return;const index=this.messages.findIndex(item=>item.id===message.id),user=[...this.messages.slice(0,index)].reverse().find(item=>item.role==='user');if(!user)return;if(!this.confirmUi(`切换到“${candidate.name} / ${candidate.models?.[0]||'默认模型'}”并重新发送上一条请求？\n\n排序依据：${(candidate.rankReasons||[]).join('；')||'本地能力与健康记录'}\n\n只有确认后才会调用该 API。`))return;this.settings.providerId=candidate.providerId;this.settings.model=candidate.models?.[0]||'';await this.saveSettings();this.attachments=[...(user.attachments||[])];this.prompt=user.text||'';this.status='已切换 Provider，正在按原请求重试…';await this.sendPrompt();},
    async stopChat(options={}) { if (!this.activeJob) return;const jobId=this.activeJob;clearTimeout(this.pollHandle);this.pollHandle=null;await this.api(`/api/chat/stop/${jobId}`, {method:'POST'}).catch(()=>{});await this.finishChat(false, options.reason||'已停止本次生成。',options); },
    async pauseChat(){if(!this.activeJob||this.paused)return;try{await this.api(`/api/chat/pause/${this.activeJob}`,{method:'POST'});this.paused=true;this.status='任务已暂停；可关闭窗口，Host 会保留状态';}catch(error){this.status='暂停失败：'+error.message;}},
    async resumeChat(){if(!this.activeJob||!this.paused)return;try{await this.api(`/api/chat/resume/${this.activeJob}`,{method:'POST'});this.paused=false;this.status='任务已继续';this.schedulePoll(80);}catch(error){this.status='继续任务失败：'+error.message;}},
    async loadApprovals(){const pending=await this.api('/api/permissions/pending').catch(()=>null);if(Array.isArray(pending))this.approvals=pending;},
    async respondApproval(item,behavior){if(this.approvalBusy)return;this.approvalBusy=item.id;try{await this.api('/api/permissions/respond',{method:'POST',body:{id:item.id,behavior,message:behavior==='deny'?'用户在图形界面中拒绝了此操作':''}});this.approvals=this.approvals.filter(value=>value.id!==item.id);this.status=behavior==='allow'?`已允许“${this.approvalSessionTitle(item)}”使用 ${item.toolName}`:`已拒绝“${this.approvalSessionTitle(item)}”使用 ${item.toolName}`;await this.syncRuns();}catch(error){this.status='权限响应失败：'+error.message;await this.loadApprovals();}finally{this.approvalBusy='';}},
    approvalInput(item){try{return JSON.stringify(item.input||{},null,2);}catch(_){return String(item.input||'');}},
    async previewTaskChange(message,change){const review=message?.taskReview;if(!review||!change||change.diffLoading)return;if(change.diffOpen){change.diffOpen=false;return;}change.diffLoading=true;try{const data=await this.api(`/api/workbench/task/diff?jobId=${encodeURIComponent(review.jobId)}&path=${encodeURIComponent(change.path)}`);change.diff=data.diff||'';change.diffOpen=true;}catch(error){this.status='读取任务 Diff 失败：'+error.message;}finally{change.diffLoading=false;}},
    hydrateTaskReview(review){if(!review)return review;review.applying=false;review.changes=(review.changes||[]).map(item=>({...item,selected:true,diff:'',diffOpen:false,diffLoading:false}));return review;},
    async applyTaskChanges(message){const review=message?.taskReview;if(!review||review.applying)return;review.applying=true;try{const paths=(review.changes||[]).filter(item=>item.selected).map(item=>item.path);if(!paths.length){this.status='请至少选择一个要应用的文件';return;}const data=await this.api('/api/workbench/task/apply',{method:'POST',body:{jobId:review.jobId,paths}});message.taskReview=this.hydrateTaskReview(data.review||review);this.status=message.taskReview.state==='partial'?`已应用 ${paths.length} 个文件，仍有变更等待 Review`:`已将 ${paths.length} 个文件的变更安全应用到原工作区`;await this.saveMessages();}catch(error){this.status='应用变更失败：'+error.message;}finally{if(message.taskReview)message.taskReview.applying=false;}},
    async revertTaskChanges(message){const review=message?.taskReview;if(!review||review.applying)return;const sourceApplied=review.kind==='git-worktree'&&(review.applyJournal?.length||0)>0;const prompt=sourceApplied?'撤销已经应用到原工作区的全部变更？\n\n如果这些文件后来又被修改，工作台会拒绝撤销，不会覆盖新内容。':'恢复运行前快照并撤销本次任务的全部文件改动？';if(!this.confirmUi(prompt))return;review.applying=true;try{const data=await this.api('/api/workbench/task/revert',{method:'POST',body:{jobId:review.jobId}});message.taskReview=this.hydrateTaskReview(data.review||review);this.status=data.sourceReverted?'已从原工作区撤销任务变更':'已恢复运行前快照';await this.saveMessages();}catch(error){this.status='撤销失败：'+error.message;}finally{if(message.taskReview)message.taskReview.applying=false;}},
    async discardTaskChanges(message){const review=message?.taskReview;if(!review||review.applying||!this.confirmUi('丢弃尚未应用的 Worktree 变更？\n\n已经应用到原工作区的内容会保留。'))return;review.applying=true;try{const data=await this.api('/api/workbench/task/discard',{method:'POST',body:{jobId:review.jobId}});message.taskReview=this.hydrateTaskReview(data.review||review);this.status='已丢弃隔离区中尚未应用的变更';await this.saveMessages();}catch(error){this.status='丢弃失败：'+error.message;}finally{if(message.taskReview)message.taskReview.applying=false;}},
    normalizeWorkflowItems(items=[]){const output=[],seen=new Set();for(const item of Array.isArray(items)?items:[]){const title=String(item?.title||'任务步骤').trim()||'任务步骤',inferred=this.workflowKind(item?.rawName||title),kind=['narrative','reasoning'].includes(item?.kind)?item.kind:inferred!=='progress'?inferred:(item?.kind||'progress'),detail=String(item?.detail||''),signature=`${kind}|${title}|${detail}`;if(seen.has(signature))continue;seen.add(signature);output.push({...item,id:item?.id||crypto.randomUUID(),kind,title,detail,open:false});}return output;},
    normalizeTranscriptMessages(messages=[]){
      const output=[],groups=new Map();let turn='';
      for(const raw of Array.isArray(messages)?messages:[]){
        if(!raw)continue;
        const internal=raw.sourceKind==='core-internal'||raw.isMeta===true||raw.isSynthetic===true||raw.isCompactSummary===true;
        if(raw.role==='user'&&!internal)turn=String(raw.turnId||raw.id||`turn-${output.length}`);
        if(raw.role!=='assistant'||internal){output.push({...raw,...(internal?{role:'system',sourceRole:raw.sourceRole||raw.role,sourceKind:'core-internal'}:{}),workflow:this.normalizeWorkflowItems(raw.workflow)});continue;}
        const key=String(raw.turnId||turn||raw.runId||raw.id||`orphan-${output.length}`);
        let group=groups.get(key);if(!group){group={items:[],view:{}};groups.set(key,group);output.push(group.view);}group.items.push(raw);
      }
      for(const [turnId,group] of groups){
        const items=group.items,last=items[items.length-1],timeline=[];let finalIndex=-1;
        for(let i=0;i<items.length;i++){const item=items[i],text=String(item.finalText||item.text||'').trim();if(text&&item.terminalAnswer===true&&!item.incomplete)finalIndex=i;}
        if(finalIndex>=0&&items.slice(finalIndex+1).some(item=>item.hasToolUse===true||item.incomplete===true||item.stopReason==='tool_use'))finalIndex=-1;
        if(finalIndex<0){const text=String(last.finalText||last.text||'').trim(),known=last.terminalAnswer!==undefined||!!last.stopReason;if(text&&!last.incomplete&&!last.hasToolUse&&(!known||last.terminalAnswer===true))finalIndex=items.length-1;}
        const final=finalIndex>=0?items[finalIndex]:null;
        for(let i=0;i<items.length;i++){const item=items[i],text=String(item.finalText||item.text||'').trim();if(text&&i!==finalIndex)timeline.push({id:`narrative-${item.id||i}`,title:(text.split(/\r?\n/).find(Boolean)||'阶段进展').replace(/^#+\s*/,'').slice(0,80),detail:text,state:'done',open:false,rawName:'narrative',kind:'narrative'});for(const flow of item.workflow||[])timeline.push(flow);}
        Object.assign(group.view,...items,{turnId,text:final?String(final.finalText||final.text||'').trim():'',finalText:final?String(final.finalText||final.text||'').trim():'',workflow:this.normalizeWorkflowItems(timeline),processOpen:last.streaming===true,terminalAnswer:!!final,incomplete:!final&&items.some(item=>item.incomplete===true),sourceRole:'assistant'});
      }
      return output;
    },
    preserveGuiOnlyTurns(loaded,cached){
      const realUser=item=>item?.role==='user'&&item.sourceKind!=='core-internal';
      const nativeUsers=loaded.filter(realUser);let cursor=-1;
      for(let index=0;index<cached.length;index++){
        const user=cached[index];if(!realUser(user))continue;
        const match=nativeUsers.findIndex((item,n)=>n>cursor&&(item.id===user.id||String(item.text||'')===String(user.text||'')));
        if(match>=0){cursor=match;continue;}
        if(user.transcript===true||loaded.some(item=>item.id===user.id))continue;
        let end=cached.findIndex((item,n)=>n>index&&realUser(item));if(end<0)end=cached.length;
        let anchor=null;
        for(let next=end;next<cached.length&&!anchor;next++){
          if(!realUser(cached[next]))continue;
          anchor=nativeUsers.find((item,n)=>n>cursor&&(item.id===cached[next].id||String(item.text||'')===String(cached[next].text||'')));
        }
        const insertion=anchor?loaded.indexOf(anchor):loaded.length;
        const ids=new Set(loaded.map(item=>item.id));loaded.splice(insertion,0,...cached.slice(index,end).filter(item=>!ids.has(item.id)));
      }
      return loaded;
    },
    mergeTranscriptMessages(loaded,saved=[]){
      const origins=new Map(loaded.filter(item=>item?.workbenchSubmittedText).map(item=>[item.workbenchSubmittedText,item.text]));const internalIds=new Set(loaded.filter(item=>item?.sourceKind==='core-internal').map(item=>item.id));const reconciled=saved.map(item=>internalIds.has(item?.id)?{...item,role:'system',sourceKind:'core-internal',sourceRole:item.sourceRole||item.role}:item?.role==='user'&&origins.has(item.text)?{...item,text:origins.get(item.text)}:item);const normalized=this.normalizeTranscriptMessages(loaded),old=this.normalizeTranscriptMessages(reconciled),byId=new Map(),byTurn=new Map();
      const branch=old.find(item=>item.role==='assistant'&&item.variants?.length&&item.variants[Number(item.activeVariant||0)]?.claudeSessionId===(this.currentSession?.claudeSessionId||''));
      if(branch){const firstUser=normalized.findIndex(item=>item.role==='user'&&item.sourceKind!=='core-internal'),nextUser=normalized.findIndex((item,index)=>index>firstUser&&item.role==='user'&&item.sourceKind!=='core-internal');if(firstUser>=0&&String(normalized[firstUser].text||'')!==String(old.find(item=>item.role==='user'&&item.sourceKind!=='core-internal')?.text||'')){const prefix=old.slice(0,old.indexOf(branch)+1),tail=nextUser>=0?normalized.slice(nextUser):[];return [...prefix,...tail];}}
      const remember=(list,visit)=>{let user='',count=0;for(const item of list){if(item.role==='user'&&item.sourceKind!=='core-internal')user=`${++count}|${String(item.text||'')}`;if(item.role==='assistant')visit(item,user);}};
      remember(old,(item,user)=>{for(const id of [item.id,item.coreMessageId])if(id)byId.set(id,item);if(user)byTurn.set(user,item);});
      remember(normalized,(item,user)=>{const cached=byId.get(item.id)||byId.get(item.coreMessageId)||byTurn.get(user);if(!cached)return;for(const key of ['variants','activeVariant','queuedRegeneration','runId','runEvidence','taskReview','activity','variantState','variantError','attachments','providerName'])if(cached[key]!==undefined)item[key]=cached[key];if(cached.variants?.length){item.id=cached.id;const selected=cached.variants[Number(cached.activeVariant||0)];if(selected&&cached.claudeSessionId&&selected.claudeSessionId===cached.claudeSessionId){item.text=cached.text||'';item.finalText=cached.finalText||'';item.workflow=cached.workflow||[];item.claudeSessionId=cached.claudeSessionId;}}});
      const realUser=item=>item.role==='user'&&item.sourceKind!=='core-internal'&&!item.isMeta&&!item.isSynthetic&&!item.isCompactSummary,loadedUsers=normalized.filter(realUser),oldUsers=old.filter(realUser),lastUser=loadedUsers[loadedUsers.length-1],cachedUser=oldUsers[loadedUsers.length-1];
      if(lastUser&&cachedUser&&String(lastUser.text||'')===String(cachedUser.text||'')){const lastIndex=normalized.indexOf(lastUser),oldIndex=old.indexOf(cachedUser),hasAnswer=normalized.slice(lastIndex+1).some(item=>item.role==='assistant'),nextOld=old.findIndex((item,index)=>index>oldIndex&&realUser(item));if(!hasAnswer)normalized.push(...old.slice(oldIndex+1,nextOld<0?old.length:nextOld));if(nextOld>=0)normalized.push(...old.slice(nextOld));}
      return this.preserveGuiOnlyTurns(normalized,old);
    },
    async reloadActiveTranscript(){const session=this.currentSession;if(!session?.started)return;const sessionId=this.activeSessionId,saved=this.messages;const loaded=(await this.api(`/api/workbench/transcripts/${session.claudeSessionId||session.id}?workspace=${encodeURIComponent(session.workspace||this.workspace)}`).catch(()=>null))?.messages;if(this.activeSessionId!==sessionId)return;if(loaded?.length){this.messages=this.mergeTranscriptMessages(loaded,saved);await this.saveMessages();}},
    shiftMessageWindow(direction){if(this.messageWindowShifting||!this.messages.length)return;const el=this.$refs.conversation;if(!el)return;const articles=[...el.querySelectorAll('.message')],anchor=direction<0?articles[0]:articles[articles.length-1],anchorId=anchor?.dataset.messageId||'',before=anchor?.getBoundingClientRect().top||0,step=Math.max(1,this.messageWindowSize-this.messageWindowOverlap),end=this.messageWindowEnd||this.messages.length;this.messageWindowShifting=true;this.followConversation=false;this.messageWindowEnd=direction<0?Math.max(this.messageWindowSize,end-step):Math.min(this.messages.length,end+step);nextTick(()=>{const next=[...el.querySelectorAll('.message')].find(node=>node.dataset.messageId===anchorId),behavior=el.style.scrollBehavior;el.style.scrollBehavior='auto';if(next)el.scrollTop+=next.getBoundingClientRect().top-before;requestAnimationFrame(()=>{el.style.scrollBehavior=behavior;this.messageWindowShifting=false;});});},
    showOlderMessages(){this.shiftMessageWindow(-1);},
    showNewerMessages(){const end=this.messageWindowEnd||0,step=Math.max(1,this.messageWindowSize-this.messageWindowOverlap);if(end+step>=this.messages.length){this.messageWindowEnd=this.messages.length;this.followConversation=true;this.scrollBottom(true);}else this.shiftMessageWindow(1);},
    markConversationScrollIntent(){this.conversationUserScrollUntil=Date.now()+600;},
    handleConversationScroll(){const el=this.$refs.conversation;if(!el||this.messageWindowShifting)return;const distance=el.scrollHeight-el.scrollTop-el.clientHeight;this.followConversation=distance<90&&!this.hasNewerMessages;if(Date.now()>this.conversationUserScrollUntil)return;const selection=window.getSelection?.();if(selection&&!selection.isCollapsed)return;if(el.scrollTop<72&&this.hasOlderMessages)this.shiftMessageWindow(-1);else if(distance<72&&this.hasNewerMessages)this.shiftMessageWindow(1);},
    scrollBottom(force=false){if(force)this.followConversation=true;if(!force&&!this.followConversation)return;this.messageWindowEnd=this.messages.length;if(!this.messages.length)return;this.messageWindowShifting=true;nextTick(()=>{const el=this.$refs.conversation;if(!el){this.messageWindowShifting=false;return;}const behavior=el.style.scrollBehavior;el.style.scrollBehavior='auto';el.scrollTop=el.scrollHeight;requestAnimationFrame(()=>{el.style.scrollBehavior=behavior;this.messageWindowShifting=false;});}); },
    openSettings(tab='api',returnFocus=null){const origin=returnFocus||document.activeElement,focusTarget=origin?.closest?.('.footer-menu-popover')?document.querySelector('.footer-menu-trigger'):origin;if(!this.providerModal)this.rememberDialogFocus('settings',focusTarget);if(this.view!=='settings')this.settingsReturnView=this.view==='image'?'image':'chat';this.settingsTab=tab;this.providerEditorMode='list';this.providerDuplicate=null;this.archivePreview=null;this.view='settings';this.openProviderModal(null);this.focusDialog('settingsDialog','.modal-close');this.loadProviderHealth();if(tab==='workspace'||tab==='runtime'){this.loadAgentRuntimes(false);if(tab==='workspace')this.loadStorage();}},
    openProviderModal(provider=null) {
      this.providerError='';this.discoverMessage='';this.modelValidationMessage='';this.providerDuplicate=null;
      if (provider) this.providerForm={id:provider.id,preset:presetForBaseUrl(provider.text?.baseUrl),name:provider.name,token:'',authStyle:provider.authStyle||'auto',capabilities:provider.capabilities||{schemaVersion:2,models:{},evidencePolicy:'unknown-until-probed'},text:{...provider.text,modelsText:(provider.text.models||[]).join(', ')},image:{...provider.image,modelsText:(provider.image.models||[]).join(', ')}};
      else this.providerForm=blankProvider();
      const candidates=this.modelsFromText(this.providerForm.text.modelsText);this.providerValidationModel=this.settings.providerId===this.providerForm.id&&candidates.includes(this.settings.model)?this.settings.model:candidates[0]||'';
      this.providerModal=true;
    },
    resetProviderForm(){this.beginProviderAdd();},
    beginProviderAdd(){this.providerEditorMode='add';this.providerDuplicate=null;this.providerError='';this.discoverMessage='';this.modelValidationMessage='';this.providerForm=blankProvider();nextTick(()=>document.querySelector('.provider-editor-dialog input[type="password"]')?.focus());},
    beginProviderEdit(provider,mode='models'){if(!provider)return;this.providerEditorMode=mode;this.openProviderModal(provider);this.providerModal=true;nextTick(()=>document.querySelector(mode==='token'?'.provider-editor-dialog input[type="password"]':'.provider-editor-dialog input')?.focus());},
    closeProviderEditor(){this.providerEditorMode='list';this.providerDuplicate=null;this.providerError='';this.discoverMessage='';this.modelValidationMessage='';this.providerForm=blankProvider();},
    providerPresetDuplicate(){if(this.providerEditorMode!=='add')return null;const preset=providerPresets[this.providerForm.preset];if(!preset)return null;const urls=[preset.textBaseUrl,preset.imageBaseUrl].filter(Boolean).map(value=>String(value).replace(/\/+$/,'').toLowerCase());return this.providers.find(provider=>[provider.text?.baseUrl,provider.image?.baseUrl].filter(Boolean).map(value=>String(value).replace(/\/+$/,'').toLowerCase()).some(value=>urls.includes(value)))||null;},
    useDuplicateProvider(){const duplicate=this.providerDuplicate;if(duplicate)this.beginProviderEdit(duplicate,'models');},
    closeProviderModal() { this.providerModal=false;this.archivePreview=null;this.view=this.settingsReturnView||'chat';this.footerMenu=false;this.restoreDialogFocus('settings'); },
    toggleFooterMenu(){this.footerMenu=!this.footerMenu;this.shellMenu.show=false;},
    async toggleSessionPinned(session){if(!session||this.sessionRun(session.id))return;session.pinned=!session.pinned;session.updatedAt=new Date().toISOString();await this.saveSessions();this.status=session.pinned?'会话已置顶':'已取消会话置顶';},
    modelsFromText(value) { return value.split(/[,，;；\n]+/).map(x=>x.trim()).filter(Boolean); },
    capabilityState(value){return value===true?'支持':value===false?'不支持':'未知';},
    capabilityStateClass(value){return value===true?'yes':value===false?'no':'unknown';},
    capabilityWindow(value){const count=Number(value||0);return count>0?this.number(count)+' Token':'未知';},
    capabilityEvidence(value){const source=value?.evidence||'model-endpoint-id-only';return source==='combined-model-endpoint'?'文字 + 生图接口':source==='model-endpoint-metadata'?'接口元数据':source==='image-model-endpoint'?'生图模型接口':'仅模型 ID';},
    providerPresetChanged() {
      const preset=providerPresets[this.providerForm.preset];if(!preset)return;
      this.providerError='';this.discoverMessage='';this.providerForm.name=preset.name;this.providerForm.authStyle=preset.authStyle;
      Object.assign(this.providerForm.text,{enabled:true,protocol:preset.textProtocol,baseUrl:preset.textBaseUrl,modelsText:''});
      Object.assign(this.providerForm.image,{enabled:!!preset.imageBaseUrl,protocol:'openai-images',baseUrl:preset.imageBaseUrl,modelsText:''});
      this.providerDuplicate=this.providerPresetDuplicate();if(this.providerDuplicate)this.discoverMessage=`${this.providerDuplicate.name} 已添加。请进入“配置模型”读取或修改模型，不需要重复添加令牌。`;
    },
    async autoConfigureProvider() {
      this.providerError='';this.discoverMessage='';
      if(!this.providerForm.token&&!this.providerForm.id){this.providerError='请先粘贴 API 令牌';return;}
      this.discovering='all';
      const inferred=presetForBaseUrl(this.providerForm.text?.baseUrl),preferred=providerPresets[inferred]?inferred:(providerPresets[this.providerForm.preset]?this.providerForm.preset:'');
      const candidates=[preferred,...Object.keys(providerPresets)].filter((value,index,array)=>value&&array.indexOf(value)===index),failures=[];
      try {
        for(let index=0;index<candidates.length;index+=1){
          const presetId=candidates[index],preset=providerPresets[presetId];this.discoverMessage=`正在匹配 API 服务商：${preset.name}（${index+1}/${candidates.length}）`;
          try{
            const data=await this.api('/api/providers/probe',{method:'POST',timeoutMs:35000,body:{preset:presetId,providerId:this.providerForm.id,token:this.providerForm.token,probeOnly:true}});
            this.providerForm.preset=data.preset||presetId;this.providerForm.name=data.name;this.providerForm.authStyle=data.authStyle;
            Object.assign(this.providerForm.text,{enabled:data.text.enabled,protocol:data.text.protocol,baseUrl:data.text.baseUrl,modelsText:(data.text.models||[]).join(', ')});
            Object.assign(this.providerForm.image,{enabled:data.image.enabled,protocol:data.image.protocol,baseUrl:data.image.baseUrl,modelsText:(data.image.models||[]).join(', ')});
            this.providerForm.capabilities=data.capabilities||{schemaVersion:2,models:{},evidencePolicy:'unknown-until-probed'};
            this.discoverMessage=`已自动匹配 ${data.name}：Text ${data.text.models.length} 个 · Image ${data.image.models.length} 个模型。${data.warning?data.warning+' ':''}确认后点击“加密保存”。`;await this.loadProviderHealth();return;
          }catch(error){failures.push(`${preset.name}: ${error.message}`);}
        }
        this.discoverMessage='';this.providerError=`未能在 ${candidates.length} 个受支持服务商中匹配此 Key。${failures.length?` 最后结果：${failures[failures.length-1]}`:''}`;
      }finally{this.discovering='';}
    },
    async discover(kind) {
      this.providerError='';this.discoverMessage='';const cap=this.providerForm[kind];if(!cap.baseUrl){this.providerError=`请先填写${kind==='text'?'文字':'生图'}接口地址`;return;}if(!this.providerForm.token&&!this.providerForm.id){this.providerError='首次导入时请先填写 API 令牌';return;}
      this.discovering=kind;
      try { const requestedAuth=this.providerForm.authStyle,data=await this.api('/api/providers/discover',{method:'POST',body:{providerId:this.providerForm.id,token:this.providerForm.token,baseUrl:cap.baseUrl,authStyle:requestedAuth}});if(requestedAuth==='auto'&&['bearer','x-api-key'].includes(data.authStyle))this.providerForm.authStyle=data.authStyle; const models=kind==='image'?(data.imageModels.length?data.imageModels:data.models):(data.textModels.length?data.textModels:data.models);cap.modelsText=models.join(', ');const existing=this.providerForm.capabilities?.models||{},discovered={...(data.capabilities||{})};if(kind==='image')for(const model of models){const combined={...(existing[model]||{}),...(discovered[model]||{})},dual=combined.chat===true;discovered[model]={...combined,chat:dual,vision:dual?combined.vision:false,tools:dual?combined.tools:false,imageGeneration:true,evidence:dual?'combined-model-endpoint':'image-model-endpoint'};}this.providerForm.capabilities={schemaVersion:2,evidencePolicy:'endpoint-metadata-not-name-guess',models:{...existing,...discovered}};this.discoverMessage=`已从 ${data.url} 读取 ${data.models.length} 个模型，并更新 ${Object.keys(discovered).length} 条能力证据${requestedAuth==='auto'&&data.authStyle?`；鉴权已识别为 ${data.authStyle}`:''}。`;await this.loadProviderHealth(); }
      catch(error){this.providerError='读取模型失败：'+error.message;}finally{this.discovering='';}
    },
    async validateProviderModel(){if(!this.providerForm.id||!this.providerValidationModel||this.validatingModel)return;if(!this.confirmUi(`实测模型“${this.providerValidationModel}”？\n\n请求会设置 max_tokens=64；实际 Token 用量以服务商返回的 usage 为准，并写入本地健康账本。`))return;this.validatingModel=true;this.modelValidationMessage='正在验证文字响应与 Tool calling…';this.providerError='';try{const data=await this.api('/api/providers/validate-model',{method:'POST',body:{providerId:this.providerForm.id,model:this.providerValidationModel}});const index=this.providers.findIndex(item=>item.id===data.provider?.id);if(index>=0)this.providers.splice(index,1,data.provider);this.providerForm.capabilities=data.provider?.capabilities||this.providerForm.capabilities;await this.loadProviderHealth();this.modelValidationMessage=`接口验证通过（未验证核心任务链路） · ${this.number(data.latencyMs)} ms · Chat 可用 · Tool ${data.toolsVerified?'已验证':'未取得证据'} · ${this.number(data.inputTokens)} Input / ${this.number(data.outputTokens)} Output Token`;}catch(error){await this.loadProviderHealth();this.modelValidationMessage='验证失败：'+error.message;}finally{this.validatingModel=false;}},
    async saveProvider() {
      this.providerError='';this.savingProvider=true;
      try {if(this.providerEditorMode==='add'){const duplicate=await this.api('/api/providers/check-token',{method:'POST',body:{token:this.providerForm.token}});if(duplicate.provider){this.providerDuplicate=duplicate.provider;this.discoverMessage=`该令牌已保存为“${duplicate.provider.name}”。请使用现有配置更新模型。`;return;}}if(this.providerEditorMode==='token'&&!this.providerForm.token.trim())throw new Error('请输入新的 API 令牌');const payload={id:this.providerForm.id||undefined,name:this.providerForm.name,token:this.providerForm.token,authStyle:this.providerForm.authStyle,capabilities:this.providerForm.capabilities,text:{enabled:this.providerForm.text.enabled,protocol:this.providerForm.text.protocol,baseUrl:this.providerForm.text.baseUrl,models:this.modelsFromText(this.providerForm.text.modelsText)},image:{enabled:this.providerForm.image.enabled,protocol:this.providerForm.image.protocol,baseUrl:this.providerForm.image.baseUrl,models:this.modelsFromText(this.providerForm.image.modelsText)}}; const saved=await this.api('/api/providers',{method:'POST',body:payload});const index=this.providers.findIndex(p=>p.id===saved.id);if(index<0)this.providers.push(saved);else this.providers.splice(index,1,saved);this.settings.providerId=saved.id;this.ensureModels();await this.saveSettings();this.providerEditorMode='list';this.providerDuplicate=null;this.providerForm=blankProvider();this.status=index<0?'API 已加密添加':'API 配置已更新'; }
      catch(error){this.providerError=error.message;}finally{this.savingProvider=false;}
    },
    async deleteProvider(provider=this.providerForm){if(!provider?.id||!this.confirmUi(`删除“${provider.name}”的 API 配置？令牌和模型配置都会从本机令牌库移除。`))return;await this.api(`/api/providers/${provider.id}`,{method:'DELETE'});this.providers=this.providers.filter(p=>p.id!==provider.id);this.settings.providerId=this.providers[0]?.id||'';this.ensureModels();this.providerEditorMode='list';this.providerForm=blankProvider();await this.saveSettings();this.status='API 配置已删除';},
    toolList(value){return String(value||'').split(/[,，;；\n]+/).map(item=>item.trim()).filter(Boolean);},
    saveDraft(){if(this.activeSessionId&&this.currentSession?.kind!=='image')localStorage.setItem(`claude-draft:${this.activeSessionId}`,this.prompt||'');},
    useSlashCommand(name){this.prompt=`/${name} `;nextTick(()=>document.querySelector('.composer textarea')?.focus());},
    escapeHtml(value){const node=document.createElement('div');node.textContent=value??'';return node.innerHTML;},
    localFileMarkup(path,label='',compact=false){const normalized=String(path||'').replace(/^file:\/\/\//i,'').replace(/\//g,'\\'),safePath=this.escapeHtml(normalized),safeLabel=this.escapeHtml(label||this.attachmentName(normalized)),kind=this.fileKind(normalized),type=this.fileTypeClass(normalized),encoded=encodeURIComponent(normalized),visual=this.isImageAttachment(normalized)?`<img src="/api/files/preview?path=${encoded}" alt="">`:`<i>${this.escapeHtml(this.fileIcon(normalized))}</i>`;return `<button type="button" class="local-document-link${compact?' compact':''}" data-local-path="${encoded}" title="打开本地文件：${safePath}"><span class="file-visual ${type}">${visual}</span><span class="file-copy"><b>${safeLabel}</b><small>${this.escapeHtml(kind)} · ${safePath}</small></span><em>打开</em></button>`;},
    handleMessageBodyClick(event){const target=event.target?.closest?.('[data-local-path]');if(!target)return;event.preventDefault();event.stopPropagation();try{this.openLocalFile(decodeURIComponent(target.dataset.localPath||''));}catch(_){this.status='本地文件地址无效';}},
    messageTextLimit(message){return Math.max(this.messageRenderBudget,Number(this.messageTextLimits[message?.id]||this.messageRenderBudget));},
    messageTextState(message){const source=String(message?.finalText||message?.text||''),limit=this.messageTextLimit(message);if(source.length<=limit)return{text:source,omitted:0};const head=Math.max(1,Math.floor(limit*.72)),tail=Math.max(1,limit-head),omitted=Math.max(0,source.length-head-tail);return{text:`${source.slice(0,head)}\n\n> 长消息已折叠 ${this.number(omitted)} 个字符，可在下方继续展开。\n\n${source.slice(-tail)}`,omitted};},
    messageTextOmitted(message){return Math.max(0,String(message?.text||'').length-this.messageTextLimit(message));},
    renderMessageMarkdown(message){const source=this.messageTextState(message).text,cached=markdownCache.get(message);if(cached&&cached.source===source)return cached.html;const html=this.renderMarkdown(source);markdownCache.set(message,{source,html});return html;},
    expandMessageText(message,all=false){if(!message?.id)return;const container=this.$refs.conversation,article=container?[...container.querySelectorAll('.message')].find(node=>node.dataset.messageId===message.id):null,before=article?.getBoundingClientRect().top||0,current=this.messageTextLimit(message),length=String(message.text||'').length,next=all&&length<=250000?length:Math.min(length,current+this.messageRenderBudget);this.messageTextLimits={...this.messageTextLimits,[message.id]:next};nextTick(()=>{if(!container||!article)return;const after=article.getBoundingClientRect().top;container.scrollTop+=after-before;});},
    renderMarkdown(value){
      let source=value||'',blocks=[],locals=[],tables=[];
      source=source.replace(/([A-Za-z]:[\\/][^\r\n]*?\.(?:docx?|xlsx?|pptx?|pdf|txt|md|csv|json|html?|css|js|ts|tsx|jsx|vue|cs|py|ps1|java|go|rs|cpp|c|h|xml|ya?ml|sql|png|jpe?g|webp|gif|bmp))[\t ]*(?:\r?\n[\t \u200b]*)+[。．.]+(?=\s|$)/gi,'$1');
      source=source.replace(/```([^\n]*)\n([\s\S]*?)```/g,(_,lang,code)=>{if(!String(code||'').trim())return '';const id=blocks.length;blocks.push(`<pre class="code-block"><span>${this.escapeHtml(lang||'code')}</span><code>${this.escapeHtml(code).trimEnd()}</code></pre>`);return `\n@@BLOCK${id}@@\n`;});
      source=source.replace(/(?:^|\n)((?: {4}\S[^\n]*(?:\n|$))+)/g,(_,body)=>{const id=blocks.length;const code=body.split(/\r?\n/).map(line=>line.startsWith('    ')?line.slice(4):line).join('\n').trimEnd();if(!code.trim()||(!/[A-Za-z0-9_$()[\]{}<>:=;]/.test(code)&&code.trim().length<4))return body;blocks.push(`<pre class="code-block"><span>code</span><code>${this.escapeHtml(code)}</code></pre>`);return `\n@@BLOCK${id}@@\n`;});
      source=source.replace(/\[([^\]]+)\]\(((?:file:\/\/\/)?[A-Za-z]:[\\/][^)]+)\)/gi,(_,label,path)=>{const id=locals.length;locals.push(this.localFileMarkup(path,label));return `@@LOCAL${id}@@`;});
      source=source.replace(/`((?:file:\/\/\/)?[A-Za-z]:[\\/][^`\n]+)`/gi,(_,path)=>{const id=locals.length;locals.push(this.localFileMarkup(path,'',true));return `@@LOCAL${id}@@`;});
      source=source.replace(/`([^`\n]+\.(?:svg|html?|css|md|pdf|txt|json|js|ts|tsx|jsx|vue|cs|py|ps1|xml|ya?ml|sql|png|jpe?g|webp))`/gi,(_,path)=>{if(/\s(?:file:\/\/\/)?[a-z]:[\\/]/i.test(path)||(/^[a-z]+:/i.test(path)&&!/^file:/i.test(path)))return '`'+path+'`';const id=locals.length;locals.push(this.localFileMarkup(this.resolveOutputPath(path),path,true));return `@@LOCAL${id}@@`;});
      source=source.replace(/\[([^\]]+)\]\(([^)]+\.(?:svg|html?|css|md|pdf|txt|json|js|ts|py|png|jpe?g|webp))\)/gi,(whole,label,path)=>{if(/^[a-z]+:/i.test(path))return whole;const id=locals.length;locals.push(this.localFileMarkup(this.resolveOutputPath(path),label));return `@@LOCAL${id}@@`;});
      source=source.replace(/(@@LOCAL\d+@@)\s*[。．.](?=\s*(?:\n|$))/g,'$1');
      source=source.replace(/(^[^\n]+\|[^\n]+\n\|?\s*:?-{3,}[^\n]*\|[^\n]*\n(?:[^\n]*\|[^\n]*(?:\n|$))+)/gm,(raw)=>{const lines=raw.trim().split(/\r?\n/).filter(Boolean);if(lines.length<2)return raw;const cells=line=>line.replace(/^\|/,'').replace(/\|$/,'').split('|').map(value=>value.trim());const head=cells(lines[0]),body=lines.slice(2).map(cells);if(!head.length||!body.length)return raw;const table=`<div class="md-table-wrap"><table><thead><tr>${head.map(cell=>`<th>${this.escapeHtml(cell)}</th>`).join('')}</tr></thead><tbody>${body.map(row=>`<tr>${head.map((_,index)=>`<td>${this.escapeHtml(row[index]||'')}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;const id=tables.length;tables.push(table);return `\n@@TABLE${id}@@\n`;});
      let text=this.escapeHtml(source);
      text=text.replace(/^######\s+(.+)$/gm,'<h6>$1</h6>').replace(/^#####\s+(.+)$/gm,'<h5>$1</h5>').replace(/^####\s+(.+)$/gm,'<h4>$1</h4>').replace(/^###\s+(.+)$/gm,'<h3>$1</h3>').replace(/^##\s+(.+)$/gm,'<h2>$1</h2>').replace(/^#\s+(.+)$/gm,'<h1>$1</h1>');
      text=text.replace(/`([^`\n]+)`/g,'<code class="inline-code">$1</code>').replace(/\*\*([^*]+)\*\*/g,'<strong>$1</strong>').replace(/(?<!\*)\*([^*\n]+)\*/g,'<em>$1</em>').replace(/~~([^~]+)~~/g,'<del>$1</del>');
      text=text.replace(/\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g,'<a href="$2" target="_blank" rel="noreferrer">$1</a>');
      text=text.replace(/(^|[\s>])([A-Za-z]:[\\/][^<>\r\n]*?\.(?:docx?|xlsx?|pptx?|pdf|txt|md|csv|json|html?|css|js|ts|tsx|jsx|vue|cs|py|ps1|java|go|rs|cpp|c|h|xml|ya?ml|sql|png|jpe?g|webp|gif|bmp))(?=$|[\s<，。；、])/g,(match,prefix,path,offset,whole)=>{const codeOpen=whole.lastIndexOf('<code',offset),codeClose=whole.lastIndexOf('</code>',offset);if(codeOpen>codeClose)return match;const id=locals.length;locals.push(this.localFileMarkup(path));return `${prefix}@@LOCAL${id}@@`;});
      text=text.replace(/(@@LOCAL\d+@@)(?:&nbsp;|\s|<br>)*[。．.](?=(?:<br>|\s|$))/g,'$1');
      text=text.replace(/^&gt;\s?(.*)$/gm,'<blockquote>$1</blockquote>').replace(/^[-*]\s+(.+)$/gm,'<div class="md-list">• <span>$1</span></div>').replace(/^\d+\.\s+(.+)$/gm,'<div class="md-list numbered"><span>$1</span></div>');
      text=text.replace(/\n{3,}/g,'\n\n').replace(/\n/g,'<br>');
      text=text.replace(/(@@LOCAL\d+@@)(?:<br>|&nbsp;|\s)*[。．.]+(?=(?:<br>|\s|$))/g,'$1');
      blocks.forEach((block,index)=>{text=text.replace(`@@BLOCK${index}@@`,block);});locals.forEach((block,index)=>{text=text.replace(`@@LOCAL${index}@@`,block);});tables.forEach((table,index)=>{text=text.replace(`@@TABLE${index}@@`,table);});text=text.replace(/(<\/button>)(?:<br>|&nbsp;|\s)*[。．.]+(?=(?:<br>|\s|$))/g,'$1');return text;
    },
    async openInspector(tab){this.inspector.open=true;this.inspector.tab=tab;if(tab==='terminal'){await nextTick();await this.ensureTerminal();await this.resizeTerminal();}await this.refreshInspector();},
    async refreshInspector(){const tab=this.inspector.tab;try{if(tab==='runs')await this.syncRuns(true);else if(tab==='files')await this.loadTree(this.tree.path||'');else if(tab==='git')await this.refreshGit();else if(tab==='search')await this.searchTranscripts();else if(tab==='extensions')await this.loadExtensions();else if(tab==='memory')await this.loadMemories();else if(tab==='usage')await this.loadUsage();else if(tab==='health')await this.loadHealth();else if(tab==='checkpoints')await this.loadCheckpoints();else if(tab==='terminal')await this.ensureTerminal();else if(tab==='schedule')await this.loadSchedules();}catch(error){this.status=`加载${tab}失败：${error.message}`;}},
    async loadTree(path=''){this.tree.loading=true;try{const data=await this.api(`/api/workbench/tree?workspace=${encodeURIComponent(this.workspace)}&path=${encodeURIComponent(path)}`);this.tree={path:data.path||'',entries:data.entries||[],loading:false};}finally{this.tree.loading=false;}},
    treeParent(){const parts=(this.tree.path||'').split(/[\\/]/).filter(Boolean);parts.pop();this.loadTree(parts.join('\\'));},
    async openTreeEntry(entry){if(entry.directory){await this.loadTree(entry.path);return;}if(/\.(pdf|docx|xlsx|pptx)$/i.test(entry.path)){await this.openLocalFile(this.workspace.replace(/[\\/]$/,'')+'/'+entry.path);return;}try{const data=await this.api(`/api/workbench/file?workspace=${encodeURIComponent(this.workspace)}&path=${encodeURIComponent(entry.path)}`);this.selectedFile=data;this.fileContent=data.content||'';this.fileDirty=false;}catch(error){this.status='文件预览失败：'+error.message;}},
    async saveSelectedFile(){if(!this.selectedFile||!this.fileDirty)return;try{await this.api('/api/workbench/file',{method:'POST',body:{workspace:this.workspace,path:this.selectedFile.path,content:this.fileContent}});this.fileDirty=false;this.status=`已保存 ${this.selectedFile.path}（同时创建 .bak）`;await this.refreshGit();}catch(error){this.status='保存失败：'+error.message;}},
    async refreshGit(){this.git.loading=true;try{const data=await this.api(`/api/workbench/git/status?workspace=${encodeURIComponent(this.workspace)}`);Object.assign(this.git,data);await this.loadGitDiff(this.git.staged);}finally{this.git.loading=false;}},
    async loadGitDiff(staged=false){this.git.staged=!!staged;const data=await this.api(`/api/workbench/git/diff?workspace=${encodeURIComponent(this.workspace)}&staged=${staged?1:0}`);this.git.diff=data.diff||data.error||'没有差异';},
    async gitAction(action,paths=[]){if(action==='commit'&&!this.git.commitMessage.trim())return;try{const body={workspace:this.workspace,action,paths,message:this.git.commitMessage};await this.api('/api/workbench/git/action',{method:'POST',body});if(action==='commit')this.git.commitMessage='';this.status=`Git ${action} 已完成`;await this.refreshGit();}catch(error){this.status=`Git ${action} 失败：${error.message}`;}},
    async searchTranscripts(){this.transcriptSearching=true;try{const results=await this.api(`/api/workbench/transcripts?query=${encodeURIComponent(this.transcriptQuery)}`);this.transcriptResults=(Array.isArray(results)?results:[]).filter(item=>!this.isInternalRegenerationTranscript(item)&&!this.sessions.some(session=>session.archived&&(session.id===item.id||session.claudeSessionId===item.id)));}finally{this.transcriptSearching=false;}},
    async openTranscriptResult(item){if(this.sessions.some(value=>value.archived&&(value.id===item.id||value.claudeSessionId===item.id))){this.status='请在归档页面显式恢复会话';return;}await this.api(`/api/workbench/transcripts/${encodeURIComponent(item.id)}?workspace=${encodeURIComponent(item.workspace||'')}`);let session=this.sessions.find(value=>value.id===item.id);if(!session){session={id:item.id,claudeSessionId:item.id,title:item.title,workspace:item.workspace,createdAt:item.createdAt,updatedAt:item.updatedAt,started:true,transcript:true,allowedDirs:[],queue:[]};this.sessions.push(session);}this.workspace=item.workspace;this.inspector.open=false;await this.activateSession(item.id,true);},
    async loadExtensions(){this.extensions=await this.api(`/api/workbench/extensions?workspace=${encodeURIComponent(this.workspace)}`);},
    async scaffoldExtension(type){const label=type==='skill'?'Skill':'Subagent',name=this.promptUi(`新建共享 ${label}\n所有 Agent 核心共用此扩展。名称只能使用字母、数字、- 和 _`,'');if(name===null||!name.trim())return;try{const data=await this.api('/api/workbench/extensions/scaffold',{method:'POST',body:{workspace:this.workspace,type,name:name.trim()}});await this.loadExtensions();this.status=`已创建共享 ${label}：${data.name}`;await this.openLocalFile(data.path);}catch(error){this.status=`创建 ${label} 失败：${error.message}`;}},
    async importExtension(){if(!this.confirmUi('扩展可能包含提示词和脚本。发布版必须通过签名与权限声明校验；未签名开发包仅供本机可信开发使用，不会因此获得额外执行权限。继续选择 ZIP？'))return;this.extensionStatus='正在校验扩展包签名与兼容版本…';try{const data=await this.api('/api/workbench/extensions/import',{method:'POST',body:{workspace:this.workspace}});if(data.cancelled){this.extensionStatus='已取消导入';return;}await this.loadExtensions();this.extensionStatus=`已安装 ${data.type==='skill'?'Skill':'Subagent'}：${data.name} · ${data.signatureStatus}`;}catch(error){this.extensionStatus='扩展包被拒绝：'+error.message;}},
    async deleteExtension(type,item){if(!item||item.scope!=='project'||!this.confirmUi(`删除项目级 ${type==='skill'?'Skill':'Agent'}“${item.name}”？\n\n这会删除工作区 .claude 下对应文件。`))return;try{await this.api('/api/workbench/extensions/delete',{method:'POST',body:{workspace:this.workspace,type,name:item.name}});await this.loadExtensions();this.status=`已删除 ${item.name}`;}catch(error){this.status='删除扩展失败：'+error.message;}},
    async trustExtension(type,item,trusted=true){if(!item||item.scope!=='project')return;const verb=trusted?'信任':'撤销信任';if(!this.confirmUi(`${verb}项目级 ${type==='skill'?'Skill':'Agent'}“${item.name}”？\n\n${trusted?'工作台会记录当前内容指纹；文件变化后会自动重新隔离。':'后续任务将被阻止，直到重新信任或删除该扩展。'}`))return;try{await this.api('/api/workbench/extensions/trust',{method:'POST',body:{workspace:this.workspace,type,name:item.name,trusted}});await this.loadExtensions();this.extensionStatus=`已${verb} ${item.name}`;}catch(error){this.extensionStatus=`${verb}失败：${error.message}`;}},
    async trustControl(item,trusted=true){if(!item||!item.relativePath)return;const verb=trusted?'信任':'撤销信任';if(!this.confirmUi(`${verb}项目控制文件“${item.relativePath}”？\n\n${trusted?'仅会作为显式输入传给 Claude Code，不会恢复隐式加载。':'文件会继续由 --bare 隔离。'}`))return;try{await this.api('/api/workbench/extensions/trust',{method:'POST',body:{workspace:this.workspace,type:'control',name:item.relativePath,trusted}});await this.loadExtensions();this.extensionStatus=`已${verb}控制文件 ${item.relativePath}`;}catch(error){this.extensionStatus=`${verb}控制文件失败：${error.message}`;}},
    async pluginAction(action){let name='';if(action!=='list'){name=(this.promptUi(`${this.uiText(action==='install'?'安装':action==='update'?'更新':'卸载')} Plugin\n请输入 plugin@marketplace 标识`,'')||'').trim();if(!name)return;if(!/^[\w@./-]+$/.test(name)){this.extensionStatus='Plugin 标识只能包含字母、数字、@、点、斜杠、下划线和连字符';return;}}this.extensionStatus=`正在执行 claude plugin ${action}…`;try{const data=await this.api('/api/workbench/runtime/claude/command',{method:'POST',body:{workspace:this.workspace,kind:'plugin',action,target:name}});this.extensionStatus=(data.output||data.error||`exit ${data.exitCode}`).trim();await this.loadExtensions();}catch(error){this.extensionStatus=error.message;}},
    async testMcp(){this.extensionStatus='正在调用 claude mcp list…';try{const data=await this.api('/api/workbench/runtime/claude/command',{method:'POST',body:{workspace:this.workspace,kind:'mcp-list'}});this.extensionStatus=(data.output||data.error||`exit ${data.exitCode}`).trim();}catch(error){this.extensionStatus=error.message;}},
    async loadUsage(){this.usage=await this.api(`/api/workbench/usage?workspace=${encodeURIComponent(this.workspace)}`);},
    async loadMemories(){this.memories=await this.api(`/api/workbench/memories?workspace=${encodeURIComponent(this.workspace)}`);},
    editMemory(item=null){this.memoryDraft=item?{editing:true,id:item.id,title:item.title,content:item.content,active:item.active!==false,saving:false,error:''}:{editing:true,id:'',title:'',content:'',active:true,saving:false,error:''};nextTick(()=>document.querySelector('.memory-editor input')?.focus());},
    cancelMemoryEdit(){this.memoryDraft={editing:false,id:'',title:'',content:'',active:true,saving:false,error:''};},
    async saveMemory(){const draft=this.memoryDraft,title=draft.title.trim(),content=draft.content.trim();draft.error='';if(!title||title.length>120){draft.error='标题必须为 1–120 个字符';return;}if(!content||content.length>8000){draft.error='正文必须为 1–8,000 个字符';return;}draft.saving=true;try{await this.api('/api/workbench/memories',{method:'POST',body:{workspace:this.workspace,id:draft.id,title,content,active:draft.active}});this.cancelMemoryEdit();await this.loadMemories();this.status='工作区长期记忆已保存；启用项会从下一轮开始注入';this.scheduleContextPreview();}catch(error){draft.error=error.message;}finally{draft.saving=false;}},
    async toggleMemory(item){try{await this.api('/api/workbench/memories/state',{method:'POST',body:{workspace:this.workspace,id:item.id,active:!item.active}});await this.loadMemories();this.status=item.active?'记忆已停用，后续 Run 不再注入':'记忆已启用，将从下一轮开始注入';this.scheduleContextPreview();}catch(error){this.status='修改记忆状态失败：'+error.message;}},
    async deleteMemory(item){if(!this.confirmUi(`永久删除长期记忆“${item.title}”？历史 Run 中只保留当时的哈希与标题证据。`))return;try{await this.api('/api/workbench/memories/delete',{method:'POST',body:{workspace:this.workspace,id:item.id}});if(this.memoryDraft.id===item.id)this.cancelMemoryEdit();await this.loadMemories();this.status='长期记忆已永久删除';this.scheduleContextPreview();}catch(error){this.status='删除记忆失败：'+error.message;}},
    async loadHealth(){this.health=await this.api(`/api/workbench/health?workspace=${encodeURIComponent(this.workspace)}`);if(!this.health.metrics)this.health.metrics=await this.api('/api/workbench/metrics').catch(()=>null);if(this.health.claudeRuntime)this.claudeRuntime={...this.claudeRuntime,...this.health.claudeRuntime};},
    async loadClaudeRuntime(probe=false){this.claudeRuntime.probing=!!probe;try{const data=await this.api(`/api/workbench/runtime/claude${probe?'?probe=1&selectedOnly=1':''}`);this.claudeRuntime={...this.claudeRuntime,...data,probing:false};return data;}finally{this.claudeRuntime.probing=false;}},
    coreStatus(item){if(item.id==='api')return this.selectedProvider?.text?.enabled&&this.settings.model&&this.selectedProvider.text.protocol==='openai'?this.t('builtIn'):this.t('connectService');return this.t(item.status);},
    async useDirectApi(){this.settings.workerHarness='api';this.settings.permissionMode=this.selectedModelCapability?.tools===false?'readonly':'edit';await this.workerHarnessChanged();if(!this.selectedProvider?.text?.enabled||!this.settings.model||this.selectedProvider.text.protocol!=='openai')this.openSettings('api');},
    async useExistingAccount(){const item=this.runtimeChoices.find(x=>['codex','antigravity','kimi','opencode','qwen','grok','trae'].includes(x.id)&&['detected','checked'].includes(x.status));if(!item){this.status=this.t('noAccountTool');return;}this.settings.workerHarness=item.id;await this.workerHarnessChanged();},
    async loadRuntimeSetup(){try{this.runtimePlans=await this.api('/api/workbench/runtime/setup');if(this.runtimeInstalling&&!this.runtimeSetupPoll){this.runtimeSetupPoll=setTimeout(async()=>{this.runtimeSetupPoll=null;await this.loadRuntimeSetup();if(!this.runtimeInstalling)await this.loadAgentRuntimes(false);},1500);}}catch(error){this.status=error.message;}},
    async installRuntime(item){if(!this.confirmUi(`${this.t('installConfirm')}\n${item.name}\n${item.url}\n${item.downloadSource}\n${item.license}\n${item.destination}\n${this.t('installNotice')}`))return;try{await this.api('/api/workbench/runtime/setup',{method:'POST',body:{id:item.id,accepted:true}});await this.loadRuntimeSetup();}catch(error){this.status=error.message;}},
    async loadAgentRuntimes(probe=false){this.agentRuntime.probing=!!probe;try{const data=await this.api(`/api/workbench/runtime/agents${probe?'?probe=1':''}`);this.agentRuntime={...this.agentRuntime,...data,probing:false};this.claudeRuntime={...this.claudeRuntime,...(data.claude||{}) };this.loadRuntimeSetup();return data;}finally{this.agentRuntime.probing=false;}},
    async workerHarnessChanged(){if(this.settings.workerHarness!=='auto')this.settings.lastWorkerHarness=this.settings.workerHarness;await this.saveSettings();await this.loadAgentRuntimes(true);this.status=this.agentRuntime.available?`Agent Worker 已切换为 ${this.agentRuntime.selected}`:'所选 Agent Worker 当前不可用';},
    async configureClaudeRuntime(){this.claudeRuntime.probing=true;try{const data=await this.api('/api/workbench/runtime/claude/configure',{method:'POST',body:{}});if(data.cancelled)return;this.claudeRuntime={...this.claudeRuntime,...data,probing:false};this.status=`Claude Code Runtime 已就绪${data.version?' · '+data.version:''}`;}catch(error){this.status='Claude Code Runtime 配置失败：'+error.message;}finally{this.claudeRuntime.probing=false;}},
    async resetClaudeRuntime(){if(!this.confirmUi('清除手动选择的 Claude Code 路径并重新自动探测？'))return;this.claudeRuntime.probing=true;try{const data=await this.api('/api/workbench/runtime/claude/reset',{method:'POST',body:{}});this.claudeRuntime={...this.claudeRuntime,...data,probing:false};this.status=data.available?'已恢复自动探测':'自动探测未找到 Claude Code';}catch(error){this.status='重置 Runtime 失败：'+error.message;}finally{this.claudeRuntime.probing=false;}},
    async exportDiagnostics(){try{this.status='正在生成已脱敏的本地诊断包…';const data=await this.api('/api/workbench/diagnostics/export',{method:'POST',body:{workspace:this.workspace}});this.health={...this.health,diagnosticBundle:data.path,diagnosticRedacted:data.redacted};this.status='诊断包已生成（仅保存在本机）';}catch(error){this.status='生成诊断包失败：'+error.message;}},
    async loadCheckpoints(){if(!this.currentSession?.started){this.checkpoints=[];return;}this.checkpoints=await this.api(`/api/workbench/checkpoints?sessionId=${encodeURIComponent(this.currentSession.claudeSessionId||this.currentSession.id)}`).catch(()=>[]);},
    async createCheckpoint(){if(!this.currentSession?.started)return;const label=this.promptUi('检查点名称','手动检查点');if(label===null)return;try{await this.api('/api/workbench/checkpoints',{method:'POST',body:{sessionId:this.currentSession.claudeSessionId||this.currentSession.id,workspace:this.currentSession.workspace||this.workspace,label}});await this.loadCheckpoints();this.status='检查点已保存';}catch(error){this.status='创建检查点失败：'+error.message;}},
    async restoreCheckpoint(item,fork=false){if(!this.confirmUi(fork?'从此检查点创建一个新的会话分支？':'恢复后会覆盖当前 transcript；系统会自动保留恢复前备份。继续吗？'))return;try{const data=await this.api('/api/workbench/checkpoints/restore',{method:'POST',body:{sessionId:this.currentSession.claudeSessionId||this.currentSession.id,workspace:this.currentSession.workspace||this.workspace,checkpointId:item.id,fork}});if(fork){await this.syncTranscripts();await this.activateSession(data.sessionId,true);}else await this.activateSession(this.activeSessionId,true);this.status=fork?'已创建会话分支':'已恢复检查点';}catch(error){this.status='恢复检查点失败：'+error.message;}},
    async handleClipboardPaste(event){const items=[...(event.clipboardData?.items||[])],image=items.find(item=>item.type?.startsWith('image/'));if(!image||!this.canAttachFiles)return;event.preventDefault();const file=image.getAsFile();if(!file)return;const reader=new FileReader();reader.onload=async()=>{try{const data=await this.api('/api/workbench/clipboard',{method:'POST',body:{mime:file.type,data:reader.result}});const reason=this.attachmentUnsupportedReason(data.path);if(reason){this.attachmentNotice=reason;return;}this.attachments.push(data.path);this.loadAttachmentPreviews([data.path]);this.status='已从剪贴板添加图片';}catch(error){this.status='粘贴图片失败：'+error.message;}};reader.readAsDataURL(file);},
    async ensureXtermView(){
      await nextTick();const host=this.$refs.xtermHost;if(!host||!globalThis.Terminal)return;
      if(terminalView&&terminalView.element?.parentElement!==host){terminalView.dispose();terminalView=null;terminalFitAddon=null;terminalSearchAddon=null;}
      if(!terminalView){
        try{
        terminalView=new globalThis.Terminal({cursorBlink:true,cursorStyle:'bar',fontFamily:'Cascadia Mono, Consolas, monospace',fontSize:11,lineHeight:1.18,scrollback:10000,allowProposedApi:false,convertEol:false,theme:{background:'#151716',foreground:'#c4cfcb',cursor:'#df8b69',selectionBackground:'#586a6455',black:'#1b1d1c',red:'#d06c68',green:'#7ca982',yellow:'#c7a56a',blue:'#7093b8',magenta:'#aa84b8',cyan:'#70aaa3',white:'#d7ddd9'}});
        const FitCtor=globalThis.FitAddon?.FitAddon||globalThis.FitAddon,SearchCtor=globalThis.SearchAddon?.SearchAddon||globalThis.SearchAddon;
        if(typeof FitCtor==='function'){terminalFitAddon=new FitCtor();terminalView.loadAddon(terminalFitAddon);}
        if(typeof SearchCtor==='function'){terminalSearchAddon=new SearchCtor();terminalView.loadAddon(terminalSearchAddon);terminalSearchAddon.onDidChangeResults(value=>{this.terminalSearchResult={resultIndex:value.resultIndex,total:value.resultCount};});}
        terminalView.open(host);
        if(this.terminalOutput)terminalView.write(this.terminalOutput);
        terminalView.onData(data=>{if(!this.terminalId)return;terminalInputQueue=terminalInputQueue.then(()=>this.api('/api/workbench/terminal/write',{method:'POST',body:{id:this.terminalId,command:data,submit:false}})).catch(error=>{this.status='终端输入失败：'+error.message;});});
        terminalView.onResize(size=>{this.terminalColumns=size.cols;this.terminalRows=size.rows;if(this.terminalId)this.api('/api/workbench/terminal/resize',{method:'POST',body:{id:this.terminalId,columns:size.cols,rows:size.rows}}).catch(()=>{});});
        }catch(error){terminalView=null;terminalFitAddon=null;terminalSearchAddon=null;this.terminalOutput='xterm.js 初始化失败：'+(error?.message||error);host.textContent=this.terminalOutput;host.classList.add('terminal-init-error');this.status=this.terminalOutput;return;}
      }
      terminalFitAddon?.fit();terminalView.focus();
    },
    searchTerminal(previous=false){if(!terminalSearchAddon)return;const value=this.terminalSearch||'';if(!value){this.clearTerminalSearch();return;}const options={caseSensitive:false,incremental:true,decorations:{matchBackground:'#67584b',activeMatchBackground:'#c87855',matchBorder:'#8e7561',activeMatchBorder:'#f1ae8e'}};if(previous)terminalSearchAddon.findPrevious(value,options);else terminalSearchAddon.findNext(value,options);},
    clearTerminalSearch(){this.terminalSearch='';this.terminalSearchResult={resultIndex:-1,total:0};terminalSearchAddon?.clearDecorations();terminalView?.clearSelection();},
    async loadTerminalProfiles(){if(this.terminalProfiles.length)return;this.terminalProfiles=await this.api('/api/workbench/terminal/profiles').catch(()=>[]);if(!this.terminalProfiles.some(item=>item.id===this.terminalShell))this.terminalShell=this.terminalProfiles[0]?.id||'cmd';},
    async changeTerminalShell(){if(this.terminalId){await this.api('/api/workbench/terminal/stop',{method:'POST',body:{id:this.terminalId}}).catch(()=>{});this.terminalId='';this.terminalActiveShell='';}await this.ensureTerminal();},
    async ensureTerminal(){await this.ensureXtermView();await this.loadTerminalProfiles();if(this.terminalId&&this.terminalWorkspace.toLowerCase()===this.workspace.toLowerCase()&&this.terminalActiveShell===this.terminalShell){await this.resizeTerminal();return;}try{if(this.terminalId)await this.api('/api/workbench/terminal/stop',{method:'POST',body:{id:this.terminalId}}).catch(()=>{});const data=await this.api('/api/workbench/terminal/start',{method:'POST',body:{workspace:this.workspace,shell:this.terminalShell}});this.terminalId=data.id;this.terminalWorkspace=data.workspace;this.terminalActiveShell=data.shell||this.terminalShell;this.terminalGrid=[[]];this.terminalRow=0;this.terminalColumn=0;this.terminalOutput='';terminalView?.reset();await this.resizeTerminal();await this.pollTerminal(true);}catch(error){this.terminalOutput=`终端启动失败：${error.message}`;terminalView?.writeln('\r\n'+this.terminalOutput);}},
    async resizeTerminal(){if(!this.terminalId)return;await nextTick();if(terminalFitAddon&&terminalView){terminalFitAddon.fit();const columns=terminalView.cols,rows=terminalView.rows;if(columns===this.terminalColumns&&rows===this.terminalRows)return;this.terminalColumns=columns;this.terminalRows=rows;try{await this.api('/api/workbench/terminal/resize',{method:'POST',body:{id:this.terminalId,columns,rows}});}catch(_){}return;}const node=document.querySelector('.terminal-output');if(!node)return;const style=getComputedStyle(node),font=parseFloat(style.fontSize)||10,line=parseFloat(style.lineHeight)||16,columns=Math.max(40,Math.min(300,Math.floor((node.clientWidth-24)/(font*.61)))),rows=Math.max(12,Math.min(120,Math.floor((node.clientHeight-20)/line)));if(columns===this.terminalColumns&&rows===this.terminalRows)return;this.terminalColumns=columns;this.terminalRows=rows;try{await this.api('/api/workbench/terminal/resize',{method:'POST',body:{id:this.terminalId,columns,rows}});}catch(_){ }},
    terminalCharWidth(ch){const cp=ch.codePointAt(0);if(cp===0)return 0;if(cp>=0x1100&&(cp<=0x115f||cp===0x2329||cp===0x232a||(cp>=0x2e80&&cp<=0xa4cf&&cp!==0x303f)||(cp>=0xac00&&cp<=0xd7a3)||(cp>=0xf900&&cp<=0xfaff)||(cp>=0xfe10&&cp<=0xfe19)||(cp>=0xfe30&&cp<=0xfe6f)||(cp>=0xff00&&cp<=0xff60)||(cp>=0xffe0&&cp<=0xffe6)||(cp>=0x1f300&&cp<=0x1faff)||(cp>=0x20000&&cp<=0x3fffd)))return 2;return 1;},
    feedTerminal(value){
      let i=0;const ensure=row=>{while(this.terminalGrid.length<=row)this.terminalGrid.push([]);};
      while(i<value.length){
        if(value[i]==='\x1b'&&value[i+1]===']'){const bell=value.indexOf('\x07',i+2),st=value.indexOf('\x1b\\',i+2);i=bell>=0&&(st<0||bell<st)?bell+1:st>=0?st+2:value.length;continue;}
        if(value[i]==='\x1b'&&value[i+1]==='['){
          const match=value.slice(i).match(/^\x1b\[([0-9;?]*)([ -\/]*)?([@-~])/);
          if(match){const parts=match[1].replace(/^\?/,'').split(';').map(x=>parseInt(x||'0',10)),n=parts[0]||1,cmd=match[3];if(cmd==='H'||cmd==='f'){this.terminalRow=Math.max(0,(parts[0]||1)-1);this.terminalColumn=Math.max(0,(parts[1]||1)-1);ensure(this.terminalRow);}else if(cmd==='A')this.terminalRow=Math.max(0,this.terminalRow-n);else if(cmd==='B'){this.terminalRow+=n;ensure(this.terminalRow);}else if(cmd==='C')this.terminalColumn+=n;else if(cmd==='D')this.terminalColumn=Math.max(0,this.terminalColumn-n);else if(cmd==='G')this.terminalColumn=Math.max(0,n-1);else if(cmd==='J'&&(parts[0]===2||parts[0]===3)){this.terminalGrid=[[]];this.terminalRow=0;this.terminalColumn=0;}else if(cmd==='K'){ensure(this.terminalRow);if(parts[0]===2)this.terminalGrid[this.terminalRow]=[];else this.terminalGrid[this.terminalRow].splice(this.terminalColumn);}i+=match[0].length;continue;}
        }
        const cp=value.codePointAt(i),ch=String.fromCodePoint(cp);i+=ch.length;
        if(ch==='\r'){this.terminalColumn=0;continue;}if(ch==='\n'){this.terminalRow++;this.terminalColumn=0;ensure(this.terminalRow);continue;}
        if(ch==='\b'){this.terminalColumn=Math.max(0,this.terminalColumn-1);ensure(this.terminalRow);if(this.terminalGrid[this.terminalRow][this.terminalColumn]==='\u0000')this.terminalColumn=Math.max(0,this.terminalColumn-1);continue;}
        if(ch==='\t'){this.terminalColumn+=8-(this.terminalColumn%8);continue;}if(cp<32)continue;
        ensure(this.terminalRow);const line=this.terminalGrid[this.terminalRow];while(line.length<this.terminalColumn)line.push(' ');
        const width=this.terminalCharWidth(ch);line[this.terminalColumn]=ch;if(width===2)line[this.terminalColumn+1]='\u0000';this.terminalColumn+=width;
        if(this.terminalColumn>=this.terminalColumns){this.terminalRow++;this.terminalColumn=0;ensure(this.terminalRow);}
        if(this.terminalGrid.length>2000){const remove=this.terminalGrid.length-1600;this.terminalGrid.splice(0,remove);this.terminalRow=Math.max(0,this.terminalRow-remove);}
      }
      this.terminalOutput=this.terminalGrid.map(line=>line.filter(ch=>ch!=='\u0000').join('').replace(/\s+$/,'')).join('\n');
    },
    async pollTerminal(force=false){if(!this.terminalId||(!force&&(!this.inspector.open||this.inspector.tab!=='terminal')))return;try{const data=await this.api(`/api/workbench/terminal/poll?id=${encodeURIComponent(this.terminalId)}`);if(data.output){this.terminalOutput=(this.terminalOutput+data.output).slice(-1000000);if(terminalView)terminalView.write(data.output);else this.feedTerminal(data.output);}if(!data.alive)this.terminalId='';}catch(_){ }},
    async runTerminal(){const command=this.terminalCommand.trim();if(!command||this.terminalRunning)return;this.terminalRunning=true;this.terminalCommand='';try{await this.ensureTerminal();await this.api('/api/workbench/terminal/write',{method:'POST',body:{id:this.terminalId,command}});await this.pollTerminal(true);}catch(error){this.terminalOutput+=`错误：${error.message}\n`;}finally{this.terminalRunning=false;}},
    async sendTerminalKey(command){try{await this.ensureTerminal();await this.api('/api/workbench/terminal/write',{method:'POST',body:{id:this.terminalId,command,submit:false}});await this.pollTerminal(true);}catch(error){this.status=`终端交互失败：${error.message}`;}},
    async openWorkspacePage(page){this.view=page;this.inspector.open=false;if(page==='schedule')await this.loadSchedules();else if(page==='plugins'){this.loadCachedCuratedDescriptions();await Promise.all([this.loadExtensions(),this.loadDshCatalog()]);}} ,
    async loadDshCatalog(){try{this.dshCatalog=await this.api('/api/workbench/extensions/dsh-catalog');}catch(error){this.dshCatalog={items:[],error:error.message,source:'npmjs.org · @deepseek-ai'};}},
    async refreshCuratedDescriptions(){if(this.curatedRefreshing)return;this.curatedRefreshing=true;try{const result=await this.api('/api/workbench/extensions/curated-descriptions',{method:'POST',body:{items:this.curatedCatalog}});const byUrl=new Map((result.items||[]).map(item=>[item.url,item]));this.curatedCatalog=this.curatedCatalog.map(item=>({...item,...(byUrl.get(item.url)||{})}));localStorage.setItem('workbench-curated-descriptions',JSON.stringify(this.curatedCatalog));this.status='精选来源描述已刷新并保存到本机';}catch(error){const cached=localStorage.getItem('workbench-curated-descriptions');if(cached){try{this.curatedCatalog=JSON.parse(cached);this.status='刷新失败，已回退到本机保存的精选来源描述';}catch(_){this.status='刷新失败，已回退到当前内置描述';}}else this.status='刷新失败，已回退到当前内置描述；请打开官方来源自行查看';}finally{this.curatedRefreshing=false;}},
    loadCachedCuratedDescriptions(){try{const cached=localStorage.getItem('workbench-curated-descriptions');if(cached){const parsed=JSON.parse(cached);if(Array.isArray(parsed))this.curatedCatalog=this.curatedCatalog.map(item=>({...item,...(parsed.find(value=>value.url===item.url)||{})}));}}catch(_){}} ,
    async tryCreateScheduleFromPrompt(text){const raw=String(text||'').trim();if(!/^(?:请)?(?:每小时|每天|每周|明天|提醒我)/.test(raw))return false;let frequency='',at=new Date(Date.now()+3600000),description=raw;const time=raw.match(/(?:上午|下午)?\s*(\d{1,2})[:：点](\d{1,2})?/);const weekdayMatch=raw.match(/^每周([一二三四五六日天])/),weekday=weekdayMatch?({一:1,二:2,三:3,四:4,五:5,六:6,日:0,天:0}[weekdayMatch[1]]):null;if(/^每小时/.test(raw)){frequency='hourly';description=raw.replace(/^每小时(?:都)?/,'');}else if(/^每天/.test(raw)){frequency='daily';description=raw.replace(/^每天(?:都)?/,'');}else if(/^每周/.test(raw)){frequency='weekly';description=raw.replace(/^每周(?:[一二三四五六日天])?(?:都)?/,'');}else if(/^明天/.test(raw)){frequency='once';at=new Date();at.setDate(at.getDate()+1);description=raw.replace(/^明天/,'');}else if(/^提醒我/.test(raw)&&/明天/.test(raw)){frequency='once';at=new Date();at.setDate(at.getDate()+1);}else return false;if(time){let hour=Number(time[1]);if(/下午/.test(raw)&&hour<12)hour+=12;if(hour>23||Number(time[2]||0)>59)return false;at.setHours(hour,Number(time[2]||0),0,0);description=description.replace(time[0],'').trim();}else if(frequency==='daily'||frequency==='weekly'){at.setHours(9,0,0,0);}if(frequency==='weekly'&&weekday!==null){const offset=(weekday-at.getDay()+7)%7;at.setDate(at.getDate()+offset);}if(frequency!=='once'&&at.getTime()<=Date.now())at.setDate(at.getDate()+(frequency==='weekly'?7:1));if(frequency==='hourly')at=new Date(Date.now()+3600000);description=description.replace(/^(?:提醒我|检查|监控|运行|执行)\s*/,'').trim();if(description.length<3)return false;await this.loadSchedules();this.openScheduleEditor();const f=this.scheduleEditor;f.title=description.slice(0,36);f.text=description;f.frequency=frequency;f.repeatMinutes={once:0,hourly:60,daily:1440,weekly:10080}[frequency];f.weekdays=frequency==='weekly'?[weekday??at.getDay()]:[];f.at=new Date(at.getTime()-at.getTimezoneOffset()*60000).toISOString().slice(0,16);await this.saveScheduleEditor();if(f.error){this.status='自动创建定时任务失败：'+f.error;return false;}this.prompt='';await this.openWorkspacePage('schedule');this.status='已根据请求创建定时任务';return true;},
    extensionScopeLabel(scope){return ({shared:'所有 Agent 共享',user:'Claude 专属',project:'当前项目',codex:'Codex 专属',agents:'Agent 共享',local:'本机'}[scope]||scope||'本机');},
    async openPluginDetail(kind,item){this.pluginDetail={kind,item,content:'',error:'',downloading:false};if(kind==='curated'){this.pluginDetail.content=`来源：${item.url}\n发布者：${item.publisher}\n${item.agent==='DSHarness'?`来源仓库：https://github.com/deepseek-ai/deepseek-harness\n该包将先进入隔离暂存；下载不会运行包内代码。`:''}\n安装前请核对项目权限、仓库与版本。`;return;}if(kind==='mcp'){this.pluginDetail.content=JSON.stringify(item.server,null,2);return;}try{const data=await this.api(`/api/workbench/extensions/content?workspace=${encodeURIComponent(this.workspace)}&kind=${encodeURIComponent(kind)}&name=${encodeURIComponent(kind==='plugin'?item.id:item.name)}&itemPath=${encodeURIComponent(item.path)}`);if(this.pluginDetail?.item===item)this.pluginDetail.content=data.content||'';}catch(error){if(this.pluginDetail?.item===item)this.pluginDetail.error=error.message;}},
    async downloadDshPackage(){const detail=this.pluginDetail,item=detail?.item;if(detail?.kind!=='curated'||item?.agent!=='DSHarness'||detail.downloading)return;detail.downloading=true;detail.error='';try{const result=await this.api('/api/workbench/extensions/dsh-download',{method:'POST',body:{name:item.name,version:item.version}});if(this.pluginDetail!==detail)return;item.downloaded=result;detail.content+=`\n\n适用范围：仅支持 DSHarness，已按 Agent 专属包暂存，不可供其他内核使用。\n已校验并暂存\n路径：${result.path}\nSHA-512：${result.integrity}\n代码未执行。`;this.status=`${item.name}@${item.version} 已作为 DSHarness 专属包安全暂存；其他内核不支持`; }catch(error){if(this.pluginDetail===detail)detail.error=error.message;}finally{if(this.pluginDetail===detail)detail.downloading=false;}},
    async copyDshBashCommand(){const command=this.pluginDetail?.item?.downloaded?.bashCommand;if(!command)return;try{await navigator.clipboard.writeText(command);this.status='完整性校验 Bash 下载命令已复制';}catch(_){this.status='无法访问剪贴板；请从详情内容复制命令';}},
    async startDshAdaptation(){const detail=this.pluginDetail,item=detail?.item;if(detail?.kind!=='curated'||item?.agent!=='DSHarness')return;const downloaded=item.downloaded;await this.newSession();const session=this.currentSession;if(!session)return;session.title=`转换 DSHarness 包为共享资产 ${item.name}`;session.workspace=this.workspace;const artifact=downloaded?.path||'';this.prompt=`请将 DSHarness 包 ${item.name}@${item.version} 转换为共享 Skill、MCP 库或插件，供所有支持内核使用。\n\n原始包范围：仅支持 DSHarness，原始包必须继续保留在 Agent 专属隔离区，不得直接复制到共享区。\n官方来源：https://github.com/deepseek-ai/deepseek-harness\n${artifact?`已下载并校验的隔离包：${artifact}`:`请先用 Bash 从 npm 官方 registry 拉取该精确包版本并校验完整性。`}\n\n请只读检查包内容、manifest、依赖、脚本、工具、事件和权限，不要执行安装脚本、插件代码或包内命令。然后在软件内生成共享转换产物：能标准化的文本步骤写入共享 Skill，能明确声明且经权限审查的工具配置转换为共享 MCP，其他可复用功能转换为带广义接口的共享插件。每个产物都要写明来源版本、适配内核、权限、转换证据和回滚信息。\n\n必须输出逐项转换报告：auto-adapted、conversation-converted、partially-converted、unsupported。凡是对话后仍无法转换为广义接口的能力，必须明确列出能力名称、失败原因、风险和仍仅支持 DSHarness 的结论；不得宣称整个原包已经跨内核兼容。`;await this.saveSessions();await this.saveDraft();this.pluginDetail=null;this.view='chat';this.status='已新建对话转换任务；将把可转换能力写入共享 Skill、MCP 或插件，并报告无法适配项';nextTick(()=>document.querySelector('.composer textarea')?.focus());},
    openCatalogSource(url){const official=this.curatedCatalog.some(item=>item.url===url),dshPackage=/^https:\/\/www\.npmjs\.com\/package\/@deepseek-ai\/dsh[\w-]*$/.test(url);if(!official&&!dshPackage)return;window.open(url,'_blank','noopener,noreferrer');},
    openScheduleEditor(item=null){const date=item?.at?new Date(item.at):new Date(Date.now()+3600000);const local=new Date(date.getTime()-date.getTimezoneOffset()*60000).toISOString().slice(0,16);const repeat=Number(item?.repeatMinutes||0);this.scheduleEditor={open:true,id:item?.id||'',title:item?.title||'',text:item?.text||'',at:local,frequency:item?.frequency||(repeat===0?'once':repeat===60?'hourly':repeat===1440?'daily':repeat===10080?'weekly':'custom'),repeatMinutes:repeat||1440,weekdays:Array.isArray(item?.weekdays)?item.weekdays.map(Number):[date.getDay()],location:'local',sessionMode:item?.sessionMode||'new',notification:item?.notification||'important',enabled:item?.enabled!==false,targetSessionId:item?.sessionId||'',targetWorkspace:item?.workspace||'',error:''};},
    toggleScheduleDay(day){const list=this.scheduleEditor.weekdays;this.scheduleEditor.weekdays=list.includes(day)?list.filter(value=>value!==day):[...list,day].sort((a,b)=>a-b);},
    async saveScheduleEditor(){const f=this.scheduleEditor;f.error='';if(!f.title.trim()||!f.text.trim()||!f.at){f.error='请填写标题、描述和首次运行时间';return;}const at=new Date(f.at);if(!Number.isFinite(at.getTime())){f.error='首次运行时间无效';return;}const repeat={once:0,hourly:60,daily:1440,weekly:10080,custom:Math.max(1,Number(f.repeatMinutes)||0)}[f.frequency];if(f.frequency==='custom'&&(!Number.isSafeInteger(Number(f.repeatMinutes))||Number(f.repeatMinutes)<1)){f.error='自定义间隔至少为 1 分钟';return;}if(f.frequency==='weekly'&&!f.weekdays.length){f.error='请至少选择一个星期';return;}const previous=this.scheduler.find(item=>item.id===f.id),targetSession=f.targetSessionId||this.activeSessionId,targetWorkspace=f.targetWorkspace||this.sessions.find(value=>value.id===targetSession)?.workspace||this.workspace;const item={...(previous||{}),id:f.id||crypto.randomUUID(),title:f.title.trim(),text:f.text.trim(),at:at.toISOString(),frequency:f.frequency,repeatMinutes:repeat,weekdays:f.frequency==='weekly'?f.weekdays:[],sessionMode:f.sessionMode,notification:f.notification,enabled:f.enabled,workspace:targetWorkspace,sessionId:f.sessionMode==='current'?targetSession:'',providerId:this.settings.providerId,providerName:this.selectedProvider?.name||this.settings.providerId,model:this.settings.model,effort:this.settings.effort,modelRequestTimeoutSeconds:Math.max(30,Math.min(600,Number(this.settings.modelRequestTimeoutSeconds)||180)),maxTurns:Number(this.settings.maxTurns)||100,workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode,allowedTools:this.settings.permissionMode==='scoped'?this.toolList(this.settings.allowedTools):[],disallowedTools:this.toolList(this.settings.disallowedTools),maxRetries:previous?.maxRetries??3,conflictPolicy:'queue'};const snapshot=[...this.scheduler.filter(value=>value.id!==item.id),item];try{await this.api('/api/workbench/schedules',{method:'POST',body:snapshot});this.scheduler=snapshot;this.scheduleEditor.open=false;await this.loadSchedules();this.status='定时任务已保存';}catch(error){f.error=error.message;}},
    async deleteScheduleEditor(){const id=this.scheduleEditor.id;if(!id)return;if(!this.confirmUi('删除这条定时任务？运行记录仍会保留。'))return;const snapshot=this.scheduler.filter(item=>item.id!==id);try{await this.api('/api/workbench/schedules',{method:'POST',body:snapshot});this.scheduler=snapshot;this.scheduleEditor.open=false;await this.loadSchedules();}catch(error){this.scheduleEditor.error=error.message;}},
    saveSchedules(){const snapshot=JSON.parse(JSON.stringify(this.scheduler));localStorage.setItem('claude-workbench-scheduler',JSON.stringify(snapshot));return this.api('/api/workbench/schedules',{method:'POST',body:snapshot});},
    async loadSchedules(){const data=await this.api('/api/workbench/schedules').catch(()=>null);if(Array.isArray(data))this.scheduler=data;},
    async addSchedule(){const text=this.scheduleForm.text.trim(),at=this.scheduleForm.at;if(!text||!at)return;this.scheduler.push({id:crypto.randomUUID(),text,at:new Date(at).toISOString(),repeatMinutes:Number(this.scheduleForm.repeatMinutes||0),maxRetries:Number(this.scheduleForm.maxRetries??3),conflictPolicy:this.scheduleForm.conflictPolicy||'queue',workspace:this.workspace,sessionId:this.activeSessionId,providerId:this.settings.providerId,providerName:this.selectedProvider?.name||this.settings.providerId,model:this.settings.model,effort:this.settings.effort,modelRequestTimeoutSeconds:Math.max(30,Math.min(600,Number(this.settings.modelRequestTimeoutSeconds)||180)),maxTurns:Number(this.settings.maxTurns)||100,workerHarness:this.settings.workerHarness||'auto',workerModel:this.settings.workerModel||'',permissionMode:this.settings.permissionMode,allowedTools:this.settings.permissionMode==='scoped'?this.toolList(this.settings.allowedTools):[],disallowedTools:this.toolList(this.settings.disallowedTools),enabled:true});await this.saveSchedules();this.scheduleForm={text:'',at:'',repeatMinutes:0,maxRetries:3,conflictPolicy:'queue'};await this.loadSchedules();this.status='后台调度已保存，并锁定当前 Provider、模型和权限配置';},
    async removeSchedule(id){this.scheduler=this.scheduler.filter(item=>item.id!==id);await this.saveSchedules();},
    async replaySchedule(item){try{await this.api('/api/workbench/schedules/replay',{method:'POST',body:{id:item.id}});await this.loadSchedules();this.status='失败任务已重新放入调度队列';}catch(error){this.status='重放失败：'+error.message;}},
    scheduleState(item){return ({scheduled:'等待执行',running:'正在领取',retry:'等待重试',completed:'已完成',dead_letter:'失败箱',disabled:'已停用'})[item?.state]||item?.state||'等待执行';},
    scheduleRunId(item){return item?.activeRunId||item?.lastRunId||'';},
    async openScheduleEvidence(item){const runId=this.scheduleRunId(item);if(!runId){this.status='这条调度还没有关联 Run';return;}if(!this.scheduleEvidence.open)this.rememberDialogFocus('schedule-evidence');this.scheduleEvidence={open:true,loading:true,runId,schedule:JSON.parse(JSON.stringify(item)),evidence:null,error:''};this.focusDialog('scheduleEvidenceDialog');try{const evidence=await this.loadRunEvidence(runId);if(this.scheduleEvidence.runId!==runId)return;if(!evidence)throw new Error('后端没有返回该 Run 的证据');this.scheduleEvidence.evidence=evidence;}catch(error){if(this.scheduleEvidence.runId===runId)this.scheduleEvidence.error=error?.message||String(error);}finally{if(this.scheduleEvidence.runId===runId)this.scheduleEvidence.loading=false;}},
    closeScheduleEvidence(){this.scheduleEvidence.open=false;this.restoreDialogFocus('schedule-evidence');},
    async refreshScheduleEvidence(){const item=this.scheduler.find(value=>value.id===this.scheduleEvidence.schedule?.id)||this.scheduleEvidence.schedule;if(item)await this.openScheduleEvidence(item);},
    async openTarget(target) { await this.api(`/api/open/${target}`, {method:'POST'}).catch(error=>this.alertUi(error.message)); },
    galleryUrl(item, query=''){return '/api/image/gallery/'+encodeURIComponent(item.id)+query;},
    galleryDay(item){
      const date=new Date(item.createdAt);
      if(Number.isNaN(date.getTime()))return '';
      return `${date.getFullYear()}-${String(date.getMonth()+1).padStart(2,'0')}-${String(date.getDate()).padStart(2,'0')}`;
    },
    async openGallery(item=null){
      this.gallerySelected=item;
      ++this.sessionLoadSerial;
      this.sessionSwitching=false;
      this.inspector.open=false;
      this.view='gallery';
      await this.loadGallery();
    },
    async loadGallery(){
      const serial=++this.gallerySerial;
      this.galleryLoading=true;
      this.galleryError='';
      try{
        const rows=await this.api('/api/image/gallery');
        if(serial!==this.gallerySerial)return;
        this.galleryItems=rows;
        if(this.gallerySelected)this.gallerySelected=rows.find(item=>item.id===this.gallerySelected.id)||null;
      }catch(error){if(serial===this.gallerySerial)this.galleryError=error.message;}
      finally{if(serial===this.gallerySerial)this.galleryLoading=false;}
    },
    async setGalleryFavorite(item){
      try{
        await this.api(this.galleryUrl(item),{method:'POST',body:{favorite:!item.favorite}});
        await this.loadGallery();
      }catch(error){this.galleryError=error.message;}
    },
    async removeGalleryImage(item){
      if(!this.confirmUi('永久删除这张图片及图库记录？'))return;
      try{
        await this.api(this.galleryUrl(item),{method:'DELETE'});
        this.imageHistory=this.imageHistory.filter(row=>row.id!==item.id);
        if(this.gallerySelected?.id===item.id)this.gallerySelected=null;
        await this.loadGallery();
      }catch(error){this.galleryError=error.message;}
    },
    async copyGalleryPrompt(item){
      try{await navigator.clipboard.writeText(item.prompt||item.submittedPrompt);this.status='提示词已复制';}
      catch(error){this.galleryError='复制失败，可选中提示词手动复制：'+error.message;}
    },
    async reuseGalleryPrompt(item){
      if(!await this.newImageTask(true))return;
      this.imageForm.prompt=item.prompt||item.submittedPrompt||'';
      const model=item.requestedModel||item.model;
      if(this.imageModels.includes(model))this.imageForm.model=model;
    },
    async openGallerySource(item){
      const session=this.sessions.find(row=>row.id===item.sessionId);
      if(!session)return;
      await this.activateSession(session.id,true);
    },
    refreshImageRunView(){
      const run=this.imageRuns[this.activeSessionId];
      this.imageBusy=!!run?.busy;
      this.imageJob=run?.jobId||'';
      this.imageStatus=run?.status||'等待生成';
      this.imageResult=this.imageHistory.length?this.galleryUrl(this.imageHistory[0]):'';
    },
    async loadImageHistory(sessionId){
      const rows=await this.api(`/api/image/gallery?sessionId=${encodeURIComponent(sessionId)}`);
      if(this.activeSessionId!==sessionId||this.view!=='image')return;
      this.imageHistory=rows.sort((a,b)=>Date.parse(b.createdAt)-Date.parse(a.createdAt));
      this.refreshImageRunView();
    },
    async activateImageSession(session){
      const serial=++this.sessionLoadSerial;
      this.sessionSwitching=true;
      if(this.currentSession&&this.currentSession.kind!=='image')this.imageReturnId=this.currentSession.id;
      this.saveDraft();
      await this.detachCurrentRunView();
      if(serial!==this.sessionLoadSerial)return;
      this.activeSessionId=session.id;
      this.workspace=session.workspace||this.workspaceRoot;
      this.messages=[];
      this.imageHistory=[];
      this.imageForm={prompt:session.imagePrompt||'',model:this.imageModels.includes(session.imageModel)?session.imageModel:(this.imageModels[0]||''),size:session.imageSize||'1024x1024'};
      this.view='image';
      this.inspector.open=false;
      this.refreshImageRunView();
      this.sessionSwitching=false;
      try{
        await this.loadImageHistory(session.id);
        if(serial!==this.sessionLoadSerial)return;
        if(!this.imageForm.prompt)this.imageForm.prompt=this.imageHistory[0]?.prompt||'';
        if(session.imageJobId&&!this.imageRuns[session.id]?.busy){
          this.imageRuns[session.id]={jobId:session.imageJobId,busy:true,status:'正在同步生成状态…'};
          this.refreshImageRunView();
          this.pollImageRun(session,session.imageJobId);
        }
      }catch(error){if(serial===this.sessionLoadSerial)this.imageStatus='读取历史图片失败：'+error.message;}
    },
    async generateImage(){
      const session=this.currentSession;
      if(session?.kind!=='image'||session.archived||!this.imageForm.prompt.trim()||!this.imageForm.model||this.imageRuns[session.id]?.busy)return;
      if(!this.confirmUi('这会调用第三方图像接口，可能产生 API 费用。确定开始生成吗？'))return;
      const request={...this.imageForm,providerId:this.selectedImageProvider?.id||'',sessionId:session.id,workspace:session.workspace||this.workspaceRoot};
      this.imageRuns[session.id]={jobId:'',busy:true,status:'正在生成图片…'};
      this.refreshImageRunView();
      try{
        session.started=true;
        delete session.draftOnly;
        session.title=this.taskTitle(request.prompt);
        session.imagePrompt=request.prompt;
        session.imageModel=request.model;
        session.imageSize=request.size;
        session.updatedAt=new Date().toISOString();
        await this.saveSessions();
        const data=await this.api('/api/image/start',{method:'POST',body:request});
        this.imageRuns[session.id].jobId=data.jobId;
        session.imageJobId=data.jobId;
        if(this.activeSessionId===session.id)this.refreshImageRunView();
        this.pollImageRun(session,data.jobId);
        await this.saveSessions().catch(error=>{this.status='保存绘图状态失败：'+error.message;});
      }catch(error){
        this.imageRuns[session.id]={busy:false,status:'生成失败：'+error.message};
        if(this.activeSessionId===session.id)this.refreshImageRunView();
      }
    },
    async pollImageRun(session,jobId){
      const run=this.imageRuns[session.id];
      if(!run?.busy||run.jobId!==jobId)return;
      let state;
      try{state=await this.api('/api/image/poll/'+encodeURIComponent(jobId));}
      catch(error){
        if(error.httpStatus!==404){setTimeout(()=>this.pollImageRun(session,jobId),2000);return;}
        try{
          const archived=await this.api(`/api/image/gallery?runId=${encodeURIComponent(jobId)}`);
          state=archived.length?{state:'completed'}:{state:'failed',error:'绘图任务已中断，可重新生成'};
        }catch(_){setTimeout(()=>this.pollImageRun(session,jobId),2000);return;}
      }
      if(this.imageRuns[session.id]!==run)return;
      if(!['completed','failed','cancelled'].includes(state.state)){
        setTimeout(()=>this.pollImageRun(session,jobId),650);
        return;
      }
      run.busy=false;
      run.jobId='';
      run.status=state.state==='completed'?'生成完成':state.state==='cancelled'?'生成已取消':'生成失败：'+(state.error||'未知错误');
      delete session.imageJobId;
      session.updatedAt=new Date().toISOString();
      if(this.activeSessionId===session.id&&this.view==='image'){
        this.refreshImageRunView();
        await this.loadImageHistory(session.id).catch(error=>{if(this.activeSessionId===session.id)this.imageStatus='读取图片失败：'+error.message;});
      }
      if(this.view==='gallery')await this.loadGallery();
      await this.saveSessions().catch(error=>{this.status='保存绘图状态失败：'+error.message;});
    },
    async cancelImage(){
      const session=this.currentSession,jobId=this.imageJob;
      if(!session||!jobId)return;
      try{await this.api('/api/image/stop/'+encodeURIComponent(jobId),{method:'POST',body:{}});}
      catch(error){if(this.activeSessionId===session.id)this.imageStatus='取消失败：'+error.message;}
    },

  }
});
workbenchApp.config.errorHandler=(error,instance)=>{console.error(error);if(instance)instance.status=`界面操作失败：${error?.message||error}`;};
window.addEventListener('unhandledrejection',event=>{console.error(event.reason);const root=document.querySelector('#app');if(root)root.dataset.lastError=String(event.reason?.message||event.reason||'unknown');});
workbenchApp.mount('#app');









