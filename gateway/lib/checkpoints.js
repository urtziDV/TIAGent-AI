'use strict';

const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { diffLines } = require('./diff');
const policy = require('./toolPolicy');

const DEFAULT_ROOT = process.env.TIAGENT_AI_CHECKPOINTS_DIR || path.join(
  process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local'),
  'TIAgentAI',
  'checkpoints'
);
const FILE_WRITE_TOOLS = new Set(['WritePlcSclSourceFile']);
const EXPORT_TOOLS = new Set([
  'ExportBlock', 'ExportBlocks', 'ExportType', 'ExportTypes', 'ExportPlcTagTable',
  'ExportAsDocuments', 'ExportBlocksAsDocuments', 'SaveExport',
]);
const UNSUPPORTED_TOOLS = new Set([
  'ImportPlcExternalSource', 'GenerateBlocksFromExternalSource',
]);
const BLOCK_BRACKET = /^([A-Za-z]+\d+)\s*,\s*(.+)$/;
const ROOT_GROUP = 'Program blocks';

function sleep(ms) { return new Promise((resolve) => setTimeout(resolve, ms)); }
function sha1(text) { return crypto.createHash('sha1').update(String(text)).digest('hex'); }
function nowStamp() {
  const d = new Date();
  const p = (n) => String(n).padStart(2, '0');
  return d.getFullYear() + p(d.getMonth() + 1) + p(d.getDate()) + '-' +
    p(d.getHours()) + p(d.getMinutes()) + p(d.getSeconds());
}
function safeId() { return crypto.randomBytes(3).toString('hex'); }

function parseLoose(text) {
  let cur = text;
  for (let i = 0; i < 3; i++) {
    if (typeof cur !== 'string') return cur;
    try { cur = JSON.parse(cur); } catch (e) { return cur; }
    if (cur && typeof cur.message === 'string') {
      try { cur = JSON.parse(cur.message); } catch (e) { /* message humano */ }
    }
  }
  return cur;
}

function parseOuterJson(text) {
  try { return JSON.parse(text); } catch (e) { return null; }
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

async function readWhenReady(file, timeoutMs) {
  const end = Date.now() + (timeoutMs || 4000);
  let lastErr = null;
  while (Date.now() < end) {
    try {
      const st = fs.statSync(file);
      if (st.isFile() && st.size > 1) {
        return fs.readFileSync(file, 'utf8');
      }
    } catch (e) { lastErr = e; }
    await sleep(150);
  }
  if (lastErr) throw lastErr;
  throw new Error('El archivo exportado está vacío o sigue bloqueado: ' + file);
}

function stem(file) {
  return path.basename(file).replace(/\.[^.]+$/, '');
}

function fileMapByStem(files) {
  const map = new Map();
  const dup = new Set();
  for (const f of files) {
    const s = stem(f).toLowerCase();
    if (map.has(s)) dup.add(s);
    map.set(s, f);
  }
  if (dup.size) {
    throw new Error('La exportación contiene nombres duplicados y no se puede asociar de forma segura: ' +
      Array.from(dup).join(', '));
  }
  return map;
}

function groupPathForBlock(blockPath) {
  const prefix = ROOT_GROUP + '/';
  if (!blockPath.startsWith(prefix)) return null;
  const rel = blockPath.slice(prefix.length);
  const idx = rel.lastIndexOf('/');
  return idx >= 0 ? rel.slice(0, idx) : '';
}
function groupPathForType(typePath) {
  const idx = typePath.lastIndexOf('/');
  return idx >= 0 ? typePath.slice(0, idx) : '';
}
function folderPathForTable(tableName) {
  const idx = tableName.lastIndexOf('/');
  return idx >= 0 ? tableName.slice(0, idx) : '';
}

function parseSoftwareTree(treeText) {
  const lines = String(treeText || '').replace(/\r/g, '').split('\n');
  const nodes = [];
  const stack = [];
  const nodeRe = /^((?:│   |    )*)(├── |└── )?(.*)$/;
  for (const line of lines) {
    if (!line || line.trim().startsWith('```')) continue;
    const m = nodeRe.exec(line);
    if (!m) continue;
    const prefix = m[1] || '';
    const connector = m[2] || '';
    const rest = (m[3] || '').trim();
    if (!rest) continue;
    let depth;
    if (!connector) {
      if (prefix.length !== 0) continue;
      depth = 0;
    } else {
      depth = prefix.length / 4 + 1;
    }
    const bm = /^(.*?)\s*\[([^\]]*)\]\s*$/.exec(rest);
    const name = (bm ? bm[1] : rest).trim();
    const bracket = bm ? bm[2].trim() : '';
    if (!name) continue;
    const parent = depth > 0 ? (stack[depth - 1] ? stack[depth - 1].path : '') : '';
    const node = { depth, name, bracket, path: parent ? parent + '/' + name : name, relativePath: '' };
    stack.length = depth;
    stack[depth] = node;
    nodes.push(node);
  }
  const root = nodes.find((n) => n.depth === 0) || null;
  if (root) {
    const rp = root.path;
    for (const n of nodes) {
      if (n.path === rp) n.relativePath = '';
      else if (n.path.startsWith(rp + '/')) n.relativePath = n.path.slice(rp.length + 1);
      else n.relativePath = n.path;
    }
  }
  return { root, nodes };
}

