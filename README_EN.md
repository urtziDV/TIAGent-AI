<p align="center">
  <img src="docs/screenshots/tia-icon.png" alt="TIAgent AI icon" width="110">
</p>

<h1 align="center">TIAgent AI</h1>

<p align="center">
  <strong>Multi-provider AI agent inside TIA Portal V19 and V21</strong><br>
  DeepSeek · Claude · OpenAI · Gemini, with controlled read and write access to the open project.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-0.18.0-blue" alt="Version 0.18.0">
  <img src="https://img.shields.io/badge/TIA%20Portal-V19_%7C_V21-orange" alt="TIA Portal V19 and V21">
  <img src="https://img.shields.io/badge/license-MIT-green" alt="MIT license">
  <img src="https://img.shields.io/badge/C%23-.NET%204.8-512BD4" alt="C# .NET Framework 4.8">
  <img src="https://img.shields.io/badge/Node.js-18%2B-339933" alt="Node.js 18+">
</p>

> [!IMPORTANT]
> **V20 is not included.** The repository and installer only ship the Add-In packages for **V19 and V21**. The V20 target is prepared in code and manifest, but **there is no prebuilt V20 `.addin`**; using it requires TIA Portal V20 with its Add-In SDK and the V20 MCP runtime. See [TIA version support](#tia-version-support).

<p align="center">
  <a href="installer/dist/TIAgentAI-Setup-0.18.0.exe"><strong>Installer</strong></a> ·
  <a href="README.md">README en español</a> ·
  <a href="docs/USER_MANUAL_EN.md">User manual (EN)</a> ·
  <a href="docs/MANUAL_USUARIO_ES.md">Manual de usuario (ES)</a> ·
  <a href="CHANGELOG.md">Changelog</a>
</p>

---

## Overview

**TIAgent AI** is a **TIA Portal V19 and V21 Add-In** that opens a chat window inside the engineering station. The window talks to a **local gateway** that connects to **DeepSeek, Claude, OpenAI, Gemini, Ollama or LM Studio** and to the **TIA Portal Openness MCP** server. The agent can inspect the open project, create or modify SCL/LAD/DB blocks, tags, UDTs and external SCL files, compile and save.

The Add-In does not call Openness directly: it delegates to the gateway and the MCP server. That keeps the model behind a curated tool list and keeps all local traffic on `127.0.0.1`.

> Repository version: **0.18.0**<br>
> Tested with: **TIA Portal V21** (Windows 10/11), an S7-1200 1214C example project.<br>
> V19: package compiled and published with its SDK; its window was validated in a .NET Framework host with the V19 assembly.<br>
> **V20 not included**: the build target is prepared; it requires TIA Portal V20 (Add-In SDK) to generate and test the package, plus the V20 MCP runtime.<br>
> Languages: **C# 5 / .NET Framework 4.8** (Add-In), **JavaScript / Node.js 18+** (gateway), **PowerShell** (installer and tests).

## Windows installer

<p align="center">
  <a href="installer/dist/TIAgentAI-Setup-0.18.0.exe"><strong>Download TIAgentAI-Setup-0.18.0.exe</strong></a>
</p>

The installer is a Spanish-language Windows wizard that installs the Add-In and gateway without typing commands or copying files:

- Detects installed TIA Portal versions (V19/V20/V21).
- Installs the available V19/V21 Add-In packages and copies the gateway.
- Detects Node.js 18+ and the TIA Portal Openness MCP folder from the existing configuration, `TIAGENT_AI_TIA_MCP_ROOT` or common locations. If not found, it warns on the MCP page and offers to open the latest release of the MCP repository (https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest); you can also point to the folder or continue without configuring it.
- Updates `%APPDATA%\TIAgentAI\config.json` while preserving keys and providers, and registers an uninstall entry.
- **Does not include** Node.js or the MCP runtime; they are external prerequisites detected by the wizard. The V20 package is not included either; it only installs V19/V21.
- The `.exe` is unsigned. Windows SmartScreen may ask for confirmation (“More info” → “Run anyway”).

<p align="center">
  <img src="docs/screenshots/tia-installer.png" alt="Installation wizard detecting TIA, Node.js and MCP" width="560">
</p>

<p align="center"><em>Installation wizard: detects TIA V19/V21, Node.js and the MCP folder. The path is masked.</em></p>

| Warning when the MCP is missing | MCP page when not detected |
|---|---|
| <img src="docs/screenshots/tia-installer-warning.png" alt="Installer warning when the MCP is not detected" width="230"> | <img src="docs/screenshots/tia-installer-mcp.png" alt="MCP page with a link to the latest release" width="360"> |

<p align="center"><em>If the MCP is not detected, the wizard warns and offers to open the latest release; the page keeps the direct link.</em></p>

The installer source is under `installer/` (Inno Setup 6.7+, preflight detection and `build-installer.ps1`).

## Screenshots

<p align="center"><em>The window and dialogue screenshots of TIAgent AI are from version 0.18.0.</em></p>

<p align="center">
  <img src="docs/screenshots/tia-chat.png" alt="TIAgent AI chat window with TIA Portal V21" width="760">
</p>

<p align="center"><em>Add-In window with the Fluent interface and TIA Portal V21 connected. The project name is masked; providers are configured in “Configurar claves”.</em></p>

| TIA project context menu | TIA Portal Add-Ins card |
|---|---|
| <img src="docs/screenshots/tia-menu.png" alt="TIA context menu with TIAgent AI" width="230"> | <img src="docs/screenshots/tia-addins-card.png" alt="Add-Ins card with TIAgentAI active" width="260"> |

The dedicated icon is shown in the window for all three versions. The context-menu action uses the TIA Portal icon API from V20 onward; on **V19 the menu is text only**. The Add-Ins card shows the active package.

<p align="center">
  <img src="docs/gifs/tia-streaming.gif" alt="TIAgent AI streaming animation with the Fluent interface" width="720">
</p>

<p align="center"><em>Animated demo of the real interface with sample text: streaming is flushed in batches, Markdown is rendered on the fly and the transcript auto-scrolls without moving the input box. TIA status is real; no model was called and no project was modified. The project name is masked.</em></p>

<p align="center"><img src="docs/screenshots/tia-markdown.png" alt="Assistant answer with rendered Markdown" width="760"></p>

<p align="center"><em>Assistant answer with Markdown: heading, lists, bold text, code and table; the project name is masked.</em></p>

<p align="center"><img src="docs/screenshots/tia-activity.png" alt="Readable assistant activity in the chat" width="760"></p>

<p align="center"><em>Clean chat: tools appear as readable activity, not JSON; the full technical details remain available under Más > Show technical details.</em></p>

<p align="center"><img src="docs/screenshots/tia-mode.png" alt="Modern access mode selector" width="760"></p>

<p align="center"><em>Access mode selector: Read-only, Permission with confirmation and Full access. In Full access the agent applies changes without asking, while keeping checkpoints and undo.</em></p>

| Provider settings (DeepSeek) | Write approval |
|---|---|
| <img src="docs/screenshots/tia-settings.png" alt="Provider settings" width="300"> | <img src="docs/screenshots/tia-approval.png" alt="Write approval dialog" width="330"> |

The settings dialog lets you change provider, key, URL, models and default model. The approval dialog shows the tool and its arguments before a write; in the screenshot the arguments are sample data.

<p align="center"><img src="docs/screenshots/tia-templates.png" alt="Block template library" width="560"></p>

<p align="center"><em>Template library: parameters, SCL preview and approval before importing and compiling the block.</em></p>

<p align="center"><img src="docs/screenshots/tia-git.png" alt="Git export" width="520"></p>

<p align="center"><em>Git export: snapshot, diff against HEAD and optional commit of the managed export folder.</em></p>

<p align="center"><img src="docs/screenshots/tia-local.png" alt="Local Ollama provider" width="430"></p>

<p align="center"><em>Local provider: Ollama and LM Studio need no key; keys for remote providers are encrypted with DPAPI.</em></p>

## Features

- Native WinForms chat window with **SSE streaming**, batched text flushing and stable auto-scroll.
- Providers: **DeepSeek**, **Claude (Anthropic)**, **OpenAI (GPT)**, **Gemini (Google)**, **Ollama** and **LM Studio**; endpoints, keys and models are editable.
- **Three access modes** in a modern dropdown: **Read-only** (does not modify the project), **Permission with confirmation** (asks approval before each write) and **Full access** (applies changes without asking, while keeping checkpoints and undo). Read-only by default.
- **Approvals** in Permission with confirmation mode: tool and arguments, a **Preview** tab (dry-run or diff) and a remember-for-this-conversation option.
- **Safe changes**: automatic checkpoint before each write (XML and, on V20+, `.s7dcl` blocks, types, tag tables and a `.zap` archive), a post-write diff available with **Show technical details** and an **Undo last change** button.
- **Read-only project audit** from the **Audit** button: duplicate addresses, tags without comments, empty tables, inconsistent blocks and tag/type usage (heuristic).
- **Context actions**: on a selected project-tree object, the TIAgent AI menu can explain it, find usages, document it, prepare tests or safely rename it.
- **Automatic documentation**: the **Document** button exports I/O, tags, blocks, UDTs, textual references and code to Markdown, HTML or Excel `.xlsx`.
- **Template library**: six parameterized FBs (motor start, valve, simple discrete PID, alarm, state machine and mode manager), with a form, SCL preview, approval, `.s7dcl` import, compilation and checkpoint.
- **Git and traceability**: the Git button exports `.s7dcl`/XML blocks, types and tag tables to a repository, compares against HEAD, prepares `git add` and optionally commits without pushing.
- **Read-only HMI**: the agent can inspect screens, tags, connections and alarms; documentation includes an HMI section and dedicated XLSX sheets. HMI writes are not exposed yet because the MCP cannot automatically restore every HMI object.
- **Privacy and local models**: Ollama and LM Studio connect to their local endpoint with no key; API keys are encrypted with Windows DPAPI; approvals and tool results are logged locally and the **Registro** button shows them.
- **Formatted answers**: the assistant Markdown is rendered in the conversation —headings, bold, italic, lists, aligned tables, code, quotes, links and checkboxes— and updates while streaming.
- **Voice dictation**: the microphone button in the composer dictates into the input box with Windows speech recognition; the language follows the UI (es-ES/en-US), phrases can be edited and no external voice services are used.
- **Clean chat**: tools appear as a readable activity line that updates when each step completes; JSON and technical diffs are hidden by default and can be enabled in **Más > Show technical details**.
- **Modernized UI**: Fluent-style shell with a dark sidebar, topbar provider/model selectors and status chips, chat card, rounded composer, centered welcome with quick actions, Segoe UI Variable typography and rounded dialog buttons.
- **Usage improvements**: persistent per-project history, a **Más** menu to export the conversation to Markdown, search (Ctrl+F/F3) and insert prompt templates; Enter to send (Shift+Enter for a new line), Ctrl+E, Ctrl+N and Ctrl+L shortcuts; taskbar notification when a response finishes.
- **Local indexed context**: **Document** (Markdown) and **Más > Indexar contexto del proyecto** create a local keyword index; the agent queries it with `SearchProjectContext` (read-only).
- **English UI**: **Más > Cambiar interfaz a inglés** toggles the window, Settings, Templates, Git, Approvals and Prompts, and remembers the choice in `%APPDATA%\TIAgentAI\ui-language.txt`. The TIA context menu updates after restart.
- Provider settings from the Add-In itself: API key, base URL, models and default model, including local providers with no key.
- Curated tool list: read, import, generate, compile and save. No PLC download, online access, deletes, project open/close/create, hardware, HMI writing or release. HMI reading is available.
- Dependency-free local Node.js gateway (no npm packages) bridging the Add-In and **TIA Portal Openness MCP**.
- **One gateway instance per TIA version** (V21: 47821, V19: 47831, V20: 47832), sharing provider/API-key settings.
- Windows `.exe` installer wizard, multi-version PowerShell script, per-version build and integration tests with a mock LLM and real TIA.
- Spanish and English UI (switch in **Más**; gateway-generated reports may remain Spanish) and manuals in both languages.

## TIA version support

| Version | Package | Add-In SDK | Menu icon | State in this repository |
|---|---|---|---|---|
| **V19** | `addin/dist/v19/TIAgentAI.AddIn.addin` | `Portal V19\PublicAPI\V19.AddIn` (monolithic API) | No | Compiled, published and installed in UserAddIns; window validated with the V19 assembly. |
| **V20** | Built with `.\build.ps1 -TiaVersion 20` | `Portal V20\PublicAPI\V20.AddIn` | Yes | Target prepared; **no prebuilt package** because TIA Portal V20 is not installed on the development machine. |
| **V21** | `addin/dist/v21/TIAgentAI.AddIn.addin` | `Portal V21\PublicAPI\V21\net48` | Yes | Compiled, published and installed; window and gateway validated against real TIA Portal V21. |

The same Add-In is compiled against each version’s SDK: V19 uses the monolithic `Siemens.Engineering.AddIn.dll`; V21 uses the `AddIn.Base`/`Engineering.Base` assemblies. The MCP server must be built for the matching TIA version (the upstream `TIA_Portal_Openness_MCP` project ships V19/V21 runtimes and can build V20 from source when TIA V20 is installed).

## Architecture

```mermaid
flowchart LR
    subgraph W["Engineering PC"]
        UI["TIAgent AI Add-In<br/>WinForms .NET 4.8<br/>STA thread + message loop"]
        GW["Node.js gateway<br/>one port per TIA version"]
        MCP["TIA Portal Openness MCP<br/>separate process, per version"]
        TIA["TIA Portal V19 / V20 / V21<br/>open project"]
        UI <-->|"HTTP / SSE"| GW
        GW <-->|"MCP stdio"| MCP
        MCP <-->|"Openness"| TIA
    end
    GW -->|"HTTPS"| DS["DeepSeek"]
    GW -->|"HTTPS"| AN["Claude / Anthropic"]
    GW -->|"HTTPS"| OA["OpenAI"]
    GW -->|"HTTPS"| GG["Gemini / Google"]
```

- **Add-In**: loaded by `Siemens.Engineering.AddIn.Loader.x64.exe`; the chat window is created on its own STA thread so it does not block TIA’s UI. The V19/V20/V21 build tells the gateway which TIA version it targets.
- **Gateway**: Node.js; binds only to `127.0.0.1`. Default ports are 47821 for V21, 47831 for V19 and 47832 for V20; `portsByTiaVersion` makes them configurable. The gateway selects the MCP engine from `tiaMcpVersions` for the active version.
- **TIA Portal Openness MCP**: external dependency from [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). Started with `--tia-major-version <19|20|21> --profile full --allow-write`; the gateway filters the tools exposed to the model.
- **Models**: the HTTP request leaves the gateway towards the selected provider. API keys are not sent to Siemens and are not in this repository.
- **OpenAI**: OpenAI-compatible Chat Completions provider at `https://api.openai.com/v1`; initial models `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` and `gpt-4o-mini`.

## Requirements

- **TIA Portal V19 or V21** on Windows 10/11, with the project open in project view (V20 only if you build the Add-In with its SDK and have its MCP runtime).
- .NET Framework 4.8 (used by the Add-In).
- **Node.js 18 or newer** (tested with 25.8.1).
- **TIA Portal Openness MCP** with the runtime matching your TIA version (`TiaMcpServer.exe`). Not included in this repository.
- To build: the Add-In SDK of the TIA version, the .NET Framework 4.8 `csc.exe` and the Siemens Publisher.
- An API key for the provider you intend to use: DeepSeek, Anthropic, OpenAI or Google.
- For the `.exe` installer: Node.js 18+ and the TIA Portal Openness MCP runtime already installed; the wizard detects them but does not bundle them.

## Installing from source (alternative)

If you prefer to build or automate with PowerShell instead of using the wizard:

```powershell
git clone https://github.com/urtziDV/TIAGent-AI.git
cd TIAGent-AI
.\install.ps1 -TiaMcpRoot "C:\path\to\TIA_Portal_Openness_MCP"
```

The PowerShell script:

1. Detects installed TIA Portal versions (V19/V20/V21) and builds/publishes the Add-In for those that have their SDK.
2. Installs each package into `%APPDATA%\Siemens\Automation\Portal V<version>\UserAddIns`.
3. Copies the gateway to `%LOCALAPPDATA%\TIAgentAI\gateway`.
4. Fills `tiaMcpVersions`, `portsByTiaVersion` and defaults in `%APPDATA%\TIAgentAI\config.json`, preserving keys and configuration.
5. Scans `runtime\v19`, `runtime\v20` and `runtime\v21` inside `-TiaMcpRoot`.

If TIA V20 is not installed, the script skips its package. To add V20 later, install TIA V20 with its SDK and run the script again; there is no need to re-enter the API keys.

The legacy `-TiaMcpExe` parameter still configures a single version; `-TiaMcpRoot` is recommended because it detects all available runtimes. On a machine without TIA V20, the MCP `v20` runtime can also be missing; build it from the upstream MCP project.

**Prebuilt packages included:** V19 and V21. The V20 package is generated with `.\build.ps1 -TiaVersion 20` on a machine with TIA V20 and its SDK; the `.exe` installer does not include it. Direct commands:

```powershell
# Build and install the Add-In for one version
cd addin
.\build.ps1 -TiaVersion 21 -Install
.\build.ps1 -TiaVersion 19 -Install

# Install prebuilt packages and copy the gateway without rebuilding
cd ..
.\install.ps1 -SkipBuild -TiaMcpRoot "C:\path\to\TIA_Portal_Openness_MCP"
```

Then:

1. **Close TIA Portal completely** if it was open.
2. Open the TIA Portal version you are going to use and **open the project first**.
3. In **Add-Ins → User Add-Ins**, activate `TIAgentAI.AddIn.addin` if it is inactive. TIA shows a trust warning because the Add-In is unsigned.
4. Right-click the **project tree** → **TIAgent AI** → **Abrir TIAgent AI...**
5. In **Configurar claves**, choose the provider (for example OpenAI), enter its API key and select the model.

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
| Provider and model | Add-In window or `config.json` | DeepSeek, Claude, OpenAI and Gemini are predefined; Ollama and LM Studio are available as local providers. Endpoints and model IDs are editable. |
| API key | “Configurar claves” or environment variables | `DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `OPENAI_API_KEY`, `GEMINI_API_KEY`. If saved from the window it is encrypted with DPAPI in `config.json`; local providers need no key. |
| Audit trail | **Registro** button or `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl` | Approvals, decisions and tool results; masks keys and sensitive arguments. |
| TIA Portal Openness MCP | `tiaMcpVersions` in `config.json` | The installer fills one entry per version. `tiaMcp` is the legacy V21-compatible object. |
| TIA version | `tiaVersion` and `TIAGENT_AI_TIA_VERSION` | The Add-In passes its version to the gateway; `tiaVersion` is the default when started manually. |
| Ports | `port` and `portsByTiaVersion` | V21: 47821, V19: 47831, V20: 47832. Binds to `127.0.0.1` only. |
| Access mode | “Read-only / Permission with confirmation / Full access” selector | Kept in the gateway session; read-only by default. |

Key-free example: [gateway/config.example.json](gateway/config.example.json). To inspect the configured engines and providers after installing:

```powershell
cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
node scripts\install-config.js "C:\path\to\TIA_Portal_Openness_MCP"
```

## Security

- The gateway listens on **127.0.0.1 only**. Do not expose it to the network.
- No authentication between Add-In and gateway: this is a single-user desktop tool.
- Writes require **explicit approval** in the window, and every tool shows its arguments.
- The default mode is **read-only**.
- On Windows API keys are encrypted with the current user's DPAPI in `config.json`. If you copy the file to another user/machine it cannot be decrypted; re-enter the keys. Environment variables remain an alternative for shared machines.
- The Add-In and the `.exe` installer are unsigned. TIA and Windows SmartScreen may show warnings; only install them from a source you control.
- The selected LLM provider receives the prompts and tool results sent to it. Do not paste secrets you do not want to share with the provider. With Ollama or LM Studio, model traffic goes to the local endpoint you configure.
- The audit trail is local; it may contain project names, tools and summaries of arguments/results. Review it before sharing. HMI writing is still pending. The UI has Spanish and English (4.12); browsing multiple saved chats is still pending.
- Chat history is stored locally per project (`%APPDATA%\TIAgentAI\chats\<project>.json`); it contains the chat text and tool context. **Nuevo chat** clears the current project's history.
- PLC download/online, delete, project open/close/create, hardware, HMI writing and release tools are excluded. HMI reads (screens, tags, connections and alarms) are exposed.

## Status and tests

- **Installer .exe**: built for 0.18.0. Silent installation was validated with 0.14.1 (TIA closed), preserving the DeepSeek key; 0.18.0 could not be installed in this session because TIA Portal was open. The MCP page with the MCP detected and the warning with the MCP missing (opening the latest release) were validated.
- **Real V21 gateway**: started with the V21 MCP engine; `connected: true`, open project and DeepSeek/Claude/OpenAI/Gemini providers. Version selection and ports were tested with the real configuration.
- **Markdown**: rendering validated in a .NET host with lists, a table, code, history and segmented streaming without duplicates; V19 and V21 built.
- **Voice**: button and tooltip verified; dictation started and stopped with the real Windows engine; phrases appended to the input; es-ES/en-US recognizers available; V19 and V21 built.
- **Clean chat**: readable activity without JSON, call line replaced on completion and technical-details toggle verified; V19 and V21 built.
- **V21 window**: validated with the real gateway and TIA V21; Fluent interface, DeepSeek provider visible, simulated streaming with auto-scroll and an empty pending buffer.
- **V19 window**: the assembly compiled with the V19 SDK loaded in a .NET Framework 4.8 host; port 47831, providers and simulated streaming validated.
- **V20**: not compiled or tested on this machine (TIA V20 is not installed). The build is ready to generate the package when run with its SDK; the `.exe` installer does not include it.
- **OpenAI**: provider configured, visible in the UI and set to the ChatGPT-compatible endpoint/models; no live OpenAI call was made in the test environment (no key).
- **Gateway**: the integration suite with a mock LLM and real MCP covers 8 chat scenarios and adds a read-only audit, preview/diff, file rollback, automatic documentation, template preview, Git export, HMI reading/documentation (validated on a copy with WinCC Unified), audit logging, persistent history (restored after restarting the gateway) and local context (`SearchProjectContext`). Unit tests: 18/18 in `gateway\test\unit.js`. On a copy of the project, the create tag → diff → rollback cycle was validated separately with verification. Reproduce it with:

```powershell
.\test\run-integration.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

TIA Portal must be open with a project, and the path to `TiaMcpServer.exe` must be valid. The script starts the gateway on port 47822 and a mock LLM on port 47900. Unit tests (no TIA): run `node gateway\test\unit.js`.

## Repository layout

```text
TIAGent-AI/
├─ addin/
│  ├─ src/                              Add-In C# (WinForms, gateway, approvals)
│  ├─ assets/                           .ico/.png icon and generator
│  ├─ build.ps1                         Per-version compile/publish/install
│  ├─ PackageConfiguration.v19.xml      V19 manifest (monolithic API, no menu icons)
│  ├─ PackageConfiguration.v20.xml      V20 manifest
│  ├─ PackageConfiguration.v21.xml      V21 manifest
│  └─ dist/v19, v20, v21/               Built packages (.addin)
├─ gateway/
│  ├─ server.js                         HTTP + SSE; TIA/MCP version selector
│  ├─ lib/                              Configuration, agent, checkpoints, audit and TIA MCP client
│  ├─ scripts/install-config.js         Fills version map and OpenAI defaults
│  ├─ public/index.html                 Optional web UI for testing
│  ├─ test/                             Mock LLM and integration tests
│  └─ config.example.json
├─ installer/
│  ├─ TIAgentAI.iss                    Inno Setup wizard
│  ├─ preflight.ps1                    TIA, Node and MCP detection
│  ├─ build-installer.ps1              Builds the installer
│  ├─ INFO_AFTER.txt                   Completion text
│  └─ dist/TIAgentAI-Setup-0.18.0.exe   Installer
├─ test/                                Integration launcher and mock config
├─ docs/                                ES/EN manuals, screenshots and GIFs
├─ install.ps1
├─ LICENSE
└─ CHANGELOG.md
```

## Development

```powershell
# Build and publish the Add-In for one version (without installing)
cd addin
.\build.ps1 -TiaVersion 21
.\build.ps1 -TiaVersion 19

# Build, publish and install into UserAddIns
.\build.ps1 -TiaVersion 21 -Install

# Build V20 on a machine with TIA V20 and its SDK
.\build.ps1 -TiaVersion 20

# Installer .exe (requires Inno Setup 6.7+)
cd ..\installer
.\build-installer.ps1

# Gateway
cd ..\gateway
node server.js
```

`build.ps1` compiles under `%LOCALAPPDATA%\TIAgentAI\addin-build\v<version>` (a local Windows zone) and publishes the `.addin` to `addin\dist\v<version>\TIAgentAI.AddIn.addin`. The Siemens Publisher requires loading the assembly from a local path. The V20 build uses the V20 SDK path; this repository does not include its package.

## Known limitations

- The Add-In does not change TIA’s layout: it opens a separate WinForms window, not a docked panel.
- It requires **TIA Portal with a project open** in project view. Do not use it from the Start page or with TIA closed.
- The Add-In UI is available in Spanish and English with a modern Fluent redesign; manuals are available in both languages.
- **TIA Portal Openness MCP** is a separate dependency and is not redistributed.
- **V20**: no prebuilt package is included and the `.exe` installer does not include it; build it where the V20 SDK is installed. The menu API with icons is prepared but has not been tested in TIA V20.
- **V19**: the menu API does not support icons; the menu entry is text. The window and assembly were validated, but the full menu was not opened inside TIA V19 on the development machine.
- **0.18.0 rollback**: not supported on projects with software units; it does not include TIA external-source contents (those tools are not exposed); newly created empty folders may remain. The full `.zap` can be restored manually.
- For OpenAI, reasoning models that require `max_completion_tokens` instead of `max_tokens` are not supported by the default configuration; the initial GPT-4.1/4o models are. You can edit the models or adapt the gateway.
- Available tools and read-only behavior depend on the gateway policy; this is not intended for production PLC downloads or online operations.

## License and credits

Released under the **MIT** license: see [LICENSE](LICENSE).

- TIA Portal, SIMATIC and S7 are trademarks of Siemens AG. This project is not affiliated with or endorsed by Siemens.
- The MCP server dependency is [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP), with its own license and requirements.
- API keys, TIA projects and Siemens binaries are not included in this repository.

Repository: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
