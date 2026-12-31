'use strict';

/**
 * Configura el gateway instalado para TIA Portal V19/V20/V21.
 *
 * Uso:
 *   node scripts/install-config.js "<ruta al repo TIA Portal Openness MCP>" "<ruta opcional a TiaMcpServer.exe>"
 *
 * - Rellena tiaMcpVersions a partir de <root>\runtime\v19|v20|v21.
 * - Añade los puertos por versión y los valores por defecto (incluido OpenAI).
 * - Conserva las claves API existentes y el resto de la configuración.
 */
const fs = require('fs');
const path = require('path');
const config = require('../lib/config');

const mcpRoot = process.argv[2] ? String(process.argv[2]).trim() : '';
const explicitExe = process.argv[3] ? String(process.argv[3]).trim() : '';

function versionFromPath(p) {
  const m = String(p || '').match(/[\\/]v(\d{2})[\\/]/i);
  return m ? m[1] : '21';
}

function ensureEntry(cfg, ver) {
  if (!cfg.tiaMcpVersions) cfg.tiaMcpVersions = {};
  if (!cfg.tiaMcpVersions[ver]) cfg.tiaMcpVersions[ver] = {};
  const e = cfg.tiaMcpVersions[ver];
  const wanted = ['--tia-major-version', ver, '--profile', 'full', '--allow-write'];
  if (!Array.isArray(e.args) || e.args.length === 0) e.args = wanted;
  else {
    // No dejar que una entrada de versión apunte a otra versión de TIA.
    const i = e.args.indexOf('--tia-major-version');
    if (i >= 0 && e.args[i + 1] !== ver) e.args[i + 1] = ver;
    if (i < 0) e.args = wanted;
  }
  return e;
}

function setExe(cfg, ver, exe) {
  if (!exe) return false;
  if (!fs.existsSync(exe)) {
    console.error('Aviso: no existe el ejecutable MCP indicado: ' + exe);
    return false;
  }
  const e = ensureEntry(cfg, ver);
  e.exe = path.resolve(exe);
  e.cwd = path.dirname(path.resolve(exe));
  return true;
}

const cfg = config.loadConfig();
let configured = 0;

// Compatibilidad: configuraciones antiguas tenían solo el objeto tiaMcp.
if (cfg.tiaMcp && cfg.tiaMcp.exe) {
  const v = versionFromPath(cfg.tiaMcp.exe);
  if (!cfg.tiaMcpVersions || !cfg.tiaMcpVersions[v] || !cfg.tiaMcpVersions[v].exe) {
    if (setExe(cfg, v, cfg.tiaMcp.exe)) configured++;
  }
}

if (mcpRoot) {
  for (const v of ['19', '20', '21']) {
    const exe = path.join(mcpRoot, 'runtime', 'v' + v, 'TiaMcpServer.exe');
    if (fs.existsSync(exe)) {
      if (setExe(cfg, v, exe)) configured++;
    } else {
      console.log('TIA V' + v + ': sin runtime MCP en ' + exe + ' (se deja sin configurar)');
    }
  }
}

if (explicitExe) {
  const v = versionFromPath(explicitExe);
  if (setExe(cfg, v, explicitExe)) configured++;
}

// Rutas que usa el Add-In para arrancar el gateway con el Node correcto.
cfg.addin = cfg.addin || {};
cfg.addin.gatewayDir = path.resolve(__dirname, '..');
cfg.addin.nodePath = process.execPath;

// Garantiza los valores por defecto nuevos (puertos y proveedores como OpenAI).
cfg.tiaVersion = cfg.tiaVersion || '21';
cfg.portsByTiaVersion = cfg.portsByTiaVersion || { '19': 47831, '20': 47832, '21': 47821 };
if (!cfg.providers || !cfg.providers.openai) {
  console.error('Aviso: el proveedor OpenAI no está en la configuración; actualiza gateway/lib/config.js.');
}

config.saveConfig(cfg);

console.log('Config: ' + config.CONFIG_FILE);
console.log('Proveedores: ' + Object.keys(cfg.providers || {}).join(', '));
console.log('Proveedor por defecto: ' + cfg.defaultProvider);
console.log('TIA version por defecto: V' + cfg.tiaVersion);
for (const v of ['19', '20', '21']) {
  const e = (cfg.tiaMcpVersions || {})[v] || {};
  console.log('TIA V' + v + ': puerto ' + ((cfg.portsByTiaVersion || {})[v] || cfg.port) +
    '; MCP ' + (e.exe || '(sin configurar)'));
}
if (configured === 0) {
  console.log('Aviso: no se configuró ningún motor MCP. Usa el parámetro -TiaMcpRoot del instalador.');
}
