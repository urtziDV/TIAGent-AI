# Changelog / Cambios

## 0.18.1 — 2026-12-31

### Español

- **README, manuales y capturas actualizados**: nuevas capturas de Ajustes (DeepSeek y proveedor local), Aprobación, Plantillas y Git; las de chat, Markdown, actividad, modos y el GIF ya se actualizaron en 0.18.0.
- Nota de versión en el README y enlaces e instalador actualizados a 0.18.1. **Sin cambios funcionales** respecto a 0.18.0.
- Pruebas unitarias 18/18; paquetes V19/V21 e instalador 0.18.1 compilados. El instalador no se ha instalado porque TIA Portal está abierto; PLCSIM V21 y la escritura HMI reversible siguen bloqueados.

### English

- **README, manuals and screenshots refreshed**: new captures for Settings (DeepSeek and local provider), Approval, Templates and Git; chat, Markdown, activity, access modes and the demo GIF were already refreshed in 0.18.0.
- Version note in the README and links/installer updated to 0.18.1. **No functional changes** since 0.18.0.
- Unit tests 18/18; V19/V21 packages and 0.18.1 installer built. The installer has not been installed because TIA Portal is open; PLCSIM V21 and reversible HMI writing remain blocked.

## 0.18.0 — 2026-12-31

### Español

- **Selectores de modo de acceso** en la barra superior: **Solo lectura**, **Permiso con confirmación** y **Acceso completo**.
- **Acceso completo** omite los diálogos de aprobación por herramienta, pero mantiene los checkpoints automáticos y **Deshacer último cambio**.
- El modo se mantiene en la sesión del gateway y se reinicia a Solo lectura al reiniciar el gateway. El selector indica el modo con color y tooltip.
- API `/api/mode` con `mode: read|confirm|full` y compatibilidad con el antiguo `allowWrite`; el prompt y el registro de auditoría distinguen los tres modos.
- Pruebas unitarias 18/18, incluidas las reglas de aprobación por modo; V19/V21 compilados.

### English

- **Access mode selectors** in the top bar: **Read-only**, **Permission with confirmation** and **Full access**.
- **Full access** skips per-tool approval dialogs but keeps automatic checkpoints and **Undo last change**.
- The mode is kept in the gateway session and resets to Read-only when the gateway restarts. The selector shows the mode with colour and tooltip.
- `/api/mode` supports `mode: read|confirm|full` and remains compatible with the legacy `allowWrite`; the prompt and audit log distinguish the three modes.
- Unit tests 18/18, including mode approval rules; V19/V21 built.

## 0.17.0 — 2026-12-31

### Español

- **Chat limpio**: las llamadas a herramientas dejan de llenar la conversación de JSON; se muestra una línea de actividad legible que se actualiza al completar el paso.
- Los resultados crudos, argumentos, IDs y diffs automáticos se ocultan por defecto. El conmutador **Más > Mostrar detalles técnicos** los recupera para los mensajes siguientes de la sesión.
- El agente recibe instrucciones para explicar en lenguaje natural qué va a hacer y qué ha hecho, sin reproducir volcados de herramientas y con actualizaciones breves.
- README, manuales, capturas y GIF actualizados; V19/V21 y pruebas unitarias verificadas.

### English

- **Clean chat**: tool calls no longer fill the conversation with JSON; a readable activity line is shown and updated when the step completes.
- Raw results, arguments, IDs and automatic diffs are hidden by default. The **Más > Show technical details** toggle restores them for the following messages in the session.
- The agent is instructed to explain in natural language what it is about to do and what it did, without reproducing tool dumps and with brief updates.
- README, manuals, screenshots and GIF updated; V19/V21 and unit tests verified.

## 0.16.0 — 2026-12-31

### Español