function normalizeXml(text) {
  return String(text === undefined || text === null ? '' : text)
    .replace(/\r\n/g, '\n')
    .replace(/<DocumentInfo>[\s\S]*?<\/DocumentInfo>\s*/, '');
}

function summarizeArgs(toolName, args) {
  const a = args || {};
  const bits = [];
  if (a.softwarePath) bits.push('PLC=' + a.softwarePath);
  if (a.blockPath) bits.push('bloque=' + a.blockPath);
  if (a.typePath) bits.push('tipo=' + a.typePath);
  if (a.tagTableName) bits.push('tabla=' + a.tagTableName);
  if (a.outputPath) bits.push('archivo=' + a.outputPath);
  if (a.kind) bits.push('tipo=' + a.kind);
  return bits.join(' · ') || 'sin argumentos';
}

class CheckpointManager {
  constructor(client, opts) {
    this.client = client;
    this.options = opts || {};
    this.root = this.options.rootDir || DEFAULT_ROOT;
    this.log = this.options.log || (() => {});
    this.retention = this.options.retention || 20;
    this.tiaVersion = String(this.options.tiaVersion || '');
    this.docsSupported = Number(this.tiaVersion) >= 20;
    fs.mkdirSync(this.root, { recursive: true });
  }

  kind(toolName, args) {
    if (!toolName) return null;
    if (FILE_WRITE_TOOLS.has(toolName)) return 'file';
    if (UNSUPPORTED_TOOLS.has(toolName)) return 'unsupported';
    if (EXPORT_TOOLS.has(toolName)) return null;
    if (!policy.isWriteTool(toolName)) return null;
    if (toolName === 'RenamePlcObject') {
      const k = String((args && args.kind) || 'block').toLowerCase();
      if (k !== 'block' && k !== 'type' && k !== 'tagtable') return 'unsupported';
    }
    return 'project';
  }

  async _call(name, args, timeoutMs) {
    return this.client.callTool(name, args || {}, timeoutMs);
  }

  async _json(name, args, timeoutMs) {
    const r = await this._call(name, args, timeoutMs);
    if (!r.ok) throw new Error(name + ': ' + String(r.text || 'error').slice(0, 1500));
    const parsed = parseLoose(r.text);
    if (!parsed || typeof parsed !== 'object') throw new Error(name + ': respuesta no JSON');
    if (parsed.meta && parsed.meta.truncated) {
      throw new Error(name + ': el resultado está paginado y el checkpoint actual requiere el texto completo.');
    }
    return parsed;
  }

  async _readInventory(softwarePath, allowTruncated) {
    const treeRes = await this._call('GetSoftwareTree', { softwarePath }, 120000);
    if (!treeRes.ok) throw new Error('No se pudo leer el árbol del PLC: ' + String(treeRes.text || '').slice(0, 1000));
    const treeOuter = parseOuterJson(treeRes.text);
    if (treeOuter && treeOuter.meta && treeOuter.meta.truncated) {
      if (!allowTruncated) throw new Error('El árbol del PLC está paginado; no se puede crear un checkpoint completo en esta versión.');
    }
    const treeText = (treeOuter && treeOuter.tree) || '';
    const parsedTree = parseSoftwareTree(treeText);
    const root = parsedTree.root;
    const rootPrefix = root ? root.path + '/' : '';
    const blocks = [];
    const groups = [];
    let hasUnits = Boolean(parsedTree.nodes.find((n) => /^Software units$/i.test(n.name)));
    const blockNames = new Map();
    for (const n of parsedTree.nodes) {
      if (!n.relativePath) continue;
      if (/^Software units(\/|$)/i.test(n.relativePath)) hasUnits = true;
      if (n.relativePath === ROOT_GROUP || n.relativePath.startsWith(ROOT_GROUP + '/')) {
        const bm = BLOCK_BRACKET.exec(n.bracket);
        if (bm) {
          const kind = bm[1].replace(/\d+/g, '');
          const existing = blockNames.get(n.name) || 0;
          blockNames.set(n.name, existing + 1);
          blocks.push({
            path: n.relativePath,
            name: n.name,
            typeName: kind,
            programmingLanguage: bm[2].trim(),
            group: groupPathForBlock(n.relativePath) || '',
          });
        } else {
          groups.push(n.relativePath);
        }
      }
    }
    for (const [name, count] of blockNames) {
      if (count > 1) throw new Error('El proyecto tiene bloques con el mismo nombre en grupos distintos (' + name + '); el checkpoint aún no los soporta.');
    }

    const typesRes = await this._call('GetTypes', { softwarePath }, 120000);
    if (!typesRes.ok) throw new Error('No se pudieron leer los tipos: ' + String(typesRes.text || '').slice(0, 1000));
    const typesOuter = parseLoose(typesRes.text);
    if (typesOuter && typesOuter.meta && typesOuter.meta.truncated) {
      throw new Error('La lista de tipos está paginada; no se puede crear un checkpoint completo.');
    }
    const types = (typesOuter && typesOuter.items ? typesOuter.items : []).map((t) => ({
      path: String(t.typePath || t.name || ''),
      name: String(t.name || ''),
      typeName: String(t.typeName || ''),
      owner: String(t.owner || ''),
    }));
    if (types.some((t) => /^Software units(\/|$)/i.test(t.owner) || /^Software units(\/|$)/i.test(t.path))) hasUnits = true;

    const tablesRes = await this._json('GetPlcTagTables', { softwarePath }, 120000);
    const tagTables = (tablesRes.items || []).map(String);
    if (tagTables.some((t) => /^Software units(\/|$)/i.test(t))) hasUnits = true;

    const tagsRes = await this._json('GetPlcTags', { softwarePath, maxTags: 100000 }, 120000);
    const tagData = tagsRes.data || tagsRes;
    if (tagData.truncated) throw new Error('La lista de etiquetas está truncada; no se puede crear un checkpoint completo.');
    const tags = (tagData.tags || []).map((t) => ({
      name: String(t.name || ''),
      table: String(t.table || ''),
      dataType: String(t.dataType || ''),
      address: String(t.address || ''),
      comment: t.comment || {},
    }));

    let externalSources = [];
    try {
      const extRes = await this._call('GetPlcExternalSources', { softwarePath }, 60000);
      if (extRes.ok) {
        const eo = parseLoose(extRes.text);
        externalSources = (eo && eo.items ? eo.items : []).map(String);
      }
    } catch (e) { /* fuentes externas no son necesarias para el rollback de objetos */ }

    try {
      const u = await this._call('GetSoftwareUnits', { softwarePath }, 60000);
      if (u.ok) {
        const up = parseLoose(u.text);
        const count = (up && up.meta && up.meta.unitCount) || (up && up.units ? up.units.length : 0);
        if (count > 0) hasUnits = true;
      }
    } catch (e) { /* CPU sin PlcUnitProvider */ }
    if (hasUnits) {
      throw new Error('El rollback automático actual no soporta proyectos con software units; usa el archivo .zap para una restauración manual.');
    }

    return {
      softwarePath,
      rootName: root ? root.name : '',
      hasUnits: false,
      blocks: blocks,
      groups: groups,
      types: types,
      tagTables: tagTables,
      tags: tags,
      externalSources: externalSources,
    };
  }

