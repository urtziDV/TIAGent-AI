'use strict';

/**
 * Diff de líneas sin dependencias externas.
 * Devuelve un diff unificado (estilo git) recortado a maxLines/maxChars.
 */

function splitLines(text) {
  return String(text === undefined || text === null ? '' : text)
    .replace(/\r\n/g, '\n')
    .replace(/\r/g, '\n')
    .split('\n');
}

function lcsOps(a, b) {
  const n = a.length;
  const m = b.length;
  if (!n && !m) return [];
  if (!n) return b.map((line) => ({ type: '+', text: line }));
  if (!m) return a.map((line) => ({ type: '-', text: line }));
  // Para bloques enormes evitamos una matriz desmedida; el diff será menos fino.
  if (n * m > 6000000) {
    return a.map((line) => ({ type: '-', text: line }))
      .concat(b.map((line) => ({ type: '+', text: line })));
  }
  const width = m + 1;
  const dp = new Uint32Array((n + 1) * width);
  for (let i = n - 1; i >= 0; i--) {
    for (let j = m - 1; j >= 0; j--) {
      if (a[i] === b[j]) dp[i * width + j] = 1 + dp[(i + 1) * width + j + 1];
      else dp[i * width + j] = Math.max(dp[(i + 1) * width + j], dp[i * width + j + 1]);
    }
  }
  const out = [];
  let i = 0;
  let j = 0;
  while (i < n && j < m) {
    if (a[i] === b[j]) {
      out.push({ type: ' ', text: a[i] });
      i++;
      j++;
    } else if (dp[(i + 1) * width + j] >= dp[i * width + j + 1]) {
      out.push({ type: '-', text: a[i] });
      i++;
    } else {
      out.push({ type: '+', text: b[j] });
      j++;
    }
  }
  while (i < n) out.push({ type: '-', text: a[i++] });
  while (j < m) out.push({ type: '+', text: b[j++] });
  return out;
}

function diffLines(oldText, newText, options) {
  const opts = options || {};
  const a = splitLines(oldText);
  const b = splitLines(newText);
  if (a.length === b.length && a.every((line, i) => line === b[i])) return '';
  let start = 0;
  while (start < a.length && start < b.length && a[start] === b[start]) start++;
  let endA = a.length - 1;
  let endB = b.length - 1;
  while (endA >= start && endB >= start && a[endA] === b[endB]) {
    endA--;
    endB--;
  }
  const midA = a.slice(start, endA + 1);
  const midB = b.slice(start, endB + 1);
  const ops = [];
  for (let i = 0; i < start; i++) ops.push({ type: ' ', text: a[i] });
  for (const op of lcsOps(midA, midB)) ops.push(op);
  for (let i = endA + 1; i < a.length; i++) ops.push({ type: ' ', text: a[i] });

  // Números de línea 1-based para las cabeceras @@.
  let oldNo = 1;
  let newNo = 1;
  for (const op of ops) {
    op.oldNo = oldNo;
    op.newNo = newNo;
    if (op.type !== '+') oldNo++;
    if (op.type !== '-') newNo++;
  }

  const context = Math.max(0, opts.context === undefined ? 3 : Number(opts.context));
  const changed = [];
  ops.forEach((op, index) => { if (op.type !== ' ') changed.push(index); });
  if (!changed.length) return '';
  const hunks = [];
  let p = 0;
  while (p < changed.length) {
    const first = changed[p];
    let last = first;
    while (p + 1 < changed.length && changed[p + 1] - last <= context * 2 + 1) {
      last = changed[++p];
    }
    p++;
    const from = Math.max(0, first - context);
    const to = Math.min(ops.length, last + context + 1);
    hunks.push([from, to]);
  }

  const lines = [];
  if (opts.oldLabel !== undefined) lines.push('--- ' + opts.oldLabel);
  if (opts.newLabel !== undefined) lines.push('+++ ' + opts.newLabel);
  for (const [from, to] of hunks) {
    const slice = ops.slice(from, to);
    const oldStart = slice.length ? slice[0].oldNo : 1;
    const newStart = slice.length ? slice[0].newNo : 1;
    const oldCount = slice.filter((op) => op.type !== '+').length;
    const newCount = slice.filter((op) => op.type !== '-').length;
    lines.push('@@ -' + oldStart + ',' + oldCount + ' +' + newStart + ',' + newCount + ' @@');
    for (const op of slice) lines.push(op.type + op.text);
  }

  const maxLines = opts.maxLines === undefined ? 500 : Number(opts.maxLines);
  const maxChars = opts.maxChars === undefined ? 24000 : Number(opts.maxChars);
  let text = lines.join('\n');
  if (lines.length > maxLines) {
    text = lines.slice(0, maxLines).join('\n') + '\n... (diff truncado por número de líneas)';
  }
  if (text.length > maxChars) {
    text = text.slice(0, maxChars) + '\n... (diff truncado por tamaño)';
  }
  return text;
}

module.exports = { diffLines, splitLines };
