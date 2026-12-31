'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');
const { parseLoose, parseSoftwareTree } = require('./checkpoints');
const { buildXlsx } = require('./xlsx');

function callText(client, name, args, timeoutMs) {
  return client.callTool(name, args || {}, timeoutMs || 180000);
}
async function callJson(client, name, args, timeoutMs) {
  const r = await callText(client, name, args, timeoutMs);
  if (!r.ok) throw new Error(name + ': ' + String(r.text || 'error').slice(0, 1200));
  const obj = parseLoose(r.text);
  if (!obj || typeof obj !== 'object') throw new Error(name + ': respuesta no JSON');
  return obj;
}

function listFiles(dir, ext) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  const walk = (d) => {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      const p = path.join(d, e.name);
      if (e.isDirectory()) walk(p);
      else if (!ext || p.toLowerCase().endsWith(ext.toLowerCase())) out.push(p);
    }
  };
  walk(dir);
  return out;
}

function escapeRegex(s) { return String(s).replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }
function mentions(text, name) {
  if (!text || !name) return false;
  return new RegExp('(^|[^A-Za-z0-9_])' + escapeRegex(name) + '([^A-Za-z0-9_]|$)', 'i').test(text);
}
function commentText(value) {
  if (!value) return '';
  if (typeof value === 'string') return value.trim();
  if (typeof value === 'object') {
    return Object.keys(value).map((k) => String(value[k] || '').trim()).filter(Boolean).join(' · ');
  }
  return String(value).trim();
}
function stripBom(s) { return String(s || '').replace(/^\uFEFF/, ''); }
function unique(arr) { return Array.from(new Set(arr)); }
function safeName(s) { return String(s || '').replace(/[^A-Za-z0-9._-]+/g, '_').replace(/^_+|_+$/g, '') || 'Proyecto'; }
function timestamp(d) {
  const pad = (n) => String(n).padStart(2, '0');
  return d.getFullYear() + pad(d.getMonth() + 1) + pad(d.getDate()) + '-' + pad(d.getHours()) + pad(d.getMinutes()) + pad(d.getSeconds());
}
function ioDirection(address) {
  const a = String(address || '').trim().toUpperCase();
  if (/^%I/.test(a)) return 'Entrada';
  if (/^%Q/.test(a)) return 'Salida';
  if (/^%M/.test(a)) return 'Memoria';
  return 'Otro';
}
function naturalCompare(a, b) {
  const ax = String(a || '').match(/(\d+|\D+)/g) || [];
  const bx = String(b || '').match(/(\d+|\D+)/g) || [];
  for (let i = 0; i < Math.max(ax.length, bx.length); i++) {
    const x = ax[i] || '';
    const y = bx[i] || '';
    if (x === y) continue;
    if (/^\d+$/.test(x) && /^\d+$/.test(y)) return Number(x) - Number(y);
    return x < y ? -1 : 1;
  }
  return 0;
}
function blockGroup(blockPath, blockName) {
  let p = String(blockPath || '');
  if (p.indexOf('Program blocks/') === 0) p = p.slice('Program blocks/'.length);
  if (p.endsWith('/' + blockName)) p = p.slice(0, -(blockName.length + 1));
  if (p === blockName) p = '';
  return p;
}

