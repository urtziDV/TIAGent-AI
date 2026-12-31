# Manual de usuario — TIAgent AI

**Versión 0.3.0** · TIA Portal V21 · Add-In WinForms + gateway local Node.js

[README](../README.md) · [English manual](USER_MANUAL_EN.md) · [Cambios](../CHANGELOG.md)

> TIAgent AI es un proyecto independiente. TIA Portal, SIMATIC y S7 son marcas de Siemens AG; este proyecto no está afiliado ni respaldado por Siemens.

## 1. Qué hace

TIAgent AI añade **TIAgent AI** al menú contextual del árbol de proyecto de TIA Portal. Al pulsar **Abrir TIAgent AI...** se abre una ventana de chat en un hilo propio. Desde ella puedes:

- consultar el proyecto abierto: árbol, dispositivos, bloques, tags, UDTs, fuentes, lógica, referencias cruzadas;
- generar o modificar bloques SCL/LAD/DB, tags, UDTs y fuentes externas;
- compilar y diagnosticar;
- guardar el proyecto;
- trabajar con DeepSeek, Claude o Gemini, cambiando de proveedor y modelo.

Por defecto el agente está en **solo lectura**. Para que escriba hay que marcar «Permitir cambios en el proyecto (con confirmación)» y aprobar cada herramienta de escritura en un diálogo.

<p align="center"><img src="screenshots/tia-chat.png" alt="Ventana de TIAgent AI" width="760"></p>

*Ventana del Add-In. En la captura el nombre del proyecto aparece enmascarado.*

## 2. Requisitos

- **TIA Portal V21** abierto con un **proyecto** (y en vista de proyecto).
- Windows 10/11.
- **Node.js 18+** (probado con 25.8.1). El gateway no necesita `npm install`.
- **TIA Portal Openness MCP** (servidor `TiaMcpServer.exe`): dependencia externa, por ejemplo [urtziDV/TIA_Portal_Openness_MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP). No se incluye en este repositorio.
- Una clave API del proveedor que vayas a usar (DeepSeek, Anthropic o Google) o variables de entorno equivalentes.
- Solo si vas a compilar el Add-In: TIA Portal V21 instalado con su Public API (`...\Portal V21\PublicAPI\V21\net48`).

## 3. Instalación

### 3.1. Instalación automática

Desde una terminal de PowerShell, en la carpeta del repositorio:

