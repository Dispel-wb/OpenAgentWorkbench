# 界面语言

语言入口位于工作台菜单 → 语言，也可在设置左栏选择“语言”。支持简中、繁中、英语、阿拉伯语、德语、西班牙语、法语、日语、韩语、葡萄牙语和俄语。选择后立即生效并保存；保存失败会回退到之前的语言。阿拉伯语使用 RTL。

## 数据边界

发布程序直接读取内嵌的 `i18n.js`、`locale-packs.js` 和 `localize-ui.js`，无需联网翻译。翻译仅改变界面显示，不改变 API 请求中的原始状态、模型输入、用户输入和模型输出。

对话正文、思考正文、代码、终端输出、文件预览、文件名和用户工作区名称保留原文。输入框的占位提示会翻译，值不会翻译。确认、提示和警告弹窗在调用原生对话框之前翻译提示文字；用户在对话框中输入的结果原样返回。

动态界面模板使用 `{0}`、`{1}` 等参数。匹配后只替换固定文案，文件名、路径、计数、服务商错误详情等参数原样插入。缺少词条时保留源文，不临时请求翻译服务。

## 生成资源

```powershell
./restore_locale_tools.ps1
node tools/extract-ui-locale.js
python -m pip install opencc-python-reimplemented==0.1.7
python tools/generate-locale-packs.py
```

生成器只读取源码中的固定文案清单，不读取运行数据库、凭据、用户消息或模型回复。它在构建时使用 Google 公共翻译端点；该端点可能变更或限流，缓存写在 `build/locale-cache-v2`，可断点续跑。发布程序不包含此网络调用逻辑。繁体中文使用 OpenCC `s2t` 字形转换。

机器生成后应用 `tools/locale-overrides.json` 的人工修订。修订应保留所有参数。生成失败不会覆盖已存在的完整资源。增加界面文案时重新提取并生成；常用操作和权限文案应人工检查，不以词条数量代替译文质量。

## 验证

```powershell
node tests/language-settings-selftest.js
node tests/language-ui-selftest.js
./tests/language-ui-visual.ps1 -Executable ./dist/opensource/OpenAgentWorkbench.exe
```

检查语言间词条覆盖、参数保留、人工修订、输入值/正文保护、动态节点、切回源文、原生对话框，以及实际 Host 中的入口、保存与回退、11 种语言、RTL、页面漏译和运行时无外部翻译请求。

测试覆盖的页面与状态不代表穷尽全部运行组合；机器译文仍可能有术语或表达不自然的问题。后续校对通过 overrides 持续修订。
