<div align="center">

# TapLingo

**轻敲两下，语言就通。**

**一个 102 KB 的 Windows 托盘英语助手：聊天时一键纠错讲解，任意软件里选中文字双击 Ctrl 全局互译，写错的单词自动进单词本。**

[![Single EXE](https://img.shields.io/badge/single%20exe-102%20KB-2ea44f?style=flat-square)](#lightweight) [![Dependencies](https://img.shields.io/badge/dependencies-0%20third--party-2ea44f?style=flat-square)](#lightweight) [![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-0078D4?style=flat-square&logo=windows&logoColor=white)](#requirements) [![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8%20built--in-512BD4?style=flat-square)](#requirements) [![License](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](LICENSE)

[![Download](https://img.shields.io/badge/download-Windows%20exe-2563EB?style=flat-square&logo=windows&logoColor=white)](https://github.com/FairmeHIT/taplingo/releases/latest)

[English](README.md) | [简体中文](README.zh-CN.md)

[功能特色](#features) · [30 秒上手](#quick-start) · [超级轻量](#lightweight) · [隐私边界](#privacy) · [构建](#build)

</div>

<a id="features"></a>
## 一句话说清

**TapLingo 把英语聊天最常遇到的两件事装进同一个托盘小工具：写完英文按 `Ctrl+Alt+E` 就地纠错并弹出中文讲解；在任意软件里选中文字后连按两下 `Ctrl`，立刻中英互译；写错的单词自动收进单词本。**

`写完英文 → Ctrl+Alt+E → 原地纠错 + 讲解 → 直接发送`

`选中文字 → 轻敲两下 Ctrl → 中英互译浮层`

不弹确认框、不需要点按钮、不打断当前窗口；不满意 `Ctrl+Z` 撤回。默认热键纠错只对微信窗口生效，划词翻译则是**全局**的——浏览器、文档、聊天窗口、记事本里都能用。

[![TapLingo 预览：左侧 Ctrl+Alt+E 纠错讲解，右侧双击 Ctrl 全局划词翻译](docs/preview.svg)](docs/preview.svg)

## 一个场景看完

在微信里写完 `I recieve teh package.`，还没按发送：

| 你做什么 | TapLingo 做什么 | 为什么省心 |
| --- | --- | --- |
| 按一次 `Ctrl+Alt+E` | 输入框原地变成 `I receive the package.`，光标旁浮层用红 / 绿标出 `recieve → receive`、`teh → the`，并给中文解释 | 零确认、零按钮，直接发送；`Ctrl+Z` 可撤回 |
| 在任意软件选中 `你好 世界`，连按两下 `Ctrl` | 光标旁浮出 `划词翻译 · 中 → 英` + 原文 + `Hello world` | 全局可用，不改原文、不抢焦点，剪贴板自动还原；浮层支持选中复制 / 右上角「复制」，点弹窗外、× 或 Esc 才关闭 |
| 托盘右键 →「单词本」 | 自动汇总写错的词，按出错次数排序，支持筛选、自测遮挡、导出 CSV | `recieve → receive`、`teh → the` 自动入账，可导入 Anki / Excel |

## 选一个入口

| 你想…… | 怎么做 |
| --- | --- |
| 发出去前把英文改对 | 微信输入框写完英文，按 `Ctrl+Alt+E` |
| 随时看懂一段英文或中文 | 任意软件选中文字，连按两下 `Ctrl` |
| 记住自己常拼错的词 | 托盘右键 →「单词本」 |
| 看看自己常犯哪类错误 | 托盘右键 →「历史与统计」 |
| 登录 Windows 后自动启动 | 托盘右键 →「设置」→ 勾选「开机自启」→ 点「保存」 |

<a id="quick-start"></a>
## 30 秒上手

1. **下载并运行**：到 [GitHub Releases](https://github.com/FairmeHIT/taplingo/releases/latest) 下载最新的单文件 `WeChatCoach.exe`，双击启动（也可以运行 `.\scripts\build.ps1` 自行构建，见[构建](#build)）。首次运行弹出设置窗：粘贴你自己的 DeepSeek API Key，点「保存」，其余保持默认。安装包内不包含任何 API Key。
2. **写完英文按一次 `Ctrl+Alt+E`**：输入框自动变成纠错结果，旁边弹出 Review 讲解浮层，显示修改点（红底原文 → 绿底改后）、错误类型和中文解释。浮层**不会自动消失，直到你点击弹窗外或关闭它**；首次弹出不抢焦点，点击弹窗内即可选中文字并按 `Ctrl+C` 复制，也可用右上角「复制」一键复制全部，或点「×」/ 按 `Esc` 关闭。原文本来就正确时不替换，只提示「没有发现明显错误」。
3. **划词翻译：先选中，再连按两下 `Ctrl`**：在任意软件里拖选 / 双击选词 / 全选，再快速按一下松开、再按一下（约 0.5 秒内）。英文 → 中文，中文 → 英文；光标旁浮出译文，不会自动消失；点击弹窗内可选中文字并按 `Ctrl+C`，或用右上角「复制」一键复制全部，点弹窗外 /「×」/ 按 `Esc` 关闭。
4. **单词本自动记**：每次纠错成功后，单词级错误自动写入单词本，浮层底部多一行「已记入单词本 · recieve → receive」。
5. **开机自启（可选）**：托盘右键 →「设置」→ 勾选「开机自启」→ 点「保存」。下次登录 Windows 后 TapLingo 会自动在托盘静默运行；只写入当前用户的 `HKCU\...\Run` 启动项（无需管理员权限），移动 exe 后下次启动会自动修正路径。

### 双击 Ctrl 的边界

- **只认两次干净的 Ctrl 轻敲**：中间夹了别的键（如 `Ctrl+C` 连按两次）、长按 Ctrl、两次间隔超过系统双击时间（默认约 0.5 秒）都不会触发。
- **全局生效**：不受「仅微信窗口触发」和「允许进程」限制（这两项只约束 `Ctrl+Alt+E` 热键纠错）；只跳过本程序自己的窗口。
- 没选中文字时轻提示「没有读到选中的文字」；选中文超过 800 字不翻译并提示；纯数字 / 符号静默忽略。
- 翻译的是当前实际选中的内容（不同软件对中文词边界的选择粒度不同，有的只选中 1 个汉字就译这 1 个字），只复制当前选区，不额外扩大选区。
- 托盘菜单「暂停热键与划词」会同时暂停 `Ctrl+Alt+E` 与双击 Ctrl 划词翻译。

<a id="lightweight"></a>
## ⚡ 超级轻量

> **只有一个 exe：102 KB，0 第三方依赖，0 安装，0 后台轮询。**

| 项目 | 实测 / 事实 |
| --- | --- |
| 程序体积 | **103,936 字节（101.5 KB）**，构建脚本设有 300 KB 硬预算 |
| 分发形态 | 单个 exe，无 DLL、无安装器、无更新服务、无后台常驻服务 |
| 第三方依赖 | **0**；只用 Windows 自带的 .NET Framework 4.8 与 Win32 / WinForms |
| 代码规模 | 19 个 C# 文件、约 4,400 行；系统 `csc.exe` 直接编译，无 SDK / NuGet |
| 运行方式 | 常驻系统托盘，无主窗口；全事件驱动，无轮询线程，空闲 CPU ≈ 0% |
| 运行时 | 不打包 WebView / Electron / Node / Python；Windows 10 / 11 开箱即用 |
| 编译时间 | 单个 `scripts\build.ps1`，几秒出包，产物可复现 |

<a id="requirements"></a>
## 系统要求

- Windows 10 / 11（x64；系统自带 .NET Framework 4.8）
- 一个 OpenAI 兼容的模型接口：默认 DeepSeek API（`https://api.deepseek.com/v1`），也可把 Base URL 指向本地 Ollama（如 `http://127.0.0.1:11434/v1`）。

## 功能细节

<details>
<summary><b>Ctrl+Alt+E：一键纠错 + 中文讲解</b></summary>

- 默认只在 `weixin.exe` / `wechat.exe` 前台响应；可在设置里关闭「仅微信窗口触发」或修改「允许进程」列表。
- 读取当前输入框文本 → DeepSeek 返回 JSON 修正方案 → 本地校验长度与改写幅度 → 通过后自动 `Ctrl+A` / `Ctrl+V` 原地替换。
- 讲解浮层（Review）首次弹出不抢焦点，且不会自动消失：点击弹窗内可选中文字并 `Ctrl+C` / `Ctrl+A`，右上角「复制」一键复制全部，点「×」、按 `Esc` 或点击弹窗外关闭；显示总评、逐条修改点（原文 / 改后 / 错误类型 / 中文解释），以及最多两条更自然的说法。
- 失败、超时、401、返回异常时原文不会被改动；焦点切不回去时，修正结果会留在剪贴板并提示手动 `Ctrl+V`。
- 热键冲突：保存设置失败会保留原热键并提示；启动时冲突会自动回退到 `ctrl+alt+e`。
- 历史记录写入本地 `history.jsonl`，可在「历史与统计」查看高频错误类型 Top 10、导出 CSV 或清空。
</details>

<details>
<summary><b>自动单词本：把写错的词攒起来</b></summary>

- 每次校验通过的纠错，会把「单词级」错误记入 `wordbook.jsonl`：单词改对（`recieve → receive`、`teh → the`、`alot → a lot`、`spll → spelling`），或 2–3 词短语里只有一个词变了（`input done → type done` 里的 `input → type`）；整句改写、语序调整、只改大小写不计。
- 跨句同「错误 → 正确」去重累计次数（忽略大小写），保留首次示例、首次与最近出现时间。
- 托盘右键 →「单词本」：按出错次数排序，显示错误拼写 / 正确拼写 / 次数 / 类型 / 最近出现 / 中文解释；支持筛选、自测模式（遮住正确答案）、导出 CSV、清空。
- 首次启用时从已有 `history.jsonl` 补录一次；清空后不会再次补录。
</details>

<details>
<summary><b>全局双击 Ctrl 划词翻译</b></summary>

- 键盘低级钩子只观察 Ctrl 键的敲击节奏，不拦截按键、不记录按键内容；左右 Ctrl 可以混按。
- 命中后只发一次 `Ctrl+C` 读取选区并立刻还原原剪贴板；不改原文、不写历史、不进单词本。
- 翻译方向自动判断：含中文 → 译成英文；否则含英文字母 → 译成中文。
- 新的划词会取消上一个进行中的请求；译文浮层约 380px 宽，跟随光标位置，不抢焦点，不会自动消失；点击弹窗内可选中文字并 `Ctrl+C`，右上角「复制」一键复制全部，点弹窗外 /「×」/ 按 `Esc` 关闭。
</details>

<details>
<summary><b>托盘与设置</b></summary>

- 托盘菜单：设置、历史与统计、单词本、暂停热键与划词 / 恢复、退出。
- 设置项：API Key（DPAPI 加密保存）、Base URL、模型、热键、超时、仅微信纠错触发、开机自启（写入当前用户 `HKCU\...\Run`，无需管理员权限）、允许进程、是否保存历史；带「测试连接」和「打开数据目录」。
- 启动参数：`--settings` 打开设置；`--history` / `--stats` 打开历史统计；`--wordbook` 打开单词本；`--debug` 记录异常堆栈。
</details>

<a id="privacy"></a>
## 隐私与边界

- **只发必要内容**：纠错只发当前这一条英文，划词翻译只发当前选区，不带聊天上下文、联系人或历史记录。
- **Key 安全**：API Key 用 Windows DPAPI 当前用户加密保存在 `secret.dat`，不写入 `config.json`、不写日志、不入库。
- **本地数据**：只写在 `%LOCALAPPDATA%\WeChatEnglishCoach\`：`config.json`、`secret.dat`、`history.jsonl`、`wordbook.jsonl`、`app.log`；日志默认只记耗时、字符数、错误码与进程名，不记原文、译文、Key。
- **键盘钩子**：仅用于识别「双击 Ctrl」，只观察 Ctrl 的按下 / 松开节奏，不拦截、不记录其他按键内容、不做自动监听或输入建议。
- **不改微信**：不注入客户端、不读写微信安装目录、不 Hook 网络或内存；只依赖系统热键、剪贴板和模拟用户按键。
- **安全限制**：剪贴板只备份纯文本，原剪贴板若是图片 / 文件会被清空；请自行确认模型返回内容后再发送。
- **独立项目**：TapLingo 是第三方开源工具，与腾讯 / 微信官方无关。

<a id="build"></a>
## 构建与运行

```powershell
git clone https://github.com/FairmeHIT/taplingo.git
cd taplingo
.\scripts\build.ps1
.\dist\WeChatCoach.exe
```

- 只需要 Windows 自带的 `csc.exe`（.NET Framework 4.x），不需要安装 .NET SDK / NuGet。
- 构建产物为单个 `dist\WeChatCoach.exe`，约 102 KB；超过 300 KB 预算时构建脚本会直接失败。
- 可执行文件名、数据目录（`WeChatEnglishCoach`）与部分环境变量沿用早期内部名，以兼容已有用户数据；仓库与产品品牌统一为 **TapLingo**。
- 可选环境变量：`WECHAT_COACH_DATA_DIR` 指定独立数据目录（便携 / 测试隔离）；`DEEPSEEK_API_KEY` 或 `WECHAT_COACH_API_KEY` 提供 Key。

<details>
<summary><b>目录结构</b></summary>

```text
taplingo/
  src/                 19 个 C# 5 源文件，平铺一层
    Program.cs           入口、单实例、全局异常兜底
    TrayApplicationContext.cs  托盘菜单、主流程、划词流程、生命周期
    HotkeyManager.cs     RegisterHotKey 热键注册与消息分发
    KeyboardDoubleTapWatcher.cs / DoubleCtrlDetector.cs  双击 Ctrl 识别
    TextCapture.cs       剪贴板取词、选区复制与回写
    DeepSeekClient.cs    OpenAI 兼容 HTTP 调用（纠错 / 翻译）
    Prompt.cs           纠错提示词与返回字段校验
    OverlayForm.cs / TranslateOverlay.cs  讲解（可复制）/ 划词翻译浮层
    WordbookStore.cs / WordbookForm.cs    自动单词本
    HistoryStore.cs / HistoryForm.cs      历史记录与统计
    SettingsForm.cs     设置窗口
    AutoStart.cs        当前用户开机自启注册表项（HKCU Run）
    AppConfig.cs        配置与 DPAPI Key 存储
    NativeMethods.cs    Win32 P/Invoke
    Translator.cs       翻译方向判断与结果清理
  assets/              app.ico、app.manifest
  scripts/build.ps1    csc 编译 + 300 KB 体积预算检查
  tests/cases.json     11 条纠错回归样例
  docs/preview.svg     README 预览图
```

</details>

## License

[MIT](LICENSE) © 2026 FairmeHIT