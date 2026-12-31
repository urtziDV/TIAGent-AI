'use strict';

// Test de integración del gateway con un LLM simulado (mock) y el TIA MCP real.
//   node test/run-tests.js [puertoGateway=47822]

const fs = require('fs');
const path = require('path');
const os = require('os');
const { execFileSync } = require('child_process');

const PORT = parseInt(process.argv[2] || '47822', 10);
const BASE = 'http://127.0.0.1:' + PORT;
let failures = 0;

function sleep(ms) { return new Promise((r) => setTimeout(r, ms)); }

async function post(pathname, body) {
  const res = await fetch(BASE + pathname, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body || {}),
  });
  const text = await res.text();
  let json = null;
  try { json = JSON.parse(text); } catch (e) { /* ignore */ }
  if (!res.ok) throw new Error('HTTP ' + res.status + ' en ' + pathname + ': ' + (json && json.error ? json.error : text.slice(0, 300)));
  return json;
}
async function get(pathname) {
  const res = await fetch(BASE + pathname, { cache: 'no-store' });
  if (!res.ok) throw new Error('HTTP ' + res.status + ' en ' + pathname);
  return res.json();
}
async function waitTia(timeoutMs) {
  const end = Date.now() + timeoutMs;
  let last = null;
  while (Date.now() < end) {
    try {
      const cfg = await get('/api/config');
      last = cfg.tia;
      if (cfg.tia && cfg.tia.connected) return cfg.tia;
      if (cfg.tia && cfg.tia.running === false && cfg.tia.reason && Date.now() > end - timeoutMs + 15000) {
        // sigue esperando: el proceso TIA MCP puede tardar en arrancar
      }
    } catch (e) { last = { error: e.message }; }
    await sleep(1000);
  }
  throw new Error('TIA no conectado tras ' + timeoutMs + ' ms: ' + JSON.stringify(last));
}

async function chat(message, approve, expectApproval) {
  const events = [];
  const result = { text: '', events: events, approvals: [], tools: [], toolResults: [], changes: [], errors: [], done: false };
  const res = await fetch(BASE + '/api/chat', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ message: message, provider: 'mock', model: 'mock-1' }),
  });
  if (!res.ok) {
    let t = await res.text();
    throw new Error('chat HTTP ' + res.status + ': ' + t.slice(0, 500));
  }
  const reader = res.body.getReader();
  const decoder = new TextDecoder();
  let buffer = '';
  while (true) {
    const chunk = await reader.read();
    if (chunk.done) break;
    buffer += decoder.decode(chunk.value, { stream: true });
    let idx;
    while ((idx = buffer.indexOf('\n\n')) >= 0) {
      const block = buffer.slice(0, idx);
      buffer = buffer.slice(idx + 2);
      for (const line of block.split('\n')) {
        if (!line.startsWith('data:')) continue;
        const data = line.slice(5).trim();
        if (!data) continue;
        let ev;
        try { ev = JSON.parse(data); } catch (e) { continue; }
        events.push(ev);
        if (ev.type === 'text_delta') result.text += ev.delta || '';
        if (ev.type === 'tool_call') result.tools.push(ev.name);
        if (ev.type === 'tool_result') result.toolResults.push(ev);
        if (ev.type === 'change') result.changes.push(ev);
        if (ev.type === 'approval_request') {
          result.approvals.push(ev);
          await sleep(150);
          await post('/api/approval', { id: ev.id, allow: Boolean(approve), remember: false });
        }
        if (ev.type === 'error') result.errors.push(ev.message);
        if (ev.type === 'done') result.done = true;
      }
    }
  }
  return result;
}