```powershell
.\install.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

El script:

1. Compila y publica el Add-In y copia `TIAgentAI.AddIn.addin` a `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns`.
2. Copia el gateway a `%LOCALAPPDATA%\TIAgentAI\gateway`.
3. Crea `%APPDATA%\TIAgentAI\config.json` si no existe.
4. Escribe en el config la ruta del servidor MCP (`tiaMcp.exe`) y su carpeta (`tiaMcp.cwd`).
5. Elimina el antiguo paquete de prueba `TiaAgente.AddIn.addin`, si existe.

El Add-In se compila con el `csc.exe` de .NET Framework y el Publisher de Siemens. El script de compilación usa una ruta local (`%LOCALAPPDATA%\TIAgentAI\addin-build`) porque el Publisher de Siemens no carga ensamblados desde ubicaciones de red/Internet.

Si TIA Portal estaba abierto, **ciérralo antes de instalar o actualizar el Add-In**.

### 3.2. Instalación manual

1. Copia `addin\TIAgentAI.AddIn.addin` a:
   ```text
   %APPDATA%\Siemens\Automation\Portal V21\UserAddIns
   ```
2. Copia la carpeta `gateway\` a:
   ```text
   %LOCALAPPDATA%\TIAgentAI\gateway
   ```
   y ejecuta una vez la creación de la configuración:
   ```powershell
   cd "$env:LOCALAPPDATA\TIAgentAI\gateway"
   node -e "const c=require('./lib/config'); console.log(c.loadConfig().tiaMcp)"
   ```
3. Edita `%APPDATA%\TIAgentAI\config.json` y rellena `tiaMcp.exe` y `tiaMcp.cwd` con la ruta de tu servidor TIA Portal Openness MCP. Ejemplo: [../gateway/config.example.json](../gateway/config.example.json).

### 3.3. Activación en TIA Portal

1. Cierra TIA Portal por completo y vuelve a abrirlo.
2. Abre **primero el proyecto** y entra en la vista de proyecto.
3. Abre la tarjeta **Add-Ins → User Add-Ins**.
4. Si `TIAgentAI.AddIn.addin` aparece desactivado, activa su estado (check verde). Si TIA solicita reiniciar, reinicia.
5. TIA mostrará un aviso de confianza porque el Add-In no está firmado. Es normal en esta versión; instálalo solo desde una fuente que controles.

| Tarjeta Add-Ins | Menú contextual |
|---|---|
| <img src="screenshots/tia-addins-card.png" alt="Tarjeta Add-Ins" width="260"> | <img src="screenshots/tia-menu.png" alt="Menú contextual" width="230"> |

El nombre de usuario de la ruta ha sido enmascarado en la captura.

## 4. Primer uso

1. Con el proyecto abierto, haz clic derecho en el **árbol del proyecto** (por ejemplo, sobre el nodo raíz).
2. Elige **TIAgent AI** y después **Abrir TIAgent AI...**.
3. La ventana se abre en un hilo propio; puede tardar unos segundos en conectar con TIA y con el gateway.
4. En la cabecera verás:
   - **Proveedor** y **Modelo**;
   - **Nuevo chat** y **Configurar claves**;
   - la casilla **Permitir cambios en el proyecto (con confirmación)**;
   - el estado **TIA conectado · nombre del proyecto** y el estado de la sesión.
5. Si el proveedor no tiene clave, pulsa **Configurar claves** y añádela.
6. Escribe la consulta y pulsa **Enviar** (o `Ctrl+Enter`).

<p align="center"><img src="screenshots/tia-chat.png" alt="Ventana de TIAgent AI" width="760"></p>

### 4.1. Configurar proveedor y clave

En **Configurar claves**:

- **Proveedor**: DeepSeek, Claude o Gemini.
- **Clave API**: se guarda en el gateway. El campo está oculto; déjalo vacío para conservar la clave actual.
- **Borrar la clave guardada**: elimina la clave de ese proveedor.
- **Base URL**: endpoint compatible con OpenAI. Normalmente no hace falta cambiarla.
- **Modelos**: lista separada por comas; se usan para el desplegable de modelos.
- **Modelo por defecto**: el que se selecciona al abrir.

La clave se guarda en `%APPDATA%\TIAgentAI\config.json` en texto plano si la introduces desde la interfaz. Para equipos compartidos es preferible usar variables de entorno:

```powershell
setx DEEPSEEK_API_KEY "sk-..."
setx ANTHROPIC_API_KEY  "sk-ant-..."
setx GEMINI_API_KEY     "AIza..."
```

El gateway busca `apiKey` en el config y, si no existe, la variable indicada en `apiKeyEnv` (por defecto `DEEPSEEK_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`).

### 4.2. Solo lectura y escritura

- Al abrir el Add-In el modo es **solo lectura**.
- Marca **Permitir cambios en el proyecto (con confirmación)** para permitir escrituras. El estado se mantiene en la sesión del gateway y el Add-In envía el cambio por `/api/mode`.
- Herramientas como `PlcBuildAndImport`, `ImportBlock`, `WritePlcSclSourceFile` o `SaveProject` pedirán aprobación o quedarán bloqueadas según el modo y la política del gateway.
- La aprobación muestra la **herramienta** y sus **argumentos** en un diálogo. Puedes **Permitir**, **Denegar** o marcar **Recordar esta herramienta durante esta conversación**.
- Las herramientas de lectura se ejecutan sin preguntar.
- No hay herramientas de descarga/online al PLC, borrado, apertura/cierre/creación de proyecto, hardware, HMI ni release.

### 4.3. Chat y sesión

- **Nuevo chat** limpia la conversación y el historial del gateway; no cambia el proyecto.
- **↻** vuelve a leer la configuración y el estado de TIA.
- **Listo.** indica que la petición ha terminado.
- El transcript usa texto coloreado: peticiones, cabeceras `TIAgent AI`, llamadas a herramientas y errores.
- Si cierras la ventana durante una petición, el gateway cancela la conexión. Al reabrir el Add-In se crea una ventana nueva; el historial del gateway se conserva hasta que pulses **Nuevo chat**.

## 5. Configuración y rutas

| Elemento | Ruta |
|---|---|
| Add-In instalado | `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin` |
| Gateway instalado | `%LOCALAPPDATA%\TIAgentAI\gateway` |
| Configuración del gateway | `%APPDATA%\TIAgentAI\config.json` |
| Logs | `%LOCALAPPDATA%\TIAgentAI\logs` (`addin.log`, `gateway.log`, `gateway.err.log`, `tia-mcp.log`) |
| Paquete compilado del repositorio | `addin\TIAgentAI.AddIn.addin` |

El gateway escucha en **127.0.0.1:47821** (configurable en `port`). No lo publiques fuera del equipo.

### 5.1. Ruta del TIA Portal Openness MCP

Edita `tiaMcp` en `%APPDATA%\TIAgentAI\config.json`:

```json
"tiaMcp": {
  "exe": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v21\\TiaMcpServer.exe",
  "args": ["--tia-major-version", "21", "--profile", "full", "--allow-write"],
  "cwd": "C:\\ruta\\a\\TIA_Portal_Openness_MCP\\runtime\\v21"
}
```

O vuelve a ejecutar:

```powershell
.\install.ps1 -SkipBuild -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

