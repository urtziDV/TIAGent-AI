'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');
const { parseLoose, parseSoftwareTree } = require('./checkpoints');

function callText(client, name, args, timeoutMs) {
  return client.callTool(name, args || {}, timeoutMs || 120000);
}
async function callJson(client, name, args, timeoutMs) {
  const r = await callText(client, name, args, timeoutMs);
  if (!r.ok) throw new Error(name + ': ' + String(r.text || 'error').slice(0, 1200));
  return parseLoose(r.text);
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
function stripComments(text) {
  return String(text || '')
    .replace(/\(\*[\s\S]*?\*\)/g, ' ')
    .replace(/\/\/[^\n]*/g, ' ')
    .replace(/<!--[\s\S]*?-->/g, ' ');
}
function escapeRegex(s) { return String(s).replace(/[.*+?^${}()|[\]\\]/g, '\\$&'); }
function mentions(text, name) {
  if (!name) return true;
  const re = new RegExp('(^|[^A-Za-z0-9_])' + escapeRegex(name) + '([^A-Za-z0-9_]|$)', 'i');
  return re.test(text);
}
function normalizeAddress(addr) {
  return String(addr || '').replace(/\s+/g, '').toUpperCase().replace(/^%/, '');
}
function hasComment(c) {
  if (!c) return false;
  if (typeof c === 'string') return Boolean(c.trim());
  if (typeof c === 'object') {
    return Object.keys(c).some((k) => c[k] !== undefined && c[k] !== null && String(c[k]).trim() !== '');
  }
  return false;
}
function addFinding(findings, severity, code, title, message, items, heuristic) {
  if (!items || !items.length) return;
  findings.push({ severity: severity, code: code, title: title, message: message || '', items: items, heuristic: Boolean(heuristic) });
}
function limitList(arr, n) { return n && arr.length > n ? arr.slice(0, n).concat('… y ' + (arr.length - n) + ' más') : arr; }

async function exportSearchText(client, softwarePath, tiaVersion, warnings) {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-audit-'));
  const xml = Number(tiaVersion) < 20;
  try {
    let r;
    if (xml) {
      r = await callText(client, 'ExportBlocks', { softwarePath: softwarePath, exportPath: dir, preservePath: false }, 300000);
    } else {
      r = await callText(client, 'ExportBlocksAsDocuments', { softwarePath: softwarePath, exportPath: dir, preservePath: false }, 300000);
    }
    if (!r.ok) {
      warnings.push('No se pudo exportar el texto de los bloques para la búsqueda de referencias: ' + String(r.text || '').slice(0, 300));
      return '';
    }
    const files = listFiles(dir, xml ? '.xml' : '.s7dcl');
    if (!files.length) {
      warnings.push('La exportación para la búsqueda de referencias no generó archivos.');
      return '';
    }
    return stripComments(files.map((f) => fs.readFileSync(f, 'utf8')).join('\n'));
  } finally {
    try { fs.rmSync(dir, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }
}

async function auditSoftware(client, project, softwarePath, tiaVersion) {
  const warnings = [];
  const treeRes = await callText(client, 'GetSoftwareTree', { softwarePath: softwarePath }, 120000);
  if (!treeRes.ok) throw new Error('No se pudo leer el árbol de ' + softwarePath + ': ' + String(treeRes.text || '').slice(0, 500));
  const treeOuter = parseLoose(treeRes.text);
  if (treeOuter && treeOuter.meta && treeOuter.meta.truncated) {
    warnings.push('El árbol de ' + softwarePath + ' está paginado; la auditoría puede estar incompleta.');
  }
  const tree = parseSoftwareTree((treeOuter && treeOuter.tree) || '');
  const blocks = [];
  for (const n of tree.nodes) {
    if (!n.relativePath) continue;
    if (n.relativePath === 'Program blocks' || n.relativePath.startsWith('Program blocks/')) {
      const bm = /^([A-Za-z]+\d+)\s*,\s*(.+)$/.exec(n.bracket);
      if (bm) blocks.push({ path: n.relativePath, name: n.name, typeName: bm[1].replace(/\d+/g, ''), language: bm[2].trim() });
    }
  }
  const typesRes = await callJson(client, 'GetTypes', { softwarePath: softwarePath }, 120000);
  const types = (typesRes.items || []).map((t) => ({ path: String(t.typePath || t.name || ''), name: String(t.name || '') }));
  const tablesRes = await callJson(client, 'GetPlcTagTables', { softwarePath: softwarePath }, 120000);
  const tagTables = (tablesRes.items || []).map(String);
  const tagsRes = await callJson(client, 'GetPlcTags', { softwarePath: softwarePath, maxTags: 100000 }, 120000);
  const tagData = tagsRes.data || tagsRes;
  if (tagData.truncated) warnings.push('La lista de etiquetas está truncada; hay etiquetas sin analizar.');
  const tags = (tagData.tags || []).map((t) => ({
    name: String(t.name || ''),
    table: String(t.table || ''),
    dataType: String(t.dataType || ''),
    address: String(t.address || ''),
    comment: t.comment || {},
  }));

  const findings = [];
  const softFindings = [];

  const addrMap = new Map();
  for (const t of tags) {
    const a = normalizeAddress(t.address);
    if (!a) continue;
    if (!addrMap.has(a)) addrMap.set(a, []);
    addrMap.get(a).push(t);
  }
  const dupAddr = [];
  for (const [addr, ts] of addrMap) {
    if (ts.length > 1) dupAddr.push(addr + ' → ' + ts.map((t) => t.name).join(', '));
  }
  addFinding(findings, 'high', 'DUPLICATE_TAG_ADDRESS', 'Direcciones de etiqueta duplicadas',
    'Varias etiquetas usan la misma dirección. Revisa si es intencionado.', limitList(dupAddr, 12));

  const noComments = tags.filter((t) => !hasComment(t.comment)).map((t) => '[' + t.table + '] ' + t.name);
  addFinding(findings, 'low', 'TAG_WITHOUT_COMMENT', 'Etiquetas sin comentario',
    'Etiquetas sin comentario en ningún idioma.', limitList(noComments, 12));

  const nonEmptyTables = new Set(tags.map((t) => t.table));
  const emptyTables = tagTables.filter((t) => !nonEmptyTables.has(t));
  addFinding(findings, 'low', 'EMPTY_TAG_TABLE', 'Tablas de etiquetas vacías',
    'Tablas sin ninguna etiqueta.', limitList(emptyTables, 12));

  // Consistencia de bloques.
  const badBlocks = [];
  const knowHow = [];
  for (const b of blocks) {
    try {
      const info = await callJson(client, 'GetBlockInfo', { softwarePath: softwarePath, blockPath: b.path }, 60000);
      if (info && info.isConsistent === false) badBlocks.push(b.path);
      if (info && info.isKnowHowProtected === true) knowHow.push(b.path);
    } catch (e) {
      warnings.push('No se pudo leer la información de ' + b.path + ': ' + (e.message || e));
    }
  }
  addFinding(findings, 'high', 'INCONSISTENT_BLOCK', 'Bloques inconsistentes',
    'Bloques marcados como no consistentes por Openness; compila o revisa su estado.', limitList(badBlocks, 12));
  if (knowHow.length) {
    warnings.push('Bloques con Know-how Protect: ' + limitList(knowHow, 8).join(', '));
  }

  // Uso de etiquetas y tipos en el texto de los bloques (heurística, sin HMI ni fuentes externas).
  let searchText = '';
  try {
    searchText = await exportSearchText(client, softwarePath, tiaVersion, warnings);
  } catch (e) {
    warnings.push('No se pudo preparar la búsqueda de referencias: ' + (e.message || e));
  }
  if (searchText) {
    const unusedTags = tags.filter((t) => !mentions(searchText, t.name)).map((t) => '[' + t.table + '] ' + t.name);
    addFinding(softFindings, 'info', 'TAG_NOT_IN_BLOCK_TEXT', 'Etiquetas no referenciadas en el texto de los bloques',
      'Heurística: no aparecen en el texto de bloques (no se analizan HMI, fuentes externas ni el runtime).',
      limitList(unusedTags, 15), true);
    const unusedTypes = types.filter((t) => !mentions(searchText, t.name)).map((t) => t.path);
    addFinding(softFindings, 'info', 'TYPE_NOT_IN_BLOCK_TEXT', 'Tipos no referenciados en el texto de los bloques',
      'Heurística: no aparecen en el texto de bloques (no se analizan HMI ni fuentes externas).',
      limitList(unusedTypes, 15), true);
  }

  const allFindings = findings.concat(softFindings);
  const summary = {
    blocks: blocks.length,
    types: types.length,
    tagTables: tagTables.length,
    tags: tags.length,
    high: allFindings.filter((f) => f.severity === 'high').length,
    low: allFindings.filter((f) => f.severity === 'low').length,
    info: allFindings.filter((f) => f.severity === 'info').length,
    warnings: warnings.length,
  };
  return { softwarePath, summary, findings: allFindings, warnings: warnings };
}

function formatReport(project, softwareReports) {
  const lines = [];
  lines.push('AUDITORÍA DE PROYECTO');
  lines.push('Proyecto: ' + (project || '(sin nombre)'));
  for (const rep of softwareReports) {
    lines.push('');
    lines.push('PLC: ' + rep.softwarePath);
    lines.push('Bloques: ' + rep.summary.blocks + ' · Tipos: ' + rep.summary.types + ' · Tablas: ' + rep.summary.tagTables + ' · Etiquetas: ' + rep.summary.tags);
    if (!rep.findings.length) lines.push('Sin hallazgos.');
    for (const f of rep.findings) {
      const tag = f.severity === 'high' ? 'ALTA' : (f.severity === 'low' ? 'BAJA' : 'INFO');
      lines.push('[' + tag + '] ' + f.title + (f.heuristic ? ' (heurística)' : ''));
      if (f.message) lines.push('  ' + f.message);
      for (const it of f.items) lines.push('  - ' + it);
    }
    if (rep.warnings.length) {
      lines.push('Avisos:');
      for (const w of rep.warnings) lines.push('  - ' + w);
    }
  }
  lines.push('');
  lines.push('Esta auditoría es de solo lectura. Las comprobaciones marcadas como heurísticas no sustituyen una revisión de seguridad o de compilación.');
  return lines.join('\n');
}

async function auditProject(client, opts) {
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
  const reports = [];
  for (const sp of software) reports.push(await auditSoftware(client, project, sp, options.tiaVersion));
  const allFindings = [];
  const warnings = [];
  for (const r of reports) {
    allFindings.push.apply(allFindings, r.findings);
    warnings.push.apply(warnings, r.warnings);
  }
  return {
    project: project,
    generatedAt: new Date().toISOString(),
    software: reports.map((r) => r.softwarePath),
    summary: {
      plcs: reports.length,
      high: allFindings.filter((f) => f.severity === 'high').length,
      low: allFindings.filter((f) => f.severity === 'low').length,
      info: allFindings.filter((f) => f.severity === 'info').length,
      warnings: warnings.length,
    },
    findings: allFindings,
    warnings: warnings,
    text: formatReport(project, reports),
    softwareReports: reports,
  };
}

module.exports = { auditProject };