  async _exportSnapshot(softwarePath, inventory, baseDir, opts) {
    const options = opts || {};
    const files = { blocks: {}, types: {}, tagTables: {}, docs: {} };
    const warnings = [];
    const dirs = {
      blocks: path.join(baseDir, 'blocks'),
      types: path.join(baseDir, 'types'),
      tagTables: path.join(baseDir, 'tagtables'),
      docs: path.join(baseDir, 'docs'),
    };
    for (const d of Object.values(dirs)) fs.mkdirSync(d, { recursive: true });

    if (inventory.blocks.length) {
      const r = await this._call('ExportBlocks', {
        softwarePath, exportPath: dirs.blocks, preservePath: false,
      }, 300000);
      if (!r.ok) throw new Error('No se pudieron exportar los bloques: ' + String(r.text || '').slice(0, 1200));
      const xmlFiles = fileMapByStem(listFiles(dirs.blocks, '.xml'));
      for (const b of inventory.blocks) {
        const f = xmlFiles.get(b.name.toLowerCase());
        if (!f) throw new Error('Falta el XML exportado del bloque ' + b.name + '; se cancela el cambio para no perder la copia.');
        await readWhenReady(f, 5000);
        files.blocks[b.path] = f;
      }
      if (this.docsSupported && options.docs !== false) {
        try {
          const dr = await this._call('ExportBlocksAsDocuments', {
            softwarePath, exportPath: dirs.docs, preservePath: false,
          }, 300000);
          if (dr.ok) {
            const docs = fileMapByStem(listFiles(dirs.docs, '.s7dcl'));
            for (const b of inventory.blocks) {
              const f = docs.get(b.name.toLowerCase());
              if (f) { await readWhenReady(f, 5000); files.docs[b.path] = f; }
            }
            if (Object.keys(files.docs).length < inventory.blocks.length) {
              warnings.push('Algunos bloques no tienen documento .s7dcl; su diff se mostrará en XML.');
            }
          } else {
            warnings.push('No se pudo exportar el texto legible de los bloques; el diff usará XML.');
          }
        } catch (e) {
          warnings.push('No se pudo exportar el texto legible de los bloques: ' + (e.message || e));
        }
      }
    }

    if (inventory.types.length) {
      const r = await this._call('ExportTypes', {
        softwarePath, exportPath: dirs.types, preservePath: false,
      }, 300000);
      if (!r.ok) throw new Error('No se pudieron exportar los tipos: ' + String(r.text || '').slice(0, 1200));
      const typeFiles = fileMapByStem(listFiles(dirs.types, '.xml'));
      for (const t of inventory.types) {
        const f = typeFiles.get(t.name.toLowerCase());
        if (!f) throw new Error('Falta el XML exportado del tipo ' + t.name + '; se cancela el cambio.');
        await readWhenReady(f, 5000);
        files.types[t.path] = f;
      }
    }

    for (let i = 0; i < inventory.tagTables.length; i++) {
      const table = inventory.tagTables[i];
      const target = path.join(dirs.tagTables, 'table-' + String(i + 1).padStart(4, '0') + '.xml');
      const r = await this._call('ExportPlcTagTable', {
        softwarePath, tagTableName: table, exportPath: target,
      }, 180000);
      if (!r.ok) throw new Error('No se pudo exportar la tabla de etiquetas ' + table + ': ' + String(r.text || '').slice(0, 1000));
      await readWhenReady(target, 5000);
      files.tagTables[table] = target;
    }

    return { files, warnings };
  }

