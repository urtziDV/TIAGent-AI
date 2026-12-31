using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Siemens.Engineering;
using Siemens.Engineering.AddIn;
using Siemens.Engineering.AddIn.Menu;

namespace TIAgentAI
{
    /// <summary>
    /// Add-In de TIA Portal V21: añade "TIAgent AI" al menú contextual del árbol
    /// de proyecto y abre la ventana de chat.
    /// </summary>
    public class ProjectTreeProvider : ProjectTreeAddInProvider
    {
        protected override IEnumerable<ContextMenuAddIn> GetContextMenuAddIns()
        {
            yield return new AgenteContextMenu("TIAgent AI");
        }
    }

    public class AgenteContextMenu : ContextMenuAddIn
    {
        public AgenteContextMenu(string displayName) : base(displayName)
        {
        }

        protected override void BuildContextMenuItems(ContextMenuAddInRoot addInRoot)
        {
#if TIA_V19
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Abrir TIAgent AI..."), OnOpen);
#else
            Icon icon = LoadIcon();
            if (icon != null)
            {
                addInRoot.Items.AddActionItemWithIcon<IEngineeringObject>(UiText.T("Abrir TIAgent AI..."), icon, OnOpen);
            }
            else
            {
                addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Abrir TIAgent AI..."), OnOpen);
            }
#endif
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Explicar selección con IA"), OnExplain);
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Buscar usos de la selección"), OnUsages);
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Documentar selección"), OnDocument);
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Generar pruebas de la selección"), OnTests);
            addInRoot.Items.AddActionItem<IEngineeringObject>(UiText.T("Renombrar selección de forma segura..."), OnRename);
        }

        private void OnExplain(MenuSelectionProvider<IEngineeringObject> selection)
        {
            RunContextAction("explain", selection);
        }

        private void OnUsages(MenuSelectionProvider<IEngineeringObject> selection)
        {
            RunContextAction("usages", selection);
        }

        private void OnDocument(MenuSelectionProvider<IEngineeringObject> selection)
        {
            RunContextAction("document", selection);
        }

        private void OnTests(MenuSelectionProvider<IEngineeringObject> selection)
        {
            RunContextAction("tests", selection);
        }

        private void OnRename(MenuSelectionProvider<IEngineeringObject> selection)
        {
            RunContextAction("rename", selection);
        }

        private void RunContextAction(string action, MenuSelectionProvider<IEngineeringObject> selection)
        {
            try
            {
                System.Collections.Generic.List<ContextActions.SelectedObject> selected = ContextActions.ReadSelection(selection);
                if (selected.Count == 0)
                {
                    System.Windows.Forms.MessageBox.Show(UiText.T("Selecciona un bloque, UDT, etiqueta o tabla en el árbol del proyecto."),
                        "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string description = ContextActions.Describe(selected);
                AddInLog.Write("Context selection: " + description + " · tipo=" + selected[0].RuntimeType);
                string newName = null;
                if (action == "rename")
                {
                    if (!ContextActions.SupportsSafeRename(selected))
                    {
                        System.Windows.Forms.MessageBox.Show(UiText.T("El renombrado seguro solo está disponible para bloques, UDTs y tablas de etiquetas."),
                            "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    newName = PromptForm.Ask("Renombrar con TIAgent AI", "Nuevo nombre:", "");
                    if (string.IsNullOrWhiteSpace(newName)) return;
                }
                string prompt = ContextActions.BuildPrompt(action, description, newName);
                AddInLog.Write("Context action: " + action + " · " + description);
                ChatForm.ShowWithPrompt(prompt, true);
            }
            catch (Exception ex)
            {
                AddInLog.Write("Context action error: " + ex);
                System.Windows.Forms.MessageBox.Show(UiText.T("No se pudo preparar la acción contextual: ") + ex.Message,
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static Icon LoadIcon()
        {
            try
            {
                using (Stream s = typeof(AgenteContextMenu).Assembly.GetManifestResourceStream("TIAgentAI.icon.ico"))
                {
                    if (s == null) return null;
                    return new Icon(s, new Size(16, 16));
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("Menu icon error: " + ex.Message);
                return null;
            }
        }

        private void OnOpen(MenuSelectionProvider<IEngineeringObject> selection)
        {
            try
            {
                ChatForm.ShowSingleton();
            }
            catch (Exception ex)
            {
                AddInLog.Write("Open error: " + ex);
                System.Windows.Forms.MessageBox.Show(
                    "No se pudo abrir TIAgent AI: " + ex.Message +
                    "\n\nConsulta el log en %LOCALAPPDATA%\\TIAgentAI\\logs\\addin.log.",
                    "TIAgent AI",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
