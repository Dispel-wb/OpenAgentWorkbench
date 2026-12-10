# Open Agent Workbench

Open Agent Workbench 是一个面向 Windows 10/11 的多语言 Agent 桌面工作台。它把图形界面、长期运行的本地 Host、任务队列、权限审批、终端、Skill/MCP 入口与多服务商模型适配放在同一个原生 EXE 中。

当前源码版本为 **1.0.3**，仍是开发候选；当前状态以 [认证状态](docs/CERTIFICATION_STATUS_1.0.0.md) 和 [1.0.3 定向验证](docs/VALIDATION_1.0.3.md) 为准。所有后续审核都必须绑定当前最终 EXE 的 SHA-256；不继承旧候选成绩。源码更新不代表已发布签名二进制或通过 Microsoft Store 认证。

当前便携候选未签名。GitHub/Sigstore 来源证明和 Microsoft Store 认证分别需要对应最终产物的可核验证据，不能从工作流或本地 MSIX 的存在推导已经完成。签名申请材料属于流程参考，实际签发与发布状态需另行验证。

## 已具备的核心能力

- UI 与后台任务生命周期分离：关闭窗口后 Host 和任务可以继续运行，由系统托盘控制。
- 原生 C# Worker Supervisor、SQLite WAL 事件存储、任务租约、故障恢复与幂等请求。
- 多服务商 API 预设、接口探测、模型读取，以及文字/生图能力分流。
- ConPTY 终端、文件与命令权限审批、任务级工作区、检查点与回滚基础能力。
- 对话归档、恢复、删除、队列插入、引用、TXT 导出、文件卡片和本地路径跳转。
- 深浅色主题以及 PNG + CSS + JSON 皮肤包导入。
- Claude Code / Codex / DSHarness / Pi 以及 Gemini、Qwen、OpenCode、Kimi、Grok、TRAE CLI 核心接入；认证、停止和能力边界详见 [命令行核心说明](docs/AGENT_WORKER_SDK.md)。

## v1.0.0 的边界

- 仅提供 Windows x64 构建；需要 Microsoft Edge WebView2 Runtime。
- 便携 EXE 当前没有 Authenticode 发布者证书，Windows 可能显示未知发布者提示；可用 GitHub attestation 与 Sigstore bundle 验证来源。Microsoft Store 包只有通过商店认证后才会获得微软签名。
- PDF 支持内嵌只读预览；DOCX/XLSX/PPTX 支持简化只读预览，DOCX/PPTX 可显示包内 PNG/JPEG。复杂图表、精确分页和文档编辑仍需系统应用。
- 服务商兼容性依赖其 OpenAI/Anthropic 兼容程度；不同中转服务的流式字段仍可能需要适配。
- 1.0.3 完成了针对消息来源、Skill/思考控制、后台任务、预览、品牌和图库的定向检查；本次不将 72 小时长稳作为源码同步或 MSIX 准备的前置要求。干净 Win10/Win11 独立环境矩阵、Narrator/NVDA 人工验收、独立安全复核、Microsoft Store 认证和第三方真实云端服务兼容性仍以认证状态文档为准。

逐项差距、验收条件与最新修复见 [成熟度清单](docs/MATURITY_GAPS.md) 和 [验证状态](docs/VALIDATION_STATUS.md)。

## 从源代码构建

要求：

- Windows 10/11 x64、.NET Framework 4.8
- Python 3.13 与 Pillow 12.3.0（构建图标）
- PowerShell；Node.js 用于测试和可选 DSHarness

构建开源版：

```powershell
python -m pip install Pillow==12.3.0
.\restore_build_dependencies.ps1
.\build_exe.ps1 -Edition OpenSource -DependencyRoot .\.packages -PythonPath (Get-Command python).Source
```

构建依赖按锁定版本与 SHA-256 恢复，不强制安装 Visual Studio。输出位于 `dist\opensource\OpenAgentWorkbench.exe`。详见 [开发指南](docs/DEVELOPMENT.md)、[可复现构建](docs/BUILD_REPRODUCIBILITY.md)、[Windows 测试矩阵](docs/WINDOWS_TEST_MATRIX.md)。

Microsoft Store 的 MSIX 构建和 Partner Center 身份配置见 [Microsoft Store 打包](docs/MICROSOFT_STORE.md)。便携 EXE 的来源验证见 [构建证明验证](docs/PROVENANCE.md)。

## 数据与安全

- 新安装默认工作区：当前用户的 Documents\OpenAgent；已有旧数据继续保留，设置中可迁移
- 便携程序可放在有权限的位置；数据目录与程序位置独立
- 无可用 D 盘时工作区回退到用户文档目录，安装目录回退到 LocalAppData/Programs；也可显式指定其他路径。
- Provider token 使用 Windows DPAPI CurrentUser 加密保存。
- 本地 API 绑定 `127.0.0.1`，并使用每次安装生成的本机认证密钥。
- 诊断包会尝试脱敏，但分享前仍应人工检查路径、机器名和任务摘要。

请勿提交真实 API Key、工作区文件、运行数据库、日志或诊断包。安全问题请通过 GitHub Security Advisory 私下报告。

完整的数据处理边界见[隐私政策](PRIVACY.md)。

## Code signing policy

候选必须由 GitHub 托管环境从公开提交构建并完成发布门禁。便携 EXE 使用 GitHub 构建证明和 Sigstore 无密钥来源证明；Microsoft Store 包在商店认证后由微软签名。任何最终分发文件都要按其最终 SHA-256 重跑适用的发布门禁。详见[代码签名政策](CODE_SIGNING_POLICY.md)。

## 品牌与项目关系

本项目不包含 Claude、Codex 或其他第三方产品的图像资产，也不隶属于或受 Anthropic、OpenAI、Microsoft 及任何模型服务商背书。相关名称仅用于说明兼容协议或用户可选的外部服务。

新版桌面信息架构研究过 PI-Desktop 的公开产品页面与截图，但桌面壳层、布局契约和视觉实现均由本项目以 C#/.NET 独立完成，没有复制或链接其代码、组件或素材。完整边界见[前端设计来源与独立实现声明](docs/FRONTEND_ORIGIN.md)。

## 许可证

项目自有代码采用 [MIT License](LICENSE)。随源码分发的第三方组件适用各自许可证，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。

本轮会话、并发、限流、更新安全和 ZIP/文件夹迁移说明见 [修复记录](docs/REMEDIATION_2026_10.md)；CLI 验证范围见 [兼容边界](docs/CLI_COMPATIBILITY.md)。
