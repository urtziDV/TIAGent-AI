'use strict';

const { spawn } = require('child_process');
const readline = require('readline');
const fs = require('fs');
const path = require('path');

/**
 * Cliente JSON-RPC (stdio) para TiaMcpServer.exe.
 * Mantiene un único proceso y serializa las llamadas a herramientas
 * (Openness no admite llamadas concurrentes sobre el mismo proyecto).
 */
class TiaMcpClient {
  constructor(cfg, logger) {
    this.cfg = cfg;
    this.log = logger || (() => {});
    this.proc = null;
    this.rl = null;
    this.nextId = 1;
    this.pending = new Map();
    this.tools = [];
    this.toolsByName = new Map();
    this._chain = Promise.resolve();
    this._startPromise = null;
    this._initialized = false;
    this.tiaConnected = false;
    this.project = '';
    this.lastStateAt = 0;
    this._stderrStream = null;
    this.maxToolResultChars = (cfg && cfg.maxToolResultChars) || 20000;
  }

  _openLog() {
    try {
      const dir = this.cfg.logDir;
      if (!dir) return;
      fs.mkdirSync(dir, { recursive: true });
      const file = path.join(dir, 'tia-mcp.log');
      try {
        const st = fs.statSync(file);
        if (st.size > 2 * 1024 * 1024) fs.renameSync(file, file + '.old');
      } catch (e) { /* no existe */ }
      this._stderrStream = fs.createWriteStream(file, { flags: 'a' });
    } catch (e) { this._stderrStream = null; }
  }

  _logStderr(line) {
    if (!this._stderrStream) return;
    try { this._stderrStream.write(line + '\n'); } catch (e) { /* ignore */ }
  }

  _send(obj) {
    if (!this.proc || !this.proc.stdin || this.proc.killed) throw new Error('TIA MCP no está iniciado');
    this.proc.stdin.write(JSON.stringify(obj) + '\n');
  }

  _request(method, params, timeoutMs) {
    return new Promise((resolve, reject) => {
      const id = this.nextId++;
      const timer = setTimeout(() => {
        this.pending.delete(id);
        reject(new Error('Tiempo de espera agotado en ' + method + ' (' + timeoutMs + ' ms)'));
      }, timeoutMs || 120000);
      this.pending.set(id, { resolve, reject, timer, method });
      try {
        this._send({ jsonrpc: '2.0', id, method, params: params || {} });
      } catch (e) {
        clearTimeout(timer);
        this.pending.delete(id);
        reject(e);
      }
    });
  }

  _handleLine(line) {
    if (!line || !line.trim()) return;
    let msg;
    try { msg = JSON.parse(line); } catch (e) {
      this.log('STDOUT no-JSON: ' + line.slice(0, 500));
      return;
    }
    if (msg.id !== undefined && this.pending.has(msg.id)) {
      const p = this.pending.get(msg.id);
      this.pending.delete(msg.id);
      clearTimeout(p.timer);
      if (msg.error) {
        const err = new Error(msg.error.message || JSON.stringify(msg.error));
        err.rpc = msg.error;
        p.reject(err);
      } else {
        p.resolve(msg.result);
      }
    }
  }

  _onExit(code, signal) {
    this.log('TIA MCP terminó (code=' + code + ', signal=' + signal + ')');
    this._initialized = false;
    this.tiaConnected = false;
    this.project = '';
    for (const [, p] of this.pending) {
      clearTimeout(p.timer);
      p.reject(new Error('El proceso TIA MCP terminó (code=' + code + ')'));
    }
    this.pending.clear();
    this.proc = null;
  }

  async ensureStarted() {
    if (this._initialized && this.proc) return;
    if (this._startPromise) return this._startPromise;
    this._startPromise = this._start().finally(() => { this._startPromise = null; });
    return this._startPromise;
  }

  async _start() {
    const exe = this.cfg.exe;
    if (!exe || !fs.existsSync(exe)) {
      throw new Error('No se encuentra TiaMcpServer.exe: ' + exe);
    }
    this._openLog();
    this.log('Iniciando TIA MCP: ' + exe + ' ' + (this.cfg.args || []).join(' '));
    this.proc = spawn(exe, this.cfg.args || [], {
      cwd: this.cfg.cwd || path.dirname(exe),
      windowsHide: true,
      stdio: ['pipe', 'pipe', 'pipe'],
    });
    this.proc.on('error', (e) => { this.log('Error TIA MCP: ' + e.message); });
    this.proc.on('exit', (code, signal) => this._onExit(code, signal));
    this.proc.stderr.setEncoding('utf8');
    this.proc.stderr.on('data', (chunk) => {
      for (const line of String(chunk).split(/\r?\n/)) {
        if (line.trim()) this._logStderr(line);
      }
    });
    this.rl = readline.createInterface({ input: this.proc.stdout });
    this.rl.on('line', (line) => this._handleLine(line));

    await this._request('initialize', {
      protocolVersion: '2024-11-05',
      capabilities: {},
      clientInfo: { name: 'TIAgentAIGateway', version: '0.18.0' },
    }, 120000);
    this._send({ jsonrpc: '2.0', method: 'notifications/initialized', params: {} });
    const res = await this._request('tools/list', {}, 120000);
    this.tools = (res && res.tools) || [];
    this.toolsByName = new Map(this.tools.map((t) => [t.name, t]));
    this._initialized = true;
    this.log('TIA MCP inicializado. Herramientas: ' + this.tools.length);
  }

