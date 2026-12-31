'use strict';

// Subconjunto curado de herramientas del TIA Portal Openness MCP (perfil full).
// - READ_TOOLS: se exponen en modo solo lectura y se ejecutan sin preguntar.
// - WRITE_TOOLS: solo en modo escritura; cada llamada pide aprobación (salvo "recordar").
// - AUTO_WRITE_TOOLS: escritura "de servicio" (compilar/guardar) sin aprobación en modo escritura.
// No se exponen: descarga/online, borrados, apertura/cierre/creación de proyectos, hardware,
// escritura HMI, herramientas de release/self-test ni las operaciones de bajo nivel no auditadas.
// La lectura HMI (pantallas, tags, conexiones y alarmas) sí está disponible sin escritura.

const READ_TOOLS = [
  'GetState',
  'GetProject',
  'GetProjectTree',
  'GetSoftwareTree',
  'GetSoftwareInfo',
  'GetSoftwareUnits',
  'GetDevices',
  'GetBlocks',
  'GetBlocksWithHierarchy',
  'GetBlockInfo',
  'GetTypes',
  'GetTypeInfo',
  'GetPlcTagTables',
  'GetPlcTags',
  'GetPlcExternalSources',
  'GetCrossReferences',
  'DescribeBlockLogic',
  'GetAuthoringGuide',
  'ValidateAutomationContext',
  'ListPortalProcessProjects',
  'SearchHardwareCatalog',
  'DescribeHmiSoftware',
  'GetHmiProgramInfo',
  'GetHmiScreens',
  'DescribeHmiScreen',
  'GetHmiScreenItemDetails',
  'GetHmiTagTables',
  'DescribeHmiTagTable',
  'GetHmiTags',
  'GetHmiTagDetails',
  'DescribeHmiTag',
  'GetHmiConnections',
  'GetUnifiedHmiDiscreteAlarms',
];

const AUTO_WRITE_TOOLS = [
  'CompileAndDiagnosePlc',
  'CompileSoftware',
  'SaveProject',
];

const WRITE_TOOLS = [
  'PlcBuildAndImport',
  'ImportFromDocuments',
  'ImportBlocksFromDocuments',
  'ImportBlock',
  'ImportType',
  'ImportPlcTagTable',
  'ImportBlocksFromDirectory',
  'ImportPlcTagTablesFromDirectory',
  'ImportPlcProgramFromDirectory',
  'CreateInstanceDB',
  'CreatePlcBlockGroup',
  'CreatePlcTagTable',
  'MoveBlockToGroup',
  'SetPlcTag',
  'RenamePlcObject',
  'WritePlcSclSourceFile',
  'RepairAndReimportBlock',
  'ExportAsDocuments',
  'ExportBlocksAsDocuments',
  'ExportBlock',
  'ExportBlocks',
  'ExportType',
  'ExportTypes',
  'ExportPlcTagTable',
  'SaveExport',
];

const READ_SET = new Set(READ_TOOLS);
const WRITE_SET = new Set(WRITE_TOOLS);
const AUTO_WRITE_SET = new Set(AUTO_WRITE_TOOLS);

function isReadTool(name) { return READ_SET.has(name); }
function isAutoWriteTool(name) { return AUTO_WRITE_SET.has(name); }
function isWriteTool(name) { return WRITE_SET.has(name); }
function isExposed(name, allowWrite) {
  if (READ_SET.has(name)) return true;
  if (!allowWrite) return false;
  return WRITE_SET.has(name) || AUTO_WRITE_SET.has(name);
}

// Una llamada con dryRun=true no modifica el proyecto.
function isDryRunCall(name, args) {
  return Boolean(args && args.dryRun === true);
}

// false = requiere aprobación del usuario.
function needsApproval(name, args, allowWrite, fullAccess) {
  if (!allowWrite) return false; // ni siquiera se expone (se rechaza antes)
  if (fullAccess) return false; // acceso completo: sin diálogos de aprobación
  if (isReadTool(name)) return false;
  if (isAutoWriteTool(name)) return false;
  if (isDryRunCall(name, args)) return false;
  return true;
}

function toOpenAiTool(tool) {
  const schema = (tool.inputSchema && JSON.parse(JSON.stringify(tool.inputSchema))) || { type: 'object', properties: {} };
  if (!schema.type) schema.type = 'object';
  if (!schema.properties) schema.properties = {};
  delete schema.$schema;
  const desc = (tool.description || '').trim();
  return {
    type: 'function',
    function: {
      name: tool.name,
      description: desc.length > 8000 ? desc.slice(0, 8000) + ' …' : desc,
      parameters: schema,
    },
  };
}

module.exports = {
  READ_TOOLS,
  WRITE_TOOLS,
  AUTO_WRITE_TOOLS,
  isReadTool,
  isWriteTool,
  isAutoWriteTool,
  isExposed,
  isDryRunCall,
  needsApproval,
  toOpenAiTool,
};