async function scenario(name, opts) {
  await post('/api/reset', {});
  await post('/api/mode', { allowWrite: opts.mode === 'write' });
  const r = await chat(opts.message, opts.approve, opts.expectApproval);
  const ok = [];
  const bad = [];
  function check(desc, cond) { (cond ? ok : bad).push(desc); }
  check('terminado', r.done);
  check('sin errores de gateway', r.errors.length === 0);
  if (opts.expectTools) {
    for (const t of opts.expectTools) check('llama a ' + t, r.tools.includes(t));
  }
  if (opts.expectApproval) {
    check('pide aprobación', r.approvals.length >= 1);
    if (r.approvals.length) check('aprobación de la herramienta esperada', r.approvals[0].tool === opts.expectApproval);
  } else {
    check('no pide aprobación', r.approvals.length === 0);
  }
  if (opts.expectToolOk !== undefined) {
    const last = r.toolResults[r.toolResults.length - 1];
    if (r.toolResults.length) check('resultado de herramienta ok=' + opts.expectToolOk, last.ok === opts.expectToolOk);
    else check('hay resultado de herramienta', false);
  }
  if (opts.expectBlocked) {
    const anyErr = r.toolResults.some((x) => !x.ok && /solo lectura/i.test(x.summary || ''));
    check('bloquea escritura en solo lectura', anyErr);
  }
  if (opts.verifyFile) check('archivo SCL creado', fs.existsSync(opts.verifyFile));
  if (opts.expectTextIncludes) check('respuesta contiene "' + opts.expectTextIncludes + '"', r.text.includes(opts.expectTextIncludes));
  if (opts.expectChange) check('emite evento de diff/checkpoint', r.changes.length > 0 && Boolean(r.changes[0].checkpointId));
  if (opts.expectPreview) check('la aprobación incluye vista previa', r.approvals.some((a) => a.preview && String(a.preview).trim().length > 0));
  if (opts.rollbackFile) {
    const cps = await get('/api/checkpoints');
    const fileCp = (cps.checkpoints || []).find((c) => c.kind === 'file' && !c.rolledBack);
    if (!fileCp) check('checkpoint de archivo listado', false);
    else {
      const rb = await post('/api/rollback', { id: fileCp.id });
      check('rollback de archivo responde ok', Boolean(rb && rb.ok));
      check('rollback elimina el archivo nuevo', !fs.existsSync(opts.verifyFile));
    }
  }
  console.log('\n=== ' + name + ' ===');
  console.log('tools:', r.tools.join(', ') || '(ninguna)');
  console.log('aprobaciones:', r.approvals.map((a) => a.tool).join(', ') || '(ninguna)');
  console.log('tool results:', r.toolResults.map((t) => t.name + ':' + (t.ok ? 'ok' : 'ERR')).join(', ') || '(ninguno)');
  console.log('checkpoints/diff:', r.changes.map((c) => c.checkpointId + ':' + String(c.text || '').slice(0, 80).replace(/\s+/g, ' ')).join(' | ') || '(ninguno)');
  console.log('errores:', r.errors.join(' | ') || '(ninguno)');
  console.log('texto final:', (r.text || '').replace(/\s+/g, ' ').slice(0, 400));
  console.log('checks OK:', ok.join('; ') || '(ninguno)');
  if (bad.length) { failures += bad.length; console.log('CHECK FALLIDOS:', bad.join('; ')); }
  else console.log('ESCENARIO OK');
  return r;
}

