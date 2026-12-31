using System;
using System.Collections.Generic;
using System.Reflection;
using Siemens.Engineering;
using Siemens.Engineering.AddIn.Menu;

namespace TIAgentAI
{
    /// <summary>Traduce la selección del árbol de TIA Portal en peticiones contextuales para el agente.</summary>
    internal static class ContextActions
    {
        internal sealed class SelectedObject
        {
            public string Name;
            public string Kind;
            public string RuntimeType;
        }

        internal static List<SelectedObject> ReadSelection(MenuSelectionProvider<IEngineeringObject> selection)
        {
            List<SelectedObject> result = new List<SelectedObject>();
            if (selection == null) return result;
            try
            {
                foreach (object item in selection.GetSelection())
                {
                    if (item == null) continue;
                    SelectedObject info = new SelectedObject();
                    info.RuntimeType = item.GetType().Name;
                    info.Name = ReadName(item);
                    info.Kind = KindOf(item.GetType(), info.Name);
                    result.Add(info);
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("ContextActions.ReadSelection error: " + ex.Message);
            }
            return result;
        }

        internal static string Describe(List<SelectedObject> selection)
        {
            if (selection == null || selection.Count == 0) return "la selección actual";
            List<string> parts = new List<string>();
            int limit = Math.Min(selection.Count, 5);
            for (int i = 0; i < limit; i++)
            {
                SelectedObject o = selection[i];
                string label = string.IsNullOrWhiteSpace(o.Name) ? o.Kind : o.Name;
                parts.Add(o.Kind + " «" + label + "»");
            }
            if (selection.Count > limit) parts.Add("y " + (selection.Count - limit) + " objeto(s) más");
            return string.Join(", ", parts.ToArray());
        }

        internal static bool SupportsSafeRename(List<SelectedObject> selection)
        {
            if (selection == null || selection.Count == 0) return false;
            foreach (SelectedObject o in selection)
            {
                if (o.Kind != "bloque" && o.Kind != "tipo de datos" && o.Kind != "tabla de etiquetas") return false;
            }
            return true;
        }

        internal static string BuildPrompt(string action, string description, string newName)
        {
            if (action == "explain")
            {
                return "En el proyecto de TIA Portal abierto, explica la selección: " + description +
                    ". Localiza el objeto en el software PLC y lee su interfaz y su lógica antes de responder. " +
                    "Resume propósito, entradas/salidas, funcionamiento, bloques o etiquetas que usa y riesgos. No modifiques el proyecto.";
            }
            if (action == "usages")
            {
                return "En el proyecto de TIA Portal abierto, busca todos los usos de la selección: " + description +
                    ". Para bloques y UDTs usa las referencias cruzadas disponibles; para etiquetas, revisa el texto exportado de los bloques. " +
                    "Indica dónde se usa, en qué contexto y si hay referencias dudosas o no encontradas. No modifiques el proyecto.";
            }
            if (action == "document")
            {
                return "Genera documentación en Markdown de la selección: " + description +
                    ". Incluye propósito, interfaz, lógica o estructura, dependencias, supuestos y riesgos. " +
                    "Basa todo en el proyecto abierto y no modifiques el proyecto.";
            }
            if (action == "tests")
            {
                return "Para la selección: " + description +
                    ", prepara un plan de pruebas y, si procede, el código SCL de un bloque de prueba. " +
                    "Indica precondiciones, entradas, resultados esperados y cómo ejecutarlo cuando haya PLCSIM o un PLC online. " +
                    "No importes ni modifiques nada sin mi aprobación.";
            }
            if (action == "rename")
            {
                return "Renombra de forma segura " + description + " a «" + (newName ?? "") +
                    "» usando RenamePlcObject. Comprueba antes que sea bloque, UDT o tabla de etiquetas; no uses otros tipos. " +
                    "Revisa las referencias cruzadas antes y después, compila y guarda. No renombres ningún otro objeto.";
            }
            return "Actúa sobre la selección: " + description + ".";
        }

        private static string ReadName(object item)
        {
            try
            {
                PropertyInfo property = item.GetType().GetProperty("Name");
                if (property != null && property.CanRead)
                {
                    object value = property.GetValue(item, null);
                    if (value != null) return Convert.ToString(value);
                }
            }
            catch { }
            try
            {
                IEngineeringObject engineeringObject = item as IEngineeringObject;
                if (engineeringObject != null)
                {
                    object value = engineeringObject.GetAttribute("Name");
                    if (value != null) return Convert.ToString(value);
                }
            }
            catch { }
            return "";
        }

        private static string KindOf(Type type, string name)
        {
            string tn = type.Name ?? "";
            if (tn.IndexOf("PlcBlockGroup", StringComparison.OrdinalIgnoreCase) >= 0) return "carpeta de bloques";
            if (tn.IndexOf("PlcBlock", StringComparison.OrdinalIgnoreCase) >= 0) return "bloque";
            if (tn.IndexOf("PlcTagTable", StringComparison.OrdinalIgnoreCase) >= 0) return "tabla de etiquetas";
            if (tn.IndexOf("PlcTag", StringComparison.OrdinalIgnoreCase) >= 0) return "etiqueta";
            if (tn.IndexOf("PlcStruct", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tn.IndexOf("PlcType", StringComparison.OrdinalIgnoreCase) >= 0) return "tipo de datos";
            if (tn.IndexOf("PlcUserConstant", StringComparison.OrdinalIgnoreCase) >= 0) return "constante";
            if (tn.IndexOf("Device", StringComparison.OrdinalIgnoreCase) >= 0) return "dispositivo";
            return "objeto";
        }
    }
}
