# Skill 与思考展示契约

本实现参考 DeepSeek Harness 的公开设计，独立使用 C#、Vue 编写；没有引入 DSH 的组件或运行依赖。
参考版本：deepseek-ai/deepseek-harness `ce7073d51254c26cd63b22a60835b8f948deb447`。

## Skill 按需读取

- 自动判断只针对本轮用户原文，不用重放的历史内容触发 Skill。
- 已启用且通过信任检查的条目形成简明目录，名称排序，描述最多 500 字符；重复名称按项目、共享、用户的优先级取一份。
- 请求只携带目录路径与按需读取规则。模型先检索目录，再读取相关的 SKILL.md；不根据通用格式词批量注入正文。
- 明确点名的 Skill 会列入优先读取提示；目录可用与实际调用是不同状态。
- 保留隔离、信任变更检查及工具、文件权限；Skill 不能增加授权。
- 用户显示消息与实际提交给核心的文本分别记录，内部目录不会回显成用户气泡。

## 思考控制

对 Claude 核心使用的 DeepSeek 官方 Anthropic 端点，支持关闭、低、高、最高档位。关闭映射为 `thinking.type=disabled` 且移除 `output_config.effort`；其他档位开启 thinking 并传递对应 effort。不使用该端点不支持的 budget_tokens，不修改已有消息、思考签名、工具历史或输出上限。

通过工作台本机转发器应用映射，保持原始 SSE。单次请求时限默认 180 秒，可配置 30–600 秒；超时终止该轮并保留错误，没有自动提高输出预算或无限续写。时限针对一次模型请求，并不保证多回合任务在相同时间内完成。降低档位也不保证模型的任务规划质量。

其他服务商保留既有核心档位，不假定各模型支持相同设置。不能识别的 DeepSeek 档位明确拒绝，不静默降级。

## 展示

- reasoning 流与阶段进展、工具调用、最终回答分开。
- 实时思考按约 80ms 合并更新，默认折叠；点击后显示完整正文。折叠预览使用段落首行。
- 用核心消息与内容块标识对齐实时片段和完整回放，避免重复；本地历史重新打开后保留 reasoning 类型。
- 结束、停止与切换会话前清空缓冲；缓冲绑定原始行，不能流入另一个聊天。
- 阶段进展标为“阶段进展”，不将其冒充模型思考；思考不写入用户消息或最终回答。

参考源码：

- [Skills 子系统](https://github.com/deepseek-ai/deepseek-harness/blob/ce7073d51254c26cd63b22a60835b8f948deb447/docs/subsystems/skills.zh.md)
- [ReasoningRow](https://github.com/deepseek-ai/deepseek-harness/blob/ce7073d51254c26cd63b22a60835b8f948deb447/packages/client/ui-chat/src/client/chat/ReasoningRow.tsx)
- [DeepSeek 序列化](https://github.com/deepseek-ai/deepseek-harness/blob/ce7073d51254c26cd63b22a60835b8f948deb447/packages/llm/llm-deepseek/src/serialize.ts)

检查范围和产物哈希以本机对应的审核记录为准；本契约不是正式发布认证。