  async _archive(softwarePath, dir, id, meta) {
    const target = path.join(dir, 'archive');
    fs.mkdirSync(target, { recursive: true });
    const name = 'checkpoint-' + id;
    try {
      const r = await this._call('ArchiveProject', {
        targetDirectory: target, archiveName: name, mode: 'compressed',
      }, 300000);
      if (!r.ok) throw new Error(String(r.text || 'ArchiveProject falló').slice(0, 1000));
      const p = parseLoose(r.text);
      const archivePath = (p && p.data && p.data.archivePath) || (p && p.outputPath) || '';
      if (archivePath && fs.existsSync(archivePath)) {
        meta.archive = { path: archivePath, sizeBytes: fs.statSync(archivePath).size };
      } else {
        const found = listFiles(target, '');
        if (found.length) meta.archive = { path: found[0], sizeBytes: fs.statSync(found[0]).size };
        else meta.warnings.push('ArchiveProject no devolvió un archivo verificable.');
      }
    } catch (e) {
      meta.warnings.push('No se pudo crear el archivo .zap completo (puede haber cambios sin guardar): ' + (e.message || e));
    }
  }

  async beforeWrite(toolName, args, ctx) {
    const kind = this.kind(toolName, args);
    if (!kind) return null;
    if (kind === 'unsupported') {
      throw new Error('La herramienta ' + toolName + ' no tiene rollback automático en esta versión. No se ejecuta.');
    }
    if (args && args.dryRun === true) return null;
    if (kind === 'file') return await this._beforeFile(toolName, args, ctx);
    return await this._beforeProject(toolName, args, ctx);
  }

