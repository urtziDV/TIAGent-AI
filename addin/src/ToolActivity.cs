using System;
using System.Collections.Generic;

namespace TIAgentAI
{
    /// <summary>Traduce llamadas y resultados técnicos en actividad legible para el chat.</summary>
    internal static class ToolActivity
    {
        public static string Call(string name, string argsJson, bool english)
        {
            return Phrases(name, argsJson, english)[0];
        }

        public static string Done(string name, string argsJson, bool english)
        {
            return Phrases(name, argsJson, english)[1];
        }

        public static string Failed(string name, string argsJson, bool english)
        {
            return Phrases(name, argsJson, english)[2];
        }

        private static string[] Phrases(string name, string argsJson, bool english)
        {
            Dictionary<string, object> args = Parse(argsJson);
            string target = CleanTarget(Pick(args, "blockPath", "blockName", "typePath", "typeName",
                "tagTableName", "tagName", "screenName", "importPath", "outputPath", "exportPath", "sourceName"));
            string query = CleanTarget(Field(args, "query"));
            bool en = english;

            if (name == "GetBlockInfo")
                return Pair(en,
                    target.Length > 0 ? "Leyendo el bloque " + target + "…" : "Leyendo un bloque…",
                    target.Length > 0 ? "Reading block " + target + "…" : "Reading a block…",
                    target.Length > 0 ? "Bloque " + target + " leído." : "Bloque leído.",
                    target.Length > 0 ? "Block " + target + " read." : "Block read.",
                    target.Length > 0 ? "No se pudo leer el bloque " + target + "." : "No se pudo leer el bloque.",
                    target.Length > 0 ? "Could not read block " + target + "." : "Could not read the block.");

            if (name == "GetTypeInfo")
                return Pair(en,
                    target.Length > 0 ? "Revisando el tipo " + target + "…" : "Revisando un tipo de datos…",
                    target.Length > 0 ? "Reviewing type " + target + "…" : "Reviewing a data type…",
                    target.Length > 0 ? "Tipo " + target + " revisado." : "Tipo de datos revisado.",
                    target.Length > 0 ? "Type " + target + " reviewed." : "Data type reviewed.",
                    target.Length > 0 ? "No se pudo revisar el tipo " + target + "." : "No se pudo revisar el tipo.",
                    target.Length > 0 ? "Could not review type " + target + "." : "Could not review the type.");

            if (name == "DescribeBlockLogic")
                return Pair(en,
                    target.Length > 0 ? "Analizando la lógica de " + target + "…" : "Analizando la lógica del bloque…",
                    target.Length > 0 ? "Analysing the logic of " + target + "…" : "Analysing the block logic…",
                    target.Length > 0 ? "Lógica de " + target + " analizada." : "Lógica del bloque analizada.",
                    target.Length > 0 ? "Logic of " + target + " analysed." : "Block logic analysed.",
                    target.Length > 0 ? "No se pudo analizar la lógica de " + target + "." : "No se pudo analizar la lógica del bloque.",
                    target.Length > 0 ? "Could not analyse the logic of " + target + "." : "Could not analyse the block logic.");

            if (name == "SearchProjectContext")
            {
                string esQuery = query.Length > 0 ? "Buscando «" + query + "» en la documentación…" : "Buscando en la documentación…";
                string enQuery = query.Length > 0 ? "Searching «" + query + "» in the documentation…" : "Searching the documentation…";
                return Pair(en,
                    esQuery,
                    enQuery,
                    "Búsqueda en la documentación completada.",
                    "Documentation search completed.",
                    "No se pudo completar la búsqueda en la documentación.",
                    "Could not complete the documentation search.");
            }

            if (name == "GetAuthoringGuide")
                return new[] { en ? "Preparing the programming guide…" : "Preparando la guía de programación…",
                    en ? "Programming guide ready." : "Guía de programación preparada.",
                    en ? "Could not prepare the programming guide." : "No se pudo preparar la guía de programación." };

            if (name == "ValidateAutomationContext")
                return new[] { en ? "Validating the automation context…" : "Validando el contexto de automatización…",
                    en ? "Automation context validated." : "Contexto de automatización validado.",
                    en ? "Could not validate the automation context." : "No se pudo validar el contexto de automatización." };

            if (name == "CompileAndDiagnosePlc" || name == "CompileSoftware")
                return new[] { en ? "Compiling the PLC…" : "Compilando el PLC…",
                    en ? "Compilation finished." : "Compilación finalizada.",
                    en ? "Compilation could not finish." : "No se pudo completar la compilación." };

            if (name == "SaveProject")
                return new[] { en ? "Saving the project…" : "Guardando el proyecto…",
                    en ? "Project saved." : "Proyecto guardado.",
                    en ? "Could not save the project." : "No se pudo guardar el proyecto." };

            if (name == "GetProjectTree" || name == "GetSoftwareTree")
                return new[] { en ? "Reviewing the project structure…" : "Revisando la estructura del proyecto…",
                    en ? "Project structure reviewed." : "Estructura del proyecto revisada.",
                    en ? "Could not review the project structure." : "No se pudo revisar la estructura del proyecto." };

            if (name == "GetBlocks" || name == "GetBlocksWithHierarchy")
                return new[] { en ? "Listing the program blocks…" : "Listando los bloques del programa…",
                    en ? "Program blocks listed." : "Bloques del programa listados.",
                    en ? "Could not list the program blocks." : "No se pudieron listar los bloques." };

            if (name == "GetTypes")
                return new[] { en ? "Listing the data types…" : "Listando los tipos de datos…",
                    en ? "Data types listed." : "Tipos de datos listados.",
                    en ? "Could not list the data types." : "No se pudieron listar los tipos de datos." };

            if (name == "GetPlcTagTables" || name == "GetPlcTags" || name == "GetPlcExternalSources")
                return new[] { en ? "Reviewing the PLC tags and sources…" : "Revisando las etiquetas y fuentes del PLC…",
                    en ? "PLC tags and sources reviewed." : "Etiquetas y fuentes del PLC revisadas.",
                    en ? "Could not review the PLC tags or sources." : "No se pudieron revisar las etiquetas o fuentes." };

            if (name == "GetCrossReferences")
                return new[] { en ? "Searching cross-references…" : "Buscando referencias cruzadas…",
                    en ? "Cross-references searched." : "Referencias cruzadas revisadas.",
                    en ? "Could not search cross-references." : "No se pudieron buscar las referencias cruzadas." };

            if (name == "GetProject" || name == "GetState" || name == "GetSoftwareInfo" ||
                name == "GetSoftwareUnits" || name == "GetDevices" || name == "ListPortalProcessProjects" ||
                name == "SearchHardwareCatalog")
                return new[] { en ? "Checking the project configuration…" : "Consultando la configuración del proyecto…",
                    en ? "Project configuration checked." : "Configuración del proyecto consultada.",
                    en ? "Could not check the project configuration." : "No se pudo consultar la configuración del proyecto." };

            if (name.StartsWith("GetHmi", StringComparison.Ordinal) || name == "DescribeHmiSoftware" ||
                name == "DescribeHmiScreen" || name == "DescribeHmiTagTable" || name == "DescribeHmiTag" ||
                name == "GetUnifiedHmiDiscreteAlarms")
                return new[] { en ? "Reviewing the HMI…" : "Revisando la interfaz HMI…",
                    en ? "HMI reviewed." : "Interfaz HMI revisada.",
                    en ? "Could not review the HMI." : "No se pudo revisar la interfaz HMI." };

            if (name.StartsWith("Export", StringComparison.Ordinal) || name == "SaveExport")
                return new[] { en ? "Preparing the export…" : "Preparando la exportación…",
                    en ? "Export prepared." : "Exportación preparada.",
                    en ? "Could not prepare the export." : "No se pudo preparar la exportación." };

            if (name == "WritePlcSclSourceFile")
                return new[] { en ? "Preparing the SCL source file…" : "Preparando el archivo de código SCL…",
                    en ? "SCL source file prepared." : "Archivo de código SCL preparado.",
                    en ? "Could not prepare the SCL source file." : "No se pudo preparar el archivo de código SCL." };

            if (IsChangeTool(name))
                return new[] { en ? "Applying the changes to the project…" : "Aplicando los cambios en el proyecto…",
                    en ? "Changes applied." : "Cambios aplicados.",
                    en ? "Could not apply the changes." : "No se pudieron aplicar los cambios." };

            return new[] { en ? "Working on the project…" : "Trabajando en el proyecto…",
                en ? "Operation completed." : "Operación completada.",
                en ? "Could not complete the operation." : "No se pudo completar la operación." };
        }