async function exportBlockSources(client, softwarePath, tiaVersion, warnings) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-docs-'));
  const useXml = Number(tiaVersion) < 20;
  try {
    const r = await callText(client, useXml ? 'ExportBlocks' : 'ExportBlocksAsDocuments', {
      softwarePath: softwarePath, exportPath: dir, preservePath: false,
    }, 300000);
    if (!r.ok) {
      warnings.push('No se pudo exportar el texto de los bloques: ' + String(r.text || '').slice(0, 300));
      return {};
    }
    const files = listFiles(dir, useXml ? '.xml' : '.s7dcl');
    if (!files.length) {
      warnings.push('La exportación de bloques no generó ' + (useXml ? 'XML' : '.s7dcl') + '.');
      return {};
    }
    const out = {};
    for (const f of files) {
      const stem = path.basename(f, path.extname(f));
      if (!out[stem]) out[stem] = stripBom(fs.readFileSync(f, 'utf8'));
    }
    return out;
  } finally {
    try { fs.rmSync(dir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }
}

async function collectPlc(client, softwarePath, tiaVersion, getNow) {
  const warnings = [];
  const treeRes = await callText(client, 'GetSoftwareTree', { softwarePath: softwarePath }, 120000);
  if (!treeRes.ok) throw new Error('No se pudo leer el árbol de ' + softwarePath + ': ' + String(treeRes.text || '').slice(0, 500));
  const treeOuter = parseLoose(treeRes.text);
  if (treeOuter && treeOuter.meta && treeOuter.meta.truncated) warnings.push('El árbol de bloques está paginado; la documentación puede estar incompleta.');
  const tree = parseSoftwareTree((treeOuter && treeOuter.tree) || '');
  const blocks = [];
  for (const n of tree.nodes) {
    if (!n.relativePath) continue;
    if (n.relativePath !== 'Program blocks' && n.relativePath.indexOf('Program blocks/') !== 0) continue;
    const bm = /^([A-Za-z]+\d+)\s*,\s*(.+)$/.exec(n.bracket);
    if (!bm) continue;
    blocks.push({
      path: n.relativePath,
      name: n.name,
      typeName: bm[1].replace(/\d+/g, ''),
      language: bm[2].trim(),
      group: blockGroup(n.relativePath, n.name),
      isConsistent: null,
      source: '',
    });
  }
  const seenNames = new Set();
  for (const b of blocks) {
    if (seenNames.has(b.name)) warnings.push('Hay más de un bloque con el nombre "' + b.name + '"; la búsqueda textual puede ser ambigua.');
    seenNames.add(b.name);
    try {
      const info = await callJson(client, 'GetBlockInfo', { softwarePath: softwarePath, blockPath: b.path }, 60000);
      if (info && typeof info.isConsistent === 'boolean') b.isConsistent = info.isConsistent;
    } catch (e) {
      warnings.push('No se pudo leer la información de ' + b.path + ': ' + (e.message || e));
    }
  }

  const typesRes = await callJson(client, 'GetTypes', { softwarePath: softwarePath }, 120000);
  const types = [];
  for (const t of (typesRes.items || [])) {
    const item = {
      name: String(t.name || ''),
      path: String(t.typePath || ''),
      typeName: String(t.typeName || ''),
      owner: String(t.owner || ''),
      isConsistent: t.isConsistent,
      members: [],
      membersComplete: null,
      memberIssues: [],
    };
    try {
      const info = await callJson(client, 'GetTypeInfo', {
        softwarePath: softwarePath, typePath: item.path, includeMembers: true,
      }, 120000);
      const mm = info && info.members;
      if (mm) {
        item.members = (mm.members || []).map((m) => ({
          path: String(m.path || m.name || ''),
          dataType: String(m.dataType || m.type || ''),
          startValue: m.startValue === undefined ? '' : String(m.startValue),
          comment: commentText(m.comment),
        }));
        item.membersComplete = mm.complete;
        item.memberIssues = Array.isArray(mm.issues) ? mm.issues.map(String) : [];
      }
      if (info && info.isConsistent !== undefined) item.isConsistent = info.isConsistent;
    } catch (e) {
      warnings.push('No se pudo leer la información de ' + item.path + ': ' + (e.message || e));
    }
    types.push(item);
  }

  const tablesRes = await callJson(client, 'GetPlcTagTables', { softwarePath: softwarePath }, 120000);
  const tagTables = (tablesRes.items || []).map((t) => String(t));
  const tagsRes = await callJson(client, 'GetPlcTags', { softwarePath: softwarePath, maxTags: 5000, includeConstants: true }, 120000);
  const tagData = tagsRes.data || tagsRes;
  if (tagData.truncated) warnings.push('La lista de etiquetas está truncada (límite de 5000).');
  const tags = (tagData.tags || []).map((t) => ({
    name: String(t.name || ''),
    table: String(t.table || ''),
    dataType: String(t.dataType || ''),
    address: String(t.address || ''),
    comment: commentText(t.comment),
    direction: ioDirection(t.address),
    externalAccessible: t.externalAccessible,
    externalVisible: t.externalVisible,
    externalWritable: t.externalWritable,
  }));

  const sources = await exportBlockSources(client, softwarePath, tiaVersion, warnings);
  for (const b of blocks) {
    b.source = sources[b.name] || '';
  }

  const typeNames = types.map((t) => t.name).filter(Boolean);
  const blockNames = unique(blocks.map((b) => b.name).filter(Boolean));
  const calls = [];
  for (const b of blocks) {
    if (!b.source) continue;
    for (const other of blockNames) {
      if (other === b.name) continue;
      if (mentions(b.source, other)) calls.push({ from: b.name, to: other, kind: 'bloque' });
    }
    for (const tn of typeNames) {
      if (mentions(b.source, tn)) calls.push({ from: b.name, to: tn, kind: 'tipo de datos' });
    }
  }
  const dedup = new Map();
  for (const c of calls) dedup.set(c.from + '\u0000' + c.to + '\u0000' + c.kind, c);
  const callsSorted = Array.from(dedup.values()).sort((a, b) => {
    const x = a.from + '|' + a.to;
    const y = b.from + '|' + b.to;
    return x < y ? -1 : (x > y ? 1 : 0);
  });

  return {
    softwarePath: softwarePath,
    blocks: blocks,
    types: types,
    tagTables: tagTables,
    tags: tags,
    calls: callsSorted,
    warnings: warnings,
  };
}

async function collectHmi(client, softwarePath) {
  const warnings = [];
  let programType = '';
  let screenNames = [];
  let tagTables = [];
  let connections = [];
  let tags = [];
  let screens = [];
  let alarms = [];
  try {
    const info = await callJson(client, 'GetHmiProgramInfo', { softwarePath: softwarePath }, 120000);
    programType = String(info.programType || '');
    if (Array.isArray(info.screens)) screenNames = info.screens.map(String);
  } catch (e) {
    warnings.push('No se pudo leer la información del programa HMI: ' + (e.message || e));
  }
  try {
    const s = await callJson(client, 'GetHmiScreens', { softwarePath: softwarePath }, 120000);
    if (Array.isArray(s.items)) screenNames = s.items.map(String);
  } catch (e) {
    if (!screenNames.length) warnings.push('No se pudieron listar las pantallas HMI: ' + (e.message || e));
  }
  for (const screenName of screenNames) {
    let detail = null;
    try {
      detail = await callJson(client, 'GetHmiScreenItemDetails', { softwarePath: softwarePath, screenName: screenName }, 120000);
    } catch (e) {
      warnings.push('No se pudieron leer los elementos de la pantalla "' + screenName + '": ' + (e.message || e));
    }
    const items = detail && Array.isArray(detail.items) ? detail.items : [];
    screens.push({
      name: screenName,
      width: detail && detail.screen ? detail.screen.width : '',
      height: detail && detail.screen ? detail.screen.height : '',
      items: items.map((it) => ({
        name: String(it.name || ''),
        type: String(it.type || ''),
        left: it.attributes && it.attributes.Left !== undefined ? it.attributes.Left : '',
        top: it.attributes && it.attributes.Top !== undefined ? it.attributes.Top : '',
        width: it.attributes && it.attributes.Width !== undefined ? it.attributes.Width : '',
        height: it.attributes && it.attributes.Height !== undefined ? it.attributes.Height : '',
      })),
    });
  }
  try {
    const t = await callJson(client, 'GetHmiTagTables', { softwarePath: softwarePath }, 120000);
    tagTables = (t.items || []).map(String);
  } catch (e) {
    warnings.push('No se pudieron listar las tablas de etiquetas HMI: ' + (e.message || e));
  }
  try {
    const d = await callJson(client, 'GetHmiTagDetails', { softwarePath: softwarePath, tagTableName: '' }, 180000);
    const items = Array.isArray(d.items) ? d.items : [];
    for (const item of items) {
      const a = item.attributes || {};
      tags.push({
        name: String(a.Name || item.name || ''),
        table: String(item.container || ''),
        dataType: String(a.DataType || ''),
        hmiDataType: String(a.HmiDataType || ''),
        connection: String(a.Connection || ''),
        address: String(a.Address || ''),
        plcTag: String(a.PlcTag || ''),
        plcName: String(a.PlcName || ''),
        acquisitionCycle: String(a.AcquisitionCycle || ''),
      });
    }
    if (d.failed && d.failed.length) warnings.push('Algunas etiquetas HMI no se pudieron leer: ' + d.failed.length + '.');
  } catch (e) {
    warnings.push('No se pudieron leer las etiquetas HMI: ' + (e.message || e));
  }
  try {
    const c = await callJson(client, 'GetHmiConnections', { softwarePath: softwarePath }, 120000);
    connections = (c.items || []).map((x) => (x && typeof x === 'object') ? String(x.name || x.Name || JSON.stringify(x)) : String(x));
  } catch (e) {
    warnings.push('No se pudieron leer las conexiones HMI: ' + (e.message || e));
  }
  if (programType.toLowerCase() !== 'unified') {
    if (programType) warnings.push('Las alarmas discretas HMI solo se leen para programas WinCC Unified; este programa es ' + programType + '.');
  } else {
    try {
      const r = await callText(client, 'GetUnifiedHmiDiscreteAlarms', { hmiSoftwarePath: softwarePath }, 180000);
      if (!r.ok) warnings.push('La lectura de alarmas HMI devolvió avisos parciales; se muestran los campos disponibles.');
      const a = parseLoose(r.text);
      const ameta = a && a.meta ? a.meta : null;
      if (ameta && ameta.success === false) warnings.push('La lectura de alarmas HMI devolvió avisos parciales; se muestran los campos disponibles.');
      const list = ameta && Array.isArray(ameta.alarms) ? ameta.alarms : (a && Array.isArray(a.alarms) ? a.alarms : []);
      alarms = list.map((x) => ({
        name: String(x.Name || ''),
        alarmClass: String(x.AlarmClass || ''),
        triggerTag: String(x.RaisedStateTag || ''),
        triggerBit: String(x.RaisedStateTagBitNumber !== undefined ? x.RaisedStateTagBitNumber : (x.TriggerBitAddress || '')),
        triggerMode: String(x.TriggerMode || ''),
        eventText: commentText(x.EventText),
        priority: String(x.Priority || ''),
        area: String(x.Area || ''),
        id: String(x.Id || ''),
      }));
      if (ameta && ameta.alarmClasses) {
        // Las clases se guardan como referencia para la configuración, sin inflar el documento.
        if (!alarms.length) warnings.push('El HMI no tiene alarmas discretas.');
      }
    } catch (e) {
      warnings.push('No se pudieron leer las alarmas HMI: ' + (e.message || e));
    }
  }
  return {
    softwarePath: softwarePath,
    programType: programType || '',
    screens: screens,
    tagTables: tagTables,
    tags: tags,
    connections: connections,
    alarms: alarms,
    warnings: warnings,
  };
}

async function collectDocumentation(client, opts) {
  const options = opts || {};
  const st = await callJson(client, 'GetState', {}, 30000);
  if (!st.isConnected) throw new Error('TIA Portal no está conectado.');
  const project = st.project || '';
  const ptRes = await callText(client, 'GetProjectTree', {}, 120000);
  if (!ptRes.ok) throw new Error('No se pudo leer el árbol del proyecto.');
  const pt = parseLoose(ptRes.text);
  const tree = String((pt && pt.tree) || '');
  const software = [];
  const re = /PlcSoftware:\s*([^\s\[]+)/g;
  let m;
  while ((m = re.exec(tree))) software.push(m[1]);
  if (!software.length) throw new Error('No se encontró software PLC en el proyecto.');
  const uniqueSoftware = unique(software);
  const hmiSoftware = [];
  const hre = /HmiSoftware:\s*([^\s\[]+)/g;
  let hm;
  while ((hm = hre.exec(tree))) hmiSoftware.push(hm[1]);
  const now = options.now instanceof Date ? options.now : new Date();
  const plcs = [];
  for (const sp of uniqueSoftware) plcs.push(await collectPlc(client, sp, options.tiaVersion, now));
  const hmis = [];
  for (const hs of unique(hmiSoftware)) hmis.push(await collectHmi(client, hs));
  const summary = {
    plcs: plcs.length,
    blocks: plcs.reduce((n, p) => n + p.blocks.length, 0),
    types: plcs.reduce((n, p) => n + p.types.length, 0),
    tags: plcs.reduce((n, p) => n + p.tags.length, 0),
    tagTables: plcs.reduce((n, p) => n + p.tagTables.length, 0),
    calls: plcs.reduce((n, p) => n + p.calls.length, 0),
    hmis: hmis.length,
    hmiScreens: hmis.reduce((n, h) => n + h.screens.length, 0),
    hmiTags: hmis.reduce((n, h) => n + h.tags.length, 0),
    hmiAlarms: hmis.reduce((n, h) => n + h.alarms.length, 0),
    hmiConnections: hmis.reduce((n, h) => n + h.connections.length, 0),
    warnings: plcs.reduce((n, p) => n + p.warnings.length, 0) + hmis.reduce((n, h) => n + h.warnings.length, 0),
  };
  return {
    project: project,
    generatedAt: now.toISOString(),
    generatedDisplay: now.toLocaleString('es-ES'),
    tiaVersion: options.tiaVersion ? String(options.tiaVersion) : '',
    plcs: plcs,
    hmis: hmis,
    summary: summary,
    warnings: plcs.reduce((a, p) => a.concat(p.warnings), []).concat(hmis.reduce((a, h) => a.concat(h.warnings), [])),
  };
}

function mdCell(value) {
  return String(value === null || value === undefined ? '' : value).replace(/\|/g, '\\|').replace(/\r?\n/g, '<br>');
}
function boolText(v) { return v === true ? 'Sí' : (v === false ? 'No' : '—'); }
function blockDesc(b) {
  return { typeName: b.typeName, language: b.language, group: b.group, isConsistent: b.isConsistent };
}
function tagRows(plc, direction) {
  return plc.tags.filter((t) => direction === 'all' || t.direction === direction);
}
function udtMemberRows(type) {
  return (type.members || []).map((m) => [type.name, m.path, m.dataType, m.startValue || '', m.comment || '']);
}
function callRows(plc) {
  return (plc.calls || []).map((c) => [c.from, c.to, c.kind]);
}

function renderHmiMarkdown(hmis) {
  const out = [];
  out.push('## HMI');
  out.push('');
  if (!hmis || !hmis.length) {
    out.push('El proyecto no contiene software HMI.');
    out.push('');
    return out;
  }
  for (const h of hmis) {
    out.push('### ' + h.softwarePath);
    out.push('');
    out.push('Tipo de programa: ' + (h.programType || 'desconocido') + '. Pantallas: ' + h.screens.length + ' · Tags HMI: ' + h.tags.length + ' · Conexiones: ' + h.connections.length + ' · Alarmas discretas: ' + h.alarms.length + '.');
    out.push('');
    out.push('#### Pantallas');
    out.push('');
    if (h.screens.length) {
      out.push('| Pantalla | Ancho | Alto | Elementos |');
      out.push('|---|---:|---:|---:|');
      for (const s of h.screens) out.push('| ' + [s.name, s.width, s.height, s.items.length].map(mdCell).join(' | ') + ' |');
      out.push('');
      for (const s of h.screens) {
        if (!s.items.length) continue;
        out.push('##### ' + s.name + ': elementos');
        out.push('');
        out.push('| Elemento | Tipo | X | Y | Ancho | Alto |');
        out.push('|---|---|---:|---:|---:|---:|');
        for (const it of s.items) out.push('| ' + [it.name, it.type, it.left, it.top, it.width, it.height].map(mdCell).join(' | ') + ' |');
        out.push('');
      }
    } else out.push('_(sin pantallas)_');
    out.push('');
    out.push('#### Tags HMI');
    out.push('');
    out.push('Tablas: ' + (h.tagTables.length ? h.tagTables.join(', ') : '_(ninguna)_'));
    out.push('');
    if (h.tags.length) {
      out.push('| Tabla | Tag | Tipo HMI | Tipo PLC | Conexión | Tag PLC | Dirección | Ciclo |');
      out.push('|---|---|---|---|---|---|---|---|');
      for (const x of h.tags) out.push('| ' + [x.table, x.name, x.hmiDataType, x.dataType, x.connection, x.plcTag, x.address, x.acquisitionCycle].map(mdCell).join(' | ') + ' |');
    } else out.push('_(sin tags HMI)_');
    out.push('');
    out.push('#### Conexiones HMI');
    out.push('');
    if (h.connections.length) for (const c of h.connections) out.push('- ' + c);
    else out.push('_(sin conexiones HMI)_');
    out.push('');
    out.push('#### Alarmas discretas HMI');
    out.push('');
    if (h.alarms.length) {
      out.push('| Alarma | Clase | Tag disparo | Bit | Modo | Texto | Prioridad | Área |');
      out.push('|---|---|---|---:|---|---|---:|---|');
      for (const a of h.alarms) out.push('| ' + [a.name, a.alarmClass, a.triggerTag, a.triggerBit, a.triggerMode, a.eventText, a.priority, a.area].map(mdCell).join(' | ') + ' |');
    } else out.push('_(sin alarmas discretas HMI legibles)_');
    out.push('');
    if (h.warnings.length) {
      out.push('Avisos HMI:');
      for (const w of h.warnings) out.push('- ' + w);
      out.push('');
    }
  }
  out.push('La lectura HMI es de solo lectura. La escritura HMI no está expuesta en esta versión porque no se puede restaurar de forma automática y completa desde el MCP.');
  out.push('');
  return out;
}

function renderHmiHtml(hmis) {
  const s = [];
  s.push('<h2>HMI</h2>');
  if (!hmis || !hmis.length) {
    s.push('<p><em>El proyecto no contiene software HMI.</em></p>');
    return s.join('\n');
  }
  for (const h of hmis) {
    s.push('<h3>' + escHtml(h.softwarePath) + '</h3>');
    s.push('<p>Tipo de programa: ' + escHtml(h.programType || 'desconocido') + '. Pantallas: ' + h.screens.length + ' · Tags HMI: ' + h.tags.length + ' · Conexiones: ' + h.connections.length + ' · Alarmas discretas: ' + h.alarms.length + '.</p>');
    s.push('<h4>Pantallas</h4>');
    s.push(h.screens.length ? htmlTable(['Pantalla', 'Ancho', 'Alto', 'Elementos'], h.screens.map((x) => [x.name, x.width, x.height, x.items.length])) : '<p><em>Sin pantallas</em></p>');
    for (const sc of h.screens) {
      if (!sc.items.length) continue;
      s.push('<h5>' + escHtml(sc.name) + ': elementos</h5>');
      s.push(htmlTable(['Elemento', 'Tipo', 'X', 'Y', 'Ancho', 'Alto'], sc.items.map((it) => [it.name, it.type, it.left, it.top, it.width, it.height])));
    }
    s.push('<h4>Tags HMI</h4>');
    s.push(h.tags.length ? htmlTable(['Tabla', 'Tag', 'Tipo HMI', 'Tipo PLC', 'Conexión', 'Tag PLC', 'Dirección', 'Ciclo'], h.tags.map((x) => [x.table, x.name, x.hmiDataType, x.dataType, x.connection, x.plcTag, x.address, x.acquisitionCycle])) : '<p><em>Sin tags HMI</em></p>');
    s.push('<h4>Conexiones HMI</h4>');
    s.push(h.connections.length ? htmlTable(['Conexión'], h.connections.map((c) => [c])) : '<p><em>Sin conexiones HMI</em></p>');
    s.push('<h4>Alarmas discretas HMI</h4>');
    s.push(h.alarms.length ? htmlTable(['Alarma', 'Clase', 'Tag disparo', 'Bit', 'Modo', 'Texto', 'Prioridad', 'Área'], h.alarms.map((a) => [a.name, a.alarmClass, a.triggerTag, a.triggerBit, a.triggerMode, a.eventText, a.priority, a.area])) : '<p><em>Sin alarmas discretas HMI legibles</em></p>');
    if (h.warnings.length) {
      s.push('<h4>Avisos HMI</h4><ul>');
      for (const w of h.warnings) s.push('<li>' + escHtml(w) + '</li>');
      s.push('</ul>');
    }
  }
  s.push('<p>La lectura HMI es de solo lectura. La escritura HMI no está expuesta en esta versión porque no se puede restaurar de forma automática y completa desde el MCP.</p>');
  return s.join('\n');
}

function renderMarkdown(data) {
  const out = [];
  out.push('# Documentación del proyecto ' + data.project);
  out.push('');
  out.push('Generada por **TIAgent AI** el ' + data.generatedDisplay + '.');
  out.push('');
  out.push('> Vista previa generada de forma determinista a partir de TIA Portal. Las referencias entre bloques son textuales y aproximadas; no sustituyen las referencias cruzadas de TIA Portal ni una revisión humana.');
  out.push('');
  out.push('## Resumen');
  out.push('');
  out.push('| PLCs | Bloques | UDTs | Tablas de etiquetas | Etiquetas | Referencias textuales | Avisos |');
  out.push('|---|---:|---:|---:|---:|---:|---:|');
  out.push('| ' + data.summary.plcs + ' | ' + data.summary.blocks + ' | ' + data.summary.types + ' | ' + data.summary.tagTables + ' | ' + data.summary.tags + ' | ' + data.summary.calls + ' | ' + data.summary.warnings + ' |');
  out.push('');
  out.push('| HMI | Pantallas HMI | Tags HMI | Conexiones HMI | Alarmas HMI |');
  out.push('|---|---:|---:|---:|---:|');
  out.push('| ' + (data.summary.hmis || 0) + ' | ' + (data.summary.hmiScreens || 0) + ' | ' + (data.summary.hmiTags || 0) + ' | ' + (data.summary.hmiConnections || 0) + ' | ' + (data.summary.hmiAlarms || 0) + ' |');
  out.push('');
  for (const plc of data.plcs) {
    out.push('## PLC ' + plc.softwarePath);
    out.push('');
    out.push('### Bloques');
    out.push('');
    out.push('| Bloque | Tipo | Lenguaje | Grupo | Consistente |');
    out.push('|---|---|---|---|---|');
    for (const b of plc.blocks) {
      out.push('| ' + [b.name, b.typeName, b.language, b.group, boolText(b.isConsistent)].map(mdCell).join(' | ') + ' |');
    }
    out.push('');
    out.push('### Lista de E/S');
    out.push('');
    const inputs = tagRows(plc, 'Entrada');
    const outputs = tagRows(plc, 'Salida');
    out.push('#### Entradas (' + inputs.length + ')');
    out.push('');
    if (inputs.length) {
      out.push('| Dirección | Etiqueta | Tipo | Comentario |');
      out.push('|---|---|---|---|');
      for (const t of inputs) out.push('| ' + [t.address, t.name, t.dataType, t.comment].map(mdCell).join(' | ') + ' |');
    } else out.push('_(sin entradas)_');
    out.push('');
    out.push('#### Salidas (' + outputs.length + ')');
    out.push('');
    if (outputs.length) {
      out.push('| Dirección | Etiqueta | Tipo | Comentario |');
      out.push('|---|---|---|---|');
      for (const t of outputs) out.push('| ' + [t.address, t.name, t.dataType, t.comment].map(mdCell).join(' | ') + ' |');
    } else out.push('_(sin salidas)_');
    out.push('');
    out.push('### Tablas de etiquetas');
    out.push('');
    out.push('| Tabla | Entradas | Salidas | Memoria | Total |');
    out.push('|---|---:|---:|---:|---:|');
    for (const table of plc.tagTables) {
      const ts = plc.tags.filter((t) => t.table === table);
      out.push('| ' + [table, ts.filter((t) => t.direction === 'Entrada').length, ts.filter((t) => t.direction === 'Salida').length, ts.filter((t) => t.direction === 'Memoria').length, ts.length].map(mdCell).join(' | ') + ' |');
    }
    out.push('');
    out.push('### UDTs');
    out.push('');
    if (!plc.types.length) out.push('_(sin UDTs)_');
    for (const t of plc.types) {
      out.push('#### ' + t.name + (t.path && t.path !== t.name ? ' (' + t.path + ')' : ''));
      out.push('');
      out.push('Tipo: ' + (t.typeName || '—') + ' · Consistente: ' + boolText(t.isConsistent) + '.');
      if (t.membersComplete === false) out.push('**Aviso:** la lectura de campos puede estar incompleta.');
      out.push('');
      if (t.members.length) {
        out.push('| Campo | Tipo | Valor inicial | Comentario |');
        out.push('|---|---|---|---|');
        for (const m of t.members) out.push('| ' + [m.path, m.dataType, m.startValue, m.comment].map(mdCell).join(' | ') + ' |');
      } else out.push('_(sin campos declarados)_');
      out.push('');
    }
    out.push('### Referencias textuales entre bloques');
    out.push('');
    if (plc.calls.length) {
      out.push('| Desde | Hacia | Tipo |');
      out.push('|---|---|---|');
      for (const c of plc.calls) out.push('| ' + [c.from, c.to, c.kind].map(mdCell).join(' | ') + ' |');
    } else out.push('_(no se detectaron referencias textuales)_');
    out.push('');
    out.push('### Anexo: código exportado de bloques');
    out.push('');
    for (const b of plc.blocks) {
      out.push('#### ' + b.name);
      out.push('');
      out.push('Tipo ' + b.typeName + ' · ' + b.language + ' · Ruta `' + b.path + '`.');
      out.push('');
      if (b.source) {
        out.push('```text');
        out.push(b.source.replace(/```/g, '` ` `'));
        out.push('```');
      } else out.push('_(sin texto exportado para este bloque)_');
      out.push('');
    }
    if (plc.warnings.length) {
      out.push('### Avisos de ' + plc.softwarePath);
      out.push('');
      for (const w of plc.warnings) out.push('- ' + w);
      out.push('');
    }
  }
  out.push.apply(out, renderHmiMarkdown(data.hmis || []));
  return out.join('\n');
}

function escHtml(s) {
  return String(s === null || s === undefined ? '' : s)
    .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
}
function htmlTable(headers, rows) {
  const head = '<tr>' + headers.map((h) => '<th>' + escHtml(h) + '</th>').join('') + '</tr>';
  const body = rows.map((r) => '<tr>' + r.map((c) => '<td>' + escHtml(c) + '</td>').join('') + '</tr>').join('');
  return '<table><thead>' + head + '</thead><tbody>' + body + '</tbody></table>';
}
function renderHtml(data) {
  const h = [];
  h.push('<!DOCTYPE html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">');
  h.push('<title>Documentación ' + escHtml(data.project) + '</title><style>');
  h.push('body{font-family:-apple-system,Segoe UI,Arial,sans-serif;margin:32px auto;max-width:1100px;padding:0 20px;color:#0f172a;line-height:1.45}h1,h2,h3,h4{line-height:1.2}table{border-collapse:collapse;width:100%;margin:10px 0 22px;font-size:14px}th,td{border:1px solid #cbd5e1;padding:6px 9px;text-align:left;vertical-align:top}th{background:#e2e8f0}pre{background:#0f172a;color:#e2e8f0;padding:14px;overflow:auto;border-radius:6px;font-size:12px;line-height:1.4}code{font-family:Consolas,monospace}.note{background:#f1f5f9;border-left:4px solid #64748b;padding:12px 16px;margin:16px 0}');
  h.push('</style></head><body>');
  h.push('<h1>Documentación del proyecto ' + escHtml(data.project) + '</h1>');
  h.push('<p>Generada por <strong>TIAgent AI</strong> el ' + escHtml(data.generatedDisplay) + '.</p>');
  h.push('<div class="note">Generada de forma determinista a partir de TIA Portal. Las referencias textuales son aproximadas; no sustituyen las referencias cruzadas de TIA Portal ni una revisión humana.</div>');
  h.push('<h2>Resumen</h2>' + htmlTable(['PLCs', 'Bloques', 'UDTs', 'Tablas de etiquetas', 'Etiquetas', 'Referencias textuales', 'Avisos'], [[data.summary.plcs, data.summary.blocks, data.summary.types, data.summary.tagTables, data.summary.tags, data.summary.calls, data.summary.warnings]]));
  h.push(htmlTable(['HMI', 'Pantallas HMI', 'Tags HMI', 'Conexiones HMI', 'Alarmas HMI'], [[data.summary.hmis || 0, data.summary.hmiScreens || 0, data.summary.hmiTags || 0, data.summary.hmiConnections || 0, data.summary.hmiAlarms || 0]]));
  for (const plc of data.plcs) {
    h.push('<h2>PLC ' + escHtml(plc.softwarePath) + '</h2>');
    h.push('<h3>Bloques</h3>');
    h.push(htmlTable(['Bloque', 'Tipo', 'Lenguaje', 'Grupo', 'Consistente'], plc.blocks.map((b) => [b.name, b.typeName, b.language, b.group, boolText(b.isConsistent)])));
    h.push('<h3>Lista de E/S</h3>');
    const inputs = tagRows(plc, 'Entrada');
    const outputs = tagRows(plc, 'Salida');
    h.push('<h4>Entradas (' + inputs.length + ')</h4>');
    h.push(inputs.length ? htmlTable(['Dirección', 'Etiqueta', 'Tipo', 'Comentario'], inputs.map((t) => [t.address, t.name, t.dataType, t.comment])) : '<p><em>Sin entradas</em></p>');
    h.push('<h4>Salidas (' + outputs.length + ')</h4>');
    h.push(outputs.length ? htmlTable(['Dirección', 'Etiqueta', 'Tipo', 'Comentario'], outputs.map((t) => [t.address, t.name, t.dataType, t.comment])) : '<p><em>Sin salidas</em></p>');
    h.push('<h3>Tablas de etiquetas</h3>');
    h.push(htmlTable(['Tabla', 'Entradas', 'Salidas', 'Memoria', 'Total'], plc.tagTables.map((table) => {
      const ts = plc.tags.filter((t) => t.table === table);
      return [table, ts.filter((t) => t.direction === 'Entrada').length, ts.filter((t) => t.direction === 'Salida').length, ts.filter((t) => t.direction === 'Memoria').length, ts.length];
    })));
    h.push('<h3>UDTs</h3>');
    if (!plc.types.length) h.push('<p><em>Sin UDTs</em></p>');
    for (const t of plc.types) {
      h.push('<h4>' + escHtml(t.name) + (t.path && t.path !== t.name ? ' <small>(' + escHtml(t.path) + ')</small>' : '') + '</h4>');
      h.push('<p>Tipo: ' + escHtml(t.typeName || '—') + ' · Consistente: ' + boolText(t.isConsistent) + '</p>');
      if (t.membersComplete === false) h.push('<p><strong>Aviso:</strong> la lectura de campos puede estar incompleta.</p>');
      if (t.members.length) h.push(htmlTable(['Campo', 'Tipo', 'Valor inicial', 'Comentario'], t.members.map((m) => [m.path, m.dataType, m.startValue, m.comment])));
      else h.push('<p><em>Sin campos declarados</em></p>');
    }
    h.push('<h3>Referencias textuales entre bloques</h3>');
    h.push(plc.calls.length ? htmlTable(['Desde', 'Hacia', 'Tipo'], plc.calls.map((c) => [c.from, c.to, c.kind])) : '<p><em>No se detectaron referencias textuales</em></p>');
    h.push('<h3>Anexo: código exportado de bloques</h3>');
    for (const b of plc.blocks) {
      h.push('<h4>' + escHtml(b.name) + '</h4>');
      h.push('<p>Tipo ' + escHtml(b.typeName) + ' · ' + escHtml(b.language) + ' · Ruta <code>' + escHtml(b.path) + '</code></p>');
      if (b.source) h.push('<pre>' + escHtml(b.source) + '</pre>');
      else h.push('<p><em>Sin texto exportado para este bloque</em></p>');
    }
    if (plc.warnings.length) {
      h.push('<h3>Avisos de ' + escHtml(plc.softwarePath) + '</h3><ul>');
      for (const w of plc.warnings) h.push('<li>' + escHtml(w) + '</li>');
      h.push('</ul>');
    }
  }
  h.push(renderHmiHtml(data.hmis || []));
  h.push('</body></html>');
  return h.join('\n');
}

function renderXlsx(data) {
  const summary = [['TIAgent AI — Documentación del proyecto'], ['Proyecto', data.project], ['Generada', data.generatedDisplay]];
  summary.push([]);
  summary.push(['PLC', 'Bloques', 'UDTs', 'Tablas de etiquetas', 'Etiquetas', 'Referencias textuales', 'Avisos']);
  for (const plc of data.plcs) {
    summary.push([
      plc.softwarePath,
      plc.blocks.length,
      plc.types.length,
      plc.tagTables.length,
      plc.tags.length,
      plc.calls.length,
      plc.warnings.length,
    ]);
  }
  summary.push([]);
  summary.push(['HMI', 'Pantallas', 'Tags HMI', 'Conexiones', 'Alarmas']);
  for (const h of (data.hmis || [])) summary.push([h.softwarePath, h.screens.length, h.tags.length, h.connections.length, h.alarms.length]);
  const blocks = [['PLC', 'Bloque', 'Tipo', 'Lenguaje', 'Grupo', 'Consistente']];
  const tags = [['PLC', 'Tabla', 'Etiqueta', 'Tipo', 'Dirección', 'Comentario', 'Zona']];
  const inputs = [['PLC', 'Dirección', 'Etiqueta', 'Tipo', 'Comentario']];
  const outputs = [['PLC', 'Dirección', 'Etiqueta', 'Tipo', 'Comentario']];
  const types = [['PLC', 'UDT', 'Tipo', 'Ruta', 'Campos', 'Consistente']];
  const fields = [['PLC', 'UDT', 'Campo', 'Tipo', 'Valor inicial', 'Comentario']];
  const calls = [['PLC', 'Desde', 'Hacia', 'Tipo']];
  const warnings = [['PLC', 'Aviso']];
  const code = [['PLC', 'Bloque', 'Tipo', 'Lenguaje', 'Ruta', 'Código exportado']];
  const hmiScreens = [['HMI', 'Pantalla', 'Ancho', 'Alto', 'Elementos']];
  const hmiTags = [['HMI', 'Tabla', 'Tag', 'Tipo HMI', 'Tipo PLC', 'Conexión', 'Tag PLC', 'Dirección', 'Ciclo']];
  const hmiAlarms = [['HMI', 'Alarma', 'Clase', 'Tag disparo', 'Bit', 'Modo', 'Texto', 'Prioridad', 'Área']];
  const hmiConnections = [['HMI', 'Conexión']];
  for (const plc of data.plcs) {
    for (const b of plc.blocks) blocks.push([plc.softwarePath, b.name, b.typeName, b.language, b.group, boolText(b.isConsistent)]);
    for (const t of plc.tags) {
      tags.push([plc.softwarePath, t.table, t.name, t.dataType, t.address, t.comment, t.direction]);
      if (t.direction === 'Entrada') inputs.push([plc.softwarePath, t.address, t.name, t.dataType, t.comment]);
      if (t.direction === 'Salida') outputs.push([plc.softwarePath, t.address, t.name, t.dataType, t.comment]);
    }
    for (const t of plc.types) {
      types.push([plc.softwarePath, t.name, t.typeName, t.path, t.members.length, boolText(t.isConsistent)]);
      for (const m of t.members) fields.push([plc.softwarePath, t.name, m.path, m.dataType, m.startValue, m.comment]);
    }
    for (const c of plc.calls) calls.push([plc.softwarePath, c.from, c.to, c.kind]);
    for (const w of plc.warnings) warnings.push([plc.softwarePath, w]);
    for (const b of plc.blocks) code.push([plc.softwarePath, b.name, b.typeName, b.language, b.path, b.source]);
  }
  for (const h of (data.hmis || [])) {
    for (const s of h.screens) hmiScreens.push([h.softwarePath, s.name, s.width, s.height, s.items.length]);
    for (const x of h.tags) hmiTags.push([h.softwarePath, x.table, x.name, x.hmiDataType, x.dataType, x.connection, x.plcTag, x.address, x.acquisitionCycle]);
    for (const a of h.alarms) hmiAlarms.push([h.softwarePath, a.name, a.alarmClass, a.triggerTag, a.triggerBit, a.triggerMode, a.eventText, a.priority, a.area]);
    for (const c of h.connections) hmiConnections.push([h.softwarePath, c]);
  }
  return buildXlsx([
    { name: 'Resumen', rows: summary },
    { name: 'Bloques', rows: blocks },
    { name: 'Entradas', rows: inputs },
    { name: 'Salidas', rows: outputs },
    { name: 'Etiquetas', rows: tags },
    { name: 'UDTs', rows: types },
    { name: 'Campos UDT', rows: fields },
    { name: 'Llamadas', rows: calls },
    { name: 'Avisos', rows: warnings },
    { name: 'Código', rows: code },
    { name: 'HMI Pantallas', rows: hmiScreens },
    { name: 'HMI Tags', rows: hmiTags },
    { name: 'HMI Alarmas', rows: hmiAlarms },
    { name: 'HMI Conexiones', rows: hmiConnections },
  ]);
}

async function generateDocumentation(client, opts) {
  const options = opts || {};
  const format = String(options.format || 'md').toLowerCase();
  if (format !== 'md' && format !== 'html' && format !== 'xlsx') throw new Error('Formato no soportado: ' + format);
  const data = await collectDocumentation(client, options);
  let content;
  let mime;
  let ext;
  if (format === 'md') {
    content = Buffer.from(renderMarkdown(data), 'utf8');
    mime = 'text/markdown; charset=utf-8';
    ext = 'md';
  } else if (format === 'html') {
    content = Buffer.from(renderHtml(data), 'utf8');
    mime = 'text/html; charset=utf-8';
    ext = 'html';
  } else {
    content = renderXlsx(data);
    mime = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
    ext = 'xlsx';
  }
  const base = safeName(data.project);
  const generated = options.now instanceof Date ? options.now : new Date(data.generatedAt);
  return {
    format: format,
    filename: 'TIAgentAI_Documentacion_' + base + '_' + timestamp(generated) + '.' + ext,
    mime: mime,
    encoding: 'base64',
    contentBase64: content.toString('base64'),
    bytes: content.length,
    summary: data.summary,
    project: data.project,
    warnings: data.warnings,
  };
}

module.exports = {
  collectDocumentation,
  generateDocumentation,
  renderMarkdown,
  renderHtml,
  renderXlsx,
  ioDirection,
  commentText,
};
