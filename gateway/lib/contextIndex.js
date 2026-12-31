'use strict';

const fs = require('fs');
const path = require('path');
const { APP_DIR } = require('./config');

// Índice local y sin embeddings de la documentación del proyecto.
// Vive en %APPDATA%\TIAgentAI\context y nunca se envía a un servidor.
const DIR = process.env.TIAGENT_AI_CONTEXT_DIR || path.join(APP_DIR, 'context');

function safeName(value) {
  return String(value || '').replace(/[^A-Za-z0-9._-]+/g, '_').replace(/^_+|_+$/g, '') || 'sin_proyecto';
}
function fileFor(project) {
  return path.join(DIR, safeName(project) + '.json');
}
function normalize(value) {
  return String(value || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}
function chunkMarkdown(markdown) {
  const lines = String(markdown || '').split(/\r?\n/);
  const chunks = [];
  let heading = 'Documento';
  let buffer = [];
  function flush() {
    const text = buffer.join('\n').trim();
    if (text) chunks.push({ heading: heading, text: text.slice(0, 6000) });
    buffer = [];
  }
  for (const line of lines) {
    const m = line.match(/^#{1,6}\s+(.*)$/);
    if (m) {
      flush();
      heading = m[1].trim();
    } else {
      buffer.push(line);
      if (buffer.length >= 40) flush();
    }
  }
  flush();
  return chunks;
}
function save(project, markdown) {
  const p = String(project || '');
  if (!p) return { ok: false, error: 'Falta el proyecto' };
  try {
    const chunks = chunkMarkdown(markdown);
    fs.mkdirSync(DIR, { recursive: true });
    const file = fileFor(p);
    fs.writeFileSync(file, JSON.stringify({
      schema: 1,
      project: p,
      generatedAt: new Date().toISOString(),
      chunks: chunks,
    }, null, 2), 'utf8');
    return { ok: true, chunks: chunks.length, bytes: Buffer.byteLength(markdown || '', 'utf8'), file: file };
  } catch (e) {
    return { ok: false, error: e.message || String(e) };
  }
}
function load(project) {
  const p = String(project || '');
  if (!p) return null;
  try {
    const file = fileFor(p);
    if (!fs.existsSync(file)) return null;
    const data = JSON.parse(fs.readFileSync(file, 'utf8'));
    if (!data || data.project !== p || !Array.isArray(data.chunks)) return null;
    return data;
  } catch (e) {
    return null;
  }
}
function search(project, query, maxResults) {
  const p = String(project || '');
  const q = String(query || '').trim();
  const limit = Math.max(1, Math.min(10, Number(maxResults) || 5));
  const index = load(p);
  if (!index) {
    return {
      ok: false, query: q, results: [],
      text: 'No hay índice local para el proyecto "' + p + '". Pide al usuario que use «Documentar» o «Más > Indexar contexto» y vuelve a intentarlo.',
    };
  }
  const terms = normalize(q).split(/\s+/).filter((x) => x.length >= 2);
  if (!terms.length) return { ok: false, query: q, results: [], text: 'Indica una consulta con al menos dos caracteres.' };
  const scored = [];
  for (const chunk of index.chunks) {
    const heading = normalize(chunk.heading || '');
    const text = normalize(chunk.text || '');
    let score = 0;
    for (const term of terms) {
      const inText = text.split(term).length - 1;
      const inHeading = heading.split(term).length - 1;
      score += inText + inHeading * 3;
    }
    if (score > 0) {
      const positions = terms.map((term) => text.indexOf(term)).filter((x) => x >= 0);
      const first = positions.length ? Math.min.apply(null, positions) : 0;
      const snippet = (chunk.text || '').slice(Math.max(0, first - 140), Math.max(0, first - 140) + 600).trim();
      scored.push({ heading: chunk.heading || '', snippet: snippet, score: score });
    }
  }
  scored.sort((a, b) => b.score - a.score);
  const results = scored.slice(0, limit);
  const lines = [];
  lines.push('ÍNDICE LOCAL DEL PROYECTO ' + p + (index.generatedAt ? ' · ' + index.generatedAt : ''));
  lines.push('Consulta: "' + q + '" · ' + results.length + ' resultado(s)');
  results.forEach((r, i) => {
    lines.push('');
    lines.push((i + 1) + '. [' + r.heading + ']');
    lines.push(r.snippet.replace(/\s+/g, ' ').slice(0, 900));
  });
  if (!results.length) lines.push('Sin coincidencias en el índice local.');
  return { ok: results.length > 0, query: q, generatedAt: index.generatedAt, results: results, text: lines.join('\n') };
}
function has(project) {
  return Boolean(load(project));
}

module.exports = { DIR, fileFor, chunkMarkdown, save, load, search, has };
