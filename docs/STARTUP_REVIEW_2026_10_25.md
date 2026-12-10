# 启动优化与测量范围

问题是用户报告的端到端启动约 10 秒，不能用单次 API 的 2.45 秒代替。当前证实的瓶颈是初始化路径执行整库完整性检查/统计，并且 WebView 等待所有二级数据恢复才显示。

前端首个请求改为 /api/bootstrap?startup=1：返回必要数据库元信息，明确 integrity=not_checked、integrityChecked=false，不声称已执行完整校验。普通 /api/bootstrap 保留既有完整诊断语义；/api/persistence/health 提供按需完整校验。删除标记读取按单次启动快照完成，不再逐个别名反复读取文件。

界面在基础配置/主题准备后显示首屏；仍在恢复时有加载提示并阻止操作，避免过早发送任务或切换会话导致竞态。完整恢复后才进入 interfaceReady/connected。WebView2 初始化期间显示中性的启动提示，不保存或重放聊天截图。

ui-connection-state.json 新增仅含耗时的 startupTimingsMs：host-ready、webview-start/environment/ready、document-loaded、shell-visible（若有）、connected。它们从 UI 进程起点计时；测试另用 Process.Start 前的秒表计完整受控链路。实际点击 EXE 前的系统调度/安全软件耗时不混为进程内部阶段。

验证包括：人工延迟可选皮肤加载 2 秒时，已准备好的首屏先显示、加载期不能误操作、错误后不无限等待；完整诊断接口仍能检查 SQLite。每版 3 次独立新 Host、新 UI 和 WebView2 目录端到端测试，使用空隔离数据，不能代表用户真实大数据目录或干净 Windows。实际数据库对比仅是只读数据库方法测量，不是实际数据的整次重启。当前未替换现役用户进程。