  async _beforeFile(toolName, args, ctx) {
    const target = path.resolve(String((args && args.outputPath) || ''));
    if (!args || !args.outputPath) throw new Error('WritePlcSclSourceFile no indicó outputPath; no se puede guardar la copia.');
    const id = nowStamp() + '-' + safeId();
    const dir = path.join(this.root, id);
    fs.mkdirSync(path.join(dir, 'before'), { recursive: true });
    const existed = fs.existsSync(target);
    let backup = '';
    let size = 0;
    if (existed) {
      const content = fs.readFileSync(target);
      backup = path.join(dir, 'before', path.basename(target || 'archivo') + '.bak');
      fs.writeFileSync(backup, content);
      size = content.length;
    }
    const meta = {
      schema: 1,
      id, createdAt: new Date().toISOString(), kind: 'file',
      tool: toolName, argsSummary: summarizeArgs(toolName, args),
      project: (ctx && ctx.project) || '', tiaVersion: this.tiaVersion,
      file: { path: target, existed, size, backup },
      warnings: [], status: 'active',
    };
    fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(meta, null, 2), 'utf8');
    this.log('Checkpoint de archivo creado: ' + id);
    this._prune();
    return meta;
  }

  async _beforeProject(toolName, args, ctx) {
    const softwarePath = String((args && args.softwarePath) || '');
    if (!softwarePath) throw new Error('La herramienta no indicó softwarePath; no se puede crear el checkpoint.');
    const stateRes = await this._call('GetState', {}, 30000);
    if (!stateRes.ok) throw new Error('No hay conexión activa con TIA Portal para crear el checkpoint.');
    const state = parseLoose(stateRes.text);
    if (!state || !state.isConnected) throw new Error('TIA Portal no está conectado; no se puede crear el checkpoint.');

    const id = nowStamp() + '-' + safeId();
    const dir = path.join(this.root, id);
    fs.mkdirSync(path.join(dir, 'before', 'program'), { recursive: true });
    const meta = {
      schema: 1,
      id, createdAt: new Date().toISOString(), kind: 'project',
      tool: toolName, argsSummary: summarizeArgs(toolName, args),
      project: state.project || (ctx && ctx.project) || '',
      tiaVersion: this.tiaVersion, softwarePath,
      warnings: [], status: 'active',
      files: {}, inventoryBefore: null, archive: null,
    };
    try {
      const inventory = await this._readInventory(softwarePath);
      const exported = await this._exportSnapshot(softwarePath, inventory, path.join(dir, 'before', 'program'), { docs: true });
      meta.inventoryBefore = inventory;
      meta.files = exported.files;
      meta.warnings.push.apply(meta.warnings, exported.warnings || []);
      await this._archive(softwarePath, path.join(dir, 'before'), id, meta);
      fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(meta, null, 2), 'utf8');
      this.log('Checkpoint creado: ' + id + ' · ' + toolName + ' · ' + meta.project);
      this._prune();
      return meta;
    } catch (e) {
      // Un checkpoint incompleto no debe habilitar una escritura.
      try { fs.rmSync(dir, { recursive: true, force: true }); } catch (e2) { /* ignore */ }
      throw new Error('No se pudo crear el checkpoint seguro: ' + (e.message || e));
    }
  }

  _dir(id) { return path.join(this.root, String(id)); }
  _readMetaById(id) {
    const p = path.join(this._dir(id), 'meta.json');
    if (!fs.existsSync(p)) throw new Error('Checkpoint no encontrado: ' + id);
    return JSON.parse(fs.readFileSync(p, 'utf8'));
  }
  _saveMeta(meta) {
    fs.writeFileSync(path.join(this._dir(meta.id), 'meta.json'), JSON.stringify(meta, null, 2), 'utf8');
  }
  list(opts) {
    const options = opts || {};
    if (!fs.existsSync(this.root)) return [];
    const rows = [];
    for (const name of fs.readdirSync(this.root)) {
      try {
        const meta = JSON.parse(fs.readFileSync(path.join(this.root, name, 'meta.json'), 'utf8'));
        if (options.project && meta.project && meta.project !== options.project) continue;
        rows.push(meta);
      } catch (e) { /* ignora directorios incompletos */ }
    }
    rows.sort((a, b) => String(b.createdAt).localeCompare(String(a.createdAt)));
    return options.limit ? rows.slice(0, options.limit) : rows;
  }
  latestActive(project) {
    return this.list({ project: project || '' }).find((m) => !m.rolledBackAt && m.status !== 'rolledBack') || null;
  }
  _prune() {
    try {
      const rows = this.list({});
      for (const meta of rows.slice(this.retention)) {
        if (!meta || !meta.id) continue;
        fs.rmSync(this._dir(meta.id), { recursive: true, force: true });
      }
    } catch (e) { /* la retención no debe impedir el cambio */ }
  }

  _blockPathForFile(block) { return block.path; }

  async _compareAndDiff(meta, beforeFiles, afterFiles, beforeInventory, afterInventory) {
    const changes = {
      blocks: { added: [], removed: [], modified: [] },
      types: { added: [], removed: [], modified: [] },
      tagTables: { added: [], removed: [], modified: [] },
      tags: { added: [], removed: [], modified: [] },
      externalSources: { added: [], removed: [] },
      groups: { added: [], removed: [] },
    };
    const beforeBlocks = new Map(beforeInventory.blocks.map((b) => [b.path, b]));
    const afterBlocks = new Map(afterInventory.blocks.map((b) => [b.path, b]));
    for (const p of afterBlocks.keys()) if (!beforeBlocks.has(p)) changes.blocks.added.push(p);
    for (const p of beforeBlocks.keys()) if (!afterBlocks.has(p)) changes.blocks.removed.push(p);
    const blockDiff = [];
    for (const [p, b] of beforeBlocks) {
      if (!afterBlocks.has(p)) continue;
      let beforeFile = '';
      let afterFile = '';
      let isXml = false;
      if (beforeFiles.docs && beforeFiles.docs[p] && afterFiles.docs && afterFiles.docs[p]) {
        beforeFile = beforeFiles.docs[p];
        afterFile = afterFiles.docs[p];
      } else if (beforeFiles.blocks && beforeFiles.blocks[p] && afterFiles.blocks && afterFiles.blocks[p]) {
        beforeFile = beforeFiles.blocks[p];
        afterFile = afterFiles.blocks[p];
        isXml = true;
      }
      if (!beforeFile || !afterFile) {
        changes.blocks.modified.push(p);
        blockDiff.push('### ' + p + '\n(no se pudo comparar el contenido exportado)');
        continue;
      }
      let beforeText = await readWhenReady(beforeFile, 2000);
      let afterText = await readWhenReady(afterFile, 2000);
      if (isXml) { beforeText = normalizeXml(beforeText); afterText = normalizeXml(afterText); }
      if (beforeText !== afterText) {
        changes.blocks.modified.push(p);
        blockDiff.push('### ' + p + '\n' + diffLines(beforeText, afterText, {
          oldLabel: 'a/' + b.name, newLabel: 'b/' + b.name, maxLines: 220, maxChars: 9000,
        }));
      }
    }

    const beforeTypes = new Map(beforeInventory.types.map((t) => [t.path, t]));
    const afterTypes = new Map(afterInventory.types.map((t) => [t.path, t]));
    for (const p of afterTypes.keys()) if (!beforeTypes.has(p)) changes.types.added.push(p);
    for (const p of beforeTypes.keys()) if (!afterTypes.has(p)) changes.types.removed.push(p);
    const typeDiff = [];
    for (const [p, t] of beforeTypes) {
      if (!afterTypes.has(p)) continue;
      const bf = beforeFiles.types && beforeFiles.types[p];
      const af = afterFiles.types && afterFiles.types[p];
      if (!bf || !af) { changes.types.modified.push(p); continue; }
      const bt = normalizeXml(await readWhenReady(bf, 2000));
      const at = normalizeXml(await readWhenReady(af, 2000));
      if (bt !== at) {
        changes.types.modified.push(p);
        typeDiff.push('### tipo ' + p + '\n' + diffLines(bt, at, {
          oldLabel: 'a/' + t.name + '.xml', newLabel: 'b/' + t.name + '.xml', maxLines: 120, maxChars: 4000,
        }));
      }
    }

    const beforeTables = new Map(beforeInventory.tagTables.map((t) => [t, t]));
    const afterTables = new Map(afterInventory.tagTables.map((t) => [t, t]));
    for (const t of afterTables.keys()) if (!beforeTables.has(t)) changes.tagTables.added.push(t);
    for (const t of beforeTables.keys()) if (!afterTables.has(t)) changes.tagTables.removed.push(t);
    const beforeTags = new Map(beforeInventory.tags.map((t) => [t.table + '\u0000' + t.name, t]));
    const afterTags = new Map(afterInventory.tags.map((t) => [t.table + '\u0000' + t.name, t]));
    for (const [k, t] of afterTags) if (!beforeTags.has(k)) changes.tags.added.push(t);
    for (const [k, t] of beforeTags) if (!afterTags.has(k)) changes.tags.removed.push(t);
    for (const [k, a] of afterTags) {
      const b = beforeTags.get(k);
      if (!b) continue;
      if (a.dataType !== b.dataType || a.address !== b.address || JSON.stringify(a.comment) !== JSON.stringify(b.comment)) {
        changes.tags.modified.push({ before: b, after: a });
      }
    }
    for (const t of afterInventory.externalSources) if (beforeInventory.externalSources.indexOf(t) < 0) changes.externalSources.added.push(t);
    for (const t of beforeInventory.externalSources) if (afterInventory.externalSources.indexOf(t) < 0) changes.externalSources.removed.push(t);
    for (const g of afterInventory.groups) if (beforeInventory.groups.indexOf(g) < 0) changes.groups.added.push(g);
    for (const g of beforeInventory.groups) if (afterInventory.groups.indexOf(g) < 0) changes.groups.removed.push(g);

    const lines = [];
    const addList = (label, arr) => { if (arr.length) lines.push(label + ': ' + arr.join(', ')); };
    addList('Bloques nuevos', changes.blocks.added);
    addList('Bloques eliminados', changes.blocks.removed);
    addList('Bloques modificados', changes.blocks.modified);
    addList('Tipos nuevos', changes.types.added);
    addList('Tipos eliminados', changes.types.removed);
    addList('Tipos modificados', changes.types.modified);
    addList('Tablas de etiquetas nuevas', changes.tagTables.added);
    addList('Tablas de etiquetas eliminadas', changes.tagTables.removed);
    if (changes.tags.added.length) lines.push('Etiquetas nuevas: ' + changes.tags.added.map((t) => '[' + t.table + '] ' + t.name).join(', '));
    if (changes.tags.removed.length) lines.push('Etiquetas eliminadas: ' + changes.tags.removed.map((t) => '[' + t.table + '] ' + t.name).join(', '));
    if (changes.tags.modified.length) lines.push('Etiquetas modificadas: ' + changes.tags.modified.map((t) => '[' + t.after.table + '] ' + t.after.name).join(', '));
    addList('Fuentes externas nuevas', changes.externalSources.added);
    addList('Fuentes externas eliminadas', changes.externalSources.removed);
    if (changes.groups.added.length) lines.push('Carpetas nuevas (no se eliminan en el rollback): ' + changes.groups.added.join(', '));

    const parts = [];
    if (lines.length) parts.push(lines.join('\n'));
    if (blockDiff.length) parts.push(blockDiff.join('\n\n'));
    if (typeDiff.length) parts.push(typeDiff.join('\n\n'));
    if (changes.tags.added.length) parts.push('Etiquetas añadidas:\n' + changes.tags.added.map((t) => '+ [' + t.table + '] ' + t.name + ' ' + t.dataType + ' ' + t.address).join('\n'));
    if (changes.tags.removed.length) parts.push('Etiquetas eliminadas:\n' + changes.tags.removed.map((t) => '- [' + t.table + '] ' + t.name).join('\n'));
    if (changes.tags.modified.length) {
      parts.push('Etiquetas modificadas:\n' + changes.tags.modified.map((x) => {
        const b = x.before, a = x.after;
        return '~ [' + a.table + '] ' + a.name + ' · tipo ' + b.dataType + '→' + a.dataType + ' · dirección ' + b.address + '→' + a.address;
      }).join('\n'));
    }
    if (changes.groups.added.length) parts.push('Nota: el rollback restaura el contenido, pero puede dejar carpetas vacías creadas por el agente.');
    let text = parts.join('\n\n');
    if (text.length > 40000) text = text.slice(0, 40000) + '\n... (diff truncado)';
    return { changes, text };
  }

  async finish(checkpoint, opts) {
    const options = opts || {};
    if (!checkpoint || !checkpoint.id) return null;
    let meta = this._readMetaById(checkpoint.id);
    if (meta.kind === 'file') {
      const oldText = meta.file.existed && meta.file.backup && fs.existsSync(meta.file.backup)
        ? fs.readFileSync(meta.file.backup, 'utf8') : '';
      const newText = fs.existsSync(meta.file.path) ? fs.readFileSync(meta.file.path, 'utf8') : '';
      meta.diff = diffLines(oldText, newText, {
        oldLabel: 'a/' + path.basename(meta.file.path), newLabel: 'b/' + path.basename(meta.file.path),
        maxLines: 300, maxChars: 12000,
      });
      meta.changes = { file: { path: meta.file.path, existed: meta.file.existed, existsNow: fs.existsSync(meta.file.path) } };
      meta.completedAt = new Date().toISOString();
      meta.toolOk = Boolean(options.toolOk);
      this._saveMeta(meta);
      return meta;
    }

    try {
      const afterInv = await this._readInventory(meta.softwarePath);
      const afterDir = path.join(this._dir(meta.id), 'after');
      const afterExp = await this._exportSnapshot(meta.softwarePath, afterInv, afterDir, { docs: true });
      const compared = await this._compareAndDiff(meta, meta.files, afterExp.files, meta.inventoryBefore, afterInv);
      meta.inventoryAfter = afterInv;
      meta.changes = compared.changes;
      meta.diff = compared.text;
      meta.afterFiles = afterExp.files;
      meta.warnings.push.apply(meta.warnings, afterExp.warnings || []);
      meta.diffComplete = true;
    } catch (e) {
      meta.diffError = e.message || String(e);
      meta.warnings.push('No se pudo capturar el estado posterior: ' + (e.message || e));
    }
    meta.completedAt = new Date().toISOString();
    meta.toolOk = Boolean(options.toolOk);
    this._saveMeta(meta);
    return meta;
  }

  _blockFilesForImport(meta) {
    const out = [];
    for (const b of meta.inventoryBefore.blocks) {
      const f = meta.files.blocks && meta.files.blocks[b.path];
      if (!f) throw new Error('No hay copia XML del bloque ' + b.path);
      out.push({ block: b, file: f, groupPath: groupPathForBlock(b.path), kind: b.typeName });
    }
    return out;
  }

  async rollback(id, ctx) {
    const meta = id ? this._readMetaById(id) : this.latestActive(ctx && ctx.project);
    if (!meta) throw new Error('No hay ningún cambio reversible guardado.');
    if (meta.rolledBackAt) throw new Error('Ese checkpoint ya se deshizo.');
    if (meta.kind === 'file') return await this._rollbackFile(meta);
    return await this._rollbackProject(meta);
  }

  async _rollbackFile(meta) {
    const f = meta.file;
    const result = { id: meta.id, kind: 'file', path: f.path, messages: [] };
    if (f.existed) {
      if (!f.backup || !fs.existsSync(f.backup)) throw new Error('Falta la copia de seguridad del archivo.');
      fs.copyFileSync(f.backup, f.path);
      result.messages.push('Archivo restaurado: ' + f.path);
    } else if (fs.existsSync(f.path)) {
      fs.unlinkSync(f.path);
      result.messages.push('Archivo nuevo eliminado: ' + f.path);
    } else {
      result.messages.push('El archivo ya no existía.');
    }
    meta.rolledBackAt = new Date().toISOString();
    meta.status = 'rolledBack';
    meta.rollback = result;
    this._saveMeta(meta);
    return { meta, result, text: result.messages.join('\n') };
  }

  async _rollbackProject(meta) {
    if (!meta.softwarePath) throw new Error('El checkpoint no tiene softwarePath.');
    const stateRes = await this._call('GetState', {}, 30000);
    const state = parseLoose(stateRes.text);
    if (!state || !state.isConnected) throw new Error('TIA Portal no está conectado.');
    if (meta.project && state.project && state.project !== meta.project) {
      throw new Error('El proyecto abierto (' + state.project + ') no es el del checkpoint (' + meta.project + ').');
    }
    const result = { id: meta.id, kind: 'project', messages: [], warnings: [], imported: { types: [], tagTables: [], blocks: [] }, removed: { blocks: [], types: [], tagTables: [], tags: [], externalSources: [] }, compile: null };
    const before = meta.inventoryBefore;
    if (!before) throw new Error('El checkpoint no tiene inventario previo.');

    // 1) Restaurar primero los objetos anteriores. Así las referencias actuales a
    // objetos nuevos dejan de existir antes de borrarlos.
    for (const t of before.types) {
      const f = meta.files.types && meta.files.types[t.path];
      if (!f) throw new Error('Falta la copia del tipo ' + t.path);
      const r = await this._call('ImportType', { softwarePath: meta.softwarePath, groupPath: groupPathForType(t.path), importPath: f }, 180000);
      if (!r.ok) result.warnings.push('No se pudo reimportar el tipo ' + t.path + ': ' + String(r.text || '').slice(0, 500));
      else result.imported.types.push(t.path);
    }
    for (const table of before.tagTables) {
      const f = meta.files.tagTables && meta.files.tagTables[table];
      if (!f) throw new Error('Falta la copia de la tabla de etiquetas ' + table);
      const r = await this._call('ImportPlcTagTable', { softwarePath: meta.softwarePath, folderPath: folderPathForTable(table), importPath: f }, 180000);
      if (!r.ok) result.warnings.push('No se pudo reimportar la tabla ' + table + ': ' + String(r.text || '').slice(0, 500));
      else result.imported.tagTables.push(table);
    }
    for (const b of meta.inventoryBefore.blocks) {
      const f = meta.files.blocks && meta.files.blocks[b.path];
      if (!f) throw new Error('Falta la copia del bloque ' + b.path);
      const groupPath = groupPathForBlock(b.path);
      if (groupPath === null) throw new Error('Bloque fuera del árbol soportado: ' + b.path);
      const r = await this._call('ImportBlock', { softwarePath: meta.softwarePath, groupPath: groupPath, importPath: f }, 300000);
      if (!r.ok) result.warnings.push('No se pudo reimportar el bloque ' + b.path + ': ' + String(r.text || '').slice(0, 500));
      else result.imported.blocks.push(b.path);
    }

    // 2) Retirar lo que no existía en el checkpoint.
    let current;
    try { current = await this._readInventory(meta.softwarePath); }
    catch (e) { throw new Error('No se pudo leer el proyecto tras restaurar: ' + e.message); }
    const beforeBlocks = new Set(before.blocks.map((b) => b.path));
    const beforeTypes = new Set(before.types.map((t) => t.path));
    const beforeTables = new Set(before.tagTables);
    const beforeTags = new Set(before.tags.map((t) => t.table + '\u0000' + t.name));
    const extraBlocks = current.blocks.filter((b) => !beforeBlocks.has(b.path))
      .sort((a, b) => (a.typeName === 'DB' ? 0 : 1) - (b.typeName === 'DB' ? 0 : 1));
    for (const b of extraBlocks) {
      const r = await this._call('DeletePlcBlock', { softwarePath: meta.softwarePath, blockPath: b.path, dryRun: false }, 120000);
      if (r.ok) result.removed.blocks.push(b.path);
      else result.warnings.push('No se pudo borrar el bloque nuevo ' + b.path + ': ' + String(r.text || '').slice(0, 500));
    }
    for (const t of current.types) {
      if (beforeTypes.has(t.path)) continue;
      const r = await this._call('DeletePlcType', { softwarePath: meta.softwarePath, typePath: t.path, dryRun: false }, 120000);
      if (r.ok) result.removed.types.push(t.path);
      else result.warnings.push('No se pudo borrar el tipo nuevo ' + t.path + ': ' + String(r.text || '').slice(0, 500));
    }
    for (const t of current.tags) {
      const key = t.table + '\u0000' + t.name;
      if (beforeTags.has(key)) continue;
      if (!beforeTables.has(t.table)) continue; // se elimina con la tabla nueva
      const r = await this._call('DeletePlcTag', { softwarePath: meta.softwarePath, tagTableName: t.table, tagName: t.name, dryRun: false }, 120000);
      if (r.ok) result.removed.tags.push('[' + t.table + '] ' + t.name);
      else result.warnings.push('No se pudo borrar la etiqueta nueva ' + t.table + '/' + t.name + ': ' + String(r.text || '').slice(0, 500));
    }
    for (const table of current.tagTables) {
      if (beforeTables.has(table)) continue;
      const r = await this._call('DeletePlcTagTable', { softwarePath: meta.softwarePath, tagTableName: table, dryRun: false }, 120000);
      if (r.ok) result.removed.tagTables.push(table);
      else result.warnings.push('No se pudo borrar la tabla nueva ' + table + ': ' + String(r.text || '').slice(0, 500));
    }
    for (const src of current.externalSources) {
      if (before.externalSources.indexOf(src) >= 0) continue;
      const r = await this._call('DeletePlcExternalSource', { softwarePath: meta.softwarePath, externalSourceName: src }, 60000);
      if (r.ok) result.removed.externalSources.push(src);
      else result.warnings.push('No se pudo borrar la fuente externa nueva ' + src + ': ' + String(r.text || '').slice(0, 500));
    }

    // 3) Compilar y guardar.
    try {
      const cr = await this._call('CompileAndDiagnosePlc', { softwarePath: meta.softwarePath }, 300000);
      if (cr.ok) result.compile = parseLoose(cr.text);
      else result.warnings.push('La compilación tras el rollback falló: ' + String(cr.text || '').slice(0, 500));
    } catch (e) { result.warnings.push('No se pudo compilar tras el rollback: ' + (e.message || e)); }
    try {
      const sr = await this._call('SaveProject', {}, 120000);
      if (!sr.ok) result.warnings.push('No se pudo guardar el proyecto tras el rollback.');
    } catch (e) { result.warnings.push('No se pudo guardar el proyecto tras el rollback: ' + (e.message || e)); }

    // 4) Verificación final.
    try {
      const after = await this._readInventory(meta.softwarePath);
      const sameBlocks = (a, b) => a.map((x) => x.path).sort().join('|') === b.map((x) => x.path).sort().join('|');
      const sameTypes = (a, b) => a.map((x) => x.path).sort().join('|') === b.map((x) => x.path).sort().join('|');
      result.verified = {
        blocks: sameBlocks(after.blocks, before.blocks),
        types: sameTypes(after.types, before.types),
        tagTables: after.tagTables.slice().sort().join('|') === before.tagTables.slice().sort().join('|'),
        tags: after.tags.map((t) => t.table + '/' + t.name).sort().join('|') === before.tags.map((t) => t.table + '/' + t.name).sort().join('|'),
        externalSources: after.externalSources.slice().sort().join('|') === before.externalSources.slice().sort().join('|'),
        groups: after.groups.slice().sort().join('|') === before.groups.slice().sort().join('|'),
      };
      if (!result.verified.groups) {
        result.warnings.push('Quedan carpetas nuevas en el árbol de bloques; Openness no ofrece una herramienta para eliminarlas. El contenido sí se ha restaurado.');
      }
      if (!Object.values(result.verified).every(Boolean)) {
        result.warnings.push('La verificación encontró diferencias residuales; revisa el proyecto y, si hace falta, restaura el archivo .zap.');
      }
    } catch (e) { result.warnings.push('No se pudo verificar el estado final: ' + (e.message || e)); }

    meta.rolledBackAt = new Date().toISOString();
    meta.status = 'rolledBack';
    meta.rollback = result;
    this._saveMeta(meta);
    const text = [
      'Rollback del checkpoint ' + meta.id + ' (' + meta.tool + ').',
      'Restaurados: ' + [result.imported.blocks.length + ' bloques', result.imported.types.length + ' tipos', result.imported.tagTables.length + ' tablas'].join(', '),
      'Eliminados nuevos: ' + [result.removed.blocks.length + ' bloques', result.removed.types.length + ' tipos', result.removed.tags.length + ' etiquetas', result.removed.tagTables.length + ' tablas'].join(', '),
      result.warnings.length ? 'Avisos:\n- ' + result.warnings.join('\n- ') : 'Sin avisos.',
      result.verified ? 'Verificación: ' + JSON.stringify(result.verified) : '',
      meta.archive ? 'Copia completa anterior: ' + meta.archive.path : '',
    ].filter(Boolean).join('\n');
    return { meta, result, text };
  }
}

module.exports = {
  CheckpointManager,
  parseSoftwareTree,
  parseLoose,
  groupPathForBlock,
  groupPathForType,
  folderPathForTable,
  DEFAULT_ROOT,
};
