/* Read-only document surface. A sandboxed frame never receives Host credentials. */
window.WorkbenchDocumentUi = {
  data() { return { documentPreview: {open:false,path:'',name:'',kind:'',html:'',text:'',url:'',view:'preview',loading:false,error:'',notice:''}, documentPreviewSerial:0 }; },
  methods: {
    resolveOutputPath(path){const value=String(path||'').replace(/^file:\/\/\//i,'').replace(/\//g,'\\');return /^[A-Za-z]:[\\/]|^\\\\/.test(value)?value:(this.currentSession?.workspace||this.workspace||'').replace(/[\\/]$/,'')+'\\'+value;},
    highlightSource(text){
      const escape=value=>String(value).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
      const source=String(text||''),pattern=/\/\*[\s\S]*?\*\/|\/\/[^\n]*|#[^\n]*|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|`[^`]*`|\b(?:class|def|function|return|import|from|const|let|var|if|else|for|while|public|private|static|using|new|true|false|null|async|await|export|interface|type|void|int|string|SELECT|FROM|WHERE)\b|\b\d+(?:\.\d+)?\b|<\/?[A-Za-z][\w:-]*|[{}()[\]<>:=;,]/g;
      let result='',offset=0;for(const match of source.matchAll(pattern)){const token=match[0],kind=/^\/\/|^\/\*|^#/.test(token)?'comment':/^["'`]/.test(token)?'string':/^\d/.test(token)?'number':/^</.test(token)?'tag':/^[A-Za-z]/.test(token)?'keyword':'punctuation';result+=escape(source.slice(offset,match.index))+'<span class="syntax-'+kind+'">'+escape(token)+'</span>';offset=match.index+token.length;}return result+escape(source.slice(offset));
    },
    async openLocalFile(path) {
      path=this.resolveOutputPath(path);
      const extension=(String(path||'').match(/\.([^.\/]+)$/)||[])[1]?.toLowerCase()||'';
      const office=['docx','xlsx','pptx'].includes(extension),pdf=extension==='pdf',image=['png','jpg','jpeg','webp','gif','bmp'].includes(extension),html=['html','htm','svg','md','css'].includes(extension),text=['txt','md','csv','json','js','ts','tsx','jsx','vue','cs','py','ps1','java','go','rs','cpp','c','h','css','xml','yaml','yml','sql','log'].includes(extension);
      if (!office&&!pdf&&!image&&!html&&!text) return this.openSystemFile(path);
      this.inspector.open=false;
      this.releaseDocumentUrl();
      const serial=++this.documentPreviewSerial;
      this.cancelDocumentRequest();
      const controller=new AbortController();this.documentRequestController=controller;
      this.documentPreview={open:true,path,name:this.attachmentName(path),kind:'',html:'',text:'',url:'',view:'preview',loading:true,error:'',notice:''};

      try {
        if(office||pdf){
          const info=await this.api('/api/files/document?path='+encodeURIComponent(path),{signal:controller.signal});
          if(serial!==this.documentPreviewSerial)return;
          Object.assign(this.documentPreview,info);
        } else {
          this.documentPreview.kind=image?'image':html?'html':'text';
          this.documentPreview.notice=image?'图片按原始比例显示。':html?'安全预览不会执行脚本；需要完整交互时请使用系统应用打开。':'只读文本预览；编辑请在文件工作台或系统编辑器中进行。';
        }
        if(pdf||image){
          const timer=setTimeout(()=>controller.abort(),30000);
          try {
            const response=await fetch('/api/files/preview?path='+encodeURIComponent(path),{signal:controller.signal});
            if(!response.ok)throw new Error('文件预览失败：HTTP '+response.status);
            const blob=await response.blob();
            if(serial!==this.documentPreviewSerial)return;
            this.documentPreview.url=URL.createObjectURL(blob);
            if(pdf){const bytes=new Uint8Array(await blob.slice(0,4096).arrayBuffer());this.documentPreview.text='PDF · '+blob.size+' bytes · first '+bytes.length+' bytes (hex)\n'+Array.from({length:Math.ceil(bytes.length/16)},(_,row)=>Array.from(bytes.slice(row*16,row*16+16),value=>value.toString(16).padStart(2,'0')).join(' ')).join('\n');}
          } finally { clearTimeout(timer); }
        } else if(html||text){
          const response=await fetch('/api/files/preview?path='+encodeURIComponent(path),{signal:controller.signal});
          if(!response.ok)throw new Error('文件预览失败：HTTP '+response.status);
          const content=await response.text();
          if(serial!==this.documentPreviewSerial)return;
          this.documentPreview.text=content;
          const csp=`<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data: blob:; style-src 'unsafe-inline'; font-src data:; script-src 'none'; form-action 'none'; base-uri 'none'">`;
          this.documentPreview.html=csp+(extension==='md'?this.renderMarkdown(content):extension==='css'?'<style>'+content+'</style><main><h1>CSS</h1><p>Typography and layout preview</p><button>Button</button><input placeholder="Input"><div class="card">Card</div></main>':content);
        }
      } catch(error) { if(serial===this.documentPreviewSerial)this.documentPreview.error=error.message; }
      finally { if(serial===this.documentPreviewSerial)this.documentPreview.loading=false;if(this.documentRequestController===controller)this.documentRequestController=null; }
    },
    async openSystemFile(path){try{await this.api('/api/files/open',{method:'POST',body:{path}});}catch(error){this.status='打开文件失败：'+error.message;}},
    releaseDocumentUrl(){if(this.documentPreview.url)URL.revokeObjectURL(this.documentPreview.url);},
    cancelDocumentRequest(){this.documentRequestController?.abort();this.documentRequestController=null;},
    closeDocumentPreview(){++this.documentPreviewSerial;this.cancelDocumentRequest();this.releaseDocumentUrl();this.documentPreview.open=false;this.documentPreview.loading=false;this.documentPreview.url='';this.documentPreview.html='';this.documentPreview.text='';this.$refs.conversation?.focus();},
    selectionMenuKey(event){
      const items=[...this.$refs.selectionMenu.querySelectorAll('button')],index=items.indexOf(document.activeElement);
      if(['ArrowRight','ArrowDown','ArrowLeft','ArrowUp','Home','End'].includes(event.key)){
        event.preventDefault();const next=event.key==='Home'?0:event.key==='End'?items.length-1:(index+(event.key==='ArrowLeft'||event.key==='ArrowUp'?-1:1)+items.length)%items.length;items[next]?.focus();
      } else if(event.key==='Escape'||event.key==='Tab'){
        event.preventDefault();event.stopPropagation();this.contextMenu.show=false;this.restoreDialogFocus('selection');
      }
    },
    keyboardSelectionMenu(message,event){
      if(event.key==='ContextMenu'||(event.shiftKey&&event.key==='F10')){this.openSelectionMenu(message,event);}
    }
  },
  beforeUnmount(){++this.documentPreviewSerial;this.cancelDocumentRequest();this.releaseDocumentUrl();}
};
