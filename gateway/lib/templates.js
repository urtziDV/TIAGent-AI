'use strict';

const { parseLoose, parseSoftwareTree } = require('./checkpoints');

function boolInput(name, comment) { return { name: name, datatype: 'Bool', comment: comment || '' }; }
function realInput(name, comment) { return { name: name, datatype: 'Real', comment: comment || '' }; }
function boolOutput(name, comment) { return { name: name, datatype: 'Bool', comment: comment || '' }; }
function realOutput(name, comment) { return { name: name, datatype: 'Real', comment: comment || '' }; }
function intOutput(name, comment) { return { name: name, datatype: 'Int', comment: comment || '' }; }
function boolStatic(name) { return { name: name, datatype: 'Bool' }; }
function realStatic(name) { return { name: name, datatype: 'Real' }; }
function intStatic(name) { return { name: name, datatype: 'Int' }; }

const BASE_FIELDS = [
  { key: 'blockName', label: 'Nombre del bloque', type: 'text', default: '', required: true, help: 'Nombre del FB; no debe existir ya.' },
  { key: 'blockNumber', label: 'Número de bloque (0 = automático)', type: 'int', default: '0', required: true, min: 0, max: 65535 },
];
function withBase(fields, defaults) {
  const base = BASE_FIELDS.map((f) => Object.assign({}, f));
  base[0].default = defaults.blockName;
  return base.concat(fields);
}

