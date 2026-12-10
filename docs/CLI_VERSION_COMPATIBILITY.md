# CLI 逐版适配记录

工作台在启动核心时读取实际版本，并选用下表中的旧版参数 profile。Claude/Codex 未列版本须通过必需参数能力探测才能作为兼容候选启动；不会被当作已验证版本。测试使用真实 CLI 和本地模拟模型服务，不使用付费 API。此表记录的是已测版本，不推断整个主版本范围。新增六家 ACP 内核及其验证限制见 `CLI_COMPATIBILITY.md`。

| 核心版本 | 启动与协议 | 版本专用参数 / 路由 | 已验证 | 尚未验证 |
| --- | --- | --- | --- | --- |
| Claude Code 2.1.304 | 原生 `claude.exe`，stream-json | `--bare`、hook/subagent 流事件、`--autocompact auto`、`--max-turns`、`--effort`、`--permission-prompt-tool`、`--append-system-prompt-file`；按权限模式映射 | 真实 CLI 离线 MCP 握手、受限读写、越界拒绝、中文路径、双轮续接、任务分支 | 真实付费模型行为 |
| Claude Code 2.0.77 | Node 启动 `cli.js`，stream-json | 独立按版本识别；使用当版已有的 stream-json、会话和权限参数，缺失的 hook/subagent 流开关、`--bare`、`--effort`、`--max-turns` 不传；需审批模式拒绝 | 真实 CLI 本地 Messages 夹具单轮中文往返、参数解析 | 工具调用、跨轮续接、工作台端到端 |
| Claude Code 1.0.128 | Node 启动 `cli.js`，stream-json | 只使用当版存在的 `--input-format`、`--output-format`、`--include-partial-messages`、`--replay-user-messages`；指令文件读入 `--append-system-prompt`；只读映射 `plan`，完整权限显式 bypass；需审批/细粒度授权的模式拒绝启动 | 真实 CLI 本地 Messages 夹具单轮中文往返、参数解析 | 工具调用、跨轮续接、工作台端到端；不能视作与 2.x 完全等价 |
| Codex 0.163.0 | `codex exec --json`，后续轮 `exec resume` | 沙箱：只读 `read-only`、工作区 `workspace-write`、完整权限显式 bypass | 真实 CLI 离线双轮、续接、中文、Token 差值、核心权限拒绝 | 命令实际执行通过 |
| Codex 0.152.1 | 同上 | 同上；版本经 `--version` 精确识别 | 同上 | 命令实际执行通过 |
| DSHarness 0.2.1-rc.2 | `node lib/bin.js --profile sdk --patch ...`，stdio JSON-RPC | DeepSeek Messages `/v1/messages`；OpenAI Provider 经工作台 Messages 适配地址 | 真实 CLI 离线双轮、`read` 工具、中文路径、SDK 事件 | 工作台 Provider 端到端路由 |
| DSHarness 0.1.2-alpha.5 | 同上 | DeepSeek Chat Completions `/chat/completions`；OpenAI Provider 使用原始地址 | 真实 CLI 离线双轮、`read` 工具、中文路径、Token | 跨进程续接 |
| Pi 1.3.0 | `node cli.js --mode rpc`，JSONL | `--extension workbench-policy.mjs`；模型写入隔离 `models.json` | 真实核心双轮、续接、停止、权限拒绝 | 其他未列版本 |
| Pi 1.0.1 | 同上 | 同上 | 同上 | 其他未列版本 |
| Pi 0.99.2 | 同上 | 同上 | 同上 | 其他未列版本 |

## 运行原则

- 版本检测失败时停止启动；Claude/Codex 新版本缺少必需参数时也停止，不默默放宽权限。其他内核继续按各自版本契约校验。
- Claude 1.0 和 2.0 的只读模式使用当版 `plan`；这两个已测版本没有工作台交互审批工具的等价接口，因此不接受需审批模式。
- DSH 0.2 的消息接口与 0.1 的 Chat Completions 不同，按确切版本选择路由。
- 能力探测通过不等于验证通过；新版本需要新增单独记录和真实 CLI 回归后才能加入已验证列表。
