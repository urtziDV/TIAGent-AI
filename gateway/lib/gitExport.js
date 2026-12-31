'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');
const { execFile } = require('child_process');
const { listSoftware } = require('./templates');

function git(root, args, timeoutMs) {
  return new Promise((resolve) => {
    execFile('git', ['-C', root].concat(args), {
      cwd: root,
      encoding: 'utf8',
      maxBuffer: 32 * 1024 * 1024,
      timeout: timeoutMs || 30000,
      env: Object.assign({}, process.env, { GIT_TERMINAL_PROMPT: '0', GIT_PAGER: 'cat' }),
    }, (err, stdout, stderr) => {
      resolve({
        ok: !err,
        code: err && typeof err.code === 'number' ? err.code : (err ? 1 : 0),
        stdout: stdout || '',
        stderr: stderr || (err ? String(err.message || err) : ''),
      });
    });
  });
}
function safeName(s) {
  return String(s || '').replace(/[^A-Za-z0-9._-]+/g, '_').replace(/^_+|_+$/g, '') || 'sin_nombre';
}
function normalizeXml(text) {
  return String(text || '').replace(/<DocumentInfo>[\s\S]*?<\/DocumentInfo>/g, '');
}
function listFiles(dir) {
  const out = [];
  if (!fs.existsSync(dir)) return out;
  const walk = (d) => {
    for (const e of fs.readdirSync(d, { withFileTypes: true })) {
      const p = path.join(d, e.name);
      if (e.isDirectory()) walk(p);
      else out.push(p);
    }
  };
  walk(dir);
  return out;
}
function cleanRelative(value) {
  return path.relative(value.root, value.path).replace(/\\/g, '/');
}
function validateSubdir(root, subdir) {
  const raw = String(subdir || '').replace(/\\/g, '/').trim();
  if (!raw) throw new Error('Indica una subcarpeta de exportación dentro del repositorio.');
  if (path.isAbsolute(raw) || /^[A-Za-z]:/.test(raw)) throw new Error('La subcarpeta de exportación debe ser relativa al repositorio.');
  const parts = raw.split('/').filter((p) => p.length > 0);
  if (!parts.length || parts.some((p) => p === '.' || p === '..')) throw new Error('La subcarpeta de exportación no puede contener "." ni "..".');
  if (parts[0] === '.git') throw new Error('No se puede exportar dentro de .git.');
  const targetRoot = path.resolve(root, parts.join(path.sep));
  if (targetRoot !== root && targetRoot.indexOf(root + path.sep) !== 0) throw new Error('La subcarpeta sale del repositorio.');
  return { relative: parts.join('/'), targetRoot: targetRoot };
}

async function gitInfo(client) {
  const software = await listSoftware(client);
  const v = await git(process.cwd(), ['--version'], 10000);
  return {
    software: software,
    git: { available: v.ok, version: v.ok ? v.stdout.trim() : '', error: v.ok ? '' : v.stderr.trim() },
  };
}

