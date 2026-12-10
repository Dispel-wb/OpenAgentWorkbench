// Layout state belongs to the shell, independent of task execution and drafts.
window.WorkbenchResponsiveLayout={
 data(){let collapsed=false;try{collapsed=localStorage.getItem('workbench.sidebar.collapsed')==='true'}catch{}return{sidebarCollapsed:collapsed,sidebarDrawerOpen:false,viewportWidth:window.innerWidth}},
 computed:{sidebarCompact(){return this.viewportWidth<860},sidebarHidden(){return this.sidebarCompact?!this.sidebarDrawerOpen:this.sidebarCollapsed}},
 methods:{
  toggleSidebar(){if(this.sidebarCompact)this.sidebarDrawerOpen=!this.sidebarDrawerOpen;else{this.sidebarCollapsed=!this.sidebarCollapsed;try{localStorage.setItem('workbench.sidebar.collapsed',String(this.sidebarCollapsed))}catch{}}this.$nextTick(()=>this.measureShellLayout())},
  closeSidebarDrawer(){this.sidebarDrawerOpen=false},
  async newConversationFromHeader(){this.sidebarDrawerOpen=false;await this.newSession()},
  measureShellLayout(){const main=document.querySelector('.main'),composer=document.querySelector('.composer-wrap'),header=document.querySelector('.topbar');if(!main)return;if(composer)main.style.setProperty('--composer-space',Math.ceil(composer.getBoundingClientRect().height+16)+'px');if(header)main.style.setProperty('--layout-header',Math.ceil(header.getBoundingClientRect().height)+'px')},
  handleShellViewport(){const old=this.viewportWidth;this.viewportWidth=window.innerWidth;if(this.viewportWidth>=860)this.sidebarDrawerOpen=false;if(this.viewportWidth<1180&&(old!==this.viewportWidth)){this.inspector.open=false;if(this.documentPreview.open)this.closeDocumentPreview();if(this.team.open)this.closeTeam()}this.$nextTick(()=>this.measureShellLayout())},
 },
 watch:{view(){this.sidebarDrawerOpen=false;this.$nextTick(()=>{this.observeShellLayout();this.measureShellLayout()})},'inspector.open'(){this.$nextTick(()=>this.measureShellLayout())},'documentPreview.open'(){this.$nextTick(()=>this.measureShellLayout())}},
 mounted(){this._shellResize=()=>this.handleShellViewport();window.addEventListener('resize',this._shellResize,{passive:true});this._sidebarEscape=e=>{if(e.key==='Escape'&&this.sidebarDrawerOpen){this.sidebarDrawerOpen=false;e.preventDefault()}};document.addEventListener('keydown',this._sidebarEscape);this.observeShellLayout=()=>{this._shellObserver?.disconnect();this._shellObserver=new ResizeObserver(()=>this.measureShellLayout());for(const el of document.querySelectorAll('.composer-wrap,.topbar'))this._shellObserver.observe(el)};this.$nextTick(()=>{this.observeShellLayout();this.measureShellLayout()})},
 beforeUnmount(){window.removeEventListener('resize',this._shellResize);document.removeEventListener('keydown',this._sidebarEscape);this._shellObserver?.disconnect()}
};
