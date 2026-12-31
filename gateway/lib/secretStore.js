'use strict';

// Protección de secretos en reposo.
// En Windows usa DPAPI (CurrentUser) a través de PowerShell; no guarda la clave en claro.
// Fuera de Windows mantiene el valor tal cual: el producto distribuido es Windows.

const { execFileSync } = require('child_process');
const PREFIX = 'dpapi:';

function isProtected(value) {
  return typeof value === 'string' && value.indexOf(PREFIX) === 0;
}

function powershell(script, input) {
  const bytes = Buffer.from(String(input), 'utf8');
  const full = script.replace('__INPUT_B64__', bytes.toString('base64'));
  const encoded = Buffer.from(full, 'utf16le').toString('base64');
  const out = execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-InputFormat', 'None', '-EncodedCommand', encoded], {
    encoding: 'utf8',
    windowsHide: true,
    timeout: 20000,
    maxBuffer: 1024 * 1024,
    stdio: ['ignore', 'pipe', 'pipe'],
  });
  return String(out || '').trim();
}

function protectSecret(value) {
  const text = String(value == null ? '' : value);
  if (!text) return '';
  if (isProtected(text)) return text;
  if (process.platform !== 'win32') return text;
  const script = [
    "$ErrorActionPreference='Stop'",
    "$ProgressPreference='SilentlyContinue'",
    'Add-Type -AssemblyName System.Security',
    "$b=[Convert]::FromBase64String('__INPUT_B64__')",
    '$p=[System.Security.Cryptography.ProtectedData]::Protect($b,$null,[System.Security.Cryptography.DataProtectionScope]::CurrentUser)',
    "[Console]::Out.Write([Convert]::ToBase64String($p))",
  ].join('\n');
  return PREFIX + powershell(script, text);
}

function unprotectSecret(value) {
  const text = String(value == null ? '' : value);
  if (!isProtected(text)) return text;
  if (process.platform !== 'win32') throw new Error('La clave está cifrada con DPAPI y este sistema no es Windows.');
  const script = [
    "$ErrorActionPreference='Stop'",
    "$ProgressPreference='SilentlyContinue'",
    'Add-Type -AssemblyName System.Security',
    // Los bytes que llegan son el texto base64 del criptograma (no el criptograma).
    "$s=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('__INPUT_B64__'))",
    '$b=[Convert]::FromBase64String($s)',
    '$p=[System.Security.Cryptography.ProtectedData]::Unprotect($b,$null,[System.Security.Cryptography.DataProtectionScope]::CurrentUser)',
    '[Console]::Out.Write([Text.Encoding]::UTF8.GetString($p))',
  ].join('\n');
  return powershell(script, text.slice(PREFIX.length));
}

module.exports = { PREFIX, isProtected, protectSecret, unprotectSecret };