- **Dictado por voz**: botón de micrófono en el compositor para hablar al chat usando el reconocedor de escritorio de Windows (`System.Speech`), sin servicios externos.
- Dictado continuo por frases: el texto reconocido se añade al cuadro de entrada para revisarlo y enviarlo con Enter; no se envía automáticamente.
- Estado visual de escucha, tooltip con el idioma del reconocedor (es-ES/en-US), parada al enviar/nuevo chat/cambiar idioma y avisos si falta micrófono o paquete de voz.
- El reconocedor y el audio quedan en Windows; solo el texto enviado llega al gateway y al modelo.
- README, manuales, capturas y GIF actualizados.

### English

- **Voice dictation**: microphone button in the composer to talk to the chat using the Windows desktop recognizer (`System.Speech`), with no external services.
- Continuous phrase dictation: recognised text is appended to the input box for review and sending with Enter; it is not sent automatically.
- Visual listening state, tooltip with the recognizer language (es-ES/en-US), stop on send/new chat/language change and notices when the microphone or speech pack is missing.
- Recognizer and audio stay in Windows; only the sent text reaches the gateway and the model.
- README, manuals, screenshots and GIF updated.

## 0.15.1 — 2026-12-31

### Español

- **Enter envía** el mensaje desde el cuadro de texto. **Shift+Enter** añade una línea y **Ctrl+Enter** sigue enviando.
- Actualizados el placeholder, el diálogo de atajos (ES/EN), README y manuales.

### English

- **Enter sends** the message from the input box. **Shift+Enter** inserts a new line and **Ctrl+Enter** still sends.
- Updated placeholder, shortcut dialog (ES/EN), README and manuals.

## 0.15.0 — 2026-12-31

### Español

- **Respuestas con Markdown**: el texto del asistente se renderiza en la conversación con títulos, negritas, cursivas, listas, tablas con columnas alineadas, bloques e inline code, citas, enlaces, checkboxes y reglas horizontales.
- Renderizado incremental durante el streaming, sin duplicar texto, y también en el historial cargado. Los mensajes del usuario siguen en texto plano.
- Renderizador propio en `MarkdownRenderer.cs`, sin dependencias externas; las tablas usan tabuladores nativos de RichTextBox.
- Nuevas capturas y GIF de demostración con una respuesta formateada.

### English

- **Markdown answers**: assistant text is rendered in the conversation with headings, bold, italic, lists, aligned tables, fenced and inline code, quotes, links, checkboxes and horizontal rules.
- Incremental rendering during streaming without duplicated text, and in loaded history. User messages remain plain text.
- Built-in renderer in `MarkdownRenderer.cs`, no external dependencies; tables use native RichTextBox tabs.
- New screenshots and demo GIF with a formatted response.

## 0.14.1 — 2026-12-31

### Español

- **Instalador**: si no detecta TIA Portal Openness MCP, avisa al llegar a la página del MCP y ofrece abrir la última release del repositorio. La página incluye un enlace directo a release y el LEEME deja la URL.
- El enlace abre `https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest`; si el navegador no se puede abrir, muestra la URL.
- No cambia la instalación cuando el MCP ya está detectado; en modo silencioso no se muestra el aviso.

### English

- **Installer**: when TIA Portal Openness MCP is not detected, it warns on the MCP page and offers to open the latest release of the repository. The page has a direct release link and the readme file keeps the URL.
- The link opens `https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest`; if the browser cannot be opened, it shows the URL.
- When the MCP is detected the install is unchanged; silent mode does not show the warning.

## 0.14.0 — 2026-12-31

### Español

