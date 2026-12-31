<p align="center">
  <img src="docs/screenshots/tia-icon.png" alt="Icono de TIAgent AI" width="110">
</p>

<h1 align="center">TIAgent AI</h1>

<p align="center">
  <strong>Agente IA multi-proveedor dentro de TIA Portal V21</strong><br>
  DeepSeek · Claude · Gemini, con lectura y escritura controlada del proyecto.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-0.3.0-blue" alt="Versión 0.3.0">
  <img src="https://img.shields.io/badge/TIA%20Portal-V21-orange" alt="TIA Portal V21">
  <img src="https://img.shields.io/badge/licencia-MIT-green" alt="Licencia MIT">
  <img src="https://img.shields.io/badge/C%23-.NET%204.8-512BD4" alt="C# .NET Framework 4.8">
  <img src="https://img.shields.io/badge/Node.js-18%2B-339933" alt="Node.js 18+">
</p>

<p align="center">
  <a href="README_EN.md">English README</a> ·
  <a href="docs/MANUAL_USUARIO_ES.md">Manual de usuario (ES)</a> ·
  <a href="docs/USER_MANUAL_EN.md">User manual (EN)</a> ·
  <a href="CHANGELOG.md">Cambios</a>
</p>

---

## Qué es

**TIAgent AI** es un Add-In para **TIA Portal V21** que abre una ventana de chat dentro de la propia estación de ingeniería. La ventana habla con un **gateway local** que conecta con **DeepSeek, Claude o Gemini** y con el servidor **TIA Portal Openness MCP**. El agente puede consultar el proyecto abierto, crear o modificar bloques SCL/LAD/DB, etiquetas, UDTs y fuentes externas, compilar y guardar.

El Add-In no accede directamente a Openness: delega en el gateway y en el servidor MCP. Así el modelo puede trabajar con las herramientas del servidor sin exponer TIA al exterior: todo el tráfico local queda en `127.0.0.1`.

> Versión de este repositorio: **0.3.0**  
> Entorno probado: **TIA Portal V21** (Windows 10/11), CPU S7-1200 1214C de un proyecto de ejemplo.  
> Lenguajes: **C# 5 / .NET Framework 4.8** (Add-In), **JavaScript / Node.js 18+** (gateway), **PowerShell** (instalador y pruebas).

## Capturas

<p align="center">
  <img src="docs/screenshots/tia-chat.png" alt="Ventana de chat de TIAgent AI en TIA Portal V21" width="760">
</p>

<p align="center"><em>Ventana del Add-In: proveedor, modelo, modo de escritura, estado de TIA, chat y entrada. Captura con el nombre del proyecto enmascarado.</em></p>

| Menú contextual del proyecto | Tarjeta Add-Ins de TIA Portal |
|---|---|
| <img src="docs/screenshots/tia-menu.png" alt="Menú contextual TIA con TIAgent AI" width="230"> | <img src="docs/screenshots/tia-addins-card.png" alt="Tarjeta Add-Ins con TIAgentAI activo" width="260"> |

El icono propio aparece en la ventana y en la acción del submenú contextual (API de TIA Portal V20+).

## Características

- Chat en ventana WinForms nativa, con **streaming SSE** y varias herramientas por turno.
- Proveedores: **DeepSeek**, **Claude (Anthropic)** y **Gemini (Google)**; endpoints y modelos editables.
- **Modo solo lectura por defecto**. Las herramientas de escritura piden aprobación; la opción «Permitir cambios en el proyecto (con confirmación)» habilita el modo escritura.
- **Aprobaciones** con herramienta y argumentos visibles y opción de recordar la herramienta durante la conversación.
- Ajustes de proveedor desde el propio Add-In: clave API, URL, modelos y modelo por defecto.
- Catálogo curado de herramientas: consulta, importación, generación, compilación y guardado. Sin descargas a PLC, online, borrado, apertura/cierre de proyecto, hardware, HMI ni release.
- Gateway local sin dependencias npm (solo Node.js) que enlaza el Add-In con **TIA Portal Openness MCP**.
- Instalador PowerShell, build reproducible y pruebas de integración con LLM simulado y TIA real.
- Interfaz en español y manuales en español e inglés.
- Licencia MIT.

## Arquitectura

