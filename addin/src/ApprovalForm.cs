using System;
using System.Drawing;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Diálogo de confirmación para una herramienta de escritura de TIA Portal.</summary>
    internal sealed class ApprovalForm : Form
    {
        private CheckBox _remember;

        public bool Remember
        {
            get { return _remember != null && _remember.Checked; }
        }

        private static string NormalizeNewlines(string text)
        {
            return (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
        }

        public ApprovalForm(string toolName, string argsJson)
            : this(toolName, argsJson, "")
        {
        }

        public ApprovalForm(string toolName, string argsJson, string previewText)
            : this(toolName, argsJson, previewText,
                "El agente quiere ejecutar una herramienta que puede modificar el proyecto abierto en TIA Portal. Revisa la herramienta, los argumentos y la vista previa.",
                true)
        {
        }

        public ApprovalForm(string toolName, string argsJson, string previewText, string introText, bool showRemember)
        {
            Text = UiText.T("TIAgent AI · Permiso requerido");
            Width = 760;
            Height = 560;
            MinimumSize = new Size(620, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = Color.FromArgb(15, 23, 42);
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(14);
            root.BackColor = BackColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = new Label();
            title.Text = "TIAgent AI necesita tu permiso";
            title.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            title.AutoSize = true;
            title.Margin = new Padding(0, 0, 0, 6);
            root.Controls.Add(title, 0, 0);

            Label warning = new Label();
            warning.Text = string.IsNullOrWhiteSpace(introText)
                ? "El agente quiere ejecutar una herramienta que puede modificar el proyecto abierto en TIA Portal. Revisa la herramienta, los argumentos y la vista previa."
                : UiText.T(introText);
            warning.AutoSize = true;
            warning.MaximumSize = new Size(700, 0);
            warning.ForeColor = Color.FromArgb(100, 116, 139);
            warning.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(warning, 0, 1);

            Label toolLabel = new Label();
            toolLabel.Text = UiText.T("Herramienta: ") + toolName;
            toolLabel.Font = new Font("Consolas", 10f, FontStyle.Bold);
            toolLabel.AutoSize = true;
            toolLabel.ForeColor = Color.FromArgb(37, 99, 235);
            toolLabel.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(toolLabel, 0, 2);

            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Segoe UI", 9f);
            tabs.Padding = new Point(12, 5);

            TabPage argsTab = new TabPage("Argumentos");
            argsTab.BackColor = Color.White;
            argsTab.Padding = new Padding(3);
            TextBox argsBox = new TextBox();
            argsBox.Dock = DockStyle.Fill;
            argsBox.Multiline = true;
            argsBox.ReadOnly = true;
            argsBox.ScrollBars = ScrollBars.Both;
            argsBox.WordWrap = false;
            argsBox.Font = new Font("Consolas", 9f);
            argsBox.BackColor = Color.White;
            argsBox.ForeColor = Color.FromArgb(15, 23, 42);
            argsBox.BorderStyle = BorderStyle.FixedSingle;
            argsBox.Text = NormalizeNewlines(argsJson);
            argsTab.Controls.Add(argsBox);
            tabs.TabPages.Add(argsTab);

            TabPage previewTab = new TabPage("Vista previa");
            previewTab.BackColor = Color.White;
            previewTab.Padding = new Padding(3);
            TextBox previewBox = new TextBox();
            previewBox.Dock = DockStyle.Fill;
            previewBox.Multiline = true;
            previewBox.ReadOnly = true;
            previewBox.ScrollBars = ScrollBars.Both;
            previewBox.WordWrap = false;
            previewBox.Font = new Font("Consolas", 9f);
            previewBox.BackColor = Color.White;
            previewBox.ForeColor = Color.FromArgb(15, 23, 42);
            previewBox.BorderStyle = BorderStyle.FixedSingle;
            previewBox.Text = NormalizeNewlines(string.IsNullOrWhiteSpace(previewText)
                ? "No hay una simulación previa para esta herramienta.\r\nSe guardará un checkpoint de seguridad antes de aplicar el cambio."
                : previewText);
            previewTab.Controls.Add(previewBox);
            tabs.TabPages.Add(previewTab);
            if (!string.IsNullOrWhiteSpace(previewText)) tabs.SelectedTab = previewTab;
            root.Controls.Add(tabs, 0, 3);

            _remember = new CheckBox();
            _remember.Text = "Recordar esta herramienta durante esta conversación";
            _remember.AutoSize = true;
            _remember.ForeColor = Color.FromArgb(15, 23, 42);
            _remember.BackColor = BackColor;
            _remember.Margin = new Padding(0, 10, 0, 10);
            _remember.Visible = showRemember;
            root.Controls.Add(_remember, 0, 4);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.BackColor = BackColor;
            buttons.Margin = new Padding(0);

            Button allow = new ModernButton();
            allow.Text = "Permitir";
            allow.Width = 100;
            allow.Height = 32;
            allow.DialogResult = DialogResult.OK;
            allow.FlatStyle = FlatStyle.Flat;
            allow.FlatAppearance.BorderSize = 0;
            allow.BackColor = Color.FromArgb(37, 99, 235);
            allow.ForeColor = Color.White;
            allow.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
            allow.Margin = new Padding(6, 0, 0, 0);
            buttons.Controls.Add(allow);
            FluentUi.Primary(allow);

            Button deny = new ModernButton();
            deny.Text = "Denegar";
            deny.Width = 100;
            deny.Height = 32;
            deny.DialogResult = DialogResult.Cancel;
            deny.FlatStyle = FlatStyle.Flat;
            deny.FlatAppearance.BorderSize = 1;
            deny.FlatAppearance.BorderColor = Color.FromArgb(220, 38, 38);
            deny.BackColor = Color.FromArgb(254, 226, 226);
            deny.ForeColor = Color.FromArgb(220, 38, 38);
            deny.Font = new Font("Segoe UI", 9.75f);
            deny.Margin = new Padding(6, 0, 0, 0);
            buttons.Controls.Add(deny);
            FluentUi.Danger(deny);

            root.Controls.Add(buttons, 0, 5);
            Controls.Add(root);
            AcceptButton = allow;
            CancelButton = deny;
            UiText.Apply(this, UiText.IsEnglish);
        }
    }
}