- **Nueva interfaz Fluent**: barra lateral oscura, topbar con proveedor/modelo y chips de estado, tarjeta de conversación, compositor redondeado y tipografía Segoe UI Variable/Cascadia Mono.
- **Bienvenida moderna**: logo, título, subtítulo y accesos rápidos **Resumir proyecto**, **Auditar** y **Documentar** que rellenan el compositor; se oculta al primer mensaje o al cargar historial.
- **Diálogos coherentes**: botones redondeados con jerarquía primario/secundario/peligro y nueva paleta en Ajustes, Plantillas, Git, Aprobaciones y Prompts.
- Menú **Más** con renderizador Fluent, tooltips de estado y versión del producto en el pie de la barra lateral.
- Corregido el refresco del chip de TIA y del estado al cambiar de idioma; el estado semántico se regenera y no vuelve a un texto obsoleto.
- El menú contextual de TIA sigue actualizándose al reiniciar; los informes del gateway pueden seguir en español.
- Siguen pendientes PLCSIM V21 y la escritura HMI (sin cambios en esta versión).

### English

- **New Fluent UI**: dark sidebar, topbar provider/model and status chips, chat card, rounded composer and Segoe UI Variable/Cascadia Mono typography.
- **Modern welcome**: logo, title, subtitle and quick actions **Summarize project**, **Audit** and **Document** that fill the composer; hidden on first message or history load.
- **Consistent dialogs**: rounded primary/secondary/danger buttons and the new palette in Settings, Templates, Git, Approvals and Prompts.
- **Más** menu with Fluent renderer, status tooltips and product version in the sidebar footer.
- Fixed TIA chip and status refresh on language switch; semantic state is regenerated instead of restoring stale text.
- The TIA context menu still updates after restart; gateway reports may remain Spanish.
- PLCSIM V21 and HMI writing remain pending (unchanged in this release).

## 0.13.0 — 2026-12-31

### Español

- **Interfaz en inglés**: conmutador en **Más > Cambiar interfaz a inglés** con preferencia persistente; se traducen ventana, Ajustes, Plantillas, Git, Aprobaciones, Prompts y mensajes principales. El menú contextual de TIA se actualiza al reiniciar.
- Traducción de `MessageBox` mediante diccionario y restauración de textos originales al volver a español.
- Los informes del gateway y las respuestas del agente pueden seguir en español.
- Sigue pendiente PLCSIM V21 y la escritura HMI; la navegación de varios chats guardados también.

### English

- **English UI**: switch in **Más > Cambiar interfaz a inglés** with a persistent preference; window, Settings, Templates, Git, Approvals, Prompts and main messages are translated. The TIA context menu updates after restart.
- MessageBox translation via dictionary and restoration of original texts when switching back to Spanish.
- Gateway reports and agent responses may remain in Spanish.
- PLCSIM V21 and HMI writing remain pending; browsing multiple saved chats too.

## 0.12.0 — 2026-12-31

### Español

- **Contexto local indexado**: **Documentar** en Markdown y **Más > Indexar contexto del proyecto** guardan un índice local por proyecto en `%APPDATA%\TIAgentAI\context\<proyecto>.json`.
- Nueva herramienta de solo lectura `SearchProjectContext` para el agente: búsqueda por palabras sin distinguir mayúsculas ni acentos, con fragmentos y sección. Sin aprobación ni checkpoint.
- Endpoints `/api/context/index` y `/api/context/search`.
- Es búsqueda por palabras clave, no un índice semántico con embeddings.
- Pruebas unitarias: 17/17; integración con 8 escenarios, incluido el agente llamando a `SearchProjectContext`.
- Siguen pendientes PLCSIM V21, la escritura HMI y la interfaz en inglés.

### English

- **Local indexed context**: Markdown **Document** and **Más > Indexar contexto del proyecto** save a per-project local index in `%APPDATA%\TIAgentAI\context\<project>.json`.
- New read-only agent tool `SearchProjectContext`: word search, case- and accent-insensitive, returning snippets and section. No approval or checkpoint.
- Endpoints `/api/context/index` and `/api/context/search`.
- It is keyword search, not a semantic/embedding index.
- Unit tests: 17/17; integration with 8 scenarios, including the agent calling `SearchProjectContext`.
- PLCSIM V21, HMI writing and the English UI remain pending.

## 0.11.0 — 2026-12-31

