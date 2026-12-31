'use strict';

const fs = require('fs');
const path = require('path');
const { diffLines } = require('./diff');

function truncate(text, max) {
  const s = String(text === undefined || text === null ? '' : text);
  return s.length > max ? s.slice(0, max) + '\n... (vista previa truncada)' : s;
}

function hasDryRun(toolDef) {
  const p = toolDef && toolDef.inputSchema && toolDef.inputSchema.properties;
  return Boolean(p && Object.prototype.hasOwnProperty.call(p, 'dryRun'));
}

function looksLikeJson(text) {
  const t = String(text || '').trim();
  return (t.startsWith('{') && t.endsWith('}')) || (t.startsWith('[') && t.endsWith(']'));
}

function fileInfoLine(p) {
  try {
    const st = fs.statSync(p);
    return 'Archivo: ' + p + ' (' + st.size + ' bytes)';
  } catch (e) {
    return 'Archivo: ' + p + ' (no encontrado)';
  }
}

async function buildPreview(opts) {
  const options = opts || {};
  const client = options.client;
  const toolName = options.toolName;
  const args = options.args || {};
  const toolDef = options.toolDef;
  const parts = [];

  if (toolName === 'WritePlcSclSourceFile') {
    const target = String(args.outputPath || '');
    const newText = String(args.sclContent || '');
    if (!target) {
      parts.push('No se indicó outputPath; no se puede mostrar vista previa.');
    } else {
      try {
        const exists = fs.existsSync(target);
        const oldText = exists ? fs.readFileSync(target, 'utf8') : '';
        parts.push('Archivo destino: ' + target + (exists ? ' (existente)' : ' (nuevo)'));
        const d = diffLines(oldText, newText, {
          oldLabel: exists ? 'a/' + path.basename(target) : '(no existe)',
          newLabel: 'b/' + path.basename(target),
          maxLines: 320, maxChars: 10000,
        });
        parts.push(d || 'El contenido propuesto es idéntico al archivo actual.');
      } catch (e) {
        parts.push('No se pudo leer el archivo destino para el diff: ' + (e.message || e));
      }
    }
    parts.push('Antes de aplicar se guardará un checkpoint y se podrá deshacer el último cambio.');
    return { text: truncate(parts.join('\n\n'), 12000), dryRun: false };
  }

  if (hasDryRun(toolDef) && args.dryRun !== true && client) {
    try {
      const simulated = await client.callTool(toolName, Object.assign({}, args, { dryRun: true }), 180000);
      let text = simulated.text || '';
      if (looksLikeJson(text)) {
        try { text = JSON.stringify(JSON.parse(text), null, 2); } catch (e) { /* dejamos el texto */ }
      }
      parts.push('Simulación dryRun=true (no aplica cambios):\n' + truncate(text, 9000));
    } catch (e) {
      parts.push('La simulación dryRun falló; la aprobación se muestra igualmente:\n' + truncate(e.message || String(e), 1000));
    }
  }

  if (!parts.some((x) => x.startsWith('Simulación dryRun'))) {
    const filePaths = [];
    for (const key of ['importPath', 'filePath', 'importFilePath', 'sclPath']) {
      if (args[key]) filePaths.push(String(args[key]));
    }
    if (filePaths.length) parts.push(filePaths.map((p) => fileInfoLine(p)).join('\n'));
    if (args.sourceDir) parts.push('Carpeta de importación: ' + args.sourceDir);
    parts.push('No hay una simulación previa completa para esta herramienta. Se guardará un checkpoint y se mostrará el diff después de aplicarla.');
  } else {
    parts.push('Antes de aplicar se guardará un checkpoint y se podrá deshacer el último cambio.');
  }

  return { text: truncate(parts.join('\n\n'), 12000), dryRun: parts.some((x) => x.startsWith('Simulación dryRun')) };
}

module.exports = { buildPreview };