        private static bool IsChangeTool(string name)
        {
            switch (name)
            {
                case "PlcBuildAndImport":
                case "ImportFromDocuments":
                case "ImportBlocksFromDocuments":
                case "ImportBlock":
                case "ImportType":
                case "ImportPlcTagTable":
                case "ImportBlocksFromDirectory":
                case "ImportPlcTagTablesFromDirectory":
                case "ImportPlcProgramFromDirectory":
                case "CreateInstanceDB":
                case "CreatePlcBlockGroup":
                case "CreatePlcTagTable":
                case "MoveBlockToGroup":
                case "SetPlcTag":
                case "RenamePlcObject":
                case "RepairAndReimportBlock":
                    return true;
                default:
                    return false;
            }
        }

        private static string[] Pair(bool english, string esCall, string enCall, string esDone, string enDone, string esFail, string enFail)
        {
            return english ? new[] { enCall, enDone, enFail } : new[] { esCall, esDone, esFail };
        }

        private static Dictionary<string, object> Parse(string argsJson)
        {
            if (string.IsNullOrWhiteSpace(argsJson)) return null;
            try { return JsonUtil.ParseObject(argsJson); }
            catch { return null; }
        }

        private static string Field(Dictionary<string, object> args, string key)
        {
            if (args == null || !args.ContainsKey(key) || args[key] == null) return "";
            return Convert.ToString(args[key], System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Pick(Dictionary<string, object> args, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                string value = Field(args, keys[i]);
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return "";
        }

        private static string CleanTarget(string value)
        {
            string s = (value ?? "").Trim();
            if (s.Length == 0) return "";
            int slash = s.LastIndexOf('/');
            int backslash = s.LastIndexOf('\\');
            int cut = Math.Max(slash, backslash);
            if (cut >= 0 && cut + 1 < s.Length) s = s.Substring(cut + 1);
            s = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (s.IndexOf("  ", StringComparison.Ordinal) >= 0) s = s.Replace("  ", " ");
            if (s.Length > 64) s = s.Substring(0, 64) + "…";
            return s;
        }
    }
}