### Español

- **Historial persistente** por proyecto en `%APPDATA%\TIAgentAI\chats\<proyecto>.json`; el Add-In lo restaura al abrir y el gateway conserva el contexto tras reiniciarse. **Nuevo chat** borra el historial actual.
- **Mejoras de uso**: menú **Más** con exportar conversación a Markdown (Ctrl+E), buscar (Ctrl+F/F3), plantillas de prompt y atajos; Ctrl+N, Ctrl+L; aviso de tarea al terminar una respuesta.
- Corregido el envío con proveedores locales: ya no exigen `hasKey` cuando `requiresApiKey` es `false`.
- Pruebas unitarias: 16/16; integración con 7 escenarios + auditoría + historial.
- Sigue pendiente la interfaz en inglés, PLCSIM V21, la escritura HMI y la indexación semántica de contexto.

### English

- **Persistent per-project history** in `%APPDATA%\TIAgentAI\chats\<project>.json`; the Add-In restores it on open and the gateway keeps context after restart. **Nuevo chat** clears the current history.
- **Usage improvements**: **Más** menu with Markdown chat export (Ctrl+E), search (Ctrl+F/F3), prompt templates and shortcuts; Ctrl+N, Ctrl+L; taskbar notification when a response finishes.
- Fixed sending with local providers: they no longer require `hasKey` when `requiresApiKey` is `false`.
- Unit tests: 16/16; integration with 7 scenarios + audit + history.
- English UI, PLCSIM V21, HMI writing and semantic context indexing remain pending.

## 0.10.0 — 2026-12-31

### Español

- **Proveedores locales**: Ollama y LM Studio (endpoints `127.0.0.1`, sin clave API).
- **Claves API cifradas con DPAPI** (Windows, usuario actual); migración automática de claves en claro de la configuración real y cifrado al guardar. `config.json` ya no guarda las claves en claro.
- **Registro de auditoría**: aprobaciones, decisiones, llamadas y resultados de herramientas en `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`, con claves y argumentos sensibles enmascarados. Nuevo botón **Registro** y endpoint `/api/audit-log`.
- Validación: prueba local sin clave contra un servidor SSE compatible OpenAI; guardado de clave por `/api/settings` verificado en disco; integración con escenario de auditoría.
- Sigue pendiente PLCSIM V21, la escritura HMI y la indexación semántica de documentación local.

### English

- **Local providers**: Ollama and LM Studio (`127.0.0.1` endpoints, no API key).
- **API keys encrypted with DPAPI** (Windows, current user); automatic migration of plaintext keys in the real configuration and encryption on save. `config.json` no longer stores keys in clear text.
- **Audit trail**: approvals, decisions, tool calls and results in `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`, with keys and sensitive arguments masked. New **Registro** button and `/api/audit-log` endpoint.
- Validation: local no-key test against an OpenAI-compatible SSE server; key save through `/api/settings` verified on disk; integration with an audit scenario.
- PLCSIM V21, HMI writing and semantic local documentation indexing remain pending.

## 0.9.0 — 2026-12-31

### Español

- **HMI de solo lectura para el agente**: pantallas, tags, conexiones y alarmas discretas Unified (selección curada de herramientas de lectura).
- **Documentación HMI** en Markdown, HTML y XLSX: resumen, pantallas y elementos, tags con binding, conexiones y alarmas; hojas HMI propias en Excel.
- La documentación tolera lecturas HMI parciales y las reporta como avisos.
- Validado en una copia con WinCC Unified: una pantalla, un tag y una alarma; sin cambios en el proyecto original.
- Sin escritura HMI en esta versión: el MCP no permite restaurar automáticamente todos los objetos HMI; se pospone hasta tener un snapshot reversible.
- Sigue pendiente PLCSIM V21 (punto 7) y su integración externa, que el MCP no cubre.

### English

