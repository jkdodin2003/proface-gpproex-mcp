<div align="center">

# ⚡ 普洛菲斯 Pro-face GP-Pro EX 零界面无头 MCP 服务 (`proface-gpproex-mcp`)

[English](./README.md) | **简体中文**

> **100% 零界面无头（Zero-GUI Headless）Model Context Protocol (MCP) Server + CLI + Agent Skill，专为普洛菲斯 Pro-face GP-Pro EX（`.prx` / `.prxe`）工业触摸屏工程打造！**
> 实时读取本机 **231 款 HMI 机型** 与 **132 种 PLC 驱动**，原生调用 `STDPARTS.PDX` 官方部件库与 `ao4` 检错编译器，让 **Claude Code / Codex / Antigravity / Cursor** 端到端产出 `0 Errors / 0 Warnings` 的原生触摸屏工程。

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](./LICENSE)
[![Pro-face HMI](https://img.shields.io/badge/Pro--face%20GP--Pro%20EX-231%20HMIs%20%7C%20132%20PLC%20Drivers-success.svg)](#核心能力)
[![MCP Tools](https://img.shields.io/badge/MCP-22%20Tools%20%7C%203%20Resources%20%7C%203%20Prompts-0A66C2.svg)](#核心能力)
[![Zero Lock Leaks](https://img.shields.io/badge/Architecture-Zero--GUI%20BYOI%20%7C%20Zero%20Lock%20Leaks-orange.svg)](#架构设计)

</div>

---

## 🎯 核心能力

- **100% 零界面原厂保真（严格 BYOI 合规）**：零捆绑任何 Pro-face / 施耐德专有二进制文件。运行时由隔离 `.NET Framework 4.8 x86` 工作进程在无头 `AppDomain` 中加载你本机的 GP-Pro EX V4.09+ 引擎（`MainWindowHandle == 0`），直接调用官方 `STDPARTS.PDX` 部件库、原生多驱动地址解析器、原生 `ao4` Error Check 与 `Designer.Frame.exe --convert` 往返核验。
- **实时本地硬件与协议全库**：
  - **231 款 Pro-face HMI 机型**（`HmiInfo.xml`）：GP3000、GP4000（`GP-4501T`/`GP-4601T`）、SP5000（`SP-5510W`/`SP-5600T`）、ST6000（`ST-6500T`）、STM6000、ET6000、LT4000M、WinGP、IPC。
  - **132 种主流 PLC 驱动**（`PlcInfo.xml`）：三菱（`MIT_SLMP`/`MIT_QETH`/`MITFXETH`）、西门子（`SIES7TCP`/`SIE_TIAE`）、Modbus（`MOD_GRE`/`MOD_TCPM`/`MOD_GRS`）、欧姆龙（`OMR_ETIP`/`OMR_FINE`）、罗克韦尔（`ROC_ETIP`）、施耐德、汇川（`SIT_MODT`/`SIT_MODS`）及内置 `#INTERNAL`（`LS`/`USR`）。
- **22 个 MCP 工具 + 3 个知识资源 + 3 个 Prompt**：
  - 工程全生命周期（`.prx` / `.prxe` 新建、巡检、转换、系统配置）与 5 类画面（`Base` / `Window` / `Header` / `Footer` / `Keyboard`）；
  - **19 种原生工业控件**：矩形/圆/线/文字、位开关（带指示灯反馈、互锁与安全等级）、字开关、画面切换开关、特殊开关、位/字指示灯、整数/浮点数值显示与带上下限/弹窗键盘的输入、文本显示、日期时间、棒图、历史趋势曲线、报警显示、文本报警、窗口调用等；
  - 符号变量表（含 CSV 导出）、1–8 号报警块、多语言文本表、1–64 组数据采样、原生 Error Check 与一键声明式建工程（`gppro_build_project`）。
- **零文件锁残留**：每条命令结束自动释放 GP-Pro EX 内部 `auh` 文件流与跨进程命名 `Mutex`，生成的 `.prx` 可立刻在 GP-Pro EX 桌面端无阻打开。

---

## 🏗️ 架构设计

```text
MCP 客户端 (Claude Code / Codex / Antigravity / Cursor / CLI)
      │  JSON-RPC 2.0 over stdio (UTF-8)
      ▼
proface-gpproex-mcp.exe  (.NET 8，零 NuGet 依赖)
      │  Base64 帧封装 stdin/stdout IPC（常驻工作进程）
      ▼
worker/ProfaceGppro.Worker.exe  (.NET Framework 4.8 x86)
      │  隔离 AppDomain -> 动态加载本机 GPPROEX_DIR (BYOI)
      ▼
本机 GP-Pro EX V4.09+ 原生引擎 (HmiInfo.xml / PlcInfo.xml / STDPARTS.PDX / ao4 检错)
```

---

## 🚀 环境要求、构建与快速上手

- **系统与依赖**：Windows 10/11 (x64) + `.NET 8 SDK` + 本机已安装 **Pro-face GP-Pro EX V4.09+**（自动通过 `GPPROEX_DIR`、注册表或 `C:\`–`G:\Pro-face\GP-Pro_EX_*` 探测）。

```powershell
# 一键编译（自动同步构建并打包 worker/ProfaceGppro.Worker.exe）
dotnet build src\ProfaceGppro.McpServer\ProfaceGppro.McpServer.csproj -c Release

# 运行全套自动化 xUnit 测试（MCP 协议 + .prx/.prxe 端到端 + 旗舰水厂示例）
dotnet test tests\ProfaceGppro.Tests\ProfaceGppro.Tests.csproj -c Release
```

### MCP 配置示例（`mcp_config.json`）

```json
{
  "mcpServers": {
    "proface-gpproex": {
      "command": "C:/path/to/proface-gpproex-mcp/src/ProfaceGppro.McpServer/bin/Release/net8.0/proface-gpproex-mcp.exe",
      "args": []
    }
  }
}
```

### 附带旗舰工业案例（`examples/`）

- 蓝图 [`examples/build_smart_water_plant.json`](./examples/build_smart_water_plant.json) → 成品 [`examples/smart_water_plant_gp4601t.prx`](./examples/smart_water_plant_gp4601t.prx)：`GP-4601T` (800×600) + 三菱 `MIT_SLMP` 以太网、5 画面（工艺总览/参数配方/历史趋势/报警中心/复位确认弹窗）、104 个原生控件、14 个 PLC 符号变量、8 条位报警、采样组 1 与双语文本表——原生 `ao4` Error Check **0 错 0 警**，已通过 GP-Pro EX V4.09 界面与 `F12` 离线仿真目检。
- 随仓附带工程技能 [`skills/proface-gpproex/SKILL.md`](./skills/proface-gpproex/SKILL.md) 与可复跑验收技能 [`.agents/skills/verify-proface-gpproex-mcp/SKILL.md`](./.agents/skills/verify-proface-gpproex-mcp/SKILL.md)。

---

## 🌐 工业自动化 AI 开源生态全家桶（`jkdodin2003`）

| 开源项目 | 领域与核心能力 |
| :--- | :--- |
| **[`proface-gpproex-mcp`](https://github.com/jkdodin2003/proface-gpproex-mcp)**（本仓库） | 普洛菲斯 Pro-face GP-Pro EX（`.prx`/`.prxe`）231 机型无头 HMI MCP |
| **[`inovance-autoshop-mcp`](https://github.com/jkdodin2003/inovance-autoshop-mcp)** | 汇川 PLC（H5U/Easy/H3U）零界面无头 MCP + 原厂编译 + HMI 点表导出 |
| **[`xinje-automation-mcp`](https://github.com/jkdodin2003/xinje-automation-mcp)** | 信捷 PLC（XDPPro 梯形图/C/ST）与 TouchWin 触摸屏（`.txp`）无头双 MCP |
| **[`eplan-electrical-schematic-skill`](https://github.com/jkdodin2003/eplan-electrical-schematic-skill)** | EPLAN Electric P8（2.7–2.9 & 2022–2027）原生 API 电气图纸与老图改造技能 |
| **[`autocad-electrical-schematic-skill`](https://github.com/jkdodin2003/autocad-electrical-schematic-skill)** | AutoCAD / ACADE（2020–2027+）无头电气原理图、改图与柜体布局技能 |
| **[`ai-ics-guide`](https://github.com/jkdodin2003/ai-ics-guide)** | AI 工控实战向导桌面软件：勾选上述工控 MCP/Skill 一键生成部署提示词与 SOP |

**关键词**：`普洛菲斯触摸屏 AI`、`Pro-face GP-Pro EX MCP`、`prx prxe 无头生成`、`HMI MCP Server`、`三菱西门子欧姆龙触摸屏`、`Claude Code 工控`、`Codex HMI`、`Antigravity 工控`。

## 📄 开源协议

基于 [MIT License](./LICENSE) 开源。`Pro-face` 与 `GP-Pro EX` 为施耐德电气日本/Digital Electronics 商标，本仓库不含任何厂商专有代码。
