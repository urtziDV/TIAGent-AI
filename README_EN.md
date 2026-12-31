<p align="center">
  <img src="docs/screenshots/tia-icon.png" alt="TIAgent AI icon" width="110">
</p>

<h1 align="center">TIAgent AI</h1>

<p align="center">
  <strong>Multi-provider AI agent inside TIA Portal V21</strong><br>
  DeepSeek · Claude · Gemini, with controlled read and write access to the open project.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-0.3.0-blue" alt="Version 0.3.0">
  <img src="https://img.shields.io/badge/TIA%20Portal-V21-orange" alt="TIA Portal V21">
  <img src="https://img.shields.io/badge/license-MIT-green" alt="MIT license">
  <img src="https://img.shields.io/badge/C%23-.NET%204.8-512BD4" alt="C# .NET Framework 4.8">
  <img src="https://img.shields.io/badge/Node.js-18%2B-339933" alt="Node.js 18+">
</p>

<p align="center">
  <a href="README.md">README en español</a> ·
  <a href="docs/USER_MANUAL_EN.md">User manual (EN)</a> ·
  <a href="docs/MANUAL_USUARIO_ES.md">Manual de usuario (ES)</a> ·
  <a href="CHANGELOG.md">Changelog</a>
</p>

---

## Overview

**TIAgent AI** is a **TIA Portal V21 Add-In** that opens a chat window inside the engineering station. The window talks to a **local gateway** that connects to **DeepSeek, Claude or Gemini** and to the **TIA Portal Openness MCP** server. The agent can inspect the open project, create or modify SCL/LAD/DB blocks, tags, UDTs and external sources, compile and save.

The Add-In does not call Openness directly: it delegates to the gateway and the MCP server. That keeps the model behind a curated tool list and keeps all local traffic on `127.0.0.1`.

> Repository version: **0.3.0**  
> Tested with: **TIA Portal V21** (Windows 10/11), an S7-1200 1214C example project.  
> Languages: **C# 5 / .NET Framework 4.8** (Add-In), **JavaScript / Node.js 18+** (gateway), **PowerShell** (installer and tests).

## Screenshots

<p align="center">
  <img src="docs/screenshots/tia-chat.png" alt="TIAgent AI chat window in TIA Portal V21" width="760">
</p>

<p align="center"><em>The Add-In window: provider, model, write switch, TIA status, chat and input. Project name masked in the screenshot.</em></p>

| TIA project context menu | TIA Portal Add-Ins card |
|---|---|
| <img src="docs/screenshots/tia-menu.png" alt="TIA context menu with TIAgent AI" width="230"> | <img src="docs/screenshots/tia-addins-card.png" alt="Add-Ins card with TIAgentAI active" width="260"> |

The dedicated icon is shown in the window and on the context-menu action (TIA Portal V20+ API).

## Features

- Native WinForms chat window with **SSE streaming** and multi-tool turns.
- Providers: **DeepSeek**, **Claude (Anthropic)** and **Gemini (Google)**; endpoints and model IDs are editable.
- **Read-only by default**. Write tools ask for approval; the “Allow changes in the project (with confirmation)” checkbox enables write mode.
- **Approval dialog** showing the tool and its arguments, with a remember-for-this-conversation option.
- Provider settings from the Add-In itself: API key, base URL, models and default model.
- Curated tool list: read, import, generate, compile and save. No PLC download, online access, deletes, project open/close/create, hardware, HMI or release.
- Dependency-free local Node.js gateway (no npm packages) bridging the Add-In and **TIA Portal Openness MCP**.
- PowerShell installer, reproducible build and integration tests with a mock LLM and real TIA.
- Spanish UI, English/Spanish manuals, MIT license.

## Architecture

```mermaid
flowchart LR
    subgraph W["Engineering PC"]
        UI["TIAgent AI Add-In<br/>WinForms .NET 4.8<br/>STA thread + message loop"]
        GW["Node.js gateway<br/>127.0.0.1:47821"]
        MCP["TIA Portal Openness MCP<br/>separate process"]
        TIA["TIA Portal V21<br/>open project"]
        UI <-->|"HTTP / SSE"| GW
        GW <-->|"MCP stdio"| MCP
        MCP <-->|"Openness"| TIA
    end
    GW -->|"HTTPS"| DS["DeepSeek"]
    GW -->|"HTTPS"| AN["Claude / Anthropic"]
    GW -->|"HTTPS"| GG["Gemini / Google"]
```

- **Add-In**: loaded by `Siemens.Engineering.AddIn.Loader.x64.exe`; the chat window is created on its own STA thread so it does not block TIA’s UI.
- **Gateway**: Node.js; binds only to `127.0.0.1:47821`, holds the session and the SSE stream.
- **TIA Portal Openness MCP**: external dependency from [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). Started with `--tia-major-version 21 --profile full --allow-write`; the gateway filters the tools exposed to the model.
- **Models**: the HTTP request leaves the gateway towards the selected provider. API keys are not sent to Siemens and are not in this repository.

## Requirements

- TIA Portal **V21** (tested with an English UI and an S7-1200 project).
- Windows 10/11 and .NET Framework 4.8 for the Add-In.
- **Node.js 18 or newer** (tested with 25.8.1).
- **TIA Portal Openness MCP** server (`TiaMcpServer.exe`), e.g. from [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). Not included in this repository.
- To build the Add-In: TIA Portal V21 installed (Add-In SDK under `PublicAPI\V21\net48`); the script uses the .NET Framework 4.8 `csc.exe` and Siemens Publisher.
- An API key for the provider you intend to use (DeepSeek, Anthropic or Google).

## Quick start

