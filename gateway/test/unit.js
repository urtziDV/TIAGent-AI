'use strict';

const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { diffLines } = require('../lib/diff');
const { parseSoftwareTree, groupPathForBlock, groupPathForType, folderPathForTable } = require('../lib/checkpoints');
const { buildPreview } = require('../lib/preview');
const policy = require('../lib/toolPolicy');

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

test('las fuentes externas no se exponen en modo seguro', () => {
  assert.strictEqual(policy.isExposed('ImportPlcExternalSource', true), false);
  assert.strictEqual(policy.isExposed('GenerateBlocksFromExternalSource', true), false);
  assert.strictEqual(policy.isExposed('SetPlcTag', true), true);
  assert.strictEqual(policy.isExposed('SetPlcTag', false), false);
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
