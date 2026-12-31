<p align="center">
  <img src="docs/screenshots/tia-icon.png" alt="Icono de TIAgent AI" width="110">
</p>

<h1 align="center">TIAgent AI</h1>

<p align="center">
  <strong>Agente IA multi-proveedor dentro de TIA Portal V19 y V21</strong><br>
  DeepSeek · Claude · OpenAI · Gemini, con lectura y escritura controlada del proyecto.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-0.18.1-blue" alt="Versión 0.18.1">
  <img src="https://img.shields.io/badge/TIA%20Portal-V19_%7C_V21-orange" alt="TIA Portal V19 y V21">
  <img src="https://img.shields.io/badge/licencia-MIT-green" alt="Licencia MIT">
  <img src="https://img.shields.io/badge/C%23-.NET%204.8-512BD4" alt="C# .NET Framework 4.8">
  <img src="https://img.shields.io/badge/Node.js-18%2B-339933" alt="Node.js 18+">
</p>

> [!IMPORTANT]
> **V20 no está incluido.** El repositorio y el instalador solo distribuyen los paquetes del Add-In para **V19 y V21**. El objetivo V20 está preparado en el código y el manifiesto, pero **no hay un `.addin` V20 precompilado**; para usarlo hace falta TIA Portal V20 con su SDK de Add-In y el runtime MCP V20. Detalles en [Compatibilidad con versiones de TIA](#compatibilidad-con-versiones-de-tia).

<p align="center">
  <a href="installer/dist/TIAgentAI-Setup-0.18.1.exe"><strong>Instalador</strong></a> ·
  <a href="README_EN.md">English README</a> ·
  <a href="docs/MANUAL_USUARIO_ES.md">Manual de usuario (ES)</a> ·
  <a href="docs/USER_MANUAL_EN.md">User manual (EN)</a> ·
  <a href="CHANGELOG.md">Cambios</a>
</p>

---

## Qué es

**TIAgent AI** es un Add-In para **TIA Portal V19 y V21** que abre una ventana de chat dentro de la propia estación de ingeniería. La ventana habla con un **gateway local** que conecta con **DeepSeek, Claude, OpenAI, Gemini, Ollama o LM Studio** y con el servidor **TIA Portal Openness MCP**. El agente puede consultar el proyecto abierto, crear o modificar bloques SCL/LAD/DB, etiquetas, UDTs y archivos SCL externos, compilar y guardar.

El Add-In no accede directamente a Openness: delega en el gateway y en el servidor MCP. Así el modelo trabaja con una lista curada de herramientas y todo el tráfico local queda en `127.0.0.1`.

> Versión de este repositorio: **0.18.1**<br>
> Probado con: **TIA Portal V21** (Windows 10/11) y un proyecto S7-1200 1214C.<br>
> V19: paquete compilado y publicado con su SDK; ventana validada en host .NET Framework con el ensamblado V19.<br>
> **V20 no incluido**: objetivo de compilación preparado; requiere TIA Portal V20 (SDK de Add-In) para generar y probar el paquete y el runtime MCP V20.<br>
> Lenguajes: **C# 5 / .NET Framework 4.8** (Add-In), **JavaScript / Node.js 18+** (gateway), **PowerShell** (instalador y pruebas).

## Instalador Windows

<p align="center">
  <a href="installer/dist/TIAgentAI-Setup-0.18.1.exe"><strong>Descargar TIAgentAI-Setup-0.18.1.exe</strong></a>
</p>

El instalador es un asistente de Windows para instalar el Add-In y el gateway sin escribir comandos ni copiar archivos:

- Detecta las versiones de TIA Portal instaladas (V19/V20/V21).
- Instala los paquetes del Add-In de V19/V21 presentes y copia el gateway.
- Detecta Node.js 18+ y la carpeta de TIA Portal Openness MCP desde la configuración existente, `TIAGENT_AI_TIA_MCP_ROOT` o rutas habituales. Si no la encuentra, lo avisa en la página del MCP y ofrece abrir la última release del repositorio (https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest); también permite indicar la carpeta o continuar sin configurarla.
- Actualiza `%APPDATA%\TIAgentAI\config.json` conservando claves y proveedores, y crea la entrada de desinstalación.
- **No incluye** Node.js ni el runtime MCP: son dependencias externas que el asistente detecta. Tampoco incluye el paquete V20; solo instala V19/V21.
- El `.exe` no está firmado. Windows SmartScreen puede pedir confirmación («Más información» → «Ejecutar de todas formas»).

<p align="center">
  <img src="docs/screenshots/tia-installer.png" alt="Asistente de instalación con la detección de TIA, Node.js y MCP" width="560">
</p>

<p align="center"><em>Asistente de instalación: detecta TIA V19/V21, Node.js y la carpeta MCP. La ruta se muestra enmascarada.</em></p>

| Aviso si no se detecta el MCP | Página del MCP sin detección |
|---|---|
| <img src="docs/screenshots/tia-installer-warning.png" alt="Aviso del instalador cuando no detecta el MCP" width="230"> | <img src="docs/screenshots/tia-installer-mcp.png" alt="Página del MCP con enlace a la última release" width="360"> |

<p align="center"><em>Si no se detecta el MCP, el asistente avisa y ofrece abrir la última release; la página mantiene el enlace directo.</em></p>

El código del instalador está en `installer/` (Inno Setup 6.7+, detección previa y `build-installer.ps1`).

## Capturas

<p align="center"><em>Las capturas de la ventana y de los diálogos de TIAgent AI corresponden a la versión 0.18.1.</em></p>

<p align="center">
  <img src="docs/screenshots/tia-chat.png" alt="Ventana de chat de TIAgent AI con TIA Portal V21" width="760">
</p>

<p align="center"><em>Ventana del Add-In con la interfaz Fluent y TIA Portal V21 conectado. El nombre del proyecto está enmascarado; los proveedores se configuran en «Configurar claves».</em></p>

| Menú contextual del proyecto | Tarjeta Add-Ins de TIA Portal |
|---|---|
| <img src="docs/screenshots/tia-menu.png" alt="Menú contextual TIA con TIAgent AI" width="230"> | <img src="docs/screenshots/tia-addins-card.png" alt="Tarjeta Add-Ins con TIAgentAI activo" width="260"> |

El icono propio aparece en la ventana en las tres versiones. La acción del menú contextual usa la API de iconos de TIA Portal a partir de V20; en **V19 el menú es solo texto**. La tarjeta Add-Ins muestra el paquete activo.

<p align="center">
  <img src="docs/gifs/tia-streaming.gif" alt="Animación del streaming de TIAgent AI con la interfaz Fluent" width="720">
</p>

<p align="center"><em>Demostración animada de la interfaz real con texto de ejemplo: el streaming se vuelca por lotes, el Markdown se renderiza al vuelo y el panel se desplaza automáticamente sin mover el cuadro de entrada. El estado de TIA es real; no se llamó a ningún modelo ni se modificó el proyecto. El nombre del proyecto está enmascarado.</em></p>

<p align="center"><img src="docs/screenshots/tia-markdown.png" alt="Respuesta del asistente con Markdown renderizado" width="760"></p>

<p align="center"><em>Respuesta del asistente con Markdown: título, listas, negritas, código y tabla; el nombre del proyecto está enmascarado.</em></p>

<p align="center"><img src="docs/screenshots/tia-activity.png" alt="Actividad legible del asistente en el chat" width="760"></p>

<p align="center"><em>Chat limpio: las herramientas aparecen como actividad legible, no como JSON; los detalles técnicos completos quedan disponibles en Más > Mostrar detalles técnicos.</em></p>

<p align="center"><img src="docs/screenshots/tia-mode.png" alt="Selector moderno de modo de acceso" width="760"></p>

<p align="center"><em>Selector de modo de acceso: Solo lectura, Permiso con confirmación y Acceso completo. En Acceso completo el agente aplica cambios sin preguntar, manteniendo checkpoint y deshacer.</em></p>

| Configuración del proveedor (DeepSeek) | Aprobación de escritura |
|---|---|
| <img src="docs/screenshots/tia-settings.png" alt="Configuración de proveedor" width="300"> | <img src="docs/screenshots/tia-approval.png" alt="Diálogo de aprobación de escritura" width="330"> |

El diálogo de configuración permite cambiar proveedor, clave, URL, modelos y modelo por defecto. El de aprobación muestra la herramienta y sus argumentos antes de ejecutar una escritura; en la captura los argumentos son de ejemplo.

<p align="center"><img src="docs/screenshots/tia-templates.png" alt="Biblioteca de plantillas de bloques" width="560"></p>

<p align="center"><em>Biblioteca de plantillas: parámetros, vista previa SCL y aprobación antes de importar y compilar el bloque.</em></p>

<p align="center"><img src="docs/screenshots/tia-git.png" alt="Exportación a Git" width="520"></p>

<p align="center"><em>Exportación Git: snapshot, diff contra HEAD y commit opcional de la carpeta exportada.</em></p>

<p align="center"><img src="docs/screenshots/tia-local.png" alt="Proveedor local Ollama" width="430"></p>

<p align="center"><em>Proveedor local: Ollama y LM Studio no necesitan clave; las claves de proveedores remotos se cifran con DPAPI.</em></p>

## Características

- Chat en ventana WinForms nativa, con **streaming SSE**, volcado por lotes y auto-scroll estable.
- Proveedores: **DeepSeek**, **Claude (Anthropic)**, **OpenAI (GPT)**, **Gemini (Google)**, **Ollama** y **LM Studio**; endpoints, claves y modelos editables.
- **Tres modos de acceso** en un selector desplegable moderno: **Solo lectura** (no modifica el proyecto), **Permiso con confirmación** (pide aprobación antes de cada escritura) y **Acceso completo** (aplica los cambios sin preguntar, manteniendo checkpoint y deshacer). Por defecto, solo lectura.
- **Aprobaciones** en modo Permiso con confirmación: herramienta y argumentos, pestaña **Vista previa** (dry-run o diff) y opción de recordar la herramienta durante la conversación.
- **Cambios seguros**: checkpoint automático antes de cada escritura (bloques XML y `.s7dcl` en V20+, tipos, tablas de etiquetas y archivo `.zap`), diff posterior disponible con **Mostrar detalles técnicos** y botón **Deshacer último cambio**.
- **Auditoría de proyecto** de solo lectura desde el botón **Auditoría**: direcciones duplicadas, etiquetas sin comentario, tablas vacías, bloques inconsistentes y uso de etiquetas/tipos (heurística).
- **Acciones contextuales**: sobre un objeto seleccionado en el árbol de TIA Portal, el menú de TIAgent AI permite explicarlo, buscar usos, documentarlo, preparar pruebas o renombrarlo de forma segura.
- **Documentación automática**: el botón **Documentar** exporta E/S, etiquetas, bloques, UDTs, referencias textuales y código a Markdown, HTML o Excel `.xlsx`.
- **Biblioteca de plantillas**: seis FB parametrizados (arranque de motor, válvula, PID discreto simple, alarma, máquina de estados y modos), con formulario, vista previa SCL, aprobación, importación `.s7dcl`, compilación y checkpoint.
- **Git y trazabilidad**: botón Git para exportar bloques `.s7dcl`/XML, tipos y tablas de etiquetas a un repositorio, comparar con HEAD, preparar `git add` y crear un commit opcional sin hacer push.
- **HMI de solo lectura**: el agente puede consultar pantallas, tags, conexiones y alarmas HMI; la documentación incluye una sección HMI y hojas propias en XLSX. La escritura HMI no está expuesta todavía porque el MCP no permite restaurar automáticamente todos sus objetos.
- **Privacidad y modelos locales**: Ollama y LM Studio se conectan a su endpoint local sin clave; las claves API se cifran con DPAPI (Windows); las aprobaciones y resultados de herramientas se registran en local y el botón **Registro** los muestra.
- **Respuestas formateadas**: el Markdown del asistente se renderiza en la conversación —títulos, negritas, cursivas, listas, tablas alineadas, código, citas, enlaces y checkboxes— y se actualiza durante el streaming.
- **Dictado por voz**: el botón de micrófono del compositor dicta al cuadro de texto con el reconocedor de Windows; el idioma sigue a la interfaz (es-ES/en-US), las frases se pueden editar y no se usan servicios de voz externos.
- **Chat limpio**: las herramientas se muestran como una línea de actividad legible que se actualiza al completar cada paso; el JSON y los diffs técnicos quedan ocultos por defecto y se pueden activar en **Más > Mostrar detalles técnicos**.
- **Interfaz modernizada**: shell tipo Fluent con barra lateral oscura, topbar con proveedor/modelo y chips de estado, tarjeta de conversación, compositor redondeado, bienvenida centrada con accesos rápidos, tipografía Segoe UI Variable y botones redondeados en los diálogos.
- **Mejoras de uso**: historial persistente por proyecto, menú **Más** para exportar la conversación a Markdown, buscar (Ctrl+F/F3) e insertar plantillas de prompt; atajos Enter para enviar (Shift+Enter nueva línea), Ctrl+E, Ctrl+N y Ctrl+L; aviso en la barra de tareas al terminar una respuesta.
- **Contexto local indexado**: **Documentar** (Markdown) y **Más > Indexar contexto del proyecto** crean un índice local por palabras clave; el agente lo consulta con la herramienta `SearchProjectContext` (solo lectura).
- **Interfaz en inglés**: menú **Más > Cambiar interfaz a inglés**; se aplica a la ventana, Ajustes, Plantillas, Git, Aprobaciones y Prompts, y se recuerda en `%APPDATA%\TIAgentAI\ui-language.txt`. El menú contextual de TIA se actualiza al reiniciar.
- Ajustes de proveedor desde el propio Add-In: clave API, URL, modelos y modelo por defecto, incluidos los proveedores locales sin clave.
- Catálogo curado de herramientas: consulta, importación, generación, compilación y guardado. Sin descargas a PLC, online, borrado, apertura/cierre de proyecto, hardware, escritura HMI ni release. La lectura HMI sí está disponible.
- Gateway local sin dependencias npm (solo Node.js) que enlaza el Add-In con **TIA Portal Openness MCP**.
- **Una instancia de gateway por versión de TIA** (V21: 47821, V19: 47831, V20: 47832), con configuración de claves compartida.
- Instalador Windows `.exe` con asistente y script PowerShell multiversión, build por versión y pruebas de integración con LLM simulado y TIA real.
- Interfaz en español e inglés (conmutador en **Más**; los informes generados por el gateway pueden seguir en español) y manuales en ambos idiomas.
- Licencia MIT.

## Compatibilidad con versiones de TIA

| Versión | Paquete | SDK de Add-In | Icono en menú | Estado en este repositorio |
|---|---|---|---|---|
| **V19** | `addin/dist/v19/TIAgentAI.AddIn.addin` | `Portal V19\PublicAPI\V19.AddIn` (API monolítica) | No | Compilado, publicado e instalado en UserAddIns; ventana validada con el ensamblado V19. |
| **V20** | Se genera con `.\build.ps1 -TiaVersion 20` | `Portal V20\PublicAPI\V20.AddIn` | Sí | Objetivo preparado; **no incluido precompilado** porque el entorno de desarrollo no tiene TIA Portal V20. |
| **V21** | `addin/dist/v21/TIAgentAI.AddIn.addin` | `Portal V21\PublicAPI\V21\net48` | Sí | Compilado, publicado e instalado; ventana y gateway validados con TIA Portal V21 real. |

El mismo Add-In se compila contra el SDK de cada versión: V19 usa el ensamblado `Siemens.Engineering.AddIn.dll` monolítico; V21 usa los ensamblados `AddIn.Base`/`Engineering.Base`. El servidor MCP debe estar construido para la versión de TIA (el proyecto `TIA_Portal_Openness_MCP` incluye runtimes V19/V21 y puede construir V20 desde sus fuentes si TIA V20 está instalado).

## Arquitectura

```mermaid
flowchart LR
    subgraph W["Mismo PC de ingeniería"]
        UI["TIAgent AI Add-In<br/>WinForms .NET 4.8<br/>hilo STA + bucle de mensajes"]
        GW["Gateway Node.js<br/>un puerto por versión de TIA"]
        MCP["TIA Portal Openness MCP<br/>proceso aparte, por versión"]
        TIA["TIA Portal V19 / V20 / V21<br/>proyecto abierto"]
        UI <-->|"HTTP / SSE"| GW
        GW <-->|"MCP stdio"| MCP
        MCP <-->|"Openness"| TIA
    end
    GW -->|"HTTPS"| DS["DeepSeek"]
    GW -->|"HTTPS"| AN["Claude / Anthropic"]
    GW -->|"HTTPS"| OA["OpenAI"]
    GW -->|"HTTPS"| GG["Gemini / Google"]
```

- **Add-In**: `Siemens.Engineering.AddIn.Loader.x64.exe` lo carga; la ventana se crea en un hilo STA propio para no bloquear la UI de TIA. El Add-In compilado para V19/V20/V21 indica su versión al gateway.
- **Gateway**: Node.js, escucha solo en `127.0.0.1`. El puerto por defecto es 47821 para V21, 47831 para V19 y 47832 para V20; `portsByTiaVersion` permite cambiarlos. El gateway elige el motor MCP de `tiaMcpVersions` según la versión activa.
- **TIA Portal Openness MCP**: dependencia externa de [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). Se arranca con `--tia-major-version <19|20|21> --profile full --allow-write`; el gateway filtra las herramientas que llegan al modelo.
- **Modelos**: la petición HTTP sale del gateway hacia el proveedor elegido. Las claves API no se envían a Siemens ni se incluyen en el repositorio.
- **OpenAI**: proveedor compatible con Chat Completions en `https://api.openai.com/v1`; modelos iniciales `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` y `gpt-4o-mini`.

## Requisitos

- **TIA Portal V19 o V21** en Windows 10/11, con el proyecto abierto en la vista de proyecto (V20 solo si compilas el Add-In con su SDK y tienes su runtime MCP).
- .NET Framework 4.8 (lo usa el Add-In).
- **Node.js 18 o superior** (probado con 25.8.1).
- **TIA Portal Openness MCP** con el runtime de la versión que vayas a usar (`TiaMcpServer.exe`). No se incluye en este repositorio.
- Para compilar: el SDK de Add-In de la versión de TIA, el `csc.exe` de .NET Framework 4.8 y el Publisher de Siemens.
- Una clave API del proveedor que vayas a usar: DeepSeek, Anthropic, OpenAI o Google.
- Para el instalador `.exe`: Node.js 18+ y el runtime del TIA Portal Openness MCP ya instalados; el asistente los detecta pero no los incluye.

## Instalación desde código (alternativa)

Si prefieres compilar o automatizar con PowerShell en lugar de usar el asistente:

```powershell
git clone https://github.com/urtziDV/TIAGent-AI.git
cd TIAGent-AI
.\install.ps1 -TiaMcpRoot "C:\ruta\a\TIA_Portal_Openness_MCP"
```

El script de PowerShell:

1. Detecta las versiones de TIA Portal instaladas (V19/V20/V21) y compila/publica el Add-In para las que tienen SDK.
2. Instala cada paquete en `%APPDATA%\Siemens\Automation\Portal V<versión>\UserAddIns`.
3. Copia el gateway a `%LOCALAPPDATA%\TIAgentAI\gateway`.
4. Rellena `tiaMcpVersions`, `portsByTiaVersion` y los valores por defecto en `%APPDATA%\TIAgentAI\config.json`, conservando claves y configuración.
5. Busca `runtime\v19`, `runtime\v20` y `runtime\v21` dentro de `-TiaMcpRoot`.

Si TIA V20 no está instalado, el script omite su paquete. Para añadir V20 más adelante, instala TIA V20 + su SDK y ejecuta de nuevo el script; no es necesario reinstalar las claves.

El parámetro antiguo `-TiaMcpExe` sigue funcionando para configurar una sola versión; `-TiaMcpRoot` es el recomendado porque detecta todos los runtimes disponibles. Para una máquina sin TIA V20, el runtime `v20` también puede faltar; compílalo desde el proyecto MCP.

**Paquetes precompilados incluidos:** V19 y V21. El paquete V20 se genera con `.\build.ps1 -TiaVersion 20` en un equipo con TIA V20 y su SDK; el instalador `.exe` no lo incluye. Uso manual directo:

```powershell
# Instalar el Add-In de una versión concreta (compilando)
cd addin
.\build.ps1 -TiaVersion 21 -Install
.\build.ps1 -TiaVersion 19 -Install

# Instalar paquetes precompilados y copiar el gateway sin recompilar
cd ..
.\install.ps1 -SkipBuild -TiaMcpRoot "C:\ruta\a\TIA_Portal_Openness_MCP"
```

Después:

1. **Cierra TIA Portal por completo** si estaba abierto.
2. Abre TIA Portal de la versión que vayas a usar y **abre primero el proyecto**.
3. En **Add-Ins → User Add-Ins**, activa `TIAgentAI.AddIn.addin` si aparece desactivado. Se muestra un aviso de confianza porque el Add-In no está firmado.
4. Clic derecho en el **árbol del proyecto** → **TIAgent AI** → **Abrir TIAgent AI...**
5. En **Configurar claves**, elige el proveedor (por ejemplo OpenAI), introduce su API key y selecciona el modelo.

El manual completo, con capturas, configuración y solución de problemas, está en:

- [Manual de usuario en español](docs/MANUAL_USUARIO_ES.md)
- [User manual in English](docs/USER_MANUAL_EN.md)

## Configuración

El archivo de configuración del gateway es:

```text
%APPDATA%\TIAgentAI\config.json
```

El gateway lo crea en el primer arranque con la configuración por defecto. Los aspectos principales:

| Ajuste | Dónde | Notas |
|---|---|---|
| Proveedor y modelo | ventana del Add-In o `config.json` | DeepSeek, Claude, OpenAI y Gemini vienen predefinidos; Ollama y LM Studio están disponibles como proveedores locales. Endpoints y modelos son editables. |
| Clave API | «Configurar claves» o variables de entorno | `DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `OPENAI_API_KEY`, `GEMINI_API_KEY`. Si la guardas desde la ventana se cifra con DPAPI en `config.json`; los proveedores locales no necesitan clave. |
| Registro de auditoría | botón **Registro** o `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl` | Aprobaciones, decisiones y resultados de herramientas; enmascara claves y argumentos sensibles. |
| TIA Portal Openness MCP | `tiaMcpVersions` en `config.json` | El instalador rellena una entrada por versión. `tiaMcp` es el objeto antiguo de compatibilidad para V21. |
| Versión de TIA | `tiaVersion` y `TIAGENT_AI_TIA_VERSION` | El Add-In pasa su versión al gateway; `tiaVersion` es el valor por defecto cuando se arranca a mano. |
| Puertos | `port` y `portsByTiaVersion` | V21: 47821, V19: 47831, V20: 47832. Solo se escucha en `127.0.0.1`. |
| Modo de acceso | selector «Solo lectura / Permiso con confirmación / Acceso completo» en la ventana | Se mantiene en la sesión del gateway; por defecto solo lectura. |

Ejemplo de configuración sin claves: [gateway/config.example.json](gateway/config.example.json). Para ver los motores configurados y los proveedores tras instalar:

```powershell
cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
node scripts\install-config.js "C:\ruta\a\TIA_Portal_Openness_MCP"
```

## Seguridad

- El gateway escucha **solo en 127.0.0.1**. No lo publiques en la red.
- Sin autenticación entre Add-In y gateway: es una herramienta para un único usuario en su PC.
- Las escrituras requieren **aprobación explícita** en la ventana, y cada herramienta muestra sus argumentos.
- El modo por defecto es **solo lectura**.
- En Windows las claves API se cifran con DPAPI del usuario actual en `config.json`. Si copias el archivo a otro usuario/equipo no se pueden descifrar; vuelve a introducir las claves. Las variables de entorno siguen siendo una alternativa para equipos compartidos.
- El Add-In y el instalador `.exe` no están firmados. TIA y Windows SmartScreen pueden mostrar avisos; instálalos solo desde una fuente que controles.
- El LLM recibe las consultas y los resultados de las herramientas que se le envían. No pegues secretos que no quieras compartir con el proveedor. Con Ollama o LM Studio el tráfico del modelo va al endpoint local que configures.
- El registro de auditoría es local; puede contener nombres de proyecto, herramientas y resúmenes de argumentos/resultados. Revísalo antes de compartirlo. La escritura HMI sigue pendiente. La interfaz tiene español e inglés (4.12); el navegador de varios chats guardados sigue pendiente.
- El historial de conversación se guarda en local por proyecto (`%APPDATA%\TIAgentAI\chats\<proyecto>.json`); contiene el texto del chat y el contexto de herramientas. **Nuevo chat** borra el historial del proyecto actual.
- Están excluidas las herramientas de descarga/online, borrado, apertura/cierre/creación de proyecto, hardware, escritura HMI y release. La lectura HMI (pantallas, tags, conexiones y alarmas) sí está expuesta.

## Estado y pruebas

- **Instalador .exe**: compilado para 0.18.1. La instalación silenciosa se validó con 0.14.1 (TIA cerrado), conservando la clave DeepSeek; la 0.18.1 no se pudo instalar en esta sesión porque TIA Portal estaba abierto. Se validaron la página MCP con MCP detectado y el aviso con MCP ausente, que abre la última release.
- **Gateway V21 real**: arrancado con el motor MCP V21; `connected: true`, proyecto abierto y proveedores DeepSeek/Claude/OpenAI/Gemini. La selección de versión y los puertos se probaron con configuración real.
- **Markdown**: renderizado validado en host .NET con listas, tabla, código, historial y streaming por segmentos sin duplicados; V19 y V21 compilados.
- **Voz**: botón y tooltip comprobados; dictado iniciado y detenido con el motor real de Windows; frases añadidas al cuadro; reconocedores es-ES/en-US disponibles; V19 y V21 compilados.
- **Chat limpio**: actividad legible sin JSON, línea de llamada sustituida al completar y conmutador de detalles técnicos comprobados; V19 y V21 compilados.
- **Ventana V21**: validada con el gateway real y TIA V21; interfaz Fluent, proveedor DeepSeek visible, streaming simulado con auto-scroll y búfer vacío.
- **Ventana V19**: el ensamblado compilado con el SDK V19 se cargó en un host .NET Framework 4.8; validados el puerto 47831, los proveedores y el streaming simulado.
- **V20**: no compilado ni probado en este entorno (TIA V20 no está instalado). El build está preparado para generar el paquete cuando se ejecute con su SDK; el instalador `.exe` no lo incluye.
- **OpenAI**: proveedor configurado, visible en la UI y con el endpoint/modelos ChatGPT; no se realizó una llamada real a OpenAI en el entorno de pruebas (no había clave).
- **Gateway**: la suite de integración con LLM simulado y MCP real contiene 8 escenarios de chat y añade auditoría de solo lectura, vista previa/diff, rollback de archivo, documentación automática, vista previa de plantilla, exportación Git, lectura/documentación HMI (validada en una copia con WinCC Unified), registro de auditoría, historial persistente (restaurado tras reiniciar el gateway) y contexto local (`SearchProjectContext`). Pruebas unitarias: 18/18 en `gateway\test\unit.js`. En una copia del proyecto se validó por separado el ciclo crear etiqueta → diff → rollback con verificación. Para reproducirla:

```powershell
.\test\run-integration.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

Necesitas TIA Portal abierto con un proyecto y la ruta del `TiaMcpServer.exe`. El script arranca el gateway en el puerto 47822 y un LLM simulado en el 47900. Pruebas unitarias (sin TIA): ejecuta `node gateway\test\unit.js`.

## Estructura del repositorio

```text
TIAGent-AI/
├─ addin/
│  ├─ src/                              C# del Add-In (WinForms, gateway, aprobaciones)
│  ├─ assets/                           Icono .ico/.png y generador
│  ├─ build.ps1                         Compila/publica/instala por versión de TIA
│  ├─ PackageConfiguration.v19.xml      Manifiesto V19 (API monolítica, sin iconos de menú)
│  ├─ PackageConfiguration.v20.xml      Manifiesto V20
│  ├─ PackageConfiguration.v21.xml      Manifiesto V21
│  └─ dist/v19, v20, v21/               Paquetes compilados (.addin)
├─ gateway/
│  ├─ server.js                         HTTP + SSE; selector de versión de TIA/MCP
│  ├─ lib/                              Configuración, agente, checkpoints, auditoría y cliente TIA MCP
│  ├─ scripts/install-config.js         Configura versiones y tiene en cuenta OpenAI
│  ├─ public/index.html                 UI web opcional de pruebas
│  ├─ test/                             LLM simulado y pruebas de integración
│  └─ config.example.json
├─ installer/
│  ├─ TIAgentAI.iss                    Asistente Inno Setup
│  ├─ preflight.ps1                    Detección de TIA, Node y MCP
│  ├─ build-installer.ps1              Compila el instalador
│  ├─ INFO_AFTER.txt                   Texto de finalización
│  └─ dist/TIAgentAI-Setup-0.18.1.exe   Instalador
├─ test/                                Lanzador de integración y configuración mock
├─ docs/                                  Manuales ES/EN, capturas y GIFs
├─ install.ps1
├─ LICENSE
└─ CHANGELOG.md
```

## Desarrollo

```powershell
# Compilar y publicar el Add-In para una versión (sin instalar)
cd addin
.\build.ps1 -TiaVersion 21
.\build.ps1 -TiaVersion 19

# Compilar, publicar e instalar en su UserAddIns
.\build.ps1 -TiaVersion 21 -Install

# Construir V20 en un equipo con TIA V20 y su SDK
.\build.ps1 -TiaVersion 20

# Instalador .exe (requiere Inno Setup 6.7+)
cd ..\installer
.\build-installer.ps1

# Gateway
cd ..\gateway
node server.js
```

`build.ps1` compila en `%LOCALAPPDATA%\TIAgentAI\addin-build\v<versión>` (zona local de Windows) y publica el `.addin` en `addin\dist\v<versión>\TIAgentAI.AddIn.addin`. El Publisher de Siemens requiere que el ensamblado se cargue desde una ruta local. La versión V20 usa la ruta de SDK de V20; esta versión del repositorio no incluye su paquete.

## Limitaciones conocidas

- El Add-In no modifica el layout de TIA: abre una ventana WinForms externa, no un panel acoplado.
- Requiere **TIA Portal y un proyecto abiertos** en la vista de proyecto. No lo uses desde la página Start ni con TIA cerrado.
- La interfaz del Add-In está en español e inglés, con un rediseño Fluent moderno; los manuales están en ambos idiomas.
- El servidor **TIA Portal Openness MCP** es una dependencia separada; no se redistribuye.
- **V20**: el paquete precompilado no está en el repositorio y el instalador `.exe` no lo incluye; hay que generarlo donde esté el SDK de V20. El soporte de su API de menú con iconos está preparado, pero no se ha probado en TIA V20.
- **V19**: la API de menú no permite iconos; la entrada del menú es texto. La ventana y el ensamblado se validaron, pero el menú completo no se abrió dentro de TIA V19 en el entorno de desarrollo.
- **Rollback 0.18.1**: no está soportado en proyectos con software units; no incluye el contenido de fuentes externas de TIA (esas herramientas no se exponen); las carpetas vacías nuevas pueden quedar en el árbol. El `.zap` completo permite recuperación manual.
- Para OpenAI, los modelos de razonamiento que exigen `max_completion_tokens` (en lugar de `max_tokens`) no están soportados por la configuración por defecto; los modelos iniciales GPT-4.1/4o sí. Puedes editar los modelos o adaptar el gateway.
- Las herramientas disponibles y el comportamiento de «solo lectura» dependen de la política del gateway; no están pensadas para PLC en producción ni para descargas online.

## Licencia y créditos

Este proyecto se publica bajo **MIT**: consulta [LICENSE](LICENSE).

- TIA Portal, SIMATIC y S7 son marcas de Siemens AG. Este proyecto no está afiliado ni respaldado por Siemens.
- El servidor MCP usado como dependencia es [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP), con su propia licencia y requisitos.
- Las claves API, los proyectos TIA y los binarios de Siemens no se incluyen en este repositorio.

Repositorio: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
