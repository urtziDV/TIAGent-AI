'use strict';

const fs = require('fs');
const path = require('path');
const { APP_DIR } = require('./config');

// Historial local de conversaciones por proyecto. Se guarda en %APPDATA%\TIAgentAI\chats.
// No se sube a ningún servidor; solo lo consume el gateway local.
const DIR = process.env.TIAGENT_AI_CHATS_DIR || path.join(APP_DIR, 'chats');

function safeName(value) {
  return String(value || '').replace(/[^A-Za-z0-9._-]+/g, '_').replace(/^_+|_+$/g, '') || 'sin_proyecto';
}
function fileFor(project) {
  return path.join(DIR, safeName(project) + '.json');
}
function load(project) {
  const p = String(project || '');
  if (!p) return null;
  try {
    const file = fileFor(p);
    if (!fs.existsSync(file)) return null;
    const data = JSON.parse(fs.readFileSync(file, 'utf8'));
    if (!data || data.project !== p || !Array.isArray(data.messages)) return null;
    return data;
  } catch (e) {
    return null;
  }
}
function save(project, messages) {
  const p = String(project || '');
  if (!p) return false;
  try {
    fs.mkdirSync(DIR, { recursive: true });
    fs.writeFileSync(fileFor(p), JSON.stringify({
      schema: 1,
      project: p,
      updatedAt: new Date().toISOString(),
      messages: Array.isArray(messages) ? messages : [],
    }, null, 2), 'utf8');
    return true;
  } catch (e) {
    return false;
  }
}
function clear(project) {
  const p = String(project || '');
  if (!p) return false;
  try {
    fs.rmSync(fileFor(p), { force: true });
    return true;
  } catch (e) {
    return false;
  }
}

module.exports = { DIR, fileFor, load, save, clear };
