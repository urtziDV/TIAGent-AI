'use strict';

const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { diffLines } = require('../lib/diff');
const { parseSoftwareTree, groupPathForBlock, groupPathForType, folderPathForTable } = require('../lib/checkpoints');
const { buildPreview } = require('../lib/preview');
const { buildXlsx } = require('../lib/xlsx');
const { renderMarkdown, renderHtml, ioDirection } = require('../lib/documentation');
const { metadata, findTemplate, normalizeParams, buildScl, buildDcl } = require('../lib/templates');
const policy = require('../lib/toolPolicy');
const { AgentSession, buildSystemPrompt, normalizeAccessMode } = require('../lib/agent');
const secretStore = require('../lib/secretStore');
const auditTrail = require('../lib/auditTrail');
const configDefaults = require('../lib/config').DEFAULT_CONFIG;

const tests = [];
function test(name, fn) { tests.push({ name: name, fn: fn }); }

test('diffLines detecta una línea cambiada', () => {
  const d = diffLines('a\nb\nc\n', 'a\nx\nc\n', { oldLabel: 'a/f', newLabel: 'b/f' });
  assert(d.includes('-b'));
  assert(d.includes('+x'));
  assert(d.includes('@@'));
});

test('diffLines devuelve vacío si no hay cambios', () => {
  assert.strictEqual(diffLines('uno\ndos\n', 'uno\ndos\n'), '');
});

test('diffLines muestra archivo nuevo', () => {
  const d = diffLines('', 'uno\ndos\n');
  assert(d.includes('+uno'));
  assert(d.includes('+dos'));
});

test('parseSoftwareTree extrae bloques y grupos', () => {
  const tree = [
    'PLC_1 [PLC Software]',
    '├── Program blocks',
    '│   ├── Main [OB1, LAD]',
    '│   └── Grupo',
    '│       └── FC_Test [FC1, SCL]',
    '└── PLC data types',
    '    └── UDT_Test [UDT]',
  ].join('\n');
  const parsed = parseSoftwareTree(tree);
  const names = parsed.nodes.map((n) => n.name);
  assert(names.includes('Main'));
  assert(names.includes('FC_Test'));
  const fc = parsed.nodes.find((n) => n.name === 'FC_Test');
  assert.strictEqual(fc.relativePath, 'Program blocks/Grupo/FC_Test');
  assert.strictEqual(groupPathForBlock(fc.relativePath), 'Grupo');
  assert.strictEqual(groupPathForBlock('Program blocks/Main'), '');
  assert.strictEqual(groupPathForType('Grupo/UDT_Test'), 'Grupo');
  assert.strictEqual(groupPathForType('UDT_Test'), '');
  assert.strictEqual(folderPathForTable('HMI/Mapa_IO'), 'HMI');
  assert.strictEqual(folderPathForTable('Mapa_IO'), '');
});

test('buildPreview muestra diff de WritePlcSclSourceFile', async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-preview-'));
  const file = path.join(dir, 'prueba.scl');
  fs.writeFileSync(file, 'FUNCTION "Vieja" : Void\nBEGIN\nEND_FUNCTION\n', 'utf8');
  try {
    const p = await buildPreview({
      toolName: 'WritePlcSclSourceFile',
      args: { outputPath: file, sclContent: 'FUNCTION "Nueva" : Void\nBEGIN\nEND_FUNCTION\n' },
      client: null, toolDef: null,
    });
    assert(p.text.includes('Archivo destino'));
    assert(p.text.includes('-FUNCTION "Vieja"'));
    assert(p.text.includes('+FUNCTION "Nueva"'));
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
});

test('buildPreview usa dryRun cuando la herramienta lo soporta', async () => {
  let seen = null;
  const client = {
    callTool: async (name, args) => { seen = { name: name, args: args }; return { ok: true, text: '{"ok":true}' }; },
  };
  const toolDef = { name: 'PlcBuildAndImport', inputSchema: { type: 'object', properties: { dryRun: { type: 'boolean' }, softwarePath: { type: 'string' } } } };
  const p = await buildPreview({ toolName: 'PlcBuildAndImport', args: { softwarePath: 'PLC_1', kind: 'FC' }, toolDef: toolDef, client: client });
  assert(seen && seen.name === 'PlcBuildAndImport');
  assert.strictEqual(seen.args.dryRun, true);
  assert(p.text.includes('Simulación dryRun=true'));
});

