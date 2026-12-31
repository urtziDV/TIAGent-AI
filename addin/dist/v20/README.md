# TIAgent AI V20 package

Este repositorio no incluye un paquete V20 precompilado porque el entorno de desarrollo no tiene TIA Portal V20 ni su SDK de Add-In.

Para generarlo en un equipo con TIA Portal V20 instalado:

```powershell
cd addin
.\build.ps1 -TiaVersion 20
.\build.ps1 -TiaVersion 20 -Install
```

El resultado es `addin\dist\v20\TIAgentAI.AddIn.addin`. También necesitas el runtime MCP `runtime\v20\TiaMcpServer.exe` del proyecto [TIA Portal Openness MCP](https://github.com/urtziDV/TIA_Portal_Openness_MCP).
