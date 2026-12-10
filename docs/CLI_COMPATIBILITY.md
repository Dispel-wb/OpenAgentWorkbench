# CLI 接入边界与验证

## 1.0.4 补充（2026-12-11）

新增内置API执行方式，无需CLI，但只支持兼容OpenAI的文字接口、项目文本文件及明确授权的图片生成，不提供终端、附件或通用MCP扩展。各核心接入协议只在详情中显示，主列表按发现和启动检查状态展示，不将认证未知写成已登录。

Antigravity单独发现`agy.exe`并验证`agy acp`入口。旧Gemini消费者接入已按Google公告迁移，企业和API场景保留兼容。Kimi显示为Kimi Code并优先发现官方新npm包，同名旧安装与旧会话不自动迁移。Claude/Codex生图工具接线属于试验接入；不能将内置API模式的本地模拟验证套用到它们。

见[1.0.4功能与验证](VALIDATION_1.0.4.md)。

更新：2026-10-22。此页描述当前开发源码，不代表正式发布认证。

## 六个新增内核

| 内核 | 当前 profile | 保留的旧 profile | 官方依据 |
| --- | --- | --- | --- |
| Google Gemini CLI | `gemini --acp` | `--experimental-acp` | [CLI 配置](https://geminicli.com/docs/reference/configuration/)、[官方旧参数表](https://github.com/google-gemini/gemini-cli/blob/main/docs/cli/cli-reference.md) |
| Alibaba Qwen Code | `qwen --acp` | `--experimental-acp` | [官方接入说明](https://docs.qwencloud.com/developer-guides/clients-and-developer-tools/qwen-code) |
| OpenCode | `opencode acp` | 保持相同子命令，协议握手决定兼容性 | [官方 ACP 说明](https://docs.opencode.ai/docs/acp/) |
| Moonshot Kimi Code | `kimi acp` | `kimi --acp` | [官方 ACP 子命令](https://www.kimi.com/code/docs/en/kimi-code-cli/reference/kimi-acp)、[旧命令参考](https://moonshotai.github.io/kimi-cli/en/reference/kimi-command.html) |
| xAI Grok Build | `grok agent stdio` | 不猜测未公开的旧入口 | [官方 CLI 参考](https://docs.x.ai/build/cli/reference)、[官方源码说明](https://github.com/xai-org/grok-build/blob/main/crates/codegen/xai-grok-shell/README.md) |
| ByteDance TRAE CLI 2.0 | `traecli acp serve` | `traecli --acp` | [官方 ACP 文档](https://docs.trae.cn/cli_agent-client-protocol)、[2.0 参数说明](https://docs.trae.cn/cli_command-line-parameters) |

六家共用 ACP v1 客户端，不以 CLI patch 号作为协议兼容条件。启动前先读取实际 `--version` 和 `--help`，仅使用安装版本声明的入口，再进行 `initialize` 协议握手。缺失入口、协议主版本不兼容、无效 JSON、跨会话事件均停止；不降级为不可审计的终端执行。

支持配置 `<id>Executable`，其中 id 为 `gemini/qwen/opencode/kimi/grok/trae`。TRAE 对应命令为 `traecli.exe`。查找 PATH 中的原生 exe，以及 Gemini/Qwen 官方 npm 包的 `package.json` 中声明的 bin。npm shim 不经过 shell：读取已安装包的 bin，再直接以 Node 启动 JS。可手工指定 `.exe/.js/.mjs`，不执行任意 `.cmd` 内容，不自动下载或登录。Grok 仅使用明确指定或找到的原生安装入口，不猜测同名 npm 包。

CLI 使用自身已有的原生账号/模型配置。工作台 API token 不传入这六个 CLI；其成功和失败也不计入另一个工作台 API 供应商的健康状态。`workerModel` 留空沿用 CLI 模型；填写时必须是 ACP 会话声明的模型，设置失败直接报错，不静默改用默认模型。

TRAE 商业 CLI、TRAE 桌面 IDE、ByteDance 开源 [trae-agent](https://github.com/bytedance/trae-agent)（`trae-cli`）和豆包桌面客户端是不同产品。开源 trae-agent 的 `--provider doubao` 是模型供应商接入，不是豆包桌面 harness。当前此处新增的是 TRAE CLI 2.0 ACP，未冒充另两者。豆包桌面没有在此实现未经官方确认的自动化协议。

## 权限与会话

- 当前新增 ACP 适配仅接受 Agent/完整权限（现有产品契约中两者均为全盘免审批）。收到权限请求时只选 `allow_once`，不持久化 `allow_always`。
- 只读、规划、工作区编辑、限定工具、手动审批均拒绝启动。ACP 自身没有统一的 Windows 强制沙箱，不能把提示词、一个叫 plan 的模式、或未知 CLI 默认行为当成权限保证。黑白名单和附件也不被静默忽略。
- 不向 ACP 声明客户端文件系统/终端能力；未知回调返回 method-not-found。子进程的树随任务取消，连接设置有超时，正常长工具不因 stdout 暂时安静被当作死进程。
- 逐会话保存原生 sessionId；恢复只在核心声明 `loadSession` 时执行，否则明确报错，不创建空上下文冒充恢复。模型变更只采用核心声明的模型。

协议依据：[ACP v1 prompt lifecycle](https://github.com/agentclientprotocol/agent-client-protocol/blob/main/docs/protocol/v1/prompt-turn.mdx)。目前只实现 v1；只支持 v2 的核心会被拒绝，需增加独立 v2 适配与回归。

## 当前验证范围

`tests/acp-worker-integration.ps1` 编译本地 fake ACP 可执行文件，对六个 harness 分别测试双进程会话恢复、中文回答、`allow_once`、受限权限拒绝、主版本不匹配和跨会话消息拒绝。它证明本机桥接逻辑；**不证明六个真实安装包的登录、模型推理、真实工具、当前所有版本或付费接口可用**。真实安装/联网行为尚待逐家验收，不应标记为已认证。

已有 Claude 1.0.128/2.0.77、Codex 0.152.1/0.163.0 的旧参数 profile 保留。未列出的 Claude/Codex 版本通过实际帮助信息检查必需参数后才可启动；这属于能力兼容候选，不会继承已测旧版本的验证结论。其他已有内核的精确验证记录见 `CLI_VERSION_COMPATIBILITY.md`。


## 本轮真实安装包初始化检查

2026-10-22 在隔离测试目录使用以下公开发行物，依次验证 `--version`、`--help` 和 ACP v1 `initialize`；没有发送用户任务、没有模型推理或付费调用。

| CLI | 版本 | 入口 / 结果 |
| --- | --- | --- |
| Gemini CLI | 0.65.0 | 官方 npm `@google/gemini-cli`，`--acp` 握手通过 |
| Qwen Code | 0.26.0 | 官方 npm `@qwen-code/qwen-code`，`--acp` 握手通过 |
| OpenCode | 1.19.3 | 官方 npm Windows 二进制，`acp` 握手通过 |
| Kimi Code CLI | 2.3.0 | 官方 npm `@moonshot-ai/kimi-code`，`acp` 握手通过 |
| Grok Build | 1.0.67 | 官方 Windows x86_64 发行物，`agent stdio` 握手通过 |

检查脚本是 `tests/real-cli-handshake.py`；具体入口摘要与返回能力保留在本机当前验证材料中。TRAE 当前只有官方协议依据与合成桥接回归，不标记为真实安装包实测通过。上述五个握手不代表登录、模型、工具、所有主版本或工作台全部功能已经逐家验证。

Kimi Code 2.x 使用 Node.js；旧 Python/uv Kimi CLI 为另一条已归档发行线，不能用其最终迁移启动器冒充新核心。新版官方安装方式见 [Kimi Code 入门](https://www.kimi.com/code/docs/en/kimi-code-cli/guides/getting-started)。