async function exportToGit(client, opts) {
  const options = opts || {};
  const warnings = [];
  const softwarePath = String(options.softwarePath || '').trim();
  if (!softwarePath) throw new Error('Falta el PLC (softwarePath).');
  const repoPath = path.resolve(String(options.repoPath || ''));
  if (!options.repoPath || !fs.existsSync(repoPath) || !fs.statSync(repoPath).isDirectory()) throw new Error('La carpeta del repositorio no existe.');
  const top = await git(repoPath, ['rev-parse', '--show-toplevel'], 30000);
  if (!top.ok) throw new Error('La carpeta indicada no es un repositorio Git: ' + top.stderr.trim().slice(0, 500));
  const root = fs.realpathSync(top.stdout.trim());
  const sub = validateSubdir(root, options.subdir || 'tia-export');

  const state = await client.callTool('GetState', {}, 30000);
  let stateObj = {};
  try { stateObj = JSON.parse(state.text); } catch (e) { /* ignore */ }
  const project = String(stateObj.project || '');
  if (!project) throw new Error('No hay un proyecto de TIA abierto.');

  const target = path.join(sub.targetRoot, safeName(project), safeName(softwarePath));
  if (target.indexOf(root + path.sep) !== 0) throw new Error('La ruta de exportación sale del repositorio.');
  let targetExists = false;
  if (fs.existsSync(target)) {
    targetExists = true;
    const manifest = path.join(target, 'manifest.json');
    const entries = fs.readdirSync(target);
    if (entries.length > 0) {
      let marker = null;
      try { marker = JSON.parse(fs.readFileSync(manifest, 'utf8')); } catch (e) { marker = null; }
      if (!marker || marker.tool !== 'TIAgent AI') {
        throw new Error('La carpeta de exportación ya existe y no está gestionada por TIAgent AI: ' + target);
      }
    }
  }

  const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'tiagent-git-'));
  const blocksDir = path.join(temp, 'blocks');
  const typesDir = path.join(temp, 'types');
  const tagsDir = path.join(temp, 'tagtables');
  fs.mkdirSync(blocksDir, { recursive: true });
  fs.mkdirSync(typesDir, { recursive: true });
  fs.mkdirSync(tagsDir, { recursive: true });
  try {
    const useXmlBlocks = Number(options.tiaVersion) < 20;
    let r = await client.callTool(useXmlBlocks ? 'ExportBlocks' : 'ExportBlocksAsDocuments', {
      softwarePath: softwarePath, exportPath: blocksDir, preservePath: false,
    }, 300000);
    if (!r.ok) throw new Error('No se pudieron exportar los bloques: ' + String(r.text || '').slice(0, 700));

    r = await client.callTool('ExportTypes', { softwarePath: softwarePath, exportPath: typesDir, preservePath: false }, 300000);
    if (!r.ok) warnings.push('No se pudieron exportar los tipos: ' + String(r.text || '').slice(0, 300));

    let tables = [];
    try {
      const tr = await client.callTool('GetPlcTagTables', { softwarePath: softwarePath }, 120000);
      const parsed = tr.ok ? JSON.parse(tr.text) : null;
      tables = (parsed && parsed.items) ? parsed.items.map(String) : [];
    } catch (e) {
      warnings.push('No se pudieron listar las tablas de etiquetas: ' + (e.message || e));
    }
    const usedNames = new Set();
    for (const table of tables) {
      let base = safeName(table);
      let fileName = base + '.xml';
      let n = 2;
      while (usedNames.has(fileName.toLowerCase())) { fileName = base + '_' + n + '.xml'; n++; }
      usedNames.add(fileName.toLowerCase());
      try {
        const er = await client.callTool('ExportPlcTagTable', {
          softwarePath: softwarePath, tagTableName: table, exportPath: path.join(tagsDir, fileName),
        }, 120000);
        if (!er.ok) warnings.push('No se pudo exportar la tabla "' + table + '": ' + String(er.text || '').slice(0, 200));
      } catch (e) {
        warnings.push('No se pudo exportar la tabla "' + table + '": ' + (e.message || e));
      }
    }

    for (const f of listFiles(temp)) {
      if (f.toLowerCase().endsWith('.xml')) {
        try { fs.writeFileSync(f, normalizeXml(fs.readFileSync(f, 'utf8')), 'utf8'); } catch (e) { /* ignore */ }
      }
    }

    const files = listFiles(temp).map((f) => path.relative(temp, f).replace(/\\/g, '/')).sort();
    const manifest = {
      tool: 'TIAgent AI',
      schema: 1,
      project: project,
      softwarePath: softwarePath,
      exportFormat: useXmlBlocks ? 'xml' : 's7dcl',
      files: files,
    };
    fs.writeFileSync(path.join(temp, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n', 'utf8');
    if (targetExists) {
      if (target === root) throw new Error('No se puede reemplazar la raíz del repositorio.');
      fs.rmSync(target, { recursive: true, force: true });
    }
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.cpSync(temp, target, { recursive: true });

    const rel = path.relative(root, target).replace(/\\/g, '/');
    const branch = await git(root, ['rev-parse', '--abbrev-ref', 'HEAD'], 15000);
    let branchName = branch.ok ? branch.stdout.trim() : '';
    if (!branchName || branchName === 'HEAD') {
      const symbolic = await git(root, ['symbolic-ref', '--short', 'HEAD'], 15000);
      if (symbolic.ok) branchName = symbolic.stdout.trim();
    }
    const stagedBefore = await git(root, ['diff', '--cached', '--name-only'], 15000);
    const unrelated = stagedBefore.ok
      ? stagedBefore.stdout.split(/\r?\n/).map((x) => x.trim()).filter((x) => x && x !== rel && x.indexOf(rel + '/') !== 0)
      : [];
    const stage = Boolean(options.stage || options.commit);
    if (options.commit && !String(options.message || '').trim()) throw new Error('Indica un mensaje de commit.');

    let status = await git(root, ['status', '--short', '--', rel], 30000);
    let diffStat = '';
    let diff = '';
    if (stage) {
      const add = await git(root, ['add', '-A', '--', rel], 60000);
      if (!add.ok) throw new Error('git add falló: ' + add.stderr.trim().slice(0, 700));
      status = await git(root, ['status', '--short', '--', rel], 30000);
      const stat = await git(root, ['diff', '--cached', '--stat', '--', rel], 60000);
      const d = await git(root, ['diff', '--cached', '--no-color', '--', rel], 120000);
      diffStat = stat.stdout.trim();
      diff = d.stdout.trim();
    } else {
      const stat = await git(root, ['diff', '--stat', '--', rel], 60000);
      const d = await git(root, ['diff', '--no-color', '--', rel], 120000);
      diffStat = stat.stdout.trim();
      diff = d.stdout.trim();
    }
    let statusAfter = status;

    let committed = false;
    let commitHash = '';
    let commitMessage = '';
    let commitError = '';
    let showStat = '';
    if (options.commit) {
      const c = await git(root, ['commit', '-m', String(options.message).trim(), '--', rel], 120000);
      if (c.ok) {
        committed = true;
        commitMessage = String(options.message).trim();
        const h = await git(root, ['rev-parse', '--short', 'HEAD'], 15000);
        commitHash = h.ok ? h.stdout.trim() : '';
        const sh = await git(root, ['show', '--stat', '--oneline', '--no-color', 'HEAD'], 30000);
        showStat = sh.stdout.trim();
      } else {
        commitError = c.stderr.trim() || c.stdout.trim() || 'git commit falló';
      }
      statusAfter = await git(root, ['status', '--short', '--', rel], 30000);
    }

    const warningsText = warnings.concat(unrelated.length
      ? ['Hay cambios preparados ajenos a la exportación; no se incluyen en el commit: ' + unrelated.slice(0, 20).join(', ')]
      : []);
    const lines = [];
    lines.push('EXPORTACIÓN A GIT');
    lines.push('Proyecto: ' + project);
    lines.push('PLC: ' + softwarePath);
    lines.push('Repositorio: ' + root);
    lines.push('Rama: ' + (branchName || '(desconocida)'));
    lines.push('Carpeta: ' + rel + ' · ' + files.length + ' archivos + manifest');
    if (warningsText.length) {
      lines.push('Avisos:');
      for (const w of warningsText) lines.push('  - ' + w);
    }
    if (statusAfter.stdout.trim()) { lines.push('Estado:'); lines.push(statusAfter.stdout.trim()); }
    if (diffStat) { lines.push('Resumen del diff:'); lines.push(diffStat); }
    if (diff) {
      lines.push('Diff' + (stage ? ' preparado (HEAD → índice)' : ' del árbol de trabajo (solo archivos ya rastreados)') + ':');
      lines.push(diff.length > 20000 ? diff.slice(0, 20000) + '\n... (diff truncado)' : diff);
    } else {
      lines.push('No hay cambios que mostrar' + (stage ? ' respecto a HEAD.' : ' en el diff de archivos rastreados.'));
    }
    if (committed) {
      lines.push('Commit: ' + commitHash + ' · ' + commitMessage);
      if (showStat) lines.push(showStat);
    } else if (commitError) {
      lines.push('Commit fallido: ' + commitError);
    } else if (!stage) {
      lines.push('Los archivos exportados están sin preparar; marca "Preparar cambios" para hacer git add.');
    }
    return {
      ok: !commitError,
      report: {
        project: project, softwarePath: softwarePath, repoRoot: root,
        branch: branchName, relativePath: rel,
        fileCount: files.length, staged: stage, committed: committed,
        commitHash: commitHash, commitMessage: commitMessage, commitError: commitError,
        status: statusAfter.stdout.trim(), diffStat: diffStat, diff: diff,
        warnings: warningsText, text: lines.join('\n'),
      },
    };
  } finally {
    try { fs.rmSync(temp, { recursive: true, force: true }); } catch (e) { /* ignore */ }
  }
}

module.exports = { gitInfo, exportToGit };
