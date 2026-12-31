'use strict';

// Simulador mínimo de un endpoint /chat/completions compatible OpenAI (SSE).
// No es un LLM: sirve para probar el gateway, las herramientas TIA, las
// aprobaciones y el streaming sin gastar claves API.
//   node mock-llm.js [puerto]

const http = require('http');
const path = require('path');
const os = require('os');

const port = parseInt(process.argv[2] || process.env.MOCK_LLM_PORT || '47900', 10);

function sendEvent(res, obj) {
  res.write('data: ' + JSON.stringify(obj) + '\n\n');
}
function chunk(delta, finish) {
  return {
    id: 'chatcmpl-mock',
    object: 'chat.completion.chunk',
    created: Math.floor(Date.now() / 1000),
    model: 'mock-1',
    choices: [{ index: 0, delta: delta || {}, finish_reason: finish || null }],
  };
}
function textOf(content) {
  if (typeof content === 'string') return content;
  if (Array.isArray(content)) return content.map((p) => (p && p.text) || '').join('');
  return '';
}

function lastTurn(messages) {
  let lastUser = -1;
  for (let i = messages.length - 1; i >= 0; i--) {
    if (messages[i].role === 'user') { lastUser = i; break; }
  }
  return {
    user: lastUser >= 0 ? textOf(messages[lastUser].content) : '',
    toolMessages: messages.slice(lastUser + 1).filter((m) => m.role === 'tool'),
  };
}

function pickScenario(text) {
  const t = String(text || '').toLowerCase();
  if (t.includes('contexto')) return 'contexto';
  if (t.includes('varias')) return 'varias';
  if (t.includes('tags') || t.includes('etiquetas')) return 'tags';
  if (t.includes('archivo') || t.includes('aprobar')) return 'archivo';
  if (t.includes('guardar')) return 'guardar';
  if (t.includes('compil')) return 'compilar';
  if (t.includes('tipos') || t.includes('udt')) return 'tipos';
  return 'arbol';
}

function toolsFor(scenario) {
  if (scenario === 'contexto') {
    return [{ name: 'SearchProjectContext', args: { query: 'FB_Control_Zona', maxResults: 3 } }];
  }
  if (scenario === 'varias') {
    return [
      { name: 'GetProjectTree', args: {} },
      { name: 'GetSoftwareTree', args: { softwarePath: 'PLC_1' } },
    ];
  }
  if (scenario === 'tags') {
    return [{ name: 'GetPlcTags', args: { softwarePath: 'PLC_1', maxTags: 10 } }];
  }
  if (scenario === 'archivo') {
    const out = path.join(os.tmpdir(), 'TIAgentAI_mock_test.scl');
    return [{ name: 'WritePlcSclSourceFile', args: {
      sclContent: 'FUNCTION "FC_MockAgente" : Void\nVERSION : 0.1\nBEGIN\n    ;\nEND_FUNCTION\n',
      outputPath: out,
    } }];
  }
  if (scenario === 'guardar') return [{ name: 'SaveProject', args: {} }];
  if (scenario === 'compilar') return [{ name: 'CompileAndDiagnosePlc', args: { softwarePath: 'PLC_1' } }];
  if (scenario === 'tipos') return [{ name: 'GetTypes', args: { softwarePath: 'PLC_1' } }];
  return [{ name: 'GetProjectTree', args: {} }];
}

function finalText(scenario, toolMessages) {
  if (!toolMessages.length) return 'Simulación: no recibí resultados de herramientas.';
  const parts = toolMessages.map((m) => textOf(m.content)).join('\n---\n');
  const preview = parts.replace(/\s+/g, ' ').slice(0, 1200);
  const hasError = /^ERROR|DENEGÓ|^El usuario/i.test(parts.trim());
  if (hasError) return 'Simulación (' + scenario + '): el resultado fue un error o denegación.\n\n' + preview;
  return 'Simulación (' + scenario + ') completada. Extracto del resultado de la herramienta:\n\n' + preview;
}

function streamFinal(res, text) {
  sendEvent(res, chunk({ role: 'assistant', content: '' }));
  const size = 80;
  for (let i = 0; i < text.length; i += size) {
    sendEvent(res, chunk({ content: text.slice(i, i + size) }));
  }
  sendEvent(res, chunk({}, 'stop'));
  sendEvent(res, { id: 'chatcmpl-mock', object: 'chat.completion.chunk', choices: [], usage: { prompt_tokens: 0, completion_tokens: 0, total_tokens: 0 } });
  res.write('data: [DONE]\n\n');
  res.end();
}

const server = http.createServer((req, res) => {
  if (req.method === 'GET' && req.url === '/health') {
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({ ok: true, name: 'mock-llm', port: port }));
    return;
  }
  if (req.method !== 'POST' || !req.url.startsWith('/chat/completions')) {
    res.writeHead(404, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({ error: { message: 'No encontrado' } }));
    return;
  }
  let raw = '';
  req.on('data', (c) => { raw += c; });
  req.on('end', () => {
    let body;
    try { body = JSON.parse(raw); } catch (e) {
      res.writeHead(400, { 'Content-Type': 'application/json' });
      res.end(JSON.stringify({ error: { message: 'JSON inválido' } }));
      return;
    }
    const messages = Array.isArray(body.messages) ? body.messages : [];
    const turn = lastTurn(messages);
    const scenario = pickScenario(turn.user);
    res.writeHead(200, { 'Content-Type': 'text/event-stream; charset=utf-8', 'Cache-Control': 'no-cache', 'Connection': 'keep-alive' });
    const tools = toolsFor(scenario);
    if (turn.toolMessages.length === 0) {
      const tc = tools.map((t, i) => ({
        index: i,
        id: 'call_mock_' + Date.now() + '_' + i,
        type: 'function',
        function: { name: t.name, arguments: '' },
      }));
      sendEvent(res, chunk({ role: 'assistant', content: null, tool_calls: tc }));
      tools.forEach((t, i) => {
        sendEvent(res, chunk({ tool_calls: [{ index: i, function: { arguments: JSON.stringify(t.args) } }] }));
      });
      sendEvent(res, chunk({}, 'tool_calls'));
      res.write('data: [DONE]\n\n');
      res.end();
      return;
    }
    streamFinal(res, finalText(scenario, turn.toolMessages));
  });
});

server.listen(port, '127.0.0.1', () => {
  console.log('Mock LLM escuchando en http://127.0.0.1:' + port);
});