const TEMPLATES = [
  {
    id: 'motor_start', name: 'Arranque de motor', kind: 'fb',
    description: 'FB de arranque/parada con enclavamiento, fallo y reset. No sustituye la protección eléctrica real.',
    fields: withBase([], { blockName: 'FB_Motor_Start' }),
    make: function () {
      return {
        inputs: [boolInput('Start'), boolInput('Stop'), boolInput('Fault'), boolInput('Reset')],
        outputs: [boolOutput('Run'), boolOutput('Faulted'), boolOutput('Healthy')],
        statics: [boolStatic('RunLatch'), boolStatic('FaultLatch')],
        lines: [
          'IF #Fault THEN',
          '    #FaultLatch := TRUE;',
          '    #RunLatch := FALSE;',
          'ELSIF #Reset THEN',
          '    #FaultLatch := FALSE;',
          'END_IF;',
          '',
          'IF #Stop OR #FaultLatch THEN',
          '    #RunLatch := FALSE;',
          'ELSIF #Start AND NOT #FaultLatch THEN',
          '    #RunLatch := TRUE;',
          'END_IF;',
          '',
          '#Run := #RunLatch;',
          '#Faulted := #FaultLatch;',
          '#Healthy := NOT #FaultLatch;',
        ],
      };
    },
  },
  {
    id: 'valve', name: 'Válvula de dos bobinas', kind: 'fb',
    description: 'FB de apertura/cierre con realimentación, fallo y reset. Las salidas se enclavan hasta la realimentación.',
    fields: withBase([], { blockName: 'FB_Valve' }),
    make: function () {
      return {
        inputs: [boolInput('Open'), boolInput('Close'), boolInput('OpenFb'), boolInput('ClosedFb'), boolInput('Fault'), boolInput('Reset')],
        outputs: [boolOutput('OpenCoil'), boolOutput('CloseCoil'), boolOutput('Opened'), boolOutput('Closed'), boolOutput('Moving'), boolOutput('Faulted'), boolOutput('Healthy')],
        statics: [boolStatic('OpenLatch'), boolStatic('CloseLatch'), boolStatic('FaultLatch')],
        lines: [
          'IF #Fault THEN',
          '    #FaultLatch := TRUE;',
          '    #OpenLatch := FALSE;',
          '    #CloseLatch := FALSE;',
          'ELSIF #Reset THEN',
          '    #FaultLatch := FALSE;',
          'END_IF;',
          '',
          'IF #FaultLatch THEN',
          '    #OpenLatch := FALSE;',
          '    #CloseLatch := FALSE;',
          'ELSIF #Open AND NOT #Close AND NOT #ClosedFb THEN',
          '    #OpenLatch := TRUE;',
          '    #CloseLatch := FALSE;',
          'ELSIF #Close AND NOT #Open AND NOT #OpenFb THEN',
          '    #CloseLatch := TRUE;',
          '    #OpenLatch := FALSE;',
          'ELSIF #OpenFb THEN',
          '    #OpenLatch := FALSE;',
          'ELSIF #ClosedFb THEN',
          '    #CloseLatch := FALSE;',
          'END_IF;',
          '',
          '#OpenCoil := #OpenLatch AND NOT #FaultLatch;',
          '#CloseCoil := #CloseLatch AND NOT #FaultLatch;',
          '#Opened := #OpenFb;',
          '#Closed := #ClosedFb;',
          '#Moving := #OpenCoil OR #CloseCoil;',
          '#Faulted := #FaultLatch;',
          '#Healthy := NOT #FaultLatch;',
        ],
      };
    },
  },
  {
    id: 'pid_simple', name: 'PID discreto simple', kind: 'fb',
    description: 'PID discreto sencillo con Auto/Manual y reset. Las constantes se insertan en el código; no incluye anti-windup ni escalado.',
    fields: withBase([
      { key: 'kp', label: 'Kp', type: 'number', default: '1.0', required: true },
      { key: 'ki', label: 'Ki', type: 'number', default: '0.2', required: true },
      { key: 'kd', label: 'Kd', type: 'number', default: '0.0', required: true },
      { key: 'dt', label: 'Periodo de muestreo (s)', type: 'number', default: '0.1', required: true, min: 0.0001 },
    ], { blockName: 'FB_PID_Simple' }),
    make: function (p) {
      return {
        inputs: [boolInput('Enable'), boolInput('Auto'), boolInput('Reset'), realInput('ProcessValue'), realInput('Setpoint'), realInput('ManualOutput')],
        outputs: [realOutput('Output'), realOutput('Error')],
        statics: [realStatic('Integral'), realStatic('LastError')],
        lines: [
          '#Error := #Setpoint - #ProcessValue;',
          'IF #Reset THEN',
          '    #Integral := 0.0;',
          '    #LastError := 0.0;',
          'END_IF;',
          'IF #Enable AND #Auto THEN',
          '    #Integral := #Integral + (#Error * (' + p.ki + ' * ' + p.dt + '));',
          '    #Output := (' + p.kp + ' * #Error) + #Integral + (' + p.kd + ' * ((#Error - #LastError) / ' + p.dt + '));',
          'ELSIF #Enable THEN',
          '    #Output := #ManualOutput;',
          'ELSE',
          '    #Output := 0.0;',
          'END_IF;',
          '#LastError := #Error;',
        ],
      };
    },
  },
  {
    id: 'alarm', name: 'Alarma con acuse y reset', kind: 'fb',
    description: 'FB de alarma con enclavamiento, acuse y reset cuando la condición desaparece.',
    fields: withBase([], { blockName: 'FB_Alarm' }),
    make: function () {
      return {
        inputs: [boolInput('Condition'), boolInput('Ack'), boolInput('Reset')],
        outputs: [boolOutput('Active'), boolOutput('Latched'), boolOutput('Acked'), boolOutput('NewAlarm')],
        statics: [boolStatic('LatchedState'), boolStatic('AckedState')],
        lines: [
          '#NewAlarm := FALSE;',
          'IF #Condition AND NOT #LatchedState THEN',
          '    #LatchedState := TRUE;',
          '    #NewAlarm := TRUE;',
          'END_IF;',
          'IF #Ack AND #Condition THEN',
          '    #AckedState := TRUE;',
          'END_IF;',
          'IF #Reset AND NOT #Condition THEN',
          '    #LatchedState := FALSE;',
          '    #AckedState := FALSE;',
          'END_IF;',
          '#Active := #Condition;',
          '#Latched := #LatchedState;',
          '#Acked := #AckedState;',
        ],
      };
    },
  },
  {
    id: 'state_machine', name: 'Máquina de estados (4 pasos)', kind: 'fb',
    description: 'FB con CASE de 4 pasos (0/10/20/30), avance por flanco de Next y condición de permiso.',
    fields: withBase([], { blockName: 'FB_StepSequence' }),
    make: function () {
      return {
        inputs: [boolInput('Enable'), boolInput('Next'), boolInput('Reset'), boolInput('ConditionOk')],
        outputs: [intOutput('StepNo'), boolOutput('Ready'), boolOutput('Busy'), boolOutput('Done')],
        statics: [intStatic('State'), boolStatic('LastNext')],
        lines: [
          'IF #Reset OR NOT #Enable THEN',
          '    #State := 0;',
          'ELSE',
          '    CASE #State OF',
          '        0:',
          '            IF #ConditionOk THEN',
          '                #State := 10;',
          '            END_IF;',
          '        10:',
          '            IF #Next AND NOT #LastNext THEN',
          '                #State := 20;',
          '            END_IF;',
          '        20:',
          '            IF #Next AND NOT #LastNext THEN',
          '                #State := 30;',
          '            END_IF;',
          '        30:',
          '            IF NOT #ConditionOk THEN',
          '                #State := 0;',
          '            END_IF;',
          '    ELSE',
          '        #State := 0;',
          '    END_CASE;',
          'END_IF;',
          '#LastNext := #Next;',
          '#StepNo := #State;',
          '#Ready := (#State = 0);',
          '#Busy := (#State > 0) AND (#State < 30);',
          '#Done := (#State = 30);',
        ],
      };
    },
  },
  {
    id: 'mode_manager', name: 'Gestión de modos', kind: 'fb',
    description: 'FB de modos Paro/Manual/Auto con prioridad de fallo y parada.',
    fields: withBase([], { blockName: 'FB_ModeManager' }),
    make: function () {
      return {
        inputs: [boolInput('AutoRequest'), boolInput('ManualRequest'), boolInput('Stop'), boolInput('Fault'), boolInput('Reset')],
        outputs: [intOutput('Mode'), boolOutput('InAuto'), boolOutput('InManual'), boolOutput('Stopped'), boolOutput('Faulted')],
        statics: [intStatic('ModeState'), boolStatic('FaultLatch')],
        lines: [
          'IF #Fault THEN',
          '    #FaultLatch := TRUE;',
          'ELSIF #Reset THEN',
          '    #FaultLatch := FALSE;',
          'END_IF;',
          'IF #FaultLatch THEN',
          '    #ModeState := 0;',
          'ELSIF #Stop THEN',
          '    #ModeState := 0;',
          'ELSIF #AutoRequest THEN',
          '    #ModeState := 2;',
          'ELSIF #ManualRequest THEN',
          '    #ModeState := 1;',
          'END_IF;',
          '#Mode := #ModeState;',
          '#InAuto := (#ModeState = 2) AND NOT #FaultLatch;',
          '#InManual := (#ModeState = 1) AND NOT #FaultLatch;',
          '#Stopped := (#ModeState = 0) OR #FaultLatch;',
          '#Faulted := #FaultLatch;',
        ],
      };
    },
  },
];