(async () => {
  try {
    console.log('Gateway:', BASE);
    const tia = await waitTia(90000);
    console.log('TIA conectado:', JSON.stringify(tia));
    const scl = path.join(os.tmpdir(), 'TIAgentAI_mock_test.scl');
    try { fs.unlinkSync(scl); } catch (e) { /* no existía */ }
    await scenario('1. Solo lectura: árbol del proyecto', { mode: 'read', message: 'dame el arbol del proyecto', approve: true, expectTools: ['GetProjectTree'], expectToolOk: true });
    console.log('\n=== Auditoría de solo lectura ===');
    try {
      const audit = await post('/api/audit', {});
      const auditOk = Boolean(audit && audit.ok && audit.report && Array.isArray(audit.report.software) && audit.report.software.length > 0);
      console.log('auditoría:', auditOk ? 'ok · ' + JSON.stringify(audit.report.summary) : 'sin informe');
      console.log(auditOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: la auditoría no devolvió el proyecto');
      if (!auditOk) failures++;
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: auditoría: ' + (e.message || e));
    }
    console.log('\n=== Vista previa de plantilla ===');
    try {
      const tpl = await post('/api/templates/preview', { id: 'motor_start', params: { blockName: 'FB_TIAgentAI_MockPreview', blockNumber: '0' }, softwarePath: 'PLC_1' });
      const prev = tpl && tpl.preview ? tpl.preview : null;
      const tplOk = Boolean(tpl && tpl.ok && prev && prev.scl && prev.scl.includes('FUNCTION_BLOCK') && prev.blockName === 'FB_TIAgentAI_MockPreview');
      console.log('plantilla:', tplOk ? 'ok · ' + prev.blockName + ' nº ' + prev.blockNumber : 'sin vista previa');
      console.log(tplOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: la vista previa de la plantilla no se generó');
      if (!tplOk) failures++;
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: plantilla: ' + (e.message || e));
    }
    console.log('\n=== Documentación del proyecto ===');
    try {
      const doc = await post('/api/documentation', { format: 'md' });
      const docBase64 = doc && doc.report && doc.report.contentBase64 ? String(doc.report.contentBase64) : '';
      const docText = docBase64 ? Buffer.from(docBase64, 'base64').toString('utf8') : '';
      const docOk = Boolean(doc && doc.ok && docText.includes('# Documentación del proyecto') && doc.report.summary && doc.report.summary.blocks > 0);
      console.log('documentación:', docOk ? 'ok · ' + JSON.stringify(doc.report.summary) : 'sin documento');
      console.log(docOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: la documentación no se generó');
      if (!docOk) failures++;
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: documentación: ' + (e.message || e));
    }
    console.log('\n=== Exportación Git ===');
    try {
      const gitRepo = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-git-it-'));
      try {
        execFileSync('git', ['init', '-q'], { cwd: gitRepo });
        execFileSync('git', ['config', 'user.email', 'tiagent-test@example.invalid'], { cwd: gitRepo });
        execFileSync('git', ['config', 'user.name', 'TIAgent Test'], { cwd: gitRepo });
        const g1 = await post('/api/git/export', { softwarePath: 'PLC_1', repoPath: gitRepo, subdir: 'tia-export', stage: true, commit: true, message: 'Integration export' });
        const g2 = await post('/api/git/export', { softwarePath: 'PLC_1', repoPath: gitRepo, subdir: 'tia-export', stage: true, commit: false, message: '' });
        const gitOk = Boolean(g1 && g1.ok && g1.report && g1.report.fileCount > 0 && g1.report.commitHash && g2 && g2.ok && g2.report && !g2.report.diff && !g2.report.status);
        console.log('git:', gitOk ? ('ok · ' + g1.report.fileCount + ' archivos · commit ' + g1.report.commitHash + ' · segunda pasada sin diff') : 'exportación o segunda pasada con cambios');
        console.log(gitOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: la exportación Git no es estable');
        if (!gitOk) failures++;
      } finally {
        try { fs.rmSync(gitRepo, { recursive: true, force: true }); } catch (e) { /* ignore */ }
      }
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: Git: ' + (e.message || e));
    }
    await scenario('2. Escritura con aprobación: fichero SCL', { mode: 'write', message: 'crea un archivo scl de prueba', approve: true, expectTools: ['WritePlcSclSourceFile'], expectApproval: 'WritePlcSclSourceFile', expectToolOk: true, verifyFile: scl, expectChange: true, expectPreview: true, rollbackFile: true });
    await scenario('3. Solo lectura: intento de guardar bloqueado', { mode: 'read', message: 'intenta guardar el proyecto', approve: true, expectTools: ['SaveProject'], expectBlocked: true, expectToolOk: false });
    await scenario('4. Escritura: compilar (sin aprobación extra)', { mode: 'write', message: 'compila el plc', approve: true, expectTools: ['CompileAndDiagnosePlc'], expectToolOk: true });
    await scenario('5. Solo lectura: tags (herramienta no-lite)', { mode: 'read', message: 'dame las tags', approve: true, expectTools: ['GetPlcTags'], expectToolOk: true });
    await scenario('6. Varias herramientas en un turno', { mode: 'read', message: 'haz varias comprobaciones', approve: true, expectTools: ['GetProjectTree', 'GetSoftwareTree'], expectToolOk: true });
    await scenario('7. Escritura denegada', { mode: 'write', message: 'crea otro archivo scl', approve: false, expectTools: ['WritePlcSclSourceFile'], expectApproval: 'WritePlcSclSourceFile' });
    await scenario('8. Contexto local: el agente busca en el índice', { mode: 'read', message: 'busca en el contexto del proyecto', approve: true, expectTools: ['SearchProjectContext'], expectToolOk: true });
    console.log('\n=== Registro de auditoría ===');
    try {
      const auditLog = await get('/api/audit-log?limit=500');
      const entries = Array.isArray(auditLog.entries) ? auditLog.entries : [];
      const approvalResults = entries.filter((e) => e.type === 'approval_result').length;
      const toolResults = entries.filter((e) => e.type === 'tool_result').length;
      const writes = entries.filter((e) => e.type === 'approval_result' && e.allow === true).length;
      const auditOk = Boolean(auditLog && auditLog.ok && approvalResults > 0 && toolResults > 0 && writes > 0 && auditLog.file);
      console.log('auditoría:', auditOk ? ('ok · ' + entries.length + ' entradas · ' + approvalResults + ' decisiones · ' + toolResults + ' resultados') : 'sin entradas de aprobación/resultados');
      console.log(auditOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: el registro de auditoría no recogió las aprobaciones');
      if (!auditOk) failures++;
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: auditoría: ' + (e.message || e));
    }
    console.log('\n=== Historial persistente ===');
    try {
      const hist = await get('/api/chat-history');
      const messages = Array.isArray(hist.messages) ? hist.messages : [];
      const userMessages = messages.filter((m) => m.role === 'user').length;
      const assistantMessages = messages.filter((m) => m.role === 'assistant' && String(m.content || '').length > 0).length;
      const histOk = Boolean(hist && hist.ok && hist.project && userMessages > 0 && assistantMessages > 0);
      console.log('historial:', histOk ? ('ok · ' + hist.project + ' · ' + userMessages + ' mensajes de usuario · ' + assistantMessages + ' respuestas') : 'sin mensajes restaurables');
      console.log(histOk ? 'ESCENARIO OK' : 'CHECK FALLIDOS: el historial no devolvió la conversación');
      if (!histOk) failures++;
    } catch (e) {
      failures++;
      console.log('CHECK FALLIDOS: historial: ' + (e.message || e));
    }
  } catch (e) {
    failures++;
    console.error('\nFALLO GENERAL:', e && e.stack ? e.stack : e);
  }
  console.log('\n=========================================');
  console.log(failures === 0 ? 'TODOS LOS CHECKS PASARON' : 'FALLOS: ' + failures);
  process.exit(failures === 0 ? 0 : 1);
})();