- **Read-only HMI for the agent**: Unified screens, tags, connections and discrete alarms (curated read-only tool selection).
- **HMI documentation** in Markdown, HTML and XLSX: summary, screens and items, tags with binding, connections and alarms; dedicated HMI sheets in Excel.
- Documentation tolerates partial HMI reads and reports them as warnings.
- Validated on a copy with WinCC Unified: one screen, one tag and one alarm; the original project was untouched.
- No HMI writing in this version: the MCP cannot automatically restore every HMI object, so it is deferred until a reversible snapshot exists.
- PLCSIM V21 (item 7) and its external integration remain pending; the MCP does not cover it.

## 0.8.0 — 2026-12-31

### Español

- **Git y trazabilidad**: exportación del PLC a un repositorio con bloques `.s7dcl`/XML, tipos, tablas de etiquetas y manifest, diff contra HEAD, `git add` y commit opcional sin push.
- Comprobación de carpeta gestionada por `manifest.json`, reemplazo completo para no dejar bloques obsoletos y commit limitado por pathspec a la carpeta exportada.
- Nuevos endpoints `/api/git/info` y `/api/git/export`, y botón **Git** en el Add-In.
- Prueba de integración Git con repositorio temporal: commit inicial y segunda exportación sin diff.
- Siguen pendientes PLCSIM/HMI y los puntos 7–10 del roadmap.

### English

- **Git and traceability**: PLC export to a repository with `.s7dcl`/XML blocks, types, tag tables and a manifest, diff against HEAD, `git add` and an optional commit without push.
- Managed-folder check via `manifest.json`, full replacement to avoid stale blocks, and a pathspec-limited commit that touches only the export folder.
- New endpoints `/api/git/info` and `/api/git/export`, and a **Git** button in the Add-In.
- Git integration test with a temporary repository: initial commit and a second export with no diff.
- PLCSIM/HMI and roadmap items 7–10 are still pending.

## 0.7.0 — 2026-12-31

### Español

- **Biblioteca de plantillas** con seis FB parametrizados: arranque de motor, válvula de dos bobinas, PID discreto simple, alarma con acuse/reset, máquina de estados y gestión de modos.
- Formulario con PLC, nombre, número de bloque (0 = siguiente libre), vista previa SCL, aprobación e importación mediante `.s7dcl`, compilación y checkpoint.
- Comprobación de que el nombre y el número de bloque están libres; no se sobrescriben bloques.
- Endpoints `/api/templates`, `/api/templates/preview` y `/api/templates/apply`.
- Pruebas unitarias de plantillas e integración de la vista previa.
- Siguen pendientes PLCSIM/HMI y el resto de apartados del roadmap.

### English

- **Template library** with six parameterized FBs: motor start, two-coil valve, simple discrete PID, alarm with acknowledge/reset, state machine and mode manager.
- Form with PLC, block name, block number (0 = next free), SCL preview, approval, `.s7dcl` import, compilation and checkpoint.
- Checks that the block name and number are free; existing blocks are never overwritten.
- New endpoints `/api/templates`, `/api/templates/preview` and `/api/templates/apply`.
- Unit tests for templates and integration coverage of the preview.
- PLCSIM/HMI and the remaining roadmap items are still pending.

## 0.6.0 — 2026-12-31

### Español

- **Acciones contextuales** en el menú del árbol de TIA Portal: explicar la selección, buscar usos, documentar, generar pruebas y renombrar de forma segura.
- El renombrado pide el nombre nuevo y pasa por aprobación y checkpoint; solo admite bloques, UDTs y tablas de etiquetas.
- La ventana de chat recibe la petición contextual y la envía automáticamente cuando está lista.
- **Documentación automática** a Markdown, HTML y **XLSX nativo** (sin dependencias npm): E/S, etiquetas, bloques, UDTs con campos, referencias textuales y código exportado.
- Nuevo botón **Documentar** y endpoint `/api/documentation`.
- Pruebas unitarias y de integración ampliadas con la generación de documentación.
- Sigue sin incluirse HMI/alarmas ni PLCSIM; corresponden a los apartados 7 y 8 del roadmap.

