'use strict';

const http = require('http');
const fs = require('fs');
const os = require('os');
const path = require('path');
const {
  APP_DIR, CONFIG_FILE, LOG_DIR, ensureDir, loadConfig, saveConfig, publicConfig,
} = require('./lib/config');
const { TiaMcpClient } = require('./lib/tiaMcp');
const { Agent, AgentSession } = require('./lib/agent');
const { CheckpointManager, parseLoose } = require('./lib/checkpoints');
const { auditProject } = require('./lib/audit');
const { generateDocumentation } = require('./lib/documentation');
const { metadata: templateMetadata, buildTemplatePlan, listSoftware } = require('./lib/templates');
const { gitInfo, exportToGit } = require('./lib/gitExport');
const auditTrail = require('./lib/auditTrail');
const chatHistory = require('./lib/chatHistory');
const contextIndex = require('./lib/contextIndex');

const VERSION = '0.18.0';
let config = loadConfig();
const LOG_FILE = path.join(LOG_DIR, 'gateway.log');
ensureDir(LOG_DIR);
ensureDir(APP_DIR);

function log(msg) {
  const line = new Date().toISOString() + ' ' + msg;
  try { fs.appendFileSync(LOG_FILE, line + '\n'); } catch (e) { /* ignore */ }
  if (process.env.TIAGENT_AI_DEBUG) console.log(line);
}

log('Gateway v' + VERSION + ' arrancando. Config: ' + CONFIG_FILE);

const activeTiaVersion = String(process.env.TIAGENT_AI_TIA_VERSION || config.tiaVersion || '21');
const gatewayPort = Number(process.env.TIAGENT_AI_PORT || config.port || 47821);

function selectTiaMcp() {
  const versions = config.tiaMcpVersions || {};
  const versionCfg = versions[activeTiaVersion];
  const legacyVersion = String(config.tiaVersion || '21');
  if (versionCfg && versionCfg.exe) return versionCfg;
  if (activeTiaVersion === legacyVersion && config.tiaMcp && config.tiaMcp.exe) return config.tiaMcp;
  if (versionCfg) return versionCfg;
  return { exe: '', args: ['--tia-major-version', activeTiaVersion, '--profile', 'full', '--allow-write'], cwd: '' };
}

const selectedTiaMcp = selectTiaMcp();
log('TIA Portal activo: V' + activeTiaVersion + '; motor MCP: ' + (selectedTiaMcp.exe || '(sin configurar)'));

const mcpCfg = Object.assign({}, selectedTiaMcp, { logDir: LOG_DIR, maxToolResultChars: config.maxToolResultChars });
const tiaClient = new TiaMcpClient(mcpCfg, log);
const session = new AgentSession('default');
session.allowWrite = false;
const checkpoints = new CheckpointManager(tiaClient, {
  log: log,
  tiaVersion: activeTiaVersion,
  retention: config.checkpointRetention || 20,
});
const agent = new Agent(tiaClient, config, log, {
  checkpoints: checkpoints,
  audit: (entry) => auditTrail.record(entry),
});

let tiaState = { connected: false, running: false, project: '', count: 0, reason: 'Aún sin comprobar' };
let tiaCheckedAt = 0;
let tiaPromise = null;
let historyProject = '';

function ensureChatHistory(project) {
  const p = String(project || '');
  if (!p) return;
  if (historyProject && historyProject !== p) session.reset();
  if (historyProject !== p) {
    const hist = chatHistory.load(p);
    if (hist) {
      session.messages = hist.messages;
      log('Historial restaurado para ' + p + ' (' + hist.messages.length + ' mensajes)');
    } else {
      session.messages = [];
    }
    historyProject = p;
  }
}

