'use strict';

const fs = require('fs');
const path = require('path');
const { LOG_DIR } = require('./config');

const AUDIT_FILE = path.join(LOG_DIR, 'audit.jsonl');

function cleanValue(value, depth) {
  if (depth > 5) return '[…]';
  if (value === null || value === undefined) return value;
  if (typeof value === 'string') return value.length > 600 ? value.slice(0, 600) + '…' : value;
  if (typeof value === 'number' || typeof value === 'boolean') return value;
  if (Array.isArray(value)) return value.slice(0, 12).map((v) => cleanValue(v, depth + 1));
  if (typeof value === 'object') {
    const out = {};
    const keys = Object.keys(value).slice(0, 25);
    for (const k of keys) {
      if (/^(apiKey|authorization|password|passwd|secret|token|bearer)$/i.test(k)) out[k] = '***';
      else out[k] = cleanValue(value[k], depth + 1);
    }
    if (Object.keys(value).length > keys.length) out._truncatedKeys = Object.keys(value).length - keys.length;
    return out;
  }
  return String(value);
}

function summarizeArgs(args) {
  return cleanValue(args || {}, 0);
}

function record(entry) {
  const e = Object.assign({ ts: new Date().toISOString() }, entry || {});
  try {
    fs.mkdirSync(LOG_DIR, { recursive: true });
    try {
      const st = fs.statSync(AUDIT_FILE);
      if (st.size > 8 * 1024 * 1024) {
        const old = AUDIT_FILE + '.old';
        try { fs.rmSync(old, { force: true }); } catch (e2) { /* ignore */ }
        fs.renameSync(AUDIT_FILE, old);
      }
    } catch (e) { /* no existe */ }
    fs.appendFileSync(AUDIT_FILE, JSON.stringify(e) + '\n', 'utf8');
  } catch (e) { /* el registro nunca debe romper la operación */ }
  return e;
}

function readRecent(limit) {
  const max = Math.max(1, Math.min(500, Number(limit) || 100));
  if (!fs.existsSync(AUDIT_FILE)) return [];
  let lines = [];
  try { lines = fs.readFileSync(AUDIT_FILE, 'utf8').split(/\r?\n/); } catch (e) { return []; }
  const out = [];
  for (const line of lines) {
    if (!line.trim()) continue;
    try { out.push(JSON.parse(line)); } catch (e) { /* línea ignorada */ }
  }
  return out.slice(-max);
}

function formatText(entries) {
  const list = entries || [];
  if (!list.length) return 'Todavía no hay actividad registrada en el registro de auditoría.';
  const lines = [];
  lines.push('REGISTRO DE AUDITORÍA (últimas ' + list.length + ' entradas)');
  lines.push('Archivo: ' + AUDIT_FILE);
  lines.push('');
  for (const e of list) {
    const bits = [];
    bits.push(String(e.ts || ''));
    bits.push(String(e.type || 'evento'));
    if (e.project) bits.push('proyecto=' + e.project);
    if (e.mode) bits.push('modo=' + e.mode);
    if (e.provider) bits.push('proveedor=' + e.provider);
    if (e.tool) bits.push('herramienta=' + e.tool);
    if (e.type === 'approval_result') bits.push('permitido=' + (e.allow ? 'sí' : 'no'));
    if (e.type === 'tool_result') bits.push('resultado=' + (e.ok ? 'ok' : 'error'));
    lines.push(bits.join(' · '));
    if (e.summary) lines.push('  ' + String(e.summary).replace(/\s+/g, ' ').slice(0, 500));
    if (e.checkpointId) lines.push('  checkpoint: ' + e.checkpointId);
    if (e.error) lines.push('  error: ' + String(e.error).replace(/\s+/g, ' ').slice(0, 500));
  }
  return lines.join('\n');
}

module.exports = { AUDIT_FILE, record, readRecent, summarizeArgs, formatText, cleanValue };