  callTool(name, args, timeoutMs) {
    const run = () => this._callToolNow(name, args, timeoutMs);
    const p = this._chain.then(run, run);
    this._chain = p.then(() => undefined, () => undefined);
    return p;
  }

  async _callToolNow(name, args, timeoutMs) {
    await this.ensureStarted();
    const timeout = timeoutMs || 300000;
    const result = await this._request('tools/call', { name, arguments: args || {} }, timeout);
    return this.formatResult(result);
  }

  formatResult(result) {
    const parts = [];
    if (result && Array.isArray(result.content)) {
      for (const c of result.content) {
        if (c && c.type === 'text' && typeof c.text === 'string') parts.push(c.text);
        else if (c && c.type === 'image') parts.push('[imagen]');
        else if (c && c.type === 'resource') parts.push('[resource] ' + (c.resource && c.resource.uri ? c.resource.uri : ''));
      }
    }
    if (!parts.length && result && result.structuredContent !== undefined) {
      try { parts.push(JSON.stringify(result.structuredContent)); } catch (e) { /* ignore */ }
    }
    let text = parts.join('\n');
    if (text.length > this.maxToolResultChars) {
      const original = text.length;
      text = text.slice(0, this.maxToolResultChars) +
        '\n\n...[resultado truncado: ' + original + ' caracteres en total; usa una herramienta más concreta o un filtro]';
    }
    return { ok: !(result && result.isError), text: text, raw: result };
  }

  /** Devuelve {running, count, connected, project}. Lanza si el MCP no responde. */
  async getTiaStatus(options) {
    const opts = options || {};
    await this.ensureStarted();
    let state = null;
    try {
      const st = await this.callTool('GetState', {});
      if (st && st.text) {
        try { state = JSON.parse(st.text); } catch (e) { state = null; }
      }
    } catch (e) { state = null; }
    this.tiaConnected = Boolean(state && state.isConnected);
    this.project = state && state.project && state.project !== '-' ? state.project : '';
    if (this.tiaConnected) {
      this.lastStateAt = Date.now();
      return { connected: true, project: this.project, count: null, running: true };
    }
    // No conectado: comprobar si hay un TIA Portal abierto antes de llamar a Connect
    // (Connect arrancaría una instancia headless si no encuentra ninguna).
    let count = 0;
    try {
      const pr = await this.callTool('ListPortalProcessProjects', {});
      const m = /process count:\s*(\d+)/i.exec(pr.text || '');
      count = m ? parseInt(m[1], 10) : 0;
    } catch (e) { count = 0; }
    if (count <= 0) {
      return { connected: false, project: '', count: 0, running: false, reason: 'TIA Portal no está abierto' };
    }
    if (opts.connect === false) {
      return { connected: false, project: '', count: count, running: true };
    }
    const con = await this.callTool('Connect', {});
    if (!con.ok) {
      return { connected: false, project: '', count: count, running: true, reason: con.text || 'Connect falló' };
    }
    const st2 = await this.callTool('GetState', {});
    let state2 = null;
    try { state2 = JSON.parse(st2.text); } catch (e) { state2 = null; }
    this.tiaConnected = Boolean(state2 && state2.isConnected);
    this.project = state2 && state2.project && state2.project !== '-' ? state2.project : '';
    this.lastStateAt = Date.now();
    if (!this.tiaConnected) {
      return { connected: false, project: '', count: count, running: true, reason: 'Connect no dejó una conexión activa' };
    }
    return { connected: true, project: this.project, count: count, running: true };
  }

  stop() {
    try {
      if (this.proc) {
        try { this.proc.stdin.end(); } catch (e) { /* ignore */ }
        const p = this.proc;
        setTimeout(() => { try { if (!p.killed) p.kill(); } catch (e) {} }, 1000);
      }
    } catch (e) { /* ignore */ }
  }
}

module.exports = { TiaMcpClient };
