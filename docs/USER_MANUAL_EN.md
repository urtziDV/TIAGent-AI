# User Manual — TIAgent AI

**Version 0.18.1** · TIA Portal V19/V20/V21 · WinForms Add-In + local Node.js gateway

[README](../README_EN.md) · [Manual de usuario (ES)](MANUAL_USUARIO_ES.md) · [Changelog](../CHANGELOG.md)

> TIAgent AI is an independent project. TIA Portal, SIMATIC and S7 are trademarks of Siemens AG; this project is not affiliated with or endorsed by Siemens.

## 1. What it does

TIAgent AI adds **TIAgent AI** to the project tree context menu in TIA Portal. Selecting **Abrir TIAgent AI...** opens a chat window on its own thread. From there you can:

- inspect the open project: tree, devices, blocks, tags, UDTs, logic and cross-references;
- create or modify SCL/LAD/DB blocks, tags, UDTs and external SCL files;
- compile and diagnose;
- save the project;
- work with **DeepSeek, Claude, OpenAI or Gemini**, switching provider and model.

The agent is **read-only by default**. The mode selector lets you choose **Read-only**, **Permission with confirmation** (approve each write in a dialog) or **Full access** (apply changes without asking, with checkpoint and undo).

<p align="center"><img src="screenshots/tia-chat.png" alt="TIAgent AI chat window" width="760"></p>

*The Add-In window with TIA Portal V21 connected and the project name masked.*

## 2. Requirements

- **TIA Portal V19, V20 or V21** with a **project open** in project view.
- Windows 10/11.
- **Node.js 18+** (tested with 25.8.1). The gateway does not need `npm install`.
- **TIA Portal Openness MCP** with the runtime matching your TIA version (`TiaMcpServer.exe`), for example from [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). It is not included in this repository.
- An API key for the provider you intend to use (DeepSeek, Anthropic, OpenAI or Google) or its environment variable, or a local Ollama/LM Studio server with a model loaded.
- For the `.exe` installer: Node.js 18+ and the TIA Portal Openness MCP runtime for your version already installed; the wizard detects them but does not bundle them. The V20 package is not included either (it requires its SDK).
- Only if you build the Add-In: the TIA Portal version installed with its Add-In SDK:
  - V19: `Portal V19\PublicAPI\V19.AddIn` (monolithic API).
  - V20: `Portal V20\PublicAPI\V20.AddIn`.
  - V21: `Portal V21\PublicAPI\V21\net48`.

### 2.1. Version compatibility status

| Version | Package | Menu icon | State |
|---|---|---|---|
| V19 | `addin\dist\v19\TIAgentAI.AddIn.addin` | No | Compiled/published with the V19 SDK; window validated. |
| V20 | Built with `build.ps1 -TiaVersion 20` | Yes | Prepared; requires TIA V20 + SDK, no prebuilt package. |
| V21 | `addin\dist\v21\TIAgentAI.AddIn.addin` | Yes | Compiled/published; window and gateway tested with real TIA V21. |

The upstream MCP project ships V19 and V21 runtimes; the V20 runtime is built from its sources on a machine with TIA V20.

## 3. Installation

### 3.1. .exe installer (recommended)

Download `installer\dist\TIAgentAI-Setup-0.18.1.exe` and double-click it. No commands or file copying are needed. The wizard interface is in Spanish. The wizard:

1. Detects installed TIA Portal versions (V19/V20/V21).
2. Installs the Add-In into the UserAddIns folders for the detected V19/V21 versions and copies the gateway.
3. Detects Node.js 18+ and the TIA Portal Openness MCP folder. If not found, it warns on the MCP page and offers to open the [latest release of the repository](https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest); you can also point to the folder or continue without configuring it.
4. Updates `config.json` while preserving keys and providers, and registers an uninstall entry.

<p align="center"><img src="screenshots/tia-installer.png" alt="Installation wizard" width="560"></p>

*Installation wizard; the path is masked.*

<p align="center"><img src="screenshots/tia-installer-warning.png" alt="Warning when the MCP is not detected" width="360"></p>

<p align="center"><em>If the MCP is not detected, the wizard warns and offers to open the latest release; the page keeps the direct link.</em></p>