test('documentación: zona de E/S y render Markdown/HTML', () => {
  assert.strictEqual(ioDirection('%I0.0'), 'Entrada');
  assert.strictEqual(ioDirection('%Q0.1'), 'Salida');
  assert.strictEqual(ioDirection('%MW10'), 'Memoria');
  const data = {
    project: 'Proyecto <Demo>',
    generatedAt: '2026-01-01T00:00:00.000Z',
    generatedDisplay: '01/01/2026 00:00:00',
    summary: { plcs: 1, blocks: 1, types: 1, tagTables: 1, tags: 3, calls: 1, hmis: 1, hmiScreens: 1, hmiTags: 1, hmiConnections: 1, hmiAlarms: 1, warnings: 0 },
    plcs: [{
      softwarePath: 'PLC_1', warnings: [], tagTables: ['Tabla'],
      blocks: [{ name: 'FB_Test', typeName: 'FB', language: 'SCL', group: '', isConsistent: true, path: 'Program blocks/FB_Test', source: 'FUNCTION "X"' }],
      types: [{ name: 'UDT_Test', path: 'UDT_Test', typeName: 'PlcStruct', isConsistent: true, members: [{ path: 'A', dataType: 'Bool', startValue: '', comment: 'demo' }], membersComplete: true }],
      tags: [
        { name: 'Entrada_1', table: 'Tabla', dataType: 'Bool', address: '%I0.0', comment: 'hola', direction: 'Entrada' },
        { name: 'Salida_1', table: 'Tabla', dataType: 'Bool', address: '%Q0.0', comment: '', direction: 'Salida' },
        { name: 'Memoria_1', table: 'Tabla', dataType: 'Bool', address: '%M0.0', comment: '', direction: 'Memoria' }
      ],
      calls: [{ from: 'FB_Test', to: 'UDT_Test', kind: 'tipo de datos' }]
    }],
    hmis: [{
      softwarePath: 'HMI_RT_1', programType: 'Unified', warnings: [], tagTables: ['HMI_Tabla'],
      screens: [{ name: 'HMI_Main', width: 800, height: 480, items: [{ name: 'StartBtn', type: 'HmiButton', left: 10, top: 20, width: 80, height: 30 }] }],
      tags: [{ table: 'HMI_Tabla', name: 'HmiStart', hmiDataType: 'Bool', dataType: 'Bool', connection: 'Conn_1', plcTag: 'PLC_1.Start', address: '%M0.0', acquisitionCycle: 'T1s' }],
      connections: ['Conn_1'],
      alarms: [{ name: 'Alarm_1', alarmClass: 'Alarm', triggerTag: 'HmiStart', triggerBit: '0', triggerMode: 'OnRisingEdge', eventText: 'Demo alarm', priority: '0', area: 'Alarming' }]
    }]
  };
  const md = renderMarkdown(data);
  assert(md.includes('# Documentación del proyecto Proyecto <Demo>'));
  assert(md.includes('| Entrada_1 |'));
  assert(md.includes('| A | Bool |'));
  assert(md.includes('HMI_RT_1'));
  assert(md.includes('HMI_Main'));
  assert(md.includes('HmiStart'));
  assert(md.includes('Alarm_1'));
  const html = renderHtml(data);
  assert(html.includes('&lt;Demo&gt;'));
  assert(html.includes('<table>'));
  assert(html.includes('HMI_RT_1'));
  assert(html.includes('Alarm_1'));
});

test('xlsx: genera un ZIP OOXML válido como contenedor', () => {
  const buf = buildXlsx([{ name: 'Resumen', rows: [['A', 'B'], [1, 'x']] }, { name: 'Hoja', rows: [['z']] }]);
  assert(Buffer.isBuffer(buf));
  assert(buf.length > 500);
  assert.strictEqual(buf.slice(0, 4).toString('hex'), '504b0304');
});

