'use strict';

const fs = require('fs');
const path = require('path');
const os = require('os');
const secretStore = require('./secretStore');

const APP_NAME = 'TIAgentAI';
const APPDATA = process.env.APPDATA || path.join(os.homedir(), 'AppData', 'Roaming');
const LOCALAPPDATA = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
const APP_DIR = process.env.TIAGENT_AI_HOME || path.join(APPDATA, APP_NAME);
const CONFIG_FILE = process.env.TIAGENT_AI_CONFIG || path.join(APP_DIR, 'config.json');
const LOG_DIR = process.env.TIAGENT_AI_LOG_DIR || path.join(LOCALAPPDATA, APP_NAME, 'logs');
const CUSTOM_CONFIG_PATH = Boolean(process.env.TIAGENT_AI_CONFIG);

const TIA_MCP_DEFAULT = process.env.TIAGENT_AI_TIA_MCP || '';

const DEFAULT_CONFIG = {
  port: 47821,
  host: '127.0.0.1',
  tiaVersion: '21',
  portsByTiaVersion: { '19': 47831, '20': 47832, '21': 47821 },
  defaultProvider: 'deepseek',
  providers: {
    deepseek: {
      label: 'DeepSeek',
      baseUrl: 'https://api.deepseek.com',
      apiKeyEnv: 'DEEPSEEK_API_KEY',
      models: ['deepseek-chat', 'deepseek-reasoner', 'deepseek-flash', 'deepseek-v4-pro'],
      defaultModel: 'deepseek-chat',
      maxTokens: 4096,
      extraHeaders: {},
    },
    anthropic: {
      label: 'Claude',
      baseUrl: 'https://api.anthropic.com/v1',
      apiKeyEnv: 'ANTHROPIC_API_KEY',
      models: ['claude-sonnet-4-6', 'claude-opus-5-6', 'claude-haiku-4-5'],
      defaultModel: 'claude-sonnet-4-6',
      maxTokens: 4096,
      extraHeaders: {},
    },
    openai: {
      label: 'OpenAI',
      baseUrl: 'https://api.openai.com/v1',
      apiKeyEnv: 'OPENAI_API_KEY',
      models: ['gpt-4.1', 'gpt-4.1-mini', 'gpt-4o', 'gpt-4o-mini'],
      defaultModel: 'gpt-4.1',
      maxTokens: 4096,
      extraHeaders: {},
    },
    google: {
      label: 'Gemini',
      baseUrl: 'https://generativelanguage.googleapis.com/v1beta/openai',
      apiKeyEnv: 'GEMINI_API_KEY',
      models: ['gemini-2.5-flash', 'gemini-2.5-pro'],
      defaultModel: 'gemini-2.5-flash',
      maxTokens: 4096,
      extraHeaders: {},
    },
    ollama: {
      label: 'Ollama (local)',
      baseUrl: 'http://127.0.0.1:11434/v1',
      apiKeyEnv: '',
      models: ['qwen2.5-coder:7b', 'llama3.2:3b'],
      defaultModel: 'qwen2.5-coder:7b',
      maxTokens: 4096,
      extraHeaders: {},
      requiresApiKey: false,
      local: true,
    },
    lmstudio: {
      label: 'LM Studio (local)',
      baseUrl: 'http://127.0.0.1:1234/v1',
      apiKeyEnv: '',
      models: ['local-model'],
      defaultModel: 'local-model',
      maxTokens: 4096,
      extraHeaders: {},
      requiresApiKey: false,
      local: true,
    },
  },
  // Compatibilidad hacia atrás: motor MCP por defecto (V21 si no se indica otra cosa).
  tiaMcp: {
    exe: TIA_MCP_DEFAULT,
    args: ['--tia-major-version', '21', '--profile', 'full', '--allow-write'],
    cwd: TIA_MCP_DEFAULT ? path.dirname(TIA_MCP_DEFAULT) : '',
  },
  // Motor MCP por versión de TIA Portal. El instalador rellena las rutas disponibles.
  tiaMcpVersions: {
    '19': {
      exe: '',
      args: ['--tia-major-version', '19', '--profile', 'full', '--allow-write'],
      cwd: '',
    },
    '20': {
      exe: '',
      args: ['--tia-major-version', '20', '--profile', 'full', '--allow-write'],
      cwd: '',
    },
    '21': {
      exe: TIA_MCP_DEFAULT,
      args: ['--tia-major-version', '21', '--profile', 'full', '--allow-write'],
      cwd: TIA_MCP_DEFAULT ? path.dirname(TIA_MCP_DEFAULT) : '',
    },
  },
  maxToolIterations: 24,
  maxToolResultChars: 20000,
  // Datos que usa el Add-In para arrancar el gateway.
  addin: {
    gatewayDir: path.join(LOCALAPPDATA, APP_NAME, 'gateway'),
    nodePath: 'C:\\Program Files\\nodejs\\node.exe',
  },
};
function isObject(v) {
  return v !== null && typeof v === 'object' && !Array.isArray(v);
}

