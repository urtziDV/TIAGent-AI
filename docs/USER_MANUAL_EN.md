# User Manual — TIAgent AI

**Version 0.3.0** · TIA Portal V21 · WinForms Add-In + local Node.js gateway

[README](../README_EN.md) · [Manual en español](MANUAL_USUARIO_ES.md) · [Changelog](../CHANGELOG.md)

> TIAgent AI is an independent project. TIA Portal, SIMATIC and S7 are trademarks of Siemens AG. This project is not affiliated with or endorsed by Siemens.

## 1. What it does

TIAgent AI adds **TIAgent AI** to the TIA Portal project tree context menu. Selecting **Abrir TIAgent AI...** opens a chat window on its own thread. From there you can:

- inspect the open project: tree, devices, blocks, tags, UDTs, sources, logic, cross-references;
- generate or modify SCL/LAD/DB blocks, tags, UDTs and external sources;
- compile and diagnose;
- save the project;
- use DeepSeek, Claude or Gemini, switching provider and model.

Read-only mode is the default. To let the agent write, enable “Permitir cambios en el proyecto (con confirmación)” (Allow changes in the project) and approve each write tool in the approval dialog.

<p align="center"><img src="screenshots/tia-chat.png" alt="TIAgent AI window" width="760"></p>

*The Add-In window. The project name is masked in this screenshot.*

## 2. Requirements

- **TIA Portal V21** open with a **project** in project view.
- Windows 10/11.
- **Node.js 18+** (tested with 25.8.1). The gateway has no `npm install` step.
- **TIA Portal Openness MCP** server (`TiaMcpServer.exe`): external dependency, e.g. [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). It is not included here.
- An API key for the provider you intend to use (DeepSeek, Anthropic or Google), or the equivalent environment variable.
- Only if you build the Add-In: TIA Portal V21 with its Public API (`...\Portal V21\PublicAPI\V21\net48`).

## 3. Installation

### 3.1. Automated install

From a PowerShell terminal in the repository folder:

```powershell
.\install.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

The script:

1. Builds/publishes the Add-In and copies `TIAgentAI.AddIn.addin` to `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns`.
2. Copies the gateway to `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Creates `%APPDATA%\TIAgentAI\config.json` if it does not exist.
4. Writes the MCP server path to `tiaMcp.exe` and its folder to `tiaMcp.cwd`.
5. Removes the old test package `TiaAgente.AddIn.addin`, if present.

The Add-In is built with .NET Framework `csc.exe` and the Siemens Publisher. `build.ps1` stages the assembly under `%LOCALAPPDATA%\TIAgentAI\addin-build` because the Siemens Publisher does not load assemblies from network/Internet-zone locations.

If TIA Portal is open, **close it before installing or updating the Add-In**.

### 3.2. Manual install

1. Copy `addin\TIAgentAI.AddIn.addin` to:
   ```text
   %APPDATA%\Siemens\Automation\Portal V21\UserAddIns
   ```