test('plantillas: catálogo de seis bloques con campos base', () => {
  const list = metadata();
  assert.strictEqual(list.length, 6);
  const ids = list.map((t) => t.id);
  for (const id of ['motor_start', 'valve', 'pid_simple', 'alarm', 'state_machine', 'mode_manager']) assert(ids.includes(id));
  for (const t of list) {
    assert(t.fields.some((f) => f.key === 'blockName'));
    assert(t.fields.some((f) => f.key === 'blockNumber'));
  }
});

test('plantillas: valida nombre y números PID', () => {
  const pid = findTemplate('pid_simple');
  const p = normalizeParams(pid, { blockName: 'FB_PID_Test', blockNumber: '200', kp: '1.5', ki: '0.2', kd: '0', dt: '0.05' });
  assert.strictEqual(p.blockName, 'FB_PID_Test');
  assert.strictEqual(p.blockNumber, '200');
  assert.strictEqual(p.kp, '1.5000');
  assert.strictEqual(p.dt, '0.0500');
  assert.throws(() => normalizeParams(pid, { blockName: 'FB mal/name', blockNumber: '0', kp: '1', ki: '1', kd: '0', dt: '1' }));
  assert.throws(() => normalizeParams(pid, { blockName: 'FB_PID_Test', blockNumber: 'x', kp: '1', ki: '1', kd: '0', dt: '1' }));
});

test('plantillas: genera SCL y documento s7dcl', () => {
  const body = { inputs: [{ name: 'Start', datatype: 'Bool' }], outputs: [], statics: [], lines: ['#Start := TRUE;'] };
  const scl = buildScl('FB_Test', 10, body);
  assert(scl.includes('FUNCTION_BLOCK "FB_Test"'));
  assert(scl.includes('#Start := TRUE;'));
  const dcl = buildDcl('FB_Test', 10, body);
  assert.strictEqual(dcl.charCodeAt(0), 0xFEFF);
  assert(dcl.includes('S7_BlockNumber := "10"'));
  assert(dcl.includes('NETWORK'));
});

test('las fuentes externas no se exponen en modo seguro', () => {
  assert.strictEqual(policy.isExposed('ImportPlcExternalSource', true), false);
  assert.strictEqual(policy.isExposed('GenerateBlocksFromExternalSource', true), false);
  assert.strictEqual(policy.isExposed('SetPlcTag', true), true);
  assert.strictEqual(policy.isExposed('SetPlcTag', false), false);
  assert.strictEqual(policy.isExposed('GetHmiScreens', false), true);
  assert.strictEqual(policy.isExposed('GetHmiTagDetails', false), true);
  assert.strictEqual(policy.isExposed('EnsureUnifiedHmiTag', true), false);
});

test('modos de acceso: lectura, confirmación y acceso completo', () => {
  assert.strictEqual(normalizeAccessMode('read'), 'read');
  assert.strictEqual(normalizeAccessMode('write'), 'confirm');
  assert.strictEqual(normalizeAccessMode('full'), 'full');
  const s = new AgentSession('unit-modes');
  assert.strictEqual(s.accessMode, 'read');
  s.setMode('confirm');
  assert.strictEqual(s.allowWrite, true);
  assert.strictEqual(s.fullAccess, false);
  assert.strictEqual(policy.needsApproval('SetPlcTag', {}, true, s.fullAccess), true);
  s.setMode('full');
  assert.strictEqual(s.allowWrite, true);
  assert.strictEqual(s.fullAccess, true);
  assert.strictEqual(policy.needsApproval('SetPlcTag', {}, true, s.fullAccess), false);
  assert(buildSystemPrompt(s, { connected: true, project: 'P' }).includes('ACCESO COMPLETO'));
  s.setMode(true);
  assert.strictEqual(s.accessMode, 'confirm');
});

test('secretos: DPAPI guarda y recupera sin dejar la clave en claro', () => {
  if (process.platform !== 'win32') return;
  const value = 'sk-unit-test-secret';
  const stored = secretStore.protectSecret(value);
  assert(stored.startsWith('dpapi:'));
  assert(!stored.includes(value));
  assert.strictEqual(secretStore.unprotectSecret(stored), value);
  assert.strictEqual(secretStore.protectSecret(stored), stored);
});