```mermaid
flowchart LR
    subgraph W["Mismo PC de ingeniería"]
        UI["TIAgent AI Add-In<br/>WinForms .NET 4.8<br/>hilo STA + bucle de mensajes"]
        GW["Gateway Node.js<br/>127.0.0.1:47821"]
        MCP["TIA Portal Openness MCP<br/>proceso aparte"]
        TIA["TIA Portal V21<br/>proyecto abierto"]
        UI <-->|"HTTP / SSE"| GW
        GW <-->|"MCP stdio"| MCP
        MCP <-->|"Openness"| TIA
    end
    GW -->|"HTTPS"| DS["DeepSeek"]
    GW -->|"HTTPS"| AN["Claude / Anthropic"]
    GW -->|"HTTPS"| GG["Gemini / Google"]
```

- **Add-In**: `Siemens.Engineering.AddIn.Loader.x64.exe` lo carga; la ventana se crea en un hilo STA propio para no bloquear la UI de TIA.
- **Gateway**: Node.js, escucha solo en `127.0.0.1:47821`, mantiene la sesión y el stream SSE.
- **TIA Portal Openness MCP**: dependencia externa de [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). Se arranca con `--tia-major-version 21 --profile full --allow-write`; el gateway filtra las herramientas que llegan al modelo.
- **Modelos**: la petición HTTP sale del gateway hacia el proveedor elegido. Las claves API no se envían a Siemens ni se incluyen en el repositorio.

## Requisitos

- TIA Portal **V21** (probado con la interfaz en inglés y un proyecto S7-1200).
- Windows 10/11 y .NET Framework 4.8 (el Add-In).
- **Node.js 18 o superior** (probado con 25.8.1).
- **TIA Portal Openness MCP** (servidor `TiaMcpServer.exe`), por ejemplo desde [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). No se incluye en este repositorio.
- Para compilar el Add-In: TIA Portal V21 instalado (SDK de Add-In en `PublicAPI\V21\net48`); el script usa `csc.exe` de .NET Framework 4.8 y el Publisher de Siemens.
- Clave API del proveedor que vayas a usar (DeepSeek, Anthropic o Google).

## Instalación rápida

```powershell
git clone https://github.com/urtziDV/TIAGent-AI.git
cd TIAGent-AI
.\install.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

El instalador:

1. Compila y publica el Add-In (`addin\TIAgentAI.AddIn.addin`) y lo copia a `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns`.
2. Copia el gateway a `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Crea `%APPDATA%\TIAgentAI\config.json` si no existe y configura `tiaMcp.exe` con la ruta indicada.

Si solo quieres instalar el paquete ya compilado, copia `addin/TIAgentAI.AddIn.addin` a `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns` y ejecuta el gateway desde `gateway/` (o usa `install.ps1 -SkipBuild`).

Después:

1. **Cierra TIA Portal por completo** si estaba abierto.
2. Abre TIA Portal y **abre primero el proyecto** (es importante hacerlo antes de usar el Add-In).
3. En la tarjeta **Add-Ins → User Add-Ins**, activa `TIAgentAI.AddIn.addin` si aparece desactivado. Si TIA lo pide, reinicia.
4. Clic derecho en el **árbol del proyecto** → **TIAgent AI** → **Abrir TIAgent AI...**
5. En **Configurar claves**, introduce la API key del proveedor y el modelo.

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
| Proveedor y modelo | ventana del Add-In o `config.json` | DeepSeek, Claude y Gemini vienen predefinidos; los endpoints y modelos son editables. |
| Clave API | «Configurar claves» o variables de entorno | `DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`. En `config.json` se guarda en texto plano si usas la ventana. |
| TIA Portal Openness MCP | `tiaMcp.exe` y `tiaMcp.cwd` en `config.json` | El instalador lo rellena con `-TiaMcpExe`. También puedes usar la variable `TIAGENT_AI_TIA_MCP` al crear la configuración. |
| Modo de escritura | casilla «Permitir cambios...» en la ventana | Solo sesión actual; por defecto solo lectura. |
| Puerto | `port` (47821) | El gateway solo escucha en `127.0.0.1`. |

Ejemplo de configuración sin claves: [gateway/config.example.json](gateway/config.example.json).

## Seguridad