2. Copy `gateway\` to `%LOCALAPPDATA%\TIAgentAI\gateway` and create the configuration once:
   ```powershell
   cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
   node -e "const c=require('./lib/config'); console.log(c.loadConfig().tiaMcp)"
   ```
3. Edit `%APPDATA%\TIAgentAI\config.json` and fill `tiaMcp.exe` and `tiaMcp.cwd`. Example: [../gateway/config.example.json](../gateway/config.example.json).

### 3.3. Activating the Add-In in TIA Portal

1. Close TIA Portal completely and open it again.
2. **Open the project first** and enter project view.
3. Open the **Add-Ins → User Add-Ins** task card.
4. If `TIAgentAI.AddIn.addin` is inactive, activate it (green check). Restart TIA if requested.
5. TIA shows a trust warning because the Add-In is unsigned. This is expected for this version; install it only from a source you control.

| Add-Ins card | Context menu |
|---|---|
| <img src="screenshots/tia-addins-card.png" alt="Add-Ins card" width="260"> | <img src="screenshots/tia-menu.png" alt="Context menu" width="230"> |

The username in the card path has been masked in the screenshot.

## 4. First use

1. With the project open, right-click the **project tree** (for example the root node).
2. Choose **TIAgent AI** and then **Abrir TIAgent AI...**.
3. The window opens on its own thread; it may take a few seconds to connect to TIA and the gateway.
4. The header shows:
   - **Proveedor** and **Modelo** (provider and model);
   - **Nuevo chat** (new chat) and **Configurar claves** (configure keys);
   - **Permitir cambios en el proyecto (con confirmación)** (allow changes);
   - **TIA conectado · project name** and the session status.
5. If the provider has no key, click **Configurar claves** and add it.
6. Type the request and click **Enviar** (or `Ctrl+Enter`).

<p align="center"><img src="screenshots/tia-chat.png" alt="TIAgent AI window" width="760"></p>

### 4.1. Configuring provider and key

In **Configurar claves**:

- **Proveedor**: DeepSeek, Claude or Gemini.
- **Clave API**: stored by the gateway. The field is masked; leave it empty to keep the current key.
- **Borrar la clave guardada**: deletes the key for that provider.
- **Base URL**: OpenAI-compatible endpoint; normally leave it unchanged.
- **Modelos**: comma-separated list used for the model selector.
- **Modelo por defecto**: selected when the window opens.

The key is stored in `%APPDATA%\TIAgentAI\config.json` in plain text if entered from the UI. On shared machines prefer environment variables:

```powershell
setx DEEPSEEK_API_KEY "sk-..."
setx ANTHROPIC_API_KEY  "sk-ant-..."
setx GEMINI_API_KEY     "AIza..."
```

The gateway checks `apiKey` in the config first and otherwise uses the environment variable in `apiKeyEnv` (`DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`).

### 4.2. Read-only and write mode

- The Add-In opens in **read-only** mode.
- Enable **Permitir cambios en el proyecto (con confirmación)** to allow writes. The state lives in the gateway session; the Add-In sends the change to `/api/mode`.
- Tools such as `PlcBuildAndImport`, `ImportBlock`, `WritePlcSclSourceFile` or `SaveProject` ask for approval or are blocked depending on the mode and the gateway policy.
- The approval dialog shows the **tool** and its **arguments**. You can **Permitir** (allow), **Denegar** (deny), or check **Recordar esta herramienta durante esta conversación**.
- Read tools run without asking.
- PLC download/online, delete, project open/close/create, hardware, HMI and release tools are not available.

### 4.3. Chat and session

- **Nuevo chat** clears the UI and the gateway conversation; it does not change the project.
- **↻** re-reads the configuration and TIA status.
- **Listo.** means the request has finished.
- The transcript is colour-coded: user requests, `TIAgent AI` headers, tool calls and errors.
- If you close the window during a request, the gateway cancels the connection. Reopening creates a new window; the gateway history remains until you click **Nuevo chat**.

## 5. Configuration and paths

| Item | Path |
|---|---|
| Installed Add-In | `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin` |
| Installed gateway | `%LOCALAPPDATA%\TIAgentAI\gateway` |
| Gateway configuration | `%APPDATA%\TIAgentAI\config.json` |
| Logs | `%LOCALAPPDATA%\TIAgentAI\logs` (`addin.log`, `gateway.log`, `gateway.err.log`, `tia-mcp.log`) |
| Repository package | `addin\TIAgentAI.AddIn.addin` |

The gateway listens on **127.0.0.1:47821** (configurable in `port`). Do not expose it to the network.

### 5.1. TIA Portal Openness MCP path

Edit `tiaMcp` in `%APPDATA%\TIAgentAI\config.json`:

```json
"tiaMcp": {
  "exe": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v21\\TiaMcpServer.exe",
  "args": ["--tia-major-version", "21", "--profile", "full", "--allow-write"],
  "cwd": "C:\\path\\to\\TIA_Portal_Openness_MCP\\runtime\\v21"
}
```

Or run:

```powershell
.\install.ps1 -SkipBuild -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

When creating the config you can also set `TIAGENT_AI_TIA_MCP`; if the config already contains an empty `tiaMcp.exe`, update it explicitly.

### 5.2. Providers and models

The provider list and endpoints are editable in `config.json` or from the window. The default model names are examples; if your provider renames a model, enter the current identifier.

Endpoints used:

- DeepSeek: `https://api.deepseek.com`
- Claude/Anthropic: `https://api.anthropic.com/v1` (OpenAI-compatible layer)
- Gemini: `https://generativelanguage.googleapis.com/v1beta/openai`

## 6. Security and privacy

- Traffic **Add-In ↔ gateway** is local (`127.0.0.1`), without TLS or authentication. This is a single-user desktop tool.
- The gateway starts TIA Portal Openness MCP with `--allow-write`; the **gateway policy** filters the tools offered to the model and approvals protect writes.
- API keys are not in this repository; if stored in `config.json`, protect that file and do not share it.
- Prompts and tool results are sent to the selected model provider. Review what information is acceptable to send.
- The window runs on its own STA thread inside TIA’s Add-In process; it does not block TIA’s main UI.
- The Add-In is unsigned. The Add-Ins card shows “Unsigned” and TIA asks for trust.

## 7. Troubleshooting

### The TIAgent AI menu is missing

- Check that the Add-In is **active** (green check) in **Add-Ins → User Add-Ins**.
- Close and reopen TIA; the card may need a restart after copying the package.
- Use the **project tree**, not the Start page.
- Verify the package was copied to the correct V21 `UserAddIns` folder.

### The window does not connect to TIA

- **Open the project before using the Add-In.** From the Start page the MCP may have no project or create an empty `Project1`. If that happens, close it without saving and open your project first.
- Check the `tiaMcp.exe` path and that the file exists.
- Inspect `%LOCALAPPDATA%\TIAgentAI\logs\gateway.log` and `tia-mcp.log`.
- Test the TIA MCP server separately if available.

### The gateway does not start

- Check Node.js:
  ```powershell
  & "C:\Program Files\nodejs\node.exe" --version
  ```
- The window shows “Gateway no disponible” if it cannot find `node.exe` or `%LOCALAPPDATA%\TIAgentAI\gateway\server.js`.
- Check that port 47821 is free. The port is changed in the config; there is no UI field for it.
- Inspect `addin.log` and `gateway.err.log`.

### The window is blank or says “No responde”

- Use version **0.3.0** or newer. The window runs on its own STA thread through `Application.Run`; earlier versions could hang on TIA’s command thread.
- After updating the Add-In, close TIA completely and open it again.
- Inspect `addin.log`; since 0.3.0 it records window and gateway startup.

### API key or model errors

- Open **Configurar claves**; the status line shows whether a key exists.
- After changing provider, select a model from the list or enter the correct identifier.
- Check the provider error message in the transcript.

### Approvals

- If a write does not run, check whether an approval dialog is pending; **Denegar** leaves the tool unexecuted and the model receives the denial.
- In read-only mode writes are rejected directly; enable **Permitir cambios en el proyecto (con confirmación)**.
- **Recordar** only affects the current gateway conversation.

### Publisher build fails

- The Siemens Publisher must load the DLL from a **local** path; `build.ps1` already uses `%LOCALAPPDATA%\TIAgentAI\addin-build`.
- Verify TIA Portal V21 is installed and `PublicAPI\V21\net48` contains the Add-In assemblies.
- Do not run the Publisher directly from a network folder or an Internet-zone location.

## 8. Uninstallation

1. Close TIA Portal.
2. Delete `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin`.
3. Optionally delete `%LOCALAPPDATA%\TIAgentAI\gateway`.
4. To keep keys and configuration, back up `%APPDATA%\TIAgentAI\config.json`; to remove everything, delete `%APPDATA%\TIAgentAI` and `%LOCALAPPDATA%\TIAgentAI` as well.
5. If the gateway is still running, close its Node process or call `POST http://127.0.0.1:47821/api/shutdown` before deleting the folder.

## 9. Development and build

```powershell
# Build and publish the Add-In without installing
cd addin
.\build.ps1

# Build, publish and install
.\build.ps1 -Install

# Gateway tests with mock LLM and real TIA
cd ..\test
.\run-integration.ps1 -TiaMcpExe "C:\path\to\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

The repository includes the full Add-In and gateway sources, icon, manuals and screenshots. The integration test requires TIA Portal open with a project.

## 10. License

MIT. See [../LICENSE](../LICENSE). TIA Portal and SIMATIC are trademarks of Siemens AG; this project is not related to Siemens. The [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP) dependency is distributed separately.

Repository: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