Al crear el config también se puede usar la variable `TIAGENT_AI_TIA_MCP`, pero si el config ya tiene `tiaMcp.exe` vacío, actualízalo explícitamente.

### 5.2. Proveedores y modelos

La lista y los endpoints son editables en `config.json` o desde la ventana. Los modelos incluidos por defecto son ejemplos; si un proveedor los renombra, escribe el identificador vigente.

Endpoints usados:

- DeepSeek: `https://api.deepseek.com`
- Claude/Anthropic: `https://api.anthropic.com/v1` (capa compatible con OpenAI)
- Gemini: `https://generativelanguage.googleapis.com/v1beta/openai`

## 6. Seguridad y privacidad

- El tráfico **Add-In ↔ gateway** es local (`127.0.0.1`), sin TLS ni autenticación. Es una herramienta de escritorio para un usuario.
- El gateway inicia el servidor TIA Portal Openness MCP con `--allow-write`; la **política del gateway** filtra las herramientas que se ofrecen al modelo y las aprobaciones protegen las escrituras.
- Las claves API no se incluyen en el repositorio; si las guardas en `config.json`, usa permisos de archivo adecuados y no compartas ese archivo.
- Las peticiones y los resultados de herramientas se envían al proveedor del modelo. Revisa qué información es aceptable enviar.
- La ventana se ejecuta en un hilo STA propio dentro del proceso de Add-In de TIA; no bloquea la interfaz principal de TIA.
- El Add-In no está firmado. La tarjeta Add-Ins muestra «Unsigned» y TIA pide confianza.

## 7. Solución de problemas

### No aparece el menú TIAgent AI

- Comprueba que el Add-In está **activo** (check verde) en la tarjeta **Add-Ins → User Add-Ins**.
- Cierra y abre TIA; a veces la tarjeta necesita un reinicio tras copiar el paquete.
- Confirma que estás en el **árbol del proyecto** y no en la página Start.
- Comprueba que instalaste el paquete en la carpeta `UserAddIns` correcta de V21.

### La ventana no conecta con TIA

