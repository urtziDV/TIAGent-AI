# Manual de usuario — TIAgent AI

**Versión 0.18.0** · TIA Portal V19/V20/V21 · Add-In WinForms + gateway local Node.js

[README](../README.md) · [English manual](USER_MANUAL_EN.md) · [Cambios](../CHANGELOG.md)

> TIAgent AI es un proyecto independiente. TIA Portal, SIMATIC y S7 son marcas de Siemens AG; este proyecto no está afiliado ni respaldado por Siemens.

## 1. Qué hace

TIAgent AI añade **TIAgent AI** al menú contextual del árbol de proyecto de TIA Portal. Al pulsar **Abrir TIAgent AI...** se abre una ventana de chat en un hilo propio. Desde ella puedes:

- consultar el proyecto abierto: árbol, dispositivos, bloques, tags, UDTs, fuentes, lógica, referencias cruzadas;
- generar o modificar bloques SCL/LAD/DB, tags, UDTs y archivos SCL externos;
- compilar y diagnosticar;
- guardar el proyecto;
- trabajar con **DeepSeek, Claude, OpenAI o Gemini**, cambiando de proveedor y modelo.

Por defecto el agente está en **solo lectura**. El selector de modo permite elegir **Solo lectura**, **Permiso con confirmación** (aprueba cada escritura en un diálogo) o **Acceso completo** (aplica cambios sin preguntar, con checkpoint y deshacer).

<p align="center"><img src="screenshots/tia-chat.png" alt="Ventana de TIAgent AI" width="760"></p>

*Ventana del Add-In con TIA Portal V21 conectado y el nombre del proyecto enmascarado.*

## 2. Requisitos

- **TIA Portal V19, V20 o V21** abierto con un **proyecto** y en la vista de proyecto.
- Windows 10/11.
- **Node.js 18+** (probado con 25.8.1). El gateway no necesita `npm install`.
- **TIA Portal Openness MCP** con el runtime de la versión que vayas a usar (`TiaMcpServer.exe`), por ejemplo [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest). No se incluye en este repositorio.
- Una clave API del proveedor que vayas a usar (DeepSeek, Anthropic, OpenAI o Google) o su variable de entorno, o un servidor local Ollama/LM Studio con un modelo cargado.
- Para usar el instalador `.exe`: Node.js 18+ y el runtime de TIA Portal Openness MCP de tu versión ya instalados; el asistente los detecta pero no los incluye. El paquete V20 tampoco está incluido (requiere su SDK).
- Solo si vas a compilar el Add-In: TIA Portal de esa versión con su SDK de Add-In:
  - V19: `Portal V19\PublicAPI\V19.AddIn` (API monolítica).
  - V20: `Portal V20\PublicAPI\V20.AddIn`.
  - V21: `Portal V21\PublicAPI\V21\net48`.

### 2.1. Estado de compatibilidad

| Versión | Paquete | Icono en menú | Estado |
|---|---|---|---|
| V19 | `addin\dist\v19\TIAgentAI.AddIn.addin` | No | Compilado/publicado con SDK V19; ventana validada. |
| V20 | Se genera con `build.ps1 -TiaVersion 20` | Sí | Preparado; requiere TIA V20 + SDK, no incluido precompilado. |
| V21 | `addin\dist\v21\TIAgentAI.AddIn.addin` | Sí | Compilado/publicado; ventana y gateway probados con TIA V21 real. |

El proyecto MCP upstream incluye runtimes V19 y V21; el runtime V20 se construye desde sus fuentes en un equipo con TIA V20.

## 3. Instalación

### 3.1. Instalador .exe (recomendado)

Descarga `installer\dist\TIAgentAI-Setup-0.18.0.exe` y haz doble clic. No hay que escribir comandos ni copiar archivos. El asistente:

1. Detecta las versiones de TIA Portal instaladas (V19/V20/V21).
2. Instala el Add-In en los UserAddIns de V19/V21 detectadas y copia el gateway.
3. Detecta Node.js 18+ y la carpeta del TIA Portal Openness MCP. Si no la encuentra, avisa en la página del MCP y ofrece abrir la [última release del repositorio](https://github.com/urtziDV/TIA_Portal_Openness_MCP/releases/latest); también permite indicarla o continuar sin configurarla.
4. Actualiza `config.json` conservando claves y proveedores, y crea la entrada de desinstalación.

<p align="center"><img src="screenshots/tia-installer.png" alt="Asistente de instalación" width="560"></p>

*Asistente de instalación; la ruta se muestra enmascarada.*

<p align="center"><img src="screenshots/tia-installer-warning.png" alt="Aviso cuando no se detecta el MCP" width="360"></p>

<p align="center"><em>Si no se detecta el MCP, el asistente avisa y ofrece abrir la última release; la página mantiene el enlace directo.</em></p>

**No incluye Node.js ni el runtime MCP**: son requisitos externos que se detectan. Tampoco incluye el paquete V20 (requiere su SDK). El `.exe` no está firmado; Windows SmartScreen puede pedir confirmación («Más información» → «Ejecutar de todas formas»).

### 3.2. Instalación con PowerShell

Desde una terminal de PowerShell, en la carpeta del repositorio:

```powershell
.\install.ps1 -TiaMcpRoot "C:\ruta\a\TIA_Portal_Openness_MCP"
```

El script:

1. Detecta las versiones de TIA instaladas y, para cada una con SDK disponible, compila/publica el Add-In y lo copia a `%APPDATA%\Siemens\Automation\Portal V<versión>\UserAddIns\TIAgentAI.AddIn.addin`.
2. Copia el gateway a `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Crea o actualiza `%APPDATA%\TIAgentAI\config.json` conservando las claves existentes.
4. Rellena `tiaMcpVersions["19"|"20"|"21"]` con los runtimes que encuentre bajo `runtime\v19`, `runtime\v20`, `runtime\v21`.
5. Añade `portsByTiaVersion`, `tiaVersion` y los proveedores por defecto (incluido OpenAI).

El Add-In se compila con el `csc.exe` de .NET Framework y el Publisher de Siemens. El build usa una ruta local (`%LOCALAPPDATA%\TIAgentAI\addin-build\v<versión>`) porque el Publisher no carga ensamblados desde ubicaciones de red/Internet.

Si TIA V20 no está instalado, el script omite su paquete. Para añadirlo después, instala TIA V20 y su SDK, abre el runtime V20 del MCP y vuelve a ejecutar el script.

El parámetro `-TiaMcpExe "C:\...\runtime\v21\TiaMcpServer.exe"` sigue funcionando para configurar una sola versión. `-TiaMcpRoot` es el recomendado.

Si TIA Portal estaba abierto, **ciérralo antes de instalar o actualizar el Add-In**.

### 3.3. Instalación manual

1. Copia el paquete de tu versión:
   ```text
   addin\dist\v21\TIAgentAI.AddIn.addin  ->  %APPDATA%\Siemens\Automation\Portal V21\UserAddIns
   addin\dist\v19\TIAgentAI.AddIn.addin  ->  %APPDATA%\Siemens\Automation\Portal V19\UserAddIns
   ```
   Para V20, genera el paquete antes con `.\build.ps1 -TiaVersion 20`.
2. Copia la carpeta `gateway\` a `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Configura el motor MCP de tu versión:
   ```powershell
   cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
   node scripts\install-config.js "C:\ruta\a\TIA_Portal_Openness_MCP"
   ```
   Alternativamente, edita `tiaMcpVersions` en `%APPDATA%\TIAgentAI\config.json`; ejemplo en [../gateway/config.example.json](../gateway/config.example.json).

### 3.4. Activación en TIA Portal

1. Cierra TIA Portal por completo y vuelve a abrirlo.
2. Abre **primero el proyecto** y entra en la vista de proyecto.
3. Abre la tarjeta **Add-Ins → User Add-Ins**.
4. Si `TIAgentAI.AddIn.addin` aparece desactivado, activa su estado (check verde). Si TIA solicita reiniciar, reinicia.
5. TIA mostrará un aviso de confianza porque el Add-In no está firmado; instálalo solo desde una fuente que controles.

| Tarjeta Add-Ins | Menú contextual |
|---|---|
| <img src="screenshots/tia-addins-card.png" alt="Tarjeta Add-Ins" width="260"> | <img src="screenshots/tia-menu.png" alt="Menú contextual" width="230"> |

En V19 el menú contextual no muestra icono (la API de iconos existe desde V20). El icono sí aparece en la ventana del Add-In.

## 4. Primer uso

1. Con el proyecto abierto, haz clic derecho en el **árbol del proyecto** (por ejemplo, sobre el nodo raíz).
2. Elige **TIAgent AI** y después **Abrir TIAgent AI...**.
3. La ventana se abre en un hilo propio; puede tardar unos segundos en conectar con TIA y con el gateway.
4. En la cabecera verás:
   - **Proveedor** y **Modelo**;
   - **Nuevo chat** y **Configurar claves**;
   - el selector de **modo de acceso** (Solo lectura / Permiso con confirmación / Acceso completo);
   - el estado **TIA conectado · nombre del proyecto** y el estado de la sesión;
- los botones **Deshacer último cambio** (con modo escritura), **Auditoría**, **Documentar**, **Plantillas**, **Git**, **Registro** y el menú **Más**.
5. Si el proveedor no tiene clave, pulsa **Configurar claves** y añádela.
6. Escribe la consulta y pulsa **Enviar** o `Enter` (`Shift+Enter` añade una línea; `Ctrl+Enter` también envía).

### 4.1. Configurar proveedor y clave

En **Configurar claves**:

- **Proveedor**: DeepSeek, Claude, OpenAI, Gemini, Ollama o LM Studio.
- **Clave API**: se guarda cifrada con DPAPI en el gateway (salvo en los proveedores locales). El campo está oculto; déjalo vacío para conservar la clave actual.
- **Borrar la clave guardada**: elimina la clave de ese proveedor.
- **Base URL**: endpoint compatible con OpenAI. Normalmente no hace falta cambiarla.
- **Modelos**: lista separada por comas; se usan para el desplegable de modelos.
- **Modelo por defecto**: el que se selecciona al abrir.

En Windows la clave se cifra con DPAPI del usuario actual al guardarla en `%APPDATA%\TIAgentAI\config.json`. Si el archivo se copia a otro usuario o equipo no se puede descifrar; vuelve a escribir la clave. Las variables de entorno siguen siendo una alternativa para equipos compartidos:

```powershell
setx DEEPSEEK_API_KEY  "sk-..."
setx ANTHROPIC_API_KEY "sk-ant-..."
setx OPENAI_API_KEY    "sk-..."
setx GEMINI_API_KEY    "AIza..."
```

El gateway busca `apiKey` en el config y, si no existe, la variable indicada en `apiKeyEnv` (`DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `OPENAI_API_KEY`, `GEMINI_API_KEY`).

OpenAI viene predefinido con `https://api.openai.com/v1` y los modelos `gpt-4.1`, `gpt-4.1-mini`, `gpt-4o` y `gpt-4o-mini`. Los modelos de razonamiento que exigen `max_completion_tokens` no están soportados por la configuración actual, que envía `max_tokens`; usa la familia GPT-4.1/4o o adapta el gateway.

<p align="center"><img src="screenshots/tia-settings.png" alt="Configuración de proveedor" width="430"></p>

*Configuración del proveedor; en la captura, DeepSeek está seleccionado y la clave está guardada (el campo no la muestra).*

### 4.2. Modos de acceso

- El selector de **modo de acceso** está en la barra superior. Al abrir el Add-In el modo es **Solo lectura**.
- **Solo lectura**: el agente no recibe herramientas de escritura; cualquier intento de modificar el proyecto se rechaza.
- **Permiso con confirmación**: las herramientas de escritura piden aprobación antes de ejecutarse. La aprobación muestra la **herramienta** y los **argumentos** en dos pestañas: **Argumentos** y **Vista previa** (dry-run o diff). Puedes **Permitir**, **Denegar** o marcar **Recordar esta herramienta durante esta conversación**. Compilar y guardar no piden aprobación adicional.
- **Acceso completo**: el agente aplica los cambios sin pedir confirmación. Cada escritura sigue creando un **checkpoint** automático y puedes usar **Deshacer último cambio**. Actívalo solo si confías en la tarea; el selector se muestra en ámbar y el tooltip lo recuerda.
- El modo se mantiene en la sesión del gateway y el Add-In lo envía por `/api/mode`. No se guarda en `config.json`; al reiniciar el gateway vuelve a **Solo lectura**.
- Herramientas como `PlcBuildAndImport`, `ImportBlock`, `WritePlcSclSourceFile` o `SaveProject` quedan bloqueadas en Solo lectura y se ejecutan según el modo en los otros dos.
- Las herramientas de lectura se ejecutan sin preguntar en los tres modos.
- No hay herramientas de descarga/online al PLC, borrado, apertura/cierre/creación de proyecto, hardware, escritura HMI ni release. La lectura HMI sí está disponible.


<p align="center"><img src="screenshots/tia-mode.png" alt="Selector de modo de acceso" width="560"></p>

<p align="center"><em>Selector de modo: tres niveles de permiso; Acceso completo mantiene checkpoints y deshacer.</em></p>

<p align="center"><img src="screenshots/tia-approval.png" alt="Diálogo de aprobación de escritura" width="480"></p>

*Diálogo de aprobación con pestañas Argumentos y Vista previa. En la captura los argumentos son de ejemplo.*

### 4.3. Chat y sesión

- **Nuevo chat** limpia la conversación y el historial del gateway; no cambia el proyecto.
- **↻** vuelve a leer la configuración y el estado de TIA.
- **Listo.** indica que la petición ha terminado.
- El transcript usa texto coloreado: peticiones, cabeceras `TIAgent AI`, llamadas a herramientas y errores. El texto en streaming se vuelca por lotes para evitar saltos del scroll.
- Si cierras la ventana durante una petición, el gateway cancela la conexión. Al reabrir el Add-In se crea una ventana nueva; el historial del gateway se conserva hasta que pulses **Nuevo chat**.

<p align="center"><img src="gifs/tia-streaming.gif" alt="Demostración del streaming de TIAgent AI" width="600"></p>

*Demostración animada con texto de ejemplo: el volcado por lotes mantiene el auto-scroll sin mover el cuadro de entrada. El estado de TIA es real; no se llamó a ningún modelo ni se modificó el proyecto.*

### 4.4. Cambios seguros y auditoría

**Checkpoint y rollback**

- Antes de cada escritura aprobada, el gateway crea un checkpoint en `%LOCALAPPDATA%\TIAgentAI\checkpoints\<id>`.
- Guarda los bloques en XML, los tipos y las tablas de etiquetas; en TIA V20+ añade el texto legible `.s7dcl`. Si el proyecto está guardado, crea además un archivo `.zap` completo.
- La pestaña **Vista previa** del diálogo de aprobación muestra una simulación `dryRun` cuando la herramienta lo soporta y el diff del archivo para `WritePlcSclSourceFile`. En otras herramientas se muestra el plan y el diff se enseña después de aplicar.
- Tras aplicar el cambio, el diff completo no aparece por defecto: la actividad queda resumida en el chat. Si lo necesitas, activa **Más > Mostrar detalles técnicos**. El botón **Deshacer último cambio** restaura el estado anterior; requiere el modo escritura. Se conservan los últimos 20 checkpoints.
- El rollback restaura bloques, tipos, tablas y etiquetas, y elimina los objetos nuevos creados por el agente. Limitaciones: no soporta proyectos con **software units**; no restaura fuentes externas de TIA (sus herramientas no se exponen); pueden quedar carpetas vacías nuevas. El `.zap` sirve para recuperación manual completa.
- El rollback automático no se ejecuta si no se pudo crear el checkpoint completo; en ese caso el agente informa y no aplica el cambio.

**Auditoría**

- El botón **Auditoría** ejecuta un análisis de solo lectura y muestra el informe en el chat.
- Comprueba direcciones duplicadas, etiquetas sin comentario, tablas vacías, bloques inconsistentes y, como heurística, etiquetas o tipos que no aparecen en el texto de los bloques.
- No compila ni sustituye una revisión de seguridad. El uso de etiquetas y tipos no analiza HMI, runtime ni fuentes externas.

### 4.5. Acciones contextuales y documentación

**Acciones contextuales**

- En el árbol del proyecto de TIA Portal, pulsa con el botón derecho sobre un bloque, UDT, etiqueta o tabla y elige **TIAgent AI**.
- El submenú ofrece **Explicar selección con IA**, **Buscar usos de la selección**, **Documentar selección**, **Generar pruebas de la selección** y **Renombrar selección de forma segura...**.
- La ventana de chat se abre con la petición ya preparada y se envía automáticamente. Para las acciones de escritura se mantienen las aprobaciones y el checkpoint.
- El renombrado seguro solo está disponible para bloques, UDTs y tablas de etiquetas; pide el nombre nuevo y usa `RenamePlcObject` para actualizar las referencias. La herramienta de renombrado no admite etiquetas individuales ni dispositivos a través del rollback automático.
- Las acciones de solo lectura (explicar, buscar usos y documentar) funcionan en modo solo lectura.

**Documentación**

- El botón **Documentar** de la cabecera abre un diálogo para guardar el proyecto como Markdown (`.md`), HTML (`.html`) o Excel (`.xlsx`).
- Incluye resumen, bloques, lista de E/S, tablas y etiquetas, UDTs con sus campos, referencias textuales entre bloques y un anexo con el código exportado. En Excel se reparte en hojas (Resumen, Bloques, Entradas, Salidas, Etiquetas, UDTs, Campos UDT, Llamadas, Avisos y Código).
- La generación es de solo lectura y no modifica el proyecto. Las referencias entre bloques se detectan por búsqueda textual, por lo que son aproximadas; no sustituyen las referencias cruzadas de TIA Portal ni una revisión humana.
- Las pantallas, tags, conexiones y alarmas HMI se incluyen desde la versión 0.9.0 cuando el proyecto tiene software HMI.

### 4.6. Biblioteca de plantillas

- El botón **Plantillas** de la cabecera está disponible en modo escritura y abre un diálogo con seis FB: arranque de motor, válvula de dos bobinas, PID discreto simple, alarma con acuse/reset, máquina de estados de 4 pasos y gestión de modos.
- Elige la plantilla y el PLC; ajusta el nombre del bloque y el número (0 = siguiente libre) y, en el PID, Kp, Ki, Kd y el periodo de muestreo.
- Pulsa **Previsualizar y aplicar…**. Se genera una vista previa SCL y un documento `.s7dcl`; el diálogo de aprobación muestra el bloque y la vista previa. Al **Permitir**, se importa el bloque en la raíz de bloques, se compila y se guarda un checkpoint.
- El resultado (checkpoint, diff y errores de compilación si los hay) aparece en el chat. Con **Deshacer último cambio** se revierte la importación.
- No se sobrescriben bloques: el nombre y el número deben estar libres. Las plantillas son FB nuevos, sin DB de instancia automático. El PID es una implementación discreta sencilla sin anti-windup; las plantillas son puntos de partida y deben revisarse.

<p align="center"><img src="screenshots/tia-templates.png" alt="Biblioteca de plantillas de bloques" width="560"></p>

### 4.7. Git y trazabilidad

- El botón **Git** está disponible con TIA Portal conectado y un proyecto abierto; no necesita el modo escritura porque no modifica el proyecto.
- Indica el PLC, la carpeta del repositorio (o una subcarpeta suya), la subcarpeta de exportación (por defecto `tia-export`) y la opción **Preparar cambios (git add)**. Si marcas **Crear commit con el mensaje**, se prepara y confirma; nunca se hace push.
- La exportación se guarda en `<repositorio>/<subcarpeta>/<proyecto>/<PLC>/` con `blocks/` (`.s7dcl`/`.s7res` en V20+ o XML en V19), `types/` (XML), `tagtables/` (XML) y `manifest.json`. La carpeta gestionada se reemplaza en cada exportación para eliminar archivos de bloques borrados.
- Solo se exporta una carpeta gestionada por TIAgent AI: si la carpeta de destino existe sin `manifest.json` de TIAgent AI, se rechaza para no borrar archivos ajenos.
- Después de exportar se muestra el estado, el resumen y el diff contra HEAD, y el resultado del `git add`/commit. El commit usa un pathspec para incluir solo la carpeta exportada; los cambios ajenos que ya estuvieran preparados siguen en el índice.
- Para crear un commit, Git necesita `user.name` y `user.email` configurados. La rama y el repositorio raíz se resuelven con `git`. No se guarda un archivo `.zap`; el historial es de texto y reconstruible con Git.
- La comparación es la exportación actual frente a HEAD; los commits anteriores se consultan con las herramientas normales de Git.

### 4.8. HMI de solo lectura y documentación

- Con un HMI WinCC Unified o Basic en el proyecto, el botón **Documentar** incluye una sección HMI con resumen, pantallas y elementos, tags HMI con su binding, conexiones y alarmas discretas. En XLSX se añaden las hojas `HMI Pantallas`, `HMI Tags`, `HMI Alarmas` y `HMI Conexiones`.
- El agente puede consultar HMI en solo lectura (pantallas, tags, conexiones y alarmas) para explicar o auditar el programa. No hay herramientas HMI de escritura en el agente.
- Las alarmas discretas se leen en WinCC Unified. La lectura puede devolver avisos parciales (por ejemplo, una propiedad no accesible); el documento muestra los campos disponibles.
- **Límite:** la escritura HMI (crear pantallas, alarmas o bindings) no está expuesta todavía porque el MCP no ofrece una restauración automática y completa de todos los objetos HMI; no se activa una escritura que no se pueda deshacer.
- PLCSIM V21 sigue pendiente de instalación en el entorno de validación; el punto 7 del roadmap no está cerrado.

### 4.9. Modelos locales, claves y registro de auditoría

- En **Configurar claves** aparecen **Ollama (local)** y **LM Studio (local)**. No necesitan clave API; el campo de clave se deshabilita.
  - Ollama: `http://127.0.0.1:11434/v1`.
  - LM Studio: `http://127.0.0.1:1234/v1`.
- El servidor local debe estar arrancado y el modelo cargado. Cambia **Modelos** y **Modelo por defecto** por el nombre exacto que muestra el servidor (por ejemplo, `qwen2.5-coder:7b` o el modelo cargado en LM Studio). TIAgent AI no instala ni descarga modelos.
- Las claves API de proveedores remotos se cifran con DPAPI (Windows, usuario actual) al guardarse en `config.json`. El archivo no contiene la clave en claro. Si se copia a otro usuario/equipo, hay que volver a introducirla.
- **Registro** muestra las últimas entradas de `%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`: inicio de llamada, aprobaciones (permitida/denegada), resultado y checkpoint. Los argumentos se resumen y las claves se enmascaran. El registro es local y no se sube a ningún servidor.
- El registro incluye las herramientas de solo lectura y las de escritura; sirve para revisar qué hizo el agente y qué aprobó el usuario.
- La escritura HMI sigue pendiente; el contexto local del proyecto se describe en 4.11.

### 4.10. Historial y mejoras de uso

- **Historial persistente**: el gateway guarda la conversación por proyecto en `%APPDATA%\TIAgentAI\chats\<proyecto>.json` y el Add-In la muestra al abrir la ventana como «Historial anterior». El agente conserva el contexto al reabrir o reiniciar el gateway. **Nuevo chat** borra el historial del proyecto actual.
- **Más**:
  - **Exportar conversación…** (Ctrl+E): guarda el transcript en Markdown.
  - **Buscar en la conversación…** (Ctrl+F) y **F3**: busca el siguiente resultado sin distinguir mayúsculas.
  - **Plantillas de prompt**: inserta prompts de ejemplo en el cuadro de texto.
  - **Atajos de teclado**: muestra la lista de atajos.
- Atajos: Enter envía, Shift+Enter añade una línea, Ctrl+Enter también envía, Ctrl+N inicia un chat nuevo, Ctrl+L lleva al cuadro de texto, Ctrl+E exporta y Ctrl+F/F3 buscan.
- Cuando el gateway termina una respuesta y la ventana no tiene el foco, la barra de tareas parpadea (aviso de tarea).
- El historial es local y contiene conversación y contexto de herramientas; no se sube a ningún servidor. Para compartirlo, expórtalo antes a Markdown.
- La interfaz en inglés está disponible (4.12); el navegador de varios chats guardados sigue pendiente.

### 4.11. Contexto local indexado

- **Documentar** en Markdown guarda además un índice local de la documentación en `%APPDATA%\TIAgentAI\context\<proyecto>.json`. **Más > Indexar contexto del proyecto** hace lo mismo directamente.
- El agente puede usar la herramienta de solo lectura `SearchProjectContext`: busca por palabras (sin distinguir mayúsculas ni acentos) y devuelve fragmentos con su sección. No requiere aprobación ni crea checkpoint.
- El índice es local y no se envía a ningún servidor. Es una búsqueda por palabras clave, no un índice semántico con embeddings ni una base vectorial.
- Si no hay índice, el agente pedirá indexar la documentación. Vuelve a indexar después de cambios importantes; la documentación se regenera al indexar.
- Qué puede encontrar: bloques, código exportado, etiquetas, UDTs, HMI y secciones de la documentación generada.

### 4.12. Interfaz en inglés

- En el menú **Más** pulsa **Cambiar interfaz a inglés**; el texto cambia a **Switch interface to Spanish** y se guarda la preferencia en `%APPDATA%\TIAgentAI\ui-language.txt`. Vuelve a pulsarlo para cambiar a español.
- Se traducen la ventana de chat, el menú **Más**, Ajustes, Plantillas, Git, Aprobaciones, Prompts y los mensajes principales. El menú contextual de TIA Portal se actualiza al reiniciar TIA.
- Los informes generados por el gateway (auditoría, documentación, Git) y las respuestas del agente pueden seguir en español; la traducción cubre la interfaz del Add-In.
- Para forzar el idioma en pruebas: variable de entorno `TIAGENT_AI_UI_LANG=en` (o `es`).

### 4.13. Interfaz modernizada

- La ventana usa un shell tipo Fluent: barra lateral oscura con accesos, topbar con proveedor/modelo y chips de estado, tarjeta de conversación, compositor redondeado y bienvenida centrada.
- La bienvenida ofrece **Resumir proyecto**, **Auditar** y **Documentar**: rellenan el cuadro de texto; no envían solas ni cambian el modo de escritura.
- Los botones tienen estados hover, foco y deshabilitado; se conserva Enter para enviar (Shift+Enter nueva línea; Ctrl+Enter también), los atajos, la aprobación y el resto de funciones.
- El conmutador de idioma sigue en **Más**; el menú contextual de TIA se actualiza al reiniciar y los informes del gateway pueden seguir en español.

### 4.14. Respuestas con Markdown

- El texto del asistente se renderiza en la ventana: títulos, **negritas**, *cursivas*, listas, tablas alineadas, código, citas, enlaces y checkboxes.
- Se actualiza mientras llega el streaming; no hay que esperar a que termine la respuesta. El historial cargado también se renderiza.
- Los mensajes del usuario se muestran como texto plano. **Exportar conversación** sigue generando el bloque de texto de la transcripción.
- Para el renderizado se usa un pequeño componente propio de WinForms, sin dependencias externas; las tablas usan tabuladores nativos.

<p align="center"><img src="screenshots/tia-markdown.png" alt="Respuesta del asistente con Markdown renderizado" width="560"></p>

<p align="center"><em>El asistente con Markdown: título, listas, negritas, código y tabla.</em></p>

### 4.15. Dictado por voz

- El botón de **micrófono** está entre el cuadro de texto y **Enviar**.
- Pulsa el micrófono para empezar: el botón se vuelve azul con el icono de parada y el estado muestra «Escuchando…». Habla con normalidad; cada frase reconocida se añade al cuadro de texto.
- Pulsa otra vez el micrófono para detener el dictado. El texto no se envía automáticamente: revísalo y pulsa **Enter** o **Enviar**; `Shift+Enter` añade una línea.
- El dictado se detiene al enviar, iniciar un chat nuevo, cambiar el idioma de la interfaz o ejecutar otra operación del asistente.
- Usa el reconocedor de escritorio de **Windows** y el idioma de la interfaz (es-ES o en-US; si no está instalado, usa otro reconocedor disponible). No usa el gateway, el modelo del chat ni servicios de voz externos.
- Necesita un micrófono y un paquete de voz de Windows. Si falta alguno, TIAgent AI muestra un aviso; revisa **Configuración > Hora e idioma > Voz**.
- Los nombres técnicos pueden reconocerse de forma imperfecta. El texto queda en el cuadro para corregirlo antes de enviarlo.
- El audio se procesa localmente por Windows; no se envía al proveedor del modelo. Solo el texto que envías llega al gateway y al modelo.

### 4.16. Actividad del asistente y detalles técnicos

- Cada herramienta se muestra como una línea de actividad legible. Mientras se ejecuta verás, por ejemplo, «Leyendo el bloque FB_Control_Zona…»; al terminar se actualiza a «✓ Bloque FB_Control_Zona leído.» en la misma línea.
- El chat no muestra argumentos JSON, resultados crudos, nombres internos de herramientas ni volcados de datos. El estado superior indica la acción en curso.
- Los cambios aplicados se resumen en la actividad; el diff completo no se muestra por defecto.
- **Más > Mostrar detalles técnicos** activa las líneas técnicas, el JSON y los diffs de los mensajes siguientes de la sesión. Está desactivado por defecto; el conmutador no modifica el proyecto.
- El registro permanente de auditoría sigue disponible en **Registro**.
- El agente recibe instrucciones para explicar en una o dos frases qué va a comprobar o cambiar, resumir después el resultado y no reproducir salidas crudas de las herramientas.
- La actividad mostrada en el chat es un resumen para el usuario; el agente sigue recibiendo los resultados técnicos completos para razonar y corregir.

<p align="center"><img src="screenshots/tia-activity.png" alt="Actividad legible del asistente" width="560"></p>

<p align="center"><em>Ejemplo de actividad limpia: el JSON técnico no se muestra en el chat.</em></p>

## 5. Configuración y rutas

| Elemento | Ruta |
|---|---|
| Add-In instalado | `%APPDATA%\Siemens\Automation\Portal V<versión>\UserAddIns\TIAgentAI.AddIn.addin` |
| Gateway instalado | `%LOCALAPPDATA%\TIAgentAI\gateway` |
| Configuración del gateway | `%APPDATA%\TIAgentAI\config.json` |
| Logs | `%LOCALAPPDATA%\TIAgentAI\logs` (`addin.log`, `gateway.log`, `gateway.err.log`, `tia-mcp.log`) |
| Checkpoints | `%LOCALAPPDATA%\TIAgentAI\checkpoints` (últimos 20) |
| Paquetes del repositorio | `addin\dist\v19\...`, `addin\dist\v21\...` (V20 se genera) |

El gateway escucha solo en `127.0.0.1`. Puertos por defecto:

| TIA Portal | Puerto |
|---|---|
| V21 | 47821 |
| V19 | 47831 |
| V20 | 47832 |

El Add-In compilado para una versión arranca su gateway en el puerto correspondiente y le pasa la versión. Así pueden convivir instancias de V19 y V21; las claves y proveedores se comparten en el mismo `config.json`.

### 5.1. Motores TIA Portal Openness MCP

El gateway usa `tiaMcpVersions`:

```json
"tiaVersion": "21",
"portsByTiaVersion": { "19": 47831, "20": 47832, "21": 47821 },
"tiaMcpVersions": {
  "19": {
    "exe": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v19\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "19", "--profile", "full", "--allow-write"],
    "cwd": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v19"
  },
  "20": {
    "exe": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v20\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "20", "--profile", "full", "--allow-write"],
    "cwd": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v20"
  },
  "21": {
    "exe": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v21\\TiaMcpServer.exe",
    "args": ["--tia-major-version", "21", "--profile", "full", "--allow-write"],
    "cwd": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v21"
  }
}
```

`tiaMcp` es el objeto antiguo equivalente a V21 y se mantiene por compatibilidad. Al arrancar, el gateway elige la entrada de la versión activa (`TIAGENT_AI_TIA_VERSION` si el Add-In la pasa; si no, `tiaVersion`).

Para volver a rellenar las rutas:

```powershell
.\install.ps1 -SkipBuild -TiaMcpRoot "C:\ruta\a\TIA_Portal_Openness_MCP"
```

o:

```powershell
cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
node scripts\install-config.js "C:\ruta\a\TIA_Portal_Openness_MCP"
```

### 5.2. Proveedores y modelos

La lista y los endpoints son editables en `config.json` o desde la ventana. Los modelos incluidos por defecto son ejemplos; si un proveedor los renombra, escribe el identificador vigente.

Endpoints usados:

- DeepSeek: `https://api.deepseek.com`
- Claude/Anthropic: `https://api.anthropic.com/v1` (capa compatible con OpenAI)
- OpenAI: `https://api.openai.com/v1`
- Gemini: `https://generativelanguage.googleapis.com/v1beta/openai`

## 6. Seguridad y privacidad

- El tráfico **Add-In ↔ gateway** es local (`127.0.0.1`), sin TLS ni autenticación. Es una herramienta de escritorio para un usuario.
- El gateway inicia el servidor TIA Portal Openness MCP con `--allow-write`; la **política del gateway** filtra las herramientas que se ofrecen al modelo y las aprobaciones protegen las escrituras.
- Las claves API no se incluyen en el repositorio. En Windows se cifran con DPAPI del usuario actual en `config.json`; si el archivo se copia a otro usuario/equipo no se puede descifrar.
- Las peticiones y los resultados de herramientas se envían al proveedor del modelo. Revisa qué información es aceptable enviar. Con Ollama o LM Studio el modelo se ejecuta en tu endpoint local.
- El registro de auditoría es local (`%LOCALAPPDATA%\TIAgentAI\logs\audit.jsonl`) y puede contener nombres de proyecto, herramientas y resúmenes de argumentos/resultados; revísalo antes de compartirlo.
- La ventana se ejecuta en un hilo STA propio dentro del proceso de Add-In de TIA; no bloquea la interfaz principal de TIA.
- El Add-In no está firmado. La tarjeta Add-Ins muestra «Unsigned» y TIA pide confianza.
- Las herramientas de descarga/online al PLC, borrado, apertura/cierre/creación de proyecto, hardware, escritura HMI y release están excluidas. La lectura HMI sí está expuesta.

## 7. Solución de problemas

### No aparece el menú TIAgent AI

- Comprueba que el Add-In está **activo** (check verde) en la tarjeta **Add-Ins → User Add-Ins**.
- Verifica que instalaste el paquete de **tu versión** de TIA: `Portal V<versión>\UserAddIns`.
- Cierra y abre TIA; a veces la tarjeta necesita un reinicio tras copiar el paquete.
- Confirma que estás en el **árbol del proyecto** y no en la página Start.

### La ventana no conecta con TIA

- **Abre el proyecto antes de usar el Add-In.** Si estás en la página Start, el MCP puede no tener proyecto o crear un proyecto vacío `Project1`. En ese caso, ciérralo sin guardar y abre primero el proyecto de trabajo.
- Comprueba que existe el runtime MCP de tu versión en `tiaMcpVersions["<versión>"]` y que el archivo `TiaMcpServer.exe` existe.
- Revisa `%LOCALAPPDATA%\TIAgentAI\logs\gateway.log` y `tia-mcp.log`; el gateway registra la versión activa y el motor elegido.
- Prueba el servidor TIA MCP por separado si lo tienes instalado.

### No arranca el gateway o el Add-In conecta con el gateway equivocado

- Comprueba Node.js:
  ```powershell
  & "C:\Program Files\nodejs\node.exe" --version
  ```
- La ventana muestra «Gateway no disponible» si no encuentra `node.exe` o `%LOCALAPPDATA%\TIAgentAI\gateway\server.js`.
- Revisa que el puerto de tu versión esté libre: 47821 (V21), 47831 (V19), 47832 (V20). Los puertos se cambian en `portsByTiaVersion`.
- Revisa `addin.log` y `gateway.err.log`.

### La ventana aparece vacía o «No responde»

- Usa la versión **0.18.0** o superior. La ventana se muestra en un hilo STA propio con `Application.Run`; las versiones iniciales podían quedarse colgadas en el hilo de comando de TIA.
- Si acabas de actualizar el Add-In, cierra TIA por completo y vuelve a abrirlo.
- Revisa el log `addin.log`; registra el arranque de la ventana y del gateway.

### Error de clave o de modelo

- Abre **Configurar claves**; el campo de estado indica si hay clave.
- Si cambiaste de modelo, selecciona uno de la lista o escribe el identificador correcto.
- Revisa el mensaje de error del proveedor en el transcript.
- En OpenAI, comprueba que el modelo elegido admite `max_tokens`; si es un modelo de razonamiento que exige `max_completion_tokens`, usa GPT-4.1/4o o adapta el gateway.

### Aprobaciones

- Si una escritura no se ejecuta, mira si el diálogo de aprobación está pendiente; **Denegar** deja la herramienta sin ejecutar y el modelo recibe la denegación.
- En modo **Solo lectura** las escrituras se rechazan directamente; cambia a **Permiso con confirmación** o **Acceso completo**.
- La opción **Recordar** solo existe en **Permiso con confirmación** y afecta a la conversación actual del gateway; **Acceso completo** no muestra diálogos de aprobación.

### Windows SmartScreen avisa al abrir el instalador

- El instalador `.exe` no está firmado. Windows SmartScreen puede mostrar «Windows protegió tu PC»; pulsa **Más información** y después **Ejecutar de todas formas**.
- Si el equipo tiene una política corporativa que bloquea ejecutables sin firma, pide a tu administrador que firme el instalador o permita su ruta.

### El Publisher falla al compilar

- El Publisher de Siemens debe cargar el DLL desde una ruta **local**; `build.ps1` ya usa `%LOCALAPPDATA%\TIAgentAI\addin-build\v<versión>`.
- Comprueba que está instalado el SDK de la versión:
  - V19: `Portal V19\PublicAPI\V19.AddIn`.
  - V20: `Portal V20\PublicAPI\V20.AddIn`.
  - V21: `Portal V21\PublicAPI\V21\net48`.
- En V19, compila solo contra el SDK `V19.AddIn`; referenciar además `Siemens.Engineering.dll` duplica `IEngineeringObject`.
- No ejecutes el Publisher directamente desde una carpeta de red o una zona marcada como Internet.

### No hay paquete V20

- Este repositorio incluye paquetes precompilados V19 y V21. V20 se genera en un equipo con TIA Portal V20 y su SDK: `.\build.ps1 -TiaVersion 20 -Install`.
- El runtime MCP V20 también debe existir; constrúyelo desde el proyecto `TIA_Portal_Openness_MCP` con TIA V20 instalado.

## 8. Desinstalación

Si instalaste con el `.exe`, puedes desinstalar desde **Configuración → Aplicaciones → Aplicaciones instaladas → TIAgent AI**. Se quitan el Add-In, el gateway y la documentación, pero se conserva `config.json` con claves y proveedores.

Procedimiento manual equivalente:

1. Cierra TIA Portal.
2. Elimina el paquete de cada versión instalada:
   ```text
   %APPDATA%\Siemens\Automation\Portal V19\UserAddIns\TIAgentAI.AddIn.addin
   %APPDATA%\Siemens\Automation\Portal V20\UserAddIns\TIAgentAI.AddIn.addin
   %APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin
   ```
3. Si quieres conservar claves y configuración, guarda `%APPDATA%\TIAgentAI\config.json`; para borrar todo, elimina también `%APPDATA%\TIAgentAI` y `%LOCALAPPDATA%\TIAgentAI`.
4. Si el gateway sigue arrancado, cierra su proceso Node o llama a `POST http://127.0.0.1:<puerto>/api/shutdown` antes de borrar la carpeta. El puerto es 47821, 47831 o 47832 según la versión.

## 9. Desarrollo y compilación

```powershell
# Compilar y publicar el Add-In sin instalar
cd addin
.\build.ps1 -TiaVersion 21
.\build.ps1 -TiaVersion 19

# Compilar, publicar e instalar en su UserAddIns
.\build.ps1 -TiaVersion 21 -Install

# V20 en un equipo con TIA V20 y su SDK
.\build.ps1 -TiaVersion 20

# Instalador .exe (requiere Inno Setup 6.7+)
cd ..\installer
.\build-installer.ps1

# Pruebas del gateway con LLM simulado y TIA real
cd ..\test
.\run-integration.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

El repositorio incluye las fuentes completas del Add-In y del gateway, el icono, los manifiestos V19/V20/V21, los paquetes V19/V21, los manuales, las capturas y el instalador. Para generar el instalador se necesita Inno Setup 6.7 o superior. La prueba de integración necesita TIA Portal abierto con un proyecto.

## 10. Licencia

MIT. Consulta [../LICENSE](../LICENSE). TIA Portal y SIMATIC son marcas de Siemens AG; este proyecto no tiene relación con Siemens. La dependencia [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP) se distribuye por separado.

Repositorio: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
