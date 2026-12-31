using System;
using System.Drawing;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Petición breve de un nombre para las acciones contextuales.</summary>
    internal sealed class PromptForm : Form
    {
        private TextBox _value;

        private PromptForm(string title, string caption, string initial)
        {
            Text = title;
            Width = 460;
            Height = 170;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(244, 246, 250);
            Font = new Font("Segoe UI", 9.75f);

            Label label = new Label();
            label.Text = caption;
            label.AutoSize = false;
            label.Location = new Point(16, 14);
            label.Size = new Size(420, 26);
            Controls.Add(label);

            _value = new TextBox();
            _value.Text = initial ?? "";
            _value.Location = new Point(16, 48);
            _value.Size = new Size(420, 26);
            Controls.Add(_value);

            Button ok = new ModernButton();
            ok.Text = "Aceptar";
            ok.Location = new Point(246, 92);
            ok.Size = new Size(90, 30);
            ok.DialogResult = DialogResult.OK;
            Controls.Add(ok);
            FluentUi.Primary(ok);

            Button cancel = new ModernButton();
            cancel.Text = "Cancelar";
            cancel.Location = new Point(346, 92);
            cancel.Size = new Size(90, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            FluentUi.Secondary(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            UiText.Apply(this, UiText.IsEnglish);
            Shown += delegate { _value.Focus(); _value.SelectAll(); };
        }

        internal static string Ask(string title, string caption, string initial)
        {
            using (PromptForm form = new PromptForm(title, caption, initial))
            {
                if (form.ShowDialog() != DialogResult.OK) return null;
                return (form._value.Text ?? "").Trim();
            }
        }
    }
}