### English

- **Context actions** in the TIA Portal tree menu: explain the selection, find usages, document it, generate tests and safely rename it.
- Rename asks for the new name and goes through approval and checkpoint; it only supports blocks, UDTs and tag tables.
- The chat window receives the contextual request and sends it automatically when ready.
- **Automatic documentation** to Markdown, HTML and native **XLSX** (no npm dependencies): I/O, tags, blocks, UDTs with fields, textual references and exported code.
- New **Document** button and `/api/documentation` endpoint.
- Unit and integration tests expanded with documentation generation.
- HMI/alarms and PLCSIM are still not included; they belong to roadmap items 7 and 8.

## 0.5.0 — 2026-12-31

### Español

- **Checkpoints seguros** antes de cada escritura aprobada: bloques XML/.s7dcl (V20+), tipos, tablas de etiquetas y archivo `.zap` completo.
- **Vista previa** en la aprobación: simulación dryRun cuando la herramienta lo soporta y diff de archivo para `WritePlcSclSourceFile`.
- **Diff posterior** en el chat y botón **Deshacer último cambio**; restaura bloques, tipos, tablas y etiquetas y elimina objetos nuevos. Retención de 20 checkpoints.
- **Auditoría de proyecto** de solo lectura: direcciones duplicadas, etiquetas sin comentario, tablas vacías, bloques inconsistentes y uso de etiquetas/tipos (heurística).
- Se retiran del agente las herramientas de fuentes externas para no permitir cambios no reversibles; `WritePlcSclSourceFile` sigue disponible.
- Pruebas unitarias y de integración ampliadas: auditoría, vista previa, diff y rollback de archivo.
- Versión 0.5.0. **V20 sigue sin paquete precompilado** (requiere su SDK).
- Limitaciones del rollback 0.5.0: sin software units, sin restauración de fuentes externas, pueden quedar carpetas vacías nuevas.

### English

- **Safe checkpoints** before every approved write: XML/.s7dcl blocks (V20+), types, tag tables and a full `.zap` archive.
- **Preview** in the approval dialog: dryRun simulation where supported and a file diff for `WritePlcSclSourceFile`.
- **Post-write diff** in the chat and an **Undo last change** button; it restores blocks, types, tables and tags and removes new objects. Keeps 20 checkpoints.
- **Read-only project audit**: duplicate addresses, tags without comments, empty tables, inconsistent blocks and tag/type usage (heuristic).
- External-source tools are no longer exposed to the agent to avoid non-reversible changes; `WritePlcSclSourceFile` remains available.
- Unit and integration tests expanded: audit, preview, diff and file rollback.
- Version 0.5.0. **V20 still has no prebuilt package** (SDK required).
- 0.5.0 rollback limitations: no software units, no external-source restoration, newly created empty folders may remain.

## 0.4.1 — 2026-12-31

### Español

- **Instalador Windows `.exe`** con asistente Inno Setup: instala Add-In y gateway sin escribir comandos ni copiar archivos; incorpora desinstalador.
- El asistente detecta TIA Portal V19/V20/V21, instala los paquetes del Add-In V19/V21 y configura `tiaMcpVersions` y los puertos.
- Detecta Node.js 18+ y la carpeta del TIA Portal Openness MCP; no incluye Node.js ni el runtime MCP (dependencias externas).
- Conserva claves y proveedores del `config.json` existente y persiste `addin.nodePath` y `addin.gatewayDir`.
- Nuevo build del instalador: `installer/build-installer.ps1`, preflight PowerShell y firma opcional con certificado.
- Paquetes del Add-In, gateway y versión actualizados a 0.4.1. V20 sigue sin paquete precompilado (requiere su SDK).
- El instalador va sin firmar: Windows SmartScreen puede solicitar confirmación.
- Nueva galería: capturas de configuración de proveedor y aprobación de escritura, y un GIF de demostración del streaming con auto-scroll.