```powershell
git clone https://github.com/urtziDV/TIAGent-AI.git
cd TIAGent-AI
.\install.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

The installer:

1. Builds/publishes the Add-In (`addin\TIAgentAI.AddIn.addin`) and copies it to `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns`.
2. Copies the gateway to `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Creates `%APPDATA%\TIAgentAI\config.json` if missing and sets `tiaMcp.exe` to the given path.

To install only the prebuilt package, copy `addin/TIAgentAI.AddIn.addin` to `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns` and run the gateway from `gateway/` (or use `install.ps1 -SkipBuild`).

Then:

1. **Close TIA Portal completely** if it was open.
2. Open TIA Portal and **open the project first** (important before using the Add-In).
3. In the **Add-Ins → User Add-Ins** card, activate `TIAgentAI.AddIn.addin` if it is inactive. Restart TIA if it asks to.
4. Right-click the project tree → **TIAgent AI** → **Abrir TIAgent AI...**
5. In **Configurar claves**, enter the provider API key and choose the model.

The full manual, with screenshots, configuration and troubleshooting, is available in:

- [User manual (English)](docs/USER_MANUAL_EN.md)
- [Manual de usuario (español)](docs/MANUAL_USUARIO_ES.md)

## Configuration

Gateway configuration file:

```text
%APPDATA%\TIAgentAI\config.json
```

The gateway creates it with defaults on first run. Main settings:

| Setting | Where | Notes |
|---|---|---|
| Provider and model | Add-In window or `config.json` | DeepSeek, Claude and Gemini are predefined; endpoints and model IDs are editable. |
| API key | “Configurar claves” or environment variables | `DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`. If saved from the window it is stored in plain text in `config.json`. |
| TIA Portal Openness MCP | `tiaMcp.exe` and `tiaMcp.cwd` in `config.json` | The installer fills it from `-TiaMcpExe`. You can also create the config with `TIAGENT_AI_TIA_MCP` set. |
| Write mode | “Permitir cambios...” checkbox | Current session only; read-only by default. |
| Port | `port` (47821) | The gateway binds only to `127.0.0.1`. |

Key-free example: [gateway/config.example.json](gateway/config.example.json).

## Security

- The gateway listens on **127.0.0.1 only**. Do not expose it to the network.
- No authentication between Add-In and gateway: this is a single-user desktop tool.
- Writes require **explicit approval** in the window, and every tool shows its arguments.
- The default mode is **read-only**.
- API keys may be stored in plain text in `config.json`; use environment variables on shared machines.
- The Add-In is unsigned. TIA shows a trust warning; only install it from a source you control.
- The selected LLM provider receives your prompts and the tool results the agent sends. Do not paste secrets you do not want to share with that provider.
- PLC download/online, delete, project open/close/create, hardware, HMI and release tools are excluded.

## Status and tests

- Gateway: integration tests with a **mock LLM** and the **real MCP** against an open TIA project; 7/7 scenarios (read, tree, write with approval, denial, save blocked in read-only, compile, tags, multiple tools in one turn).
- Add-In: window validated in TIA Portal V21 with a real project and a **DeepSeek** conversation.
- Reproduce the gateway tests:

```powershell
.\test\run-integration.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

TIA Portal must be open with a project, and the path to `TiaMcpServer.exe` must be valid. The script starts the gateway on port 47822 and a mock LLM on port 47900.

## Repository layout

```text
TIAGent-AI/
├─ addin/
│  ├─ src/                         Add-In C# (WinForms, gateway client, approvals)
│  ├─ assets/                      .ico/.png icon and generator
│  ├─ build.ps1                    csc + Siemens Publisher build
│  ├─ PackageConfiguration.xml     Add-In package manifest
│  └─ TIAgentAI.AddIn.addin        Built package
├─ gateway/
│  ├─ server.js                    HTTP + SSE server
│  ├─ lib/                         Config, agent and TIA MCP client
│  ├─ public/index.html            Optional web UI for testing
│  ├─ test/                        Mock LLM and integration tests
│  └─ config.example.json
├─ test/                           Integration launcher and mock config
├─ docs/                           ES/EN manuals and screenshots
├─ install.ps1
├─ LICENSE
└─ CHANGELOG.md
```

## Development

```powershell
# Build and publish the Add-In (without installing)
cd addin
.\build.ps1

# Build, publish and install into UserAddIns
.\build.ps1 -Install

# Gateway
cd ..\gateway
node server.js
```

`build.ps1` compiles under `%LOCALAPPDATA%\TIAgentAI\addin-build` (a local Windows zone) and publishes the `.addin` to `addin\TIAgentAI.AddIn.addin`. The Siemens Publisher requires loading the assembly from a local path; that is why the build does not run directly in a network/Internet-zone working directory.

## Known limitations

- The Add-In does not change TIA’s layout: it opens a separate WinForms window, not a docked panel.
- It requires **TIA Portal with a project open** in project view. Do not use it from the Start page or with TIA closed.
- The Add-In UI is in Spanish; manuals are available in Spanish and English.
- **TIA Portal Openness MCP** is a separate dependency and is not redistributed.
- This version targets TIA Portal V21. The context-menu icon API exists since V20, but this build uses the V21 SDK.
- Available tools and read-only behavior depend on the gateway policy; this is not intended for production PLC downloads or online operations.

## License and credits

Released under the **MIT** license: see [LICENSE](LICENSE).

- TIA Portal, SIMATIC and S7 are trademarks of Siemens AG. This project is not affiliated with or endorsed by Siemens.
- The MCP server dependency is [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP), with its own license and requirements.
- API keys, TIA projects and Siemens binaries are not included in this repository.

Repository: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
