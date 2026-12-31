using System;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Fachada local de MessageBox que traduce los textos de la interfaz.</summary>
    internal static class MessageBox
    {
        public static DialogResult Show(string text)
        {
            return System.Windows.Forms.MessageBox.Show(UiText.T(text));
        }
        public static DialogResult Show(string text, string caption)
        {
            return System.Windows.Forms.MessageBox.Show(UiText.T(text), UiText.T(caption));
        }
        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons)
        {
            return System.Windows.Forms.MessageBox.Show(UiText.T(text), UiText.T(caption), buttons);
        }
        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return System.Windows.Forms.MessageBox.Show(UiText.T(text), UiText.T(caption), buttons, icon);
        }
        public static DialogResult Show(IWin32Window owner, string text)
        {
            return System.Windows.Forms.MessageBox.Show(owner, UiText.T(text));
        }
        public static DialogResult Show(IWin32Window owner, string text, string caption)
        {
            return System.Windows.Forms.MessageBox.Show(owner, UiText.T(text), UiText.T(caption));
        }
        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons)
        {
            return System.Windows.Forms.MessageBox.Show(owner, UiText.T(text), UiText.T(caption), buttons);
        }
        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return System.Windows.Forms.MessageBox.Show(owner, UiText.T(text), UiText.T(caption), buttons, icon);
        }
    }
}