- El gateway escucha **solo en 127.0.0.1**. No lo publiques en la red.
- Sin autenticación entre Add-In y gateway: es una herramienta para un único usuario en su PC.
- Las escrituras requieren **aprobación explícita** en la ventana, y cada herramienta muestra sus argumentos.
- El modo por defecto es **solo lectura**.
- Las claves API pueden guardarse en texto plano en `config.json`; para producción/equipos compartidos usa variables de entorno.
- El Add-In no está firmado. TIA muestra un aviso de confianza; instálalo solo desde una fuente que controles.
- El LLM recibe las consultas y los resultados de las herramientas que se le envían. No pegues secretos que no quieras compartir con el proveedor.
- Están excluidas las herramientas de descarga/online, borrado, apertura/cierre/creación de proyecto, hardware, HMI y release.

## Estado y pruebas

- Gateway: pruebas de integración con un **LLM simulado** y el **MCP real** contra un proyecto TIA abierto; 7/7 escenarios (lectura, árbol, escritura con aprobación, denegación, guardado bloqueado en solo lectura, compilación, tags y varias herramientas en un turno).
- Add-In: ventana comprobada en TIA Portal V21 con un proyecto real y una conversación con **DeepSeek**.
- Para reproducir las pruebas del gateway:

```powershell
.\test\run-integration.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

Necesitas **TIA Portal abierto con un proyecto** y la ruta del `TiaMcpServer.exe`. El script arranca el gateway en el puerto 47822 y un LLM simulado en el 47900.

## Estructura del repositorio

```text
TIAGent-AI/
├─ addin/
│  ├─ src/                         C# del Add-In (WinForms, gateway client, aprobaciones)
│  ├─ assets/                      Icono .ico/.png y generador
│  ├─ build.ps1                    Compila y publica con csc + Publisher
│  ├─ PackageConfiguration.xml     Manifiesto del paquete .addin
│  └─ TIAgentAI.AddIn.addin        Paquete compilado
├─ gateway/
│  ├─ server.js                    Servidor HTTP + SSE
│  ├─ lib/                         Configuración, agente y cliente TIA MCP
│  ├─ public/index.html            UI web opcional de pruebas
│  ├─ test/                        LLM simulado y pruebas de integración
│  └─ config.example.json
├─ test/                           Lanzador de integración y config mock
├─ docs/                           Manuales ES/EN y capturas
├─ install.ps1
├─ LICENSE
└─ CHANGELOG.md
```

## Desarrollo

```powershell
# Compilar y publicar el Add-In (sin instalar)
cd addin
.\build.ps1

# Compilar, publicar e instalar en UserAddIns
.\build.ps1 -Install

# Gateway
cd ..\gateway
node server.js
```

El `build.ps1` compila en `%LOCALAPPDATA%\TIAgentAI\addin-build` (zona local de Windows) y publica el `.addin` en `addin\TIAgentAI.AddIn.addin`. El Publisher de Siemens requiere que el ensamblado se cargue desde una ruta local; por eso no se compila directamente en el directorio de trabajo si está en una zona de Internet.

## Limitaciones conocidas

- El Add-In no modifica el layout de TIA: abre una ventana WinForms externa, no un panel acoplado.
- Requiere **TIA Portal y un proyecto abiertos** en la vista de proyecto. No lo uses desde la página Start ni con TIA cerrado.
- La interfaz del Add-In está en español; los manuales están en español e inglés.
- El servidor **TIA Portal Openness MCP** es una dependencia separada; no se redistribuye.
- El Add-In está pensado para TIA Portal V21. La API de iconos del menú contextual existe desde V20, pero esta versión se compila contra el SDK de V21.
- Las herramientas disponibles y el comportamiento de «solo lectura» dependen de la política del gateway; no están pensadas para PLC en producción ni para descargas online.

## Licencia y créditos

Este proyecto se publica bajo **MIT**: consulta [LICENSE](LICENSE).

- TIA Portal, SIMATIC y S7 son marcas de Siemens AG. Este proyecto no está afiliado ni respaldado por Siemens.
- El servidor MCP usado como dependencia es [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP), con su propia licencia y requisitos.
- Las claves API, los proyectos TIA y los binarios de Siemens no se incluyen en este repositorio.

Repositorio: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
