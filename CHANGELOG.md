# Changelog / Cambios

## 0.3.0 — 2026-12-31

### Español

- Add-In de TIA Portal V21 con ventana de chat WinForms integrada en el menú contextual del proyecto.
- Gateway local Node.js multi-proveedor (DeepSeek, Claude y Gemini) con streaming SSE.
- Modo solo lectura por defecto, aprobaciones para herramientas de escritura y modo "Permitir cambios".
- Ajustes de proveedor/clave desde la propia ventana del Add-In.
- Interfaz en español, tema claro y ventana en un hilo STA con su propio bucle de mensajes (corrige el bloqueo de la primera versión WinForms).
- Icono propio en la ventana y en la acción del menú contextual (API V20+).
- Ruta del servidor TIA Portal Openness MCP configurable mediante `config.json` o `TIAGENT_AI_TIA_MCP`.
- Instalador PowerShell, scripts de compilación/publicación y pruebas de integración del gateway con LLM simulado y TIA real.
- Documentación ES/EN, LICENSE MIT y capturas de pantalla.

### English

- TIA Portal V21 Add-In with a WinForms chat window in the project context menu.
- Local multi-provider Node.js gateway (DeepSeek, Claude, Gemini) with SSE streaming.
- Read-only by default, write-tool approvals and a "Allow changes" mode.
- Provider/API-key settings from the Add-In window.
- Spanish UI, light theme and the window running on its own STA thread with a message loop (fixes the first WinForms version hang).
- Dedicated icon in the window and context-menu entry (V20+ API).
- TIA Portal Openness MCP server path configurable via `config.json` or `TIAGENT_AI_TIA_MCP`.
- PowerShell installer, build/publish scripts and gateway integration tests with a mock LLM and real TIA.
- ES/EN documentation, MIT LICENSE and screenshots.
