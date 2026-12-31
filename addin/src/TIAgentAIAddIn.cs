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
            addInRoot.Items.AddActionItem<IEngineeringObject>("Abrir TIAgent AI...", OnOpen);
#else
            Icon icon = LoadIcon();
            if (icon != null)
            {
                addInRoot.Items.AddActionItemWithIcon<IEngineeringObject>("Abrir TIAgent AI...", icon, OnOpen);
            }
            else
            {
                addInRoot.Items.AddActionItem<IEngineeringObject>("Abrir TIAgent AI...", OnOpen);
            }
#endif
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