### English

- **Windows `.exe` installer** with an Inno Setup wizard: installs Add-In and gateway without typing commands or copying files; includes an uninstaller.
- The wizard detects TIA Portal V19/V20/V21, installs the V19/V21 Add-In packages and configures `tiaMcpVersions` and ports.
- Detects Node.js 18+ and the TIA Portal Openness MCP folder; it does not bundle Node.js or the MCP runtime (external dependencies).
- Preserves existing `config.json` keys/providers and persists `addin.nodePath` and `addin.gatewayDir`.
- New installer build: `installer/build-installer.ps1`, PowerShell preflight and optional certificate signing.
- Add-In packages, gateway and version bumped to 0.4.1. V20 still has no prebuilt package (SDK required).
- The installer is unsigned: Windows SmartScreen may ask for confirmation.
- New gallery: provider-settings and write-approval screenshots, plus a streaming demo GIF with auto-scroll.

## 0.4.0 — 2026-12-31

### Español

- Proveedor **OpenAI** añadido (endpoint `https://api.openai.com/v1` y variable `OPENAI_API_KEY`), con modelos iniciales `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` y `gpt-4o-mini`.
- Compatibilidad con **TIA Portal V19, V20 y V21**:
  - Add-In compilable y empaquetable por versión, con manifiestos `PackageConfiguration.v19/v20/v21.xml`.
  - V19 usa la API monolítica y no llama a la API de iconos de menú (solo disponible desde V20); V20/V21 usan icono.
  - El Add-In pasa su versión al gateway; el gateway elige el motor de `tiaMcpVersions` y usa un puerto por versión (V21: 47821, V19: 47831, V20: 47832).
  - Instalador multiversión que detecta las versiones instaladas, instala cada paquete y configura los motores MCP.
  - Paquetes precompilados V19 y V21. El paquete V20 se genera con `build.ps1 -TiaVersion 20` en un equipo con TIA V20 y su SDK; no se incluye en este repositorio.
- Nuevo configurador `gateway/scripts/install-config.js` para rellenar `tiaMcpVersions`, puertos y proveedores conservando las claves.
- Corregido el **logo de la cabecera** del Add-In (carga del recurso PNG).
- Corregido el **baile del scroll durante el streaming**: el texto SSE se acumula y se vuelca por lotes; el auto-scroll solo sigue el final si el usuario ya estaba al final.
- Capturas actualizadas y README/manuales ES/EN revisados con el estado real de compatibilidad.

### English

- **OpenAI** provider added (`https://api.openai.com/v1`, `OPENAI_API_KEY`), with initial `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` and `gpt-4o-mini` models.
- **TIA Portal V19, V20 and V21** support:
  - Per-version Add-In builds and `PackageConfiguration.v19/v20/v21.xml` manifests.
  - V19 uses the monolithic API and does not call the context-menu icon API (available from V20); V20/V21 use the icon.
  - The Add-In passes its version to the gateway; the gateway selects the engine from `tiaMcpVersions` and uses one port per version (V21: 47821, V19: 47831, V20: 47832).
  - Multi-version installer that detects installed TIA versions, installs each package and configures the MCP engines.
  - Prebuilt V19 and V21 packages. The V20 package is generated with `build.ps1 -TiaVersion 20` on a machine with TIA V20 and its SDK; it is not included in this repository.
- New `gateway/scripts/install-config.js` helper to fill `tiaMcpVersions`, ports and providers while preserving keys.
- Fixed the Add-In **header logo** (PNG resource loading).
- Fixed the **scroll jumping during streaming**: SSE text is buffered and flushed in batches; auto-scroll follows the tail only when the user was already at the bottom.
- Updated screenshots and revised ES/EN READMEs and manuals with the actual compatibility status.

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