function deepMerge(base, override) {
  const out = Array.isArray(base) ? base.slice() : Object.assign({}, base);
  if (!isObject(override)) return out;
  for (const key of Object.keys(override)) {
    if (isObject(out[key]) && isObject(override[key])) {
      out[key] = deepMerge(out[key], override[key]);
    } else {
      out[key] = override[key];
    }
  }
  return out;
}

function ensureDir(dir) {
  try { fs.mkdirSync(dir, { recursive: true }); } catch (e) { /* ignore */ }
}

function decryptProviderKeys(cfg) {
  const providers = (cfg && cfg.providers) || {};
  for (const id of Object.keys(providers)) {
    const p = providers[id];
    if (p && p.apiKey && secretStore.isProtected(p.apiKey)) {
      try {
        p.apiKey = secretStore.unprotectSecret(p.apiKey);
      } catch (e) {
        console.error('No se pudo descifrar la clave de ' + id + ': ' + (e.message || e));
        p.apiKey = '';
      }
    }
  }
  return cfg;
}

function hasPlaintextKeys(cfg) {
  const providers = (cfg && cfg.providers) || {};
  for (const id of Object.keys(providers)) {
    const p = providers[id];
    if (p && p.apiKey && !secretStore.isProtected(p.apiKey)) return true;
  }
  return false;
}

function loadConfig() {
  ensureDir(APP_DIR);
  if (!fs.existsSync(CONFIG_FILE)) {
    fs.writeFileSync(CONFIG_FILE, JSON.stringify(DEFAULT_CONFIG, null, 2), 'utf8');
    return JSON.parse(JSON.stringify(DEFAULT_CONFIG));
  }
  try {
    const raw = JSON.parse(fs.readFileSync(CONFIG_FILE, 'utf8'));
    const merged = decryptProviderKeys(deepMerge(DEFAULT_CONFIG, raw));
    // Migración automática solo para la configuración real del usuario; los tests
    // usan una ruta personalizada y no deben modificar su archivo de configuración.
    if (!CUSTOM_CONFIG_PATH && hasPlaintextKeys(merged)) {
      try { saveConfig(merged); } catch (e) { console.error('No se pudieron cifrar las claves existentes: ' + (e.message || e)); }
    }
    return merged;
  } catch (e) {
    const backup = CONFIG_FILE + '.broken-' + Date.now();
    try { fs.copyFileSync(CONFIG_FILE, backup); } catch (e2) { /* ignore */ }
    return JSON.parse(JSON.stringify(DEFAULT_CONFIG));
  }
}

function saveConfig(cfg) {
  ensureDir(path.dirname(CONFIG_FILE));
  const copy = JSON.parse(JSON.stringify(cfg));
  const providers = (copy && copy.providers) || {};
  for (const id of Object.keys(providers)) {
    const p = providers[id];
    if (p && p.apiKey) {
      try { p.apiKey = secretStore.protectSecret(p.apiKey); }
      catch (e) { console.error('No se pudo cifrar la clave de ' + id + ': ' + (e.message || e)); }
    }
  }
  fs.writeFileSync(CONFIG_FILE, JSON.stringify(copy, null, 2), 'utf8');
}

function apiKeyFor(provider) {
  if (!provider) return '';
  if (provider.apiKey) return String(provider.apiKey).trim();
  if (provider.apiKeyEnv && process.env[provider.apiKeyEnv]) return String(process.env[provider.apiKeyEnv]).trim();
  return '';
}

// Lo que se puede enseñar al cliente: nunca la clave.
function publicProvider(id, p) {
  return {
    id,
    label: p.label || id,
    baseUrl: p.baseUrl,
    models: p.models || [],
    defaultModel: p.defaultModel || (p.models && p.models[0]) || '',
    hasKey: Boolean(apiKeyFor(p)),
    apiKeyEnv: p.apiKeyEnv || '',
    maxTokens: p.maxTokens || 4096,
    requiresApiKey: p.requiresApiKey !== false,
    local: Boolean(p.local),
  };
}

function publicConfig(cfg) {
  const providers = Object.keys(cfg.providers || {}).map((id) => publicProvider(id, cfg.providers[id]));
  return {
    defaultProvider: cfg.defaultProvider,
    providers,
    port: cfg.port,
    tiaMcpExe: cfg.tiaMcp && cfg.tiaMcp.exe ? path.basename(cfg.tiaMcp.exe) : '',
    configFile: CONFIG_FILE,
    keyProtection: process.platform === 'win32' ? 'DPAPI (usuario actual de Windows)' : 'sin cifrado (plataforma no Windows)',
  };
}

module.exports = {
  APP_NAME,
  APP_DIR,
  CONFIG_FILE,
  LOG_DIR,
  DEFAULT_CONFIG,
  ensureDir,
  loadConfig,
  saveConfig,
  apiKeyFor,
  publicConfig,
  publicProvider,
};