**It does not include Node.js or the MCP runtime**: they are external prerequisites detected by the wizard. The V20 package is not included either (it requires its SDK). The `.exe` is unsigned; Windows SmartScreen may ask for confirmation (“More info” → “Run anyway”).

### 3.2. Installation with PowerShell

From a PowerShell terminal in the repository folder:

```powershell
.\install.ps1 -TiaMcpRoot "C:\path\to\TIA_Portal_Openness_MCP"
```

The script:

1. Detects installed TIA Portal versions and, for each one with its SDK, builds/publishes the Add-In and copies it to `%APPDATA%\Siemens\Automation\Portal V<version>\UserAddIns\TIAgentAI.AddIn.addin`.
2. Copies the gateway to `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Creates or updates `%APPDATA%\TIAgentAI\config.json`, preserving existing keys.
4. Fills `tiaMcpVersions["19"|"20"|"21"]` with the runtimes found under `runtime\v19`, `runtime\v20`, `runtime\v21`.
5. Adds `portsByTiaVersion`, `tiaVersion` and the default providers (including OpenAI).

The Add-In is compiled with the .NET Framework `csc.exe` and the Siemens Publisher. The build uses a local path (`%LOCALAPPDATA%\TIAgentAI\addin-build\v<version>`) because the Publisher cannot load assemblies from network/Internet-zone locations.

If TIA V20 is not installed, the script omits its package. To add it later, install TIA V20 and its SDK, build the MCP V20 runtime and run the script again.

The legacy `-TiaMcpExe "C:\...\runtime\v21\TiaMcpServer.exe"` parameter still configures one version. `-TiaMcpRoot` is recommended.

If TIA Portal was open, **close it before installing or updating the Add-In**.

### 3.3. Manual installation

1. Copy the package for your version:
   ```text
   addin\dist\v21\TIAgentAI.AddIn.addin  ->  %APPDATA%\Siemens\Automation\Portal V21\UserAddIns
   addin\dist\v19\TIAgentAI.AddIn.addin  ->  %APPDATA%\Siemens\Automation\Portal V19\UserAddIns
   ```
   For V20, generate the package first with `.\build.ps1 -TiaVersion 20`.
2. Copy the `gateway\` folder to `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Configure the MCP engine for your version:
   ```powershell
   cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
   node scripts\install-config.js "C:\path\to\TIA_Portal_Openness_MCP"
   ```
   Alternatively, edit `tiaMcpVersions` in `%APPDATA%\TIAgentAI\config.json`; example in [../gateway/config.example.json](../gateway/config.example.json).

### 3.4. Activating the Add-In in TIA Portal

1. Close TIA Portal completely and open it again.
2. **Open the project first** and switch to project view.
3. Open the **Add-Ins → User Add-Ins** card.
4. If `TIAgentAI.AddIn.addin` is inactive, enable it (green check). Restart TIA if it asks.
5. TIA shows a trust warning because the Add-In is unsigned; install it only from a source you control.

| Add-Ins card | Context menu |
|---|---|
| <img src="screenshots/tia-addins-card.png" alt="Add-Ins card" width="260"> | <img src="screenshots/tia-menu.png" alt="Context menu" width="230"> |

On V19 the context menu entry has no icon (the icon API exists from V20). The icon is still shown in the Add-In window.

## 4. First use

1. With the project open, right-click the **project tree** (for example, the root node).
2. Select **TIAgent AI** and then **Abrir TIAgent AI...**.
3. The window opens on its own thread; it may take a few seconds to connect to TIA and the gateway.
4. The header shows:
   - **Proveedor** and **Modelo**;
   - **Nuevo chat** and **Configurar claves**;
   - the **access mode** selector (Read-only / Permission with confirmation / Full access);
   - the **TIA conectado · project name** status and the session status;
- the **Undo last change** (write mode required), **Audit**, **Document**, **Templates**, **Git**, **Registro** buttons and the **Más** menu.
5. If the provider has no key, click **Configurar claves** and add one.
6. Type the request and click **Enviar** or press `Enter` (`Shift+Enter` inserts a new line; `Ctrl+Enter` also sends).

### 4.1. Configuring provider and key

In **Configurar claves**:

- **Proveedor**: DeepSeek, Claude, OpenAI, Gemini, Ollama or LM Studio.
- **Clave API**: stored encrypted with DPAPI in the gateway (except for local providers). The field is masked; leave it empty to keep the current key.
- **Borrar la clave guardada**: removes that provider’s key.
- **Base URL**: OpenAI-compatible endpoint. It normally does not need changing.
- **Modelos**: comma-separated list; used for the model drop-down.
- **Modelo por defecto**: selected when the window opens.

On Windows the key is encrypted with the current user's DPAPI when saved to `%APPDATA%\TIAgentAI\config.json`. If the file is copied to another user or machine it cannot be decrypted; re-enter the key. Environment variables remain an alternative for shared machines:

```powershell
setx DEEPSEEK_API_KEY  "sk-..."
setx ANTHROPIC_API_KEY "sk-ant-..."
setx OPENAI_API_KEY    "sk-..."
setx GEMINI_API_KEY    "AIza..."
```

The gateway checks `apiKey` in the config and, if absent, the variable in `apiKeyEnv` (`DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `OPENAI_API_KEY`, `GEMINI_API_KEY`).

OpenAI is predefined with `https://api.openai.com/v1` and models `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` and `gpt-4o-mini`. Reasoning models that require `max_completion_tokens` are not supported by the current configuration, which sends `max_tokens`; use the GPT-4.1/4o family or adapt the gateway.

<p align="center"><img src="screenshots/tia-settings.png" alt="Provider settings" width="430"></p>

*Provider settings; in the screenshot, DeepSeek is selected and the key is stored (the field does not show it).*

### 4.2. Access modes

- The **access mode** selector is in the top bar. The Add-In starts in **Read-only** mode.
- **Read-only**: the agent receives no write tools; any attempt to modify the project is rejected.
- **Permission with confirmation**: write tools ask for approval before running. The dialog shows the **tool** and its **arguments** in two tabs: **Arguments** and **Preview** (dry-run or diff). You can **Permitir**, **Denegar** or check **Recordar esta herramienta durante esta conversación**. Compile and save need no extra approval.
- **Full access**: the agent applies changes without asking for confirmation. Every write still creates an automatic **checkpoint**, and **Undo last change** remains available. Enable it only if you trust the task; the selector turns amber and its tooltip warns you.
- The mode is kept in the gateway session and the Add-In posts it to `/api/mode`. It is not stored in `config.json`; after restarting the gateway it returns to **Read-only**.
- Tools such as `PlcBuildAndImport`, `ImportBlock`, `WritePlcSclSourceFile` or `SaveProject` are blocked in Read-only and run according to the mode in the other two.
- Read tools run without asking in all three modes.
- PLC download/online, delete, project open/close/create, hardware, HMI writing and release tools are excluded. HMI reading is available.


<p align="center"><img src="screenshots/tia-mode.png" alt="Access mode selector" width="560"></p>

<p align="center"><em>Mode selector: three permission levels; Full access keeps checkpoints and undo.</em></p>

<p align="center"><img src="screenshots/tia-approval.png" alt="Write approval dialog" width="480"></p>

*Approval dialog with Argument and Preview tabs. The arguments in the screenshot are sample data.*

### 4.3. Chat and session

- **Nuevo chat** clears the conversation and the gateway history; it does not change the project.
- **↻** reloads the configuration and TIA status.
- **Listo.** means the request has finished.
- The transcript uses coloured text: requests, `TIAgent AI` headers, tool calls and errors. Streamed text is flushed in batches to keep scrolling stable.
- If you close the window during a request, the gateway cancels the connection. Reopening the Add-In creates a new window; the gateway history remains until you press **Nuevo chat**.

<p align="center"><img src="gifs/tia-streaming.gif" alt="TIAgent AI streaming demo" width="600"></p>

*Animated demo with sample text: batched flushing keeps auto-scroll stable without moving the input box. TIA status is real; no model was called and no project was modified.*

### 4.4. Safe changes and audit

**Checkpoint and rollback**

- Before every approved write, the gateway creates a checkpoint under `%LOCALAPPDATA%\TIAgentAI\checkpoints\<id>`.
- It saves the blocks as XML, the types and the tag tables; on TIA V20+ it also saves readable `.s7dcl` text. If the project is saved, it also creates a full `.zap` archive.
- The **Preview** tab of the approval dialog shows a `dryRun` simulation when the tool supports it, and the file diff for `WritePlcSclSourceFile`. For other tools it shows the plan and the diff is shown after applying.
- After the change, the full diff is not shown by default: the activity is summarised in the chat. If needed, enable **Más > Show technical details**. The **Undo last change** button restores the previous state; it requires write mode. The last 20 checkpoints are kept.
- Rollback restores blocks, types, tables and tags, and removes new objects created by the agent. Limitations: it does not support projects with **software units**; it does not restore TIA external sources (those tools are not exposed); newly created empty folders may remain. The `.zap` can be used for a full manual recovery.
- Automatic rollback is skipped if the complete checkpoint could not be created; the agent reports it and does not apply the change.

**Audit**

- The **Audit** button runs a read-only analysis and prints the report in the chat.
- It checks duplicate addresses, tags without comments, empty tables, inconsistent blocks and, as a heuristic, tags or types that do not appear in the block text.
- It does not compile and does not replace a security review. Tag and type usage does not analyse HMI, runtime or external sources.

### 4.5. Context actions and documentation

**Context actions**

- In the TIA Portal project tree, right-click a block, UDT, tag or table and choose **TIAgent AI**.
- The submenu offers **Explicar selección con IA**, **Buscar usos de la selección**, **Documentar selección**, **Generar pruebas de la selección** and **Renombrar selección de forma segura...**.
- The chat window opens with the request already prepared and sends it automatically. Write actions still go through approvals and the checkpoint.
- Safe rename is only available for blocks, UDTs and tag tables. It asks for the new name and uses `RenamePlcObject` to update references. The tool does not support renaming individual tags or devices through automatic rollback.
- Read-only actions (explain, find usages and document) work in read-only mode.

**Documentation**

- The **Documentar** button in the header opens a Save dialog for Markdown (`.md`), HTML (`.html`) or Excel (`.xlsx`).
- It includes a summary, blocks, I/O list, tag tables and tags, UDTs with their fields, textual references between blocks and an appendix with the exported code. The Excel workbook is split into sheets (Resumen, Bloques, Entradas, Salidas, Etiquetas, UDTs, Campos UDT, Llamadas, Avisos and Código).
- Generation is read-only and does not modify the project. Block references are detected by text search, so they are approximate and do not replace TIA Portal cross-references or a human review.
- HMI screens, tags, connections and alarms are included from version 0.9.0 when the project has HMI software.

### 4.6. Template library

- The **Plantillas** button in the header is available in write mode and opens a dialog with six FBs: motor start, two-coil valve, simple discrete PID, alarm with acknowledge/reset, 4-step state machine and mode manager.
- Choose the template and PLC; set the block name and number (0 = next free) and, for the PID, Kp, Ki, Kd and sample time.
- Click **Previsualizar y aplicar…**. An SCL preview and a `.s7dcl` document are generated; the approval dialog shows the block and the preview. On **Permitir**, the block is imported at the root of program blocks, compiled and a checkpoint is saved.
- The result (checkpoint, diff and compile errors if any) is shown in the chat. **Deshacer último cambio** reverts the import.
- Blocks are never overwritten: the name and number must be free. The templates create new FBs, without an automatic instance DB. The PID is a simple discrete implementation without anti-windup; templates are starting points and must be reviewed.

<p align="center"><img src="screenshots/tia-templates.png" alt="Block template library" width="560"></p>

### 4.7. Git and traceability

- The **Git** button is available with TIA Portal connected and a project open; it does not need write mode because it does not modify the project.
- Choose the PLC, the repository folder (or a subfolder), the export subfolder (default `tia-export`) and **Preparar cambios (git add)**. If **Crear commit con el mensaje** is checked, the export is staged and committed; it never pushes.
- The export is saved under `<repo>/<subfolder>/<project>/<PLC>/` with `blocks/` (`.s7dcl`/`.s7res` on V20+ or XML on V19), `types/` (XML), `tagtables/` (XML) and `manifest.json`. The managed folder is replaced on every export so deleted blocks do not leave stale files.
- Only folders managed by TIAgent AI are replaced: if the target exists without a TIAgent AI `manifest.json`, it is refused to protect unrelated files.
- After exporting, the status, summary and diff against HEAD are shown, along with the `git add`/commit result. The commit uses a pathspec so it only includes the export folder; unrelated staged changes remain in the index.
- Git needs `user.name` and `user.email` configured to create commits. The repository root and branch are resolved with `git`. No `.zap` archive is stored; the history is textual and reconstructable with Git.
- The comparison is the current export against HEAD; older commits are inspected with the normal Git tools.

### 4.8. Read-only HMI and documentation

- With a WinCC Unified or Basic HMI in the project, **Document** includes an HMI section with a summary, screens and items, HMI tags with their binding, connections and discrete alarms. XLSX adds `HMI Pantallas`, `HMI Tags`, `HMI Alarmas` and `HMI Conexiones` sheets.
- The agent can inspect HMI in read-only mode (screens, tags, connections and alarms) to explain or audit the HMI program. No HMI write tools are exposed to the agent.
- Discrete alarms are read for WinCC Unified. A read can return partial warnings (for example, one inaccessible property); the document shows the available fields.
- **Limit:** HMI writing (creating screens, alarms or bindings) is not exposed yet because the MCP does not offer an automatic, complete restore of every HMI object; a write that cannot be undone is not enabled.
- PLCSIM V21 is still pending installation in the validation environment; roadmap item 7 is not closed.

### 4.9. Local models, keys and audit trail

- **Configurar claves** lists **Ollama (local)** and **LM Studio (local)**. They need no API key; the key field is disabled.
  - Ollama: `http://127.0.0.1:11434/v1`.
  - LM Studio: `http://127.0.0.1:1234/v1`.
- The local server must be running and the model loaded. Change **Models** and **Default model** to the exact name shown by the server (for example, `qwen2.5-coder:7b` or the model loaded in LM Studio). TIAgent AI does not install or download models.
- API keys for remote providers are encrypted with DPAPI (Windows, current user) when saved in `config.json`. The file does not contain the key in clear text. If it is copied to another user/machine, re-enter it.
- **Registro** shows the latest entries from `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`: call start, approvals (allowed/denied), result and checkpoint. Arguments are summarized and keys are masked. The log is local and is not uploaded to any server.
- The log includes read-only and write tools; use it to review what the agent did and what the user approved.
- HMI writing is still pending; local project context is described in 4.11.

### 4.10. History and usage improvements

- **Persistent history**: the gateway stores the conversation per project in `%APPDATA%\TIAgentAI\chats\<project>.json`, and the Add-In shows it when the window opens as “Historial anterior”. The agent keeps context after reopening or restarting the gateway. **Nuevo chat** clears the current project's history.
- **Más**:
  - **Exportar conversación…** (Ctrl+E): saves the transcript as Markdown.
  - **Buscar en la conversación…** (Ctrl+F) and **F3**: find the next match, case-insensitive.
  - **Plantillas de prompt**: inserts example prompts into the input box.
  - **Atajos de teclado**: shows the shortcut list.
- Shortcuts: Enter sends, Shift+Enter inserts a new line, Ctrl+Enter also sends, Ctrl+N starts a new chat, Ctrl+L focuses the input, Ctrl+E exports and Ctrl+F/F3 search.
- When the gateway finishes a response and the window is not focused, the taskbar flashes (task notification).
- History is local and contains the conversation and tool context; it is not uploaded to any server. Export it to Markdown before sharing.
- The English UI is available (4.12); browsing multiple saved chats is still pending.

### 4.11. Local indexed context

- **Document** in Markdown also stores a local documentation index at `%APPDATA%\TIAgentAI\context\<project>.json`. **Más > Indexar contexto del proyecto** does the same directly.
- The agent can use the read-only `SearchProjectContext` tool: it searches by words (case- and accent-insensitive) and returns snippets with their section. It needs no approval and creates no checkpoint.
- The index is local and is not sent to any server. It is keyword search, not a semantic/embedding index or a vector database.
- If there is no index, the agent asks to index the documentation. Re-index after significant changes; indexing regenerates the documentation.
- It can find blocks, exported code, tags, UDTs, HMI and sections of the generated documentation.

### 4.12. English UI

- In the **Más** menu click **Cambiar interfaz a inglés**; it becomes **Switch interface to Spanish** and the preference is stored in `%APPDATA%\TIAgentAI\ui-language.txt`. Click it again to switch back to Spanish.
- The chat window, **Más** menu, Settings, Templates, Git, Approvals, Prompts and main messages are translated. The TIA Portal context menu updates after restarting TIA.
- Reports generated by the gateway (audit, documentation, Git) and agent responses may remain in Spanish; the translation covers the Add-In UI.
- To force the language in tests: `TIAGENT_AI_UI_LANG=en` (or `es`) environment variable.

### 4.13. Modernized UI

- The window uses a Fluent-style shell: dark sidebar with navigation, topbar provider/model selectors and status chips, chat card, rounded composer and a centered welcome.
- The welcome offers **Summarize project**, **Audit** and **Document**: they fill the text box; they do not send by themselves or change write mode.
- Buttons have hover, focus and disabled states; Enter to send (Shift+Enter new line; Ctrl+Enter also), shortcuts, approvals and the other functions are preserved.
- The language switch remains in **Más**; the TIA context menu updates after restart and gateway reports may remain in Spanish.

### 4.14. Markdown answers

- The assistant text is rendered in the window: headings, **bold**, *italic*, lists, aligned tables, code, quotes, links and checkboxes.
- It updates while streaming; there is no need to wait for the answer to finish. Loaded history is rendered too.
- User messages are shown as plain text. **Export conversation** still writes the transcript text block.
- A small built-in WinForms component renders the text, with no external dependencies; tables use native tab stops.

<p align="center"><img src="screenshots/tia-markdown.png" alt="Assistant answer with rendered Markdown" width="560"></p>

<p align="center"><em>The assistant with Markdown: heading, lists, bold text, code and table.</em></p>

### 4.15. Voice dictation

- The **microphone** button sits between the input box and **Enviar**.
- Press the microphone to start: the button turns blue with a stop icon and the status shows “Listening…”. Speak normally; every recognised phrase is appended to the input box.
- Press the microphone again to stop dictation. Text is not sent automatically: review it and press **Enter** or **Enviar**; `Shift+Enter` inserts a line.
- Dictation stops when you send, start a new chat, change the interface language or run another assistant operation.
- It uses **Windows** desktop speech recognition and the interface language (es-ES or en-US; another available recognizer is used if that one is missing). It does not use the gateway, the chat model or external voice services.
- It needs a microphone and a Windows speech language pack. If either is missing, TIAgent AI shows a notice; check **Settings > Time & language > Speech**.
- Technical names may be recognised imperfectly. The text stays in the input box for correction before sending.
- Audio is processed locally by Windows and is not sent to the model provider. Only the text you send reaches the gateway and the model.

### 4.16. Assistant activity and technical details

- Each tool appears as a readable activity line. While it runs you will see, for example, “Reading block FB_Control_Zona…”; when it finishes, the same line becomes “✓ Block FB_Control_Zona read.”
- The chat does not show JSON arguments, raw results, internal tool names or data dumps. The top status indicates the current action.
- Applied changes are summarised in the activity; the full diff is not shown by default.
- **Más > Show technical details** enables technical lines, JSON and diffs for the following messages in the session. It is off by default; the toggle does not modify the project.
- The permanent audit trail remains available under **Registro**.
- The agent is instructed to explain in one or two sentences what it is about to check or change, summarise the result afterwards and not reproduce raw tool output.
- The activity shown in the chat is a user summary; the agent still receives the complete technical results to reason and correct errors.

<p align="center"><img src="screenshots/tia-activity.png" alt="Readable assistant activity" width="560"></p>

<p align="center"><em>Clean activity example: technical JSON is not shown in the chat.</em></p>

## 5. Configuration and paths

| Item | Path |
|---|---|
| Installed Add-In | `%APPDATA%\Siemens\Automation\Portal V<version>\UserAddIns\TIAgentAI.AddIn.addin` |
| Installed gateway | `%LOCALAPPDATA%\TIAgentAI\gateway` |
| Gateway configuration | `%APPDATA%\TIAgentAI\config.json` |
| Logs | `%LOCALAPPDATA%\TIAgentAI\logs` (`addin.log`, `gateway.log`, `gateway.err.log`, `tia-mcp.log`) |
| Checkpoints | `%LOCALAPPDATA%\TIAgentAI\checkpoints` (last 20) |
| Repository packages | `addin\dist\v19\...`, `addin\dist\v21\...` (V20 is built) |

The gateway binds to `127.0.0.1` only. Default ports:

| TIA Portal | Port |
|---|---|
| V21 | 47821 |
| V19 | 47831 |
| V20 | 47832 |

The Add-In built for a version starts its gateway on the matching port and passes its version. This allows V19 and V21 instances to coexist; keys and providers are shared in the same `config.json`.

### 5.1. TIA Portal Openness MCP engines

The gateway uses `tiaMcpVersions`:

```json
"tiaVersion": "21",
"portsByTiaVersion": { "19": 47831, "20": 47832, "21": 47821 },
"tiaMcpVersions": {
  "19": {
    "exe": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v19\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "19", "--profile", "full", "--allow-write"],
    "cwd": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v19"
  },
  "20": {
    "exe": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v20\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "20", "--profile", "full", "--allow-write"],
    "cwd": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v20"
  },
  "21": {
    "exe": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v21\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "21", "--profile", "full", "--allow-write"],
    "cwd": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v21"
  }
}
```

`tiaMcp` is the legacy V21-compatible object. At startup, the gateway selects the entry for the active version (`TIAGENT_AI_TIA_VERSION` from the Add-In; otherwise `tiaVersion`).

To refill the paths:

```powershell
.\install.ps1 -SkipBuild -TiaMcpRoot "C:\path\to\TIA_Portal_Openness_MCP"
```

or:

```powershell
cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
node scripts\install-config.js "C:\path\to\TIA_Portal_Openness_MCP"
```

### 5.2. Providers and models

The list and endpoints are editable in `config.json` or from the window. The default model IDs are examples; if a provider renames them, enter the current identifier.

Endpoints:

- DeepSeek: `https://api.deepseek.com`
- Claude/Anthropic: `https://api.anthropic.com/v1` (OpenAI-compatible layer)
- OpenAI: `https://api.openai.com/v1`
- Gemini: `https://generativelanguage.googleapis.com/v1beta/openai`

## 6. Security and privacy

- **Add-In ↔ gateway** traffic is local (`127.0.0.1`), with no TLS or authentication. This is a single-user desktop tool.
- The gateway starts the TIA Portal Openness MCP server with `--allow-write`; the **gateway policy** filters the tools exposed to the model, and approvals protect writes.
- API keys are not included in the repository. On Windows they are encrypted with the current user's DPAPI in `config.json`; if the file is copied to another user/machine it cannot be decrypted.
- Requests and tool results are sent to the selected model provider. Review what information is acceptable to send. With Ollama or LM Studio the model runs on your local endpoint.
- The audit trail is local (`%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`) and may contain project names, tools and summaries of arguments/results; review it before sharing.
- The window runs on its own STA thread inside the TIA Add-In process; it does not block the main TIA UI.
- The Add-In is unsigned. The Add-Ins card shows “Unsigned” and TIA asks for trust.
- PLC download/online, delete, project open/close/create, hardware, HMI writing and release tools are excluded. HMI reading is available.

## 7. Troubleshooting

### The TIAgent AI menu is missing

- Check that the Add-In is **active** (green check) in the **Add-Ins → User Add-Ins** card.
- Verify that you installed the package for **your TIA version**: `Portal V<version>\UserAddIns`.
- Close and reopen TIA; after copying the package, the card may need a restart.
- Make sure you are in the **project tree**, not the Start page.

### The window does not connect to TIA

- **Open the project before using the Add-In.** From the Start page, the MCP may have no project or may create an empty `Project1`. If that happens, close it without saving and open your working project first.
- Check that the runtime for your version exists in `tiaMcpVersions["<version>"]` and that `TiaMcpServer.exe` exists.
- Inspect `%LOCALAPPDATA%\TIAgentAI\logs\gateway.log` and `tia-mcp.log`; the gateway logs the active version and selected engine.
- Test the TIA MCP server separately if available.

### The gateway does not start, or the Add-In connects to the wrong gateway

- Check Node.js:
  ```powershell
  & "C:\Program Files\nodejs\node.exe" --version
  ```
- The window shows “Gateway no disponible” if it cannot find `node.exe` or `%LOCALAPPDATA%\TIAgentAI\gateway\server.js`.
- Check that the port for your version is free: 47821 (V21), 47831 (V19), 47832 (V20). Ports are changed in `portsByTiaVersion`.
- Inspect `addin.log` and `gateway.err.log`.

### The window is blank or says “No responde”

- Use version **0.9.0** or newer. The window runs on its own STA thread through `Application.Run`; earlier versions could hang on TIA’s command thread.
- After updating the Add-In, close TIA completely and open it again.
- Inspect `addin.log`; it records window and gateway startup.

### API key or model errors

- Open **Configurar claves**; the status line shows whether a key exists.
- After changing provider, select a model from the list or enter the correct identifier.
- Check the provider error message in the transcript.
- For OpenAI, verify that the selected model accepts `max_tokens`; if it is a reasoning model that requires `max_completion_tokens`, use GPT-4.1/4o or adapt the gateway.

### Approvals

- If a write does not run, check whether an approval dialog is pending; **Denegar** leaves the tool unexecuted and the model receives the denial.
- In **Read-only** mode writes are rejected directly; switch to **Permission with confirmation** or **Full access**.
- **Recordar** is only offered in **Permission with confirmation** and affects the current gateway conversation; **Full access** shows no approval dialogs.

### Windows SmartScreen warns when opening the installer

- The `.exe` installer is unsigned. Windows SmartScreen may show “Windows protected your PC”; click **More info** and then **Run anyway**.
- If a corporate policy blocks unsigned executables, ask your administrator to sign the installer or allow its path.

### Publisher build fails

- The Siemens Publisher must load the DLL from a **local** path; `build.ps1` already uses `%LOCALAPPDATA%\TIAgentAI\addin-build\v<version>`.
- Verify the SDK for the version is installed:
  - V19: `Portal V19\PublicAPI\V19.AddIn`.
  - V20: `Portal V20\PublicAPI\V20.AddIn`.
  - V21: `Portal V21\PublicAPI\V21\net48`.
- For V19, compile only against the `V19.AddIn` SDK; also referencing `Siemens.Engineering.dll` duplicates `IEngineeringObject`.
- Do not run the Publisher directly from a network folder or an Internet-zone location.

### No V20 package

- This repository includes prebuilt V19 and V21 packages. V20 is generated on a machine with TIA Portal V20 and its SDK: `.\build.ps1 -TiaVersion 20 -Install`.
- The MCP V20 runtime must also exist; build it from `TIA_Portal_Openness_MCP` with TIA V20 installed.

## 8. Uninstallation

If you installed with the `.exe`, you can uninstall from **Settings → Apps → Installed apps → TIAgent AI**. The Add-In, gateway and documentation are removed, but `config.json` (keys and providers) is kept.

Manual equivalent:

1. Close TIA Portal.
2. Delete the package for each installed version:
   ```text
   %APPDATA%\Siemens\Automation\Portal V19\UserAddIns\TIAgentAI.AddIn.addin
   %APPDATA%\Siemens\Automation\Portal V20\UserAddIns\TIAgentAI.AddIn.addin
   %APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin
   ```
3. To keep keys and configuration, back up `%APPDATA%\TIAgentAI\config.json`; to remove everything, delete `%APPDATA%\TIAgentAI` and `%LOCALAPPDATA%\TIAgentAI` as well.
4. If the gateway is still running, close its Node process or call `POST http://127.0.0.1:<port>/api/shutdown` before deleting the folder. The port is 47821, 47831 or 47832 depending on the version.

## 9. Development and build

```powershell
# Build and publish the Add-In without installing
cd addin
.\build.ps1 -TiaVersion 21
.\build.ps1 -TiaVersion 19

# Build, publish and install into UserAddIns
.\build.ps1 -TiaVersion 21 -Install

# V20 on a machine with TIA V20 and its SDK
.\build.ps1 -TiaVersion 20

# Installer .exe (requires Inno Setup 6.7+)
cd ..\installer
.\build-installer.ps1

# Gateway tests with mock LLM and real TIA
cd ..\test
.\run-integration.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

The repository includes the full Add-In and gateway sources, icon, V19/V20/V21 manifests, V19/V21 packages, manuals, screenshots and the installer. Building the installer requires Inno Setup 6.7 or newer. The integration test requires TIA Portal open with a project.

## 10. License

MIT. See [../LICENSE](../LICENSE). TIA Portal and SIMATIC are trademarks of Siemens AG; this project is not related to Siemens. The [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP) dependency is distributed separately.

Repository: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