- **Abre el proyecto antes de usar el Add-In.** Si estás en la página Start, el MCP puede no tener proyecto o crear un proyecto vacío `Project1`. En ese caso, ciérralo sin guardar y abre primero el proyecto de ejemplo/de trabajo.
- Comprueba la ruta de `tiaMcp.exe` y que el archivo exista.
- Revisa `%LOCALAPPDATA%\TIAgentAI\logs\gateway.log` y `tia-mcp.log`.
- Prueba el servidor TIA MCP por separado si lo tienes instalado.

### No arranca el gateway

- Comprueba Node.js:
  ```powershell
  & "C:\Program Files\nodejs\node.exe" --version
  ```
- La ventana muestra «Gateway no disponible» si no encuentra `node.exe` o `%LOCALAPPDATA%\TIAgentAI\gateway\server.js`.
- Comprueba que el puerto 47821 no esté ocupado. El puerto se cambia en el config y en la ventana no hay un campo para ello.
- Revisa `addin.log` y `gateway.err.log`.

### La ventana aparece vacía o «No responde»

- Usa la versión **0.3.0** o superior. La ventana se muestra en un hilo STA propio con `Application.Run`; las versiones iniciales podían quedarse colgadas en el hilo de comando de TIA.
- Si acabas de actualizar el Add-In, cierra TIA por completo y vuelve a abrirlo.
- Revisa el log `addin.log`; desde 0.3.0 registra el arranque de la ventana y del gateway.

### Error de clave o de modelo

- Abre **Configurar claves**; el campo de estado indica si hay clave.
- Si cambiaste de modelo, selecciona uno de la lista o escribe el identificador correcto.
- Revisa el mensaje de error del proveedor en el transcript.

### Aprobaciones

- Si una escritura no se ejecuta, mira si el diálogo de aprobación está pendiente; **Denegar** deja la herramienta sin ejecutar y el modelo recibe la denegación.
- En modo solo lectura las escrituras se rechazan directamente; marca la casilla correspondiente.
- La opción **Recordar** solo afecta a la conversación actual del gateway.

### El Publisher falla al compilar

- El Publisher de Siemens debe cargar el DLL desde una ruta **local**; `build.ps1` ya usa `%LOCALAPPDATA%\TIAgentAI\addin-build`.
- Comprueba que TIA Portal V21 está instalado y que `PublicAPI\V21\net48` contiene los ensamblados de Add-In.
- No ejecutes el Publisher directamente desde una carpeta de red o una zona marcada como Internet.

## 8. Desinstalación

1. Cierra TIA Portal.
2. Elimina `%APPDATA%\Siemens\Automation\Portal V21\UserAddIns\TIAgentAI.AddIn.addin`.
3. Opcionalmente elimina `%LOCALAPPDATA%\TIAgentAI\gateway`.
4. Si quieres conservar claves y configuración, guarda `%APPDATA%\TIAgentAI\config.json`; para borrar todo, elimina también `%APPDATA%\TIAgentAI` y `%LOCALAPPDATA%\TIAgentAI`.
5. Si el gateway sigue arrancado, cierra su proceso Node o llama a `POST http://127.0.0.1:47821/api/shutdown` antes de borrar la carpeta.

## 9. Desarrollo y compilación

```powershell
# Compilar y publicar el Add-In sin instalar
cd addin
.\build.ps1

# Compilar, publicar e instalar
.\build.ps1 -Install

# Pruebas del gateway con LLM simulado y TIA real
cd ..\test
.\run-integration.ps1 -TiaMcpExe "C:\ruta\a\TIA_Portal_Openness_MCP\runtime\v21\TiaMcpServer.exe"
```

El repositorio incluye las fuentes completas del Add-In y del gateway, el icono, los manuales y las capturas. La prueba de integración necesita TIA Portal abierto con un proyecto.

## 10. Licencia

MIT. Consulta [../LICENSE](../LICENSE). TIA Portal y SIMATIC son marcas de Siemens AG; este proyecto no tiene relación con Siemens. La dependencia [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP) se distribuye por separado.

Repositorio: [github.com/urtziDV/TIAGent-AI](https://github.com/urtziDV/TIAGent-AI)