async function refreshTiaStatus(force) {
  if (!force && tiaCheckedAt && (Date.now() - tiaCheckedAt) < 4000) return tiaState;
  if (tiaPromise) return tiaPromise;
  tiaPromise = (async () => {
    try {
      const st = await tiaClient.getTiaStatus({ connect: true });
      tiaState = {
        connected: Boolean(st.connected),
        running: Boolean(st.running),
        project: st.project || '',
        count: typeof st.count === 'number' ? st.count : null,
        reason: st.reason || '',
      };
    } catch (e) {
      tiaState = { connected: false, running: false, project: '', count: null, reason: e.message || String(e) };
      log('getTiaStatus error: ' + (e.message || e));
    } finally {
      tiaCheckedAt = Date.now();
      tiaPromise = null;
    }
    return tiaState;
  })();
  return tiaPromise;
}

function sendJson(res, code, obj) {
  const body = JSON.stringify(obj);
  res.writeHead(code, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': Buffer.byteLength(body),
    'Cache-Control': 'no-store',
  });
  res.end(body);
}

function readBody(req, maxBytes) {
  return new Promise((resolve, reject) => {
    let size = 0;
    const chunks = [];
    req.on('data', (c) => {
      size += c.length;
      if (size > (maxBytes || 2 * 1024 * 1024)) {
        reject(new Error('Cuerpo de petición demasiado grande'));
        req.destroy();
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      try {
        const text = Buffer.concat(chunks).toString('utf8');
        resolve(text ? JSON.parse(text) : {});
      } catch (e) { reject(new Error('JSON inválido: ' + e.message)); }
    });
    req.on('error', reject);
  });
}

function hostAllowed(req) {
  const host = String(req.headers.host || '');
  return host === '' || /^(127\.0\.0\.1|localhost)(:\d+)?$/i.test(host);
}

function sseWriter(res) {
  const write = (obj) => {
    if (res.writableEnded || res.destroyed) return;
    try { res.write('data: ' + JSON.stringify(obj) + '\n\n'); } catch (e) { /* ignore */ }
  };
  return write;
}

function currentConfigPayload() {
  return {
    ok: true,
    version: VERSION,
    tiaVersion: activeTiaVersion,
    config: publicConfig(config),
    allowWrite: session.allowWrite,
    fullAccess: session.fullAccess,
    mode: session.accessMode,
    tia: tiaState,
    logFile: LOG_FILE,
    configFile: CONFIG_FILE,
    auditFile: auditTrail.AUDIT_FILE,
  };
}

async function handleApi(req, res, url) {
  const pathname = url.pathname;
  const method = req.method || 'GET';

  if (method === 'GET' && pathname === '/api/health') {
    return sendJson(res, 200, { ok: true, name: 'TIAgentAIGateway', version: VERSION, time: new Date().toISOString() });
  }

  if (method === 'GET' && pathname === '/api/config') {
    await refreshTiaStatus(false);
    return sendJson(res, 200, currentConfigPayload());
  }

  if (method === 'POST' && pathname === '/api/shutdown') {
    sendJson(res, 200, { ok: true });
    log('Apagado solicitado por API');
    setTimeout(() => {
      try { tiaClient.stop(); } catch (e) { /* ignore */ }
      try { server.close(() => process.exit(0)); } catch (e) { /* ignore */ }
      setTimeout(() => process.exit(0), 1500);
    }, 150);
    return;
  }

  if (method === 'POST' && pathname === '/api/mode') {
    const body = await readBody(req);
    const requested = body && body.mode !== undefined ? body.mode : (body && body.allowWrite ? 'confirm' : 'read');
    session.setMode(requested);
    log('Modo de sesión: ' + session.accessMode);
    return sendJson(res, 200, { ok: true, mode: session.accessMode, allowWrite: session.allowWrite, fullAccess: session.fullAccess });
  }

  if (method === 'POST' && pathname === '/api/reset') {
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o cierra la petición antes de iniciar un chat nuevo.' });
    const project = tiaState.project || historyProject || '';
    session.reset();
    if (project) chatHistory.clear(project);
    historyProject = '';
    log('Chat nuevo');
    return sendJson(res, 200, { ok: true });
  }

  if (method === 'GET' && pathname === '/api/chat-history') {
    const st = await refreshTiaStatus(true);
    if (!st.connected || !st.project) return sendJson(res, 200, { ok: true, project: '', messages: [] });
    ensureChatHistory(st.project);
    return sendJson(res, 200, { ok: true, project: st.project, messages: session.messages });
  }

  if (method === 'GET' && pathname === '/api/checkpoints') {
    const list = checkpoints.list({ project: tiaState.project || '', limit: 50 });
    return sendJson(res, 200, {
      ok: true,
      checkpoints: list.map((m) => ({
        id: m.id, createdAt: m.createdAt, kind: m.kind, project: m.project, tool: m.tool,
        argsSummary: m.argsSummary, status: m.status, rolledBackAt: m.rolledBackAt || '',
        archivePath: m.archive && m.archive.path ? m.archive.path : '',
        hasDiff: Boolean(m.diff), rolledBack: Boolean(m.rolledBackAt),
      })),
      latest: checkpoints.latestActive(tiaState.project || '') ? checkpoints.latestActive(tiaState.project || '').id : '',
    });
  }

  if (method === 'GET' && pathname === '/api/templates') {
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const software = await listSoftware(tiaClient);
      return sendJson(res, 200, { ok: true, templates: templateMetadata(), software: software });
    } catch (e) {
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'GET' && pathname === '/api/git/info') {
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const info = await gitInfo(tiaClient);
      return sendJson(res, 200, { ok: true, software: info.software, git: info.git });
    } catch (e) {
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/git/export') {
    let body;
    try { body = await readBody(req); } catch (e) { return sendJson(res, 400, { ok: false, error: e.message }); }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de exportar a Git.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const result = await exportToGit(tiaClient, {
        softwarePath: String((body && body.softwarePath) || ''),
        repoPath: String((body && body.repoPath) || ''),
        subdir: String((body && body.subdir) || 'tia-export'),
        tiaVersion: activeTiaVersion,
        stage: Boolean(body && body.stage),
        commit: Boolean(body && body.commit),
        message: String((body && body.message) || ''),
      });
      log('Exportación Git: ' + result.report.project + ' · ' + result.report.relativePath + ' · ok=' + result.ok + (result.report.commitHash ? ' · commit=' + result.report.commitHash : ''));
      return sendJson(res, 200, { ok: result.ok, report: result.report });
    } catch (e) {
      log('Git export error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/templates/preview') {
    let body;
    try { body = await readBody(req); } catch (e) { return sendJson(res, 400, { ok: false, error: e.message }); }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de previsualizar.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const plan = await buildTemplatePlan(tiaClient, {
        id: String((body && body.id) || ''),
        params: (body && body.params) || {},
        softwarePath: String((body && body.softwarePath) || ''),
      });
      const argsForDisplay = {
        softwarePath: plan.softwarePath, groupPath: '', regexName: '', importOption: plan.importOption,
        compileAfter: true,
        note: 'La importación se hace desde un .s7dcl SCL generado y se compila después; el archivo temporal se crea al aplicar.',
      };
      log('Plantilla previsualizada: ' + plan.template.name + ' · ' + plan.blockName);
      return sendJson(res, 200, {
        ok: true,
        preview: {
          template: plan.template, blockName: plan.blockName, blockNumber: plan.blockNumber,
          softwarePath: plan.softwarePath, scl: plan.scl, toolName: 'ImportBlocksFromDocuments',
          args: argsForDisplay, compileAfter: true,
        },
      });
    } catch (e) {
      log('Plantilla preview error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/templates/apply') {
    let body;
    try { body = await readBody(req); } catch (e) { return sendJson(res, 400, { ok: false, error: e.message }); }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de aplicar la plantilla.' });
    if (!session.allowWrite) return sendJson(res, 409, { ok: false, error: 'Selecciona «Permiso con confirmación» o «Acceso completo» para aplicar plantillas.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    let tempDir = '';
    try {
      const plan = await buildTemplatePlan(tiaClient, {
        id: String((body && body.id) || ''),
        params: (body && body.params) || {},
        softwarePath: String((body && body.softwarePath) || ''),
      });
      tempDir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-template-'));
      const fileName = String(plan.blockName).replace(/[^A-Za-z0-9_.-]+/g, '_') + '.s7dcl';
      fs.writeFileSync(path.join(tempDir, fileName), plan.dcl, 'utf8');
      const importArgs = {
        softwarePath: plan.softwarePath, groupPath: '', importPath: tempDir,
        regexName: '', importOption: plan.importOption,
      };
      let checkpoint = null;
      try {
        checkpoint = await checkpoints.beforeWrite('ImportBlocksFromDocuments', importArgs, { project: st.project || '' });
      } catch (e) {
        return sendJson(res, 409, { ok: false, error: 'No se pudo crear el checkpoint seguro: ' + (e.message || e) });
      }
      let importOk = false;
      let importText = '';
      try {
        const r = await tiaClient.callTool('ImportBlocksFromDocuments', importArgs, 600000);
        importOk = Boolean(r.ok);
        importText = r.text || '';
      } catch (e) {
        importText = 'ERROR ejecutando ImportBlocksFromDocuments: ' + (e.message || e);
      }
      let compileOk = false;
      let compileText = '';
      let compileParsed = null;
      if (importOk) {
        try {
          const cr = await tiaClient.callTool('CompileAndDiagnosePlc', { softwarePath: plan.softwarePath }, 600000);
          compileOk = Boolean(cr.ok);
          compileText = cr.text || '';
          compileParsed = parseLoose(compileText);
          if (compileParsed && typeof compileParsed.errorCount === 'number') compileOk = compileOk && compileParsed.errorCount === 0;
        } catch (e) {
          compileText = 'ERROR ejecutando CompileAndDiagnosePlc: ' + (e.message || e);
        }
      }
      let cp = null;
      let finishError = '';
      try { cp = await checkpoints.finish(checkpoint, { toolOk: Boolean(importOk && compileOk) }); }
      catch (e) { finishError = e.message || String(e); }
      tiaCheckedAt = 0;
      const meta = cp || checkpoint;
      const report = {
        template: plan.template, blockName: plan.blockName, blockNumber: plan.blockNumber,
        softwarePath: plan.softwarePath, checkpointId: meta ? meta.id : '',
        importOk: importOk, compileOk: compileOk,
        compileErrorCount: compileParsed && typeof compileParsed.errorCount === 'number' ? compileParsed.errorCount : null,
        toolOk: Boolean(importOk && compileOk),
        toolText: String(importText + '\n\n' + compileText).slice(0, 8000),
        diff: cp && cp.diff ? cp.diff : (finishError ? 'No se pudo calcular el diff posterior: ' + finishError : ''),
        warnings: cp && cp.warnings ? cp.warnings : [],
        archivePath: meta && meta.archive && meta.archive.path ? meta.archive.path : '',
      };
      log('Plantilla aplicada: ' + plan.template.name + ' · ' + plan.blockName + ' · importOk=' + importOk + ' compileOk=' + compileOk);
      return sendJson(res, 200, { ok: Boolean(importOk && compileOk), report: report });
    } catch (e) {
      log('Plantilla apply error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
      if (tempDir) {
        try { fs.rmSync(tempDir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
      }
    }
  }

  if (method === 'POST' && pathname === '/api/rollback') {
    let body;
    try { body = await readBody(req); } catch (e) { return sendJson(res, 400, { ok: false, error: e.message }); }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de deshacer.' });
    if (!session.allowWrite) return sendJson(res, 409, { ok: false, error: 'Selecciona «Permiso con confirmación» o «Acceso completo» para poder deshacer un cambio.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    const wantedId = body && body.id ? String(body.id) : '';
    let target = null;
    try {
      target = checkpoints.latestActive(st.project || '');
    } catch (e) { /* ignore */ }
    if (!target) return sendJson(res, 404, { ok: false, error: 'No hay ningún cambio reversible para este proyecto.' });
    const id = wantedId || target.id;
    session.busy = true;
    try {
      const result = await checkpoints.rollback(id, { project: st.project || '' });
      tiaCheckedAt = 0;
      log('Rollback completado: ' + id);
      return sendJson(res, 200, { ok: true, id: id, text: result.text, result: result.result });
    } catch (e) {
      log('Rollback error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'GET' && pathname === '/api/audit-log') {
    const limit = url.searchParams ? Number(url.searchParams.get('limit') || 100) : 100;
    const entries = auditTrail.readRecent(limit);
    return sendJson(res, 200, {
      ok: true,
      file: auditTrail.AUDIT_FILE,
      entries: entries,
      text: auditTrail.formatText(entries),
    });
  }

  if (method === 'POST' && pathname === '/api/audit') {
    try { await readBody(req); } catch (e) { /* consume el cuerpo aunque no se use */ }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de auditar.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const report = await auditProject(tiaClient, { tiaVersion: activeTiaVersion });
      log('Auditoría completada: ' + report.project + ' · hallazgos=' + report.findings.length);
      return sendJson(res, 200, { ok: true, report: report });
    } catch (e) {
      log('Auditoría error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/documentation') {
    let body = {};
    try { body = await readBody(req); } catch (e) { body = {}; }
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de documentar.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const report = await generateDocumentation(tiaClient, {
        format: String((body && body.format) || 'md').toLowerCase(),
        tiaVersion: activeTiaVersion,
      });
      if (report.format === 'md' && report.contentBase64) {
        const idx = contextIndex.save(report.project, Buffer.from(report.contentBase64, 'base64').toString('utf8'));
        if (idx.ok) report.contextIndex = { chunks: idx.chunks, bytes: idx.bytes };
      }
      log('Documentación generada: ' + report.project + ' · ' + report.format + ' · ' + report.bytes + ' bytes');
      return sendJson(res, 200, { ok: true, report: report });
    } catch (e) {
      log('Documentación error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/context/index') {
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Hay una petición en curso. Espera o ciérrala antes de indexar el contexto.' });
    const st = await refreshTiaStatus(true);
    if (!st.connected) return sendJson(res, 409, { ok: false, error: 'No hay conexión con TIA Portal.' });
    session.busy = true;
    try {
      const report = await generateDocumentation(tiaClient, { format: 'md', tiaVersion: activeTiaVersion });
      const markdown = Buffer.from(report.contentBase64 || '', 'base64').toString('utf8');
      const idx = contextIndex.save(report.project, markdown);
      if (!idx.ok) throw new Error(idx.error || 'No se pudo guardar el índice de contexto.');
      log('Contexto local indexado: ' + report.project + ' · ' + idx.chunks + ' fragmentos');
      return sendJson(res, 200, {
        ok: true,
        report: { project: report.project, chunks: idx.chunks, bytes: idx.bytes, summary: report.summary },
      });
    } catch (e) {
      log('Contexto error: ' + (e.stack || e.message || e));
      return sendJson(res, 400, { ok: false, error: e.message || String(e) });
    } finally {
      session.busy = false;
    }
  }

  if (method === 'POST' && pathname === '/api/context/search') {
    let body = {};
    try { body = await readBody(req); } catch (e) { body = {}; }
    const st = await refreshTiaStatus(false);
    if (!st.project) return sendJson(res, 409, { ok: false, error: 'No hay un proyecto abierto.' });
    const r = contextIndex.search(st.project, String((body && body.query) || ''), body && body.maxResults);
    return sendJson(res, 200, { ok: r.ok, project: st.project, query: r.query, generatedAt: r.generatedAt || '', results: r.results, text: r.text });
  }

  if (method === 'POST' && pathname === '/api/approval') {
    const body = await readBody(req);
    if (!body || !body.id) return sendJson(res, 400, { ok: false, error: 'Falta id' });
    const ok = session.approve(body.id, Boolean(body.allow), Boolean(body.remember));
    if (!ok) return sendJson(res, 404, { ok: false, error: 'No hay una aprobación pendiente con ese id' });
    return sendJson(res, 200, { ok: true });
  }

  if (method === 'POST' && pathname === '/api/settings') {
    const body = await readBody(req);
    const pid = String(body.provider || '');
    const provider = config.providers[pid];
    if (!provider) return sendJson(res, 400, { ok: false, error: 'Proveedor desconocido' });
    if (body.baseUrl !== undefined) {
      const bu = String(body.baseUrl || '').trim();
      if (!/^https?:\/\//i.test(bu)) return sendJson(res, 400, { ok: false, error: 'baseUrl debe empezar por http:// o https://' });
      provider.baseUrl = bu;
    }
    if (body.models !== undefined) {
      let models = body.models;
      if (typeof models === 'string') models = models.split(',');
      if (!Array.isArray(models)) return sendJson(res, 400, { ok: false, error: 'models debe ser una lista o una cadena separada por comas' });
      models = models.map((s) => String(s).trim()).filter(Boolean);
      if (!models.length) return sendJson(res, 400, { ok: false, error: 'Debe haber al menos un modelo' });
      provider.models = models;
    }
    if (body.defaultModel !== undefined) {
      const dm = String(body.defaultModel || '').trim();
      if (dm) provider.defaultModel = dm;
    }
    if (body.clearKey === true) {
      delete provider.apiKey;
    } else if (typeof body.apiKey === 'string' && body.apiKey.trim() !== '') {
      provider.apiKey = body.apiKey.trim();
    }
    if (body.maxTokens !== undefined && Number(body.maxTokens) > 0) provider.maxTokens = Math.floor(Number(body.maxTokens));
    if (body.defaultProvider && config.providers[body.defaultProvider]) config.defaultProvider = body.defaultProvider;
    saveConfig(config);
    log('Configuración actualizada para proveedor ' + pid + ' (clave ' + (provider.apiKey ? 'definida' : 'no definida') + ')');
    return sendJson(res, 200, { ok: true, config: publicConfig(config), allowWrite: session.allowWrite, fullAccess: session.fullAccess, mode: session.accessMode, tia: tiaState });
  }

  if (method === 'POST' && pathname === '/api/chat') {
    if (session.busy) return sendJson(res, 409, { ok: false, error: 'Ya hay una petición en curso' });
    let body;
    try { body = await readBody(req); } catch (e) { return sendJson(res, 400, { ok: false, error: e.message }); }
    const message = String(body.message || '').trim();
    if (!message) return sendJson(res, 400, { ok: false, error: 'Mensaje vacío' });
    const providerId = String(body.provider || config.defaultProvider || '');
    if (!config.providers[providerId]) return sendJson(res, 400, { ok: false, error: 'Proveedor desconocido: ' + providerId });
    const model = String(body.model || config.providers[providerId].defaultModel || '').trim();

    session.busy = true;
    res.writeHead(200, {
      'Content-Type': 'text/event-stream; charset=utf-8',
      'Cache-Control': 'no-cache, no-transform',
      'Connection': 'keep-alive',
      'X-Accel-Buffering': 'no',
    });
    if (typeof res.flushHeaders === 'function') res.flushHeaders();
    const sse = sseWriter(res);
    let sseClosed = false;
    const controller = new AbortController();
    res.on('close', () => {
      if (!res.writableEnded) {
        sseClosed = true;
        try { controller.abort(); } catch (e) { /* ignore */ }
        session.cancelApproval();
        log('Conexión SSE cerrada por el cliente');
      }
    });

    try {
      sse({ type: 'status', text: 'Comprobando TIA Portal…' });
      const st = await refreshTiaStatus(true);
      if (!st.connected) {
        const reason = st.reason || (st.running ? 'TIA Portal no está accesible o no hay proyecto abierto' : 'TIA Portal no está abierto');
        sse({ type: 'error', message: 'No hay conexión con TIA Portal: ' + reason + '. Abre TIA Portal con tu proyecto y vuelve a intentarlo.' });
        sse({ type: 'done', finishReason: 'tia_not_connected' });
      } else {
        sse({ type: 'status', text: 'TIA Portal conectado' + (st.project ? ' · ' + st.project : '') });
        log('Chat inicio: proveedor=' + providerId + ' modelo=' + model + ' modo=' + session.accessMode + ' TIA=' + (st.project || 'sin proyecto'));
        ensureChatHistory(st.project);
        await agent.run(session, { message: message, provider: providerId, model: model }, sse, controller.signal, st);
        if (st.project) {
          if (chatHistory.save(st.project, session.messages)) historyProject = st.project;
        }
        log('Chat fin');
      }
    } catch (e) {
      const msg = e && e.message ? e.message : String(e);
      log('Chat error: ' + msg);
      sse({ type: 'error', message: msg });
      sse({ type: 'done', finishReason: 'error' });
    } finally {
      session.busy = false;
      try { if (!res.writableEnded) res.end(); } catch (e) { /* ignore */ }
    }
    return;
  }

  return sendJson(res, 404, { ok: false, error: 'No existe ' + method + ' ' + pathname });
}

function serveStatic(req, res, url) {
  let rel = url.pathname === '/' ? '/index.html' : url.pathname;
  rel = decodeURIComponent(rel);
  if (rel.includes('..')) { res.writeHead(400); res.end('bad path'); return; }
  const file = path.join(__dirname, 'public', rel);
  if (!file.startsWith(path.join(__dirname, 'public'))) { res.writeHead(400); res.end('bad path'); return; }
  fs.readFile(file, (err, data) => {
    if (err) { res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' }); res.end('No encontrado'); return; }
    const ext = path.extname(file).toLowerCase();
    const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.svg': 'image/svg+xml', '.png': 'image/png', '.ico': 'image/x-icon' };
    res.writeHead(200, { 'Content-Type': types[ext] || 'application/octet-stream', 'Cache-Control': 'no-store' });
    res.end(data);
  });
}

const server = http.createServer((req, res) => {
  if (!hostAllowed(req)) { res.writeHead(403); res.end('Host no permitido'); return; }
  const url = new URL(req.url, 'http://' + (req.headers.host || '127.0.0.1'));
  if (url.pathname === '/api' || url.pathname.startsWith('/api/')) {
    handleApi(req, res, url).catch((e) => {
      log('API error: ' + (e.stack || e.message || e));
      if (!res.headersSent) sendJson(res, 500, { ok: false, error: e.message || String(e) });
      else { try { res.end(); } catch (e2) { /* ignore */ } }
    });
    return;
  }
  serveStatic(req, res, url);
});

server.on('error', (e) => {
  log('Error del servidor HTTP: ' + (e.message || e));
  if (e.code === 'EADDRINUSE') process.exit(0);
  process.exit(1);
});

server.listen(gatewayPort, config.host, () => {
  log('Gateway escuchando en http://' + config.host + ':' + gatewayPort + ' (PID ' + process.pid + ')');
  // Precarga el cliente MCP y el estado de TIA sin bloquear el arranque HTTP.
  refreshTiaStatus(true).catch((e) => log('Precarga TIA: ' + (e.message || e)));
});

process.on('uncaughtException', (e) => log('uncaughtException: ' + (e.stack || e.message || e)));
process.on('unhandledRejection', (e) => log('unhandledRejection: ' + (e && (e.stack || e.message) ? (e.stack || e.message) : e)));
process.on('SIGINT', () => { log('SIGINT'); tiaClient.stop(); server.close(() => process.exit(0)); setTimeout(() => process.exit(0), 2000); });
process.on('SIGTERM', () => { log('SIGTERM'); tiaClient.stop(); server.close(() => process.exit(0)); setTimeout(() => process.exit(0), 2000); });