function metadata() {
  return TEMPLATES.map((t) => ({ id: t.id, name: t.name, kind: t.kind, description: t.description, fields: t.fields }));
}
function findTemplate(id) {
  const t = TEMPLATES.find((x) => x.id === id);
  if (!t) throw new Error('Plantilla desconocida: ' + id);
  return t;
}
function parseField(field, raw) {
  let value = raw === undefined || raw === null ? field.default : String(raw);
  value = value.trim();
  if (field.required && value === '') throw new Error('El campo "' + field.label + '" es obligatorio.');
  if (field.type === 'int') {
    if (!/^-?\d+$/.test(value)) throw new Error('El campo "' + field.label + '" debe ser un entero.');
    const n = Number(value);
    if (field.min !== undefined && n < field.min) throw new Error('El campo "' + field.label + '" debe ser >= ' + field.min + '.');
    if (field.max !== undefined && n > field.max) throw new Error('El campo "' + field.label + '" debe ser <= ' + field.max + '.');
    return String(n);
  }
  if (field.type === 'number') {
    const n = Number(value);
    if (!Number.isFinite(n)) throw new Error('El campo "' + field.label + '" debe ser un número.');
    if (field.min !== undefined && n < field.min) throw new Error('El campo "' + field.label + '" debe ser >= ' + field.min + '.');
    return n.toFixed(4);
  }
  return value;
}
function normalizeParams(template, params) {
  const out = {};
  for (const f of template.fields) out[f.key] = parseField(f, params && params[f.key]);
  if (!/^[A-Za-z_][A-Za-z0-9 _-]*$/.test(out.blockName)) {
    throw new Error('El nombre del bloque debe empezar por letra o guion bajo y usar solo letras, números, espacios, guion y guion bajo.');
  }
  return out;
}
function sclInterface(section, items, isStatic) {
  if (!items || !items.length) return [];
  const lines = [section];
  for (const x of items) {
    const comment = x.comment ? ' // ' + x.comment : '';
    lines.push('    ' + x.name + ' : ' + x.datatype + ';' + (isStatic ? '' : comment));
  }
  lines.push('END_VAR');
  return lines;
}
function buildScl(blockName, blockNumber, body) {
  const lines = [];
  lines.push('FUNCTION_BLOCK "' + blockName + '"');
  if (blockNumber) lines.push('// Número de bloque: ' + blockNumber);
  lines.push('VERSION : 0.1');
  lines.push.apply(lines, sclInterface('VAR_INPUT', body.inputs, false));
  lines.push.apply(lines, sclInterface('VAR_OUTPUT', body.outputs, false));
  lines.push.apply(lines, sclInterface('VAR', body.statics, true));
  lines.push('BEGIN');
  lines.push.apply(lines, body.lines);
  lines.push('END_FUNCTION_BLOCK');
  return lines.join('\n') + '\n';
}
function dclSection(section, items) {
  if (!items || !items.length) return [];
  const lines = ['    ' + section];
  for (const x of items) lines.push('        ' + x.name + ' : ' + x.datatype + ';');
  lines.push('    END_VAR');
  return lines;
}
function buildDcl(blockName, blockNumber, body) {
  // Formato de documento .s7dcl exportado por TIA para un bloque SCL (UTF-8 con BOM).
  const lines = [];
  lines.push('\uFEFF{');
  lines.push('    S7_EditorMode := "SCL";');
  lines.push('    S7_BlockNumber := "' + blockNumber + '";');
  lines.push('    S7_Optimized := "TRUE";');
  lines.push('    S7_Version := "0.1"');
  lines.push('}');
  lines.push('FUNCTION_BLOCK "' + blockName + '"');
  lines.push.apply(lines, dclSection('VAR_INPUT', body.inputs));
  lines.push.apply(lines, dclSection('VAR_OUTPUT', body.outputs));
  lines.push.apply(lines, dclSection('VAR', body.statics));
  lines.push('    { S7_Language := "SCL" }');
  lines.push('    NETWORK');
  lines.push('');
  for (const line of body.lines) lines.push('        ' + line);
  lines.push('');
  lines.push('    END_NETWORK');
  lines.push('END_FUNCTION_BLOCK');
  return lines.join('\n') + '\n';
}
function allNumbersAndNames(tree) {
  const names = new Set();
  const numbers = new Set();
  for (const n of tree.nodes || []) {
    if (!n.relativePath) continue;
    if (n.relativePath !== 'Program blocks' && n.relativePath.indexOf('Program blocks/') !== 0) continue;
    if (n.name) names.add(n.name);
    const m = /^[A-Za-z]+(\d+)\b/.exec(String(n.bracket || ''));
    if (m) numbers.add(Number(m[1]));
  }
  return { names: names, numbers: numbers };
}
async function callText(client, name, args, timeoutMs) {
  return client.callTool(name, args || {}, timeoutMs || 180000);
}
async function listSoftware(client) {
  const r = await callText(client, 'GetProjectTree', {}, 120000);
  if (!r.ok) throw new Error('No se pudo leer el árbol del proyecto: ' + String(r.text || '').slice(0, 400));
  const obj = parseLoose(r.text);
  const tree = String(obj && obj.tree || '');
  const software = [];
  const re = /PlcSoftware:\s*([^\s\[]+)/g;
  let m;
  while ((m = re.exec(tree))) software.push(m[1]);
  return Array.from(new Set(software));
}
async function buildTemplatePlan(client, opts) {
  const options = opts || {};
  const template = findTemplate(options.id);
  const params = normalizeParams(template, options.params || {});
  let softwarePath = String(options.softwarePath || '').trim();
  if (!softwarePath) {
    const list = await listSoftware(client);
    if (!list.length) throw new Error('No se encontró software PLC en el proyecto.');
    softwarePath = list[0];
  }
  const treeRes = await callText(client, 'GetSoftwareTree', { softwarePath: softwarePath }, 120000);
  if (!treeRes.ok) throw new Error('No se pudo leer el árbol de ' + softwarePath + ': ' + String(treeRes.text || '').slice(0, 500));
  const treeOuter = parseLoose(treeRes.text);
  if (treeOuter && treeOuter.meta && treeOuter.meta.truncated) throw new Error('El árbol de bloques está paginado; no se puede comprobar el nombre/número con seguridad.');
  const tree = parseSoftwareTree((treeOuter && treeOuter.tree) || '');
  const existing = allNumbersAndNames(tree);
  if (existing.names.has(params.blockName)) throw new Error('Ya existe un bloque con el nombre "' + params.blockName + '".');
  let blockNumber = Number(params.blockNumber);
  if (!blockNumber) {
    let max = 0;
    for (const n of existing.numbers) if (n > max) max = n;
    blockNumber = max + 1;
    if (blockNumber > 65535) throw new Error('No quedan números de bloque libres.');
  } else if (existing.numbers.has(blockNumber)) {
    throw new Error('El número de bloque ' + blockNumber + ' ya está en uso.');
  }
  const body = template.make(params);
  const scl = buildScl(params.blockName, blockNumber, body);
  return {
    template: { id: template.id, name: template.name },
    params: params,
    softwarePath: softwarePath,
    blockName: params.blockName,
    blockNumber: blockNumber,
    scl: scl,
    dcl: buildDcl(params.blockName, blockNumber, body),
    importOption: 'Override',
  };
}

module.exports = { metadata, findTemplate, buildTemplatePlan, listSoftware, normalizeParams, buildScl, buildDcl };