test('auditoría: resume, enmascara claves y formatea aprobaciones', () => {
  const s = auditTrail.summarizeArgs({ apiKey: 'secreto', code: 'x'.repeat(700), nested: { token: 't' } });
  assert.strictEqual(s.apiKey, '***');
  assert.strictEqual(s.nested.token, '***');
  assert(s.code.length < 700);
  const text = auditTrail.formatText([
    { ts: '2026-01-01T00:00:00.000Z', type: 'approval_result', project: 'P', mode: 'write', provider: 'mock', tool: 'SetPlcTag', allow: true },
    { ts: '2026-01-01T00:00:01.000Z', type: 'tool_result', tool: 'SetPlcTag', ok: true, summary: 'ok', checkpointId: 'cp1' },
  ]);
  assert(text.includes('approval_result'));
  assert(text.includes('permitido=sí'));
  assert(text.includes('cp1'));
});

test('historial de chat: guarda, recarga y borra por proyecto', () => {
  const old = process.env.TIAGENT_AI_CHATS_DIR;
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-chat-store-'));
  process.env.TIAGENT_AI_CHATS_DIR = dir;
  const modPath = require.resolve('../lib/chatHistory');
  delete require.cache[modPath];
  try {
    const history = require('../lib/chatHistory');
    const messages = [{ role: 'user', content: 'hola' }, { role: 'assistant', content: 'respuesta' }];
    assert.strictEqual(history.save('Proyecto Demo', messages), true);
    const loaded = history.load('Proyecto Demo');
    assert.strictEqual(loaded.project, 'Proyecto Demo');
    assert.deepStrictEqual(loaded.messages, messages);
    assert.strictEqual(history.load('Otro'), null);
    history.clear('Proyecto Demo');
    assert.strictEqual(history.load('Proyecto Demo'), null);
  } finally {
    delete require.cache[modPath];
    if (old === undefined) delete process.env.TIAGENT_AI_CHATS_DIR; else process.env.TIAGENT_AI_CHATS_DIR = old;
    try { fs.rmSync(dir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }
});

test('contexto local: indexa y busca por encabezado y contenido', () => {
  const old = process.env.TIAGENT_AI_CONTEXT_DIR;
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-context-'));
  process.env.TIAGENT_AI_CONTEXT_DIR = dir;
  const modPath = require.resolve('../lib/contextIndex');
  delete require.cache[modPath];
  try {
    const context = require('../lib/contextIndex');
    const saved = context.save('Proyecto Demo', '# Documentación\n\n## FB_Control_Zona\n\nControla la zona y el motor.\n\n## Etiquetas\n\nStart y Stop.');
    assert.strictEqual(saved.ok, true);
    assert(saved.chunks >= 2);
    const found = context.search('Proyecto Demo', 'control zona', 3);
    assert.strictEqual(found.ok, true);
    assert(found.results.some((r) => r.heading.includes('FB_Control_Zona')));
    assert.strictEqual(context.search('Proyecto Demo', 'inexistente', 3).ok, false);
    assert.strictEqual(context.search('Otro', 'zona', 3).ok, false);
  } finally {
    delete require.cache[modPath];
    if (old === undefined) delete process.env.TIAGENT_AI_CONTEXT_DIR; else process.env.TIAGENT_AI_CONTEXT_DIR = old;
    try { fs.rmSync(dir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }
});

test('proveedores locales: Ollama y LM Studio no requieren clave', () => {
  assert.strictEqual(configDefaults.providers.ollama.local, true);
  assert.strictEqual(configDefaults.providers.ollama.requiresApiKey, false);
  assert.strictEqual(configDefaults.providers.lmstudio.local, true);
  assert.strictEqual(configDefaults.providers.lmstudio.requiresApiKey, false);
  assert(/^http:\/\/127\.0\.0\.1:11434\/v1$/.test(configDefaults.providers.ollama.baseUrl));
  assert(/^http:\/\/127\.0\.0\.1:1234\/v1$/.test(configDefaults.providers.lmstudio.baseUrl));
});

(async () => {
  let failed = 0;
  for (const t of tests) {
    try {
      await t.fn();
      console.log('OK  ' + t.name);
    } catch (e) {
      failed++;
      console.error('FAIL ' + t.name + ': ' + (e && e.stack ? e.stack : e));
    }
  }
  console.log(failed ? ('FALLOS: ' + failed) : 'UNIT TESTS OK');
  process.exit(failed ? 1 : 0);
})();
