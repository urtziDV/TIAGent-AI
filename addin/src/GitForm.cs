using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Exportación del PLC a un repositorio Git, con diff, preparación y commit opcional (sin push).</summary>
    internal sealed class GitForm : Form
    {
        private readonly GatewayClient _gateway;
        private ComboBox _plcCombo;
        private TextBox _repoBox;
        private TextBox _subdirBox;
        private TextBox _messageBox;
        private CheckBox _stageCheck;
        private CheckBox _commitCheck;
        private Label _statusLabel;
        private Button _exportButton;
        private Button _cancelButton;
        private bool _working;
        private bool _gitAvailable;

        public string ResultReport = "";
        public bool ResultOk;

        public GitForm(GatewayClient gateway)
        {
            _gateway = gateway;
            Text = "TIAgent AI · Git";
            Width = 780;
            Height = 560;
            MinimumSize = new Size(700, 480);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = Color.FromArgb(15, 23, 42);
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildUi();
            UiText.Apply(this, UiText.IsEnglish);
            Shown += async delegate { await LoadInfoAsync(); };
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 9;
            root.Padding = new Padding(14);
            root.BackColor = BackColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 8; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label plcLabel = new Label();
            plcLabel.Text = "PLC:";
            plcLabel.AutoSize = true;
            plcLabel.Margin = new Padding(0, 6, 8, 6);
            root.Controls.Add(plcLabel, 0, 0);

            _plcCombo = new ComboBox();
            _plcCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _plcCombo.Dock = DockStyle.Fill;
            root.Controls.Add(_plcCombo, 1, 0);

            Label repoLabel = new Label();
            repoLabel.Text = "Repositorio Git:";
            repoLabel.AutoSize = true;
            repoLabel.Margin = new Padding(0, 6, 8, 6);
            root.Controls.Add(repoLabel, 0, 1);

            FlowLayoutPanel repoRow = new FlowLayoutPanel();
            repoRow.Dock = DockStyle.Fill;
            repoRow.AutoSize = true;
            repoRow.WrapContents = false;
            repoRow.Margin = new Padding(0, 3, 0, 3);
            _repoBox = new TextBox();
            _repoBox.Width = 420;
            repoRow.Controls.Add(_repoBox);
            Button browse = new ModernButton();
            browse.Text = "Examinar…";
            browse.Width = 100;
            browse.Height = 27;
            browse.Margin = new Padding(8, 0, 0, 0);
            browse.Click += delegate
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    dialog.Description = "Selecciona la raíz o una subcarpeta de un repositorio Git";
                    dialog.ShowNewFolderButton = true;
                    if (dialog.ShowDialog(this) == DialogResult.OK) _repoBox.Text = dialog.SelectedPath;
                }
            };
            repoRow.Controls.Add(browse);
            FluentUi.Secondary(browse);
            root.Controls.Add(repoRow, 1, 1);

            Label subLabel = new Label();
            subLabel.Text = "Subcarpeta:";
            subLabel.AutoSize = true;
            subLabel.Margin = new Padding(0, 6, 8, 6);
            root.Controls.Add(subLabel, 0, 2);

            _subdirBox = new TextBox();
            _subdirBox.Text = "tia-export";
            _subdirBox.Dock = DockStyle.Fill;
            root.Controls.Add(_subdirBox, 1, 2);

            Label note = new Label();
            note.Text = "Se exportan bloques, tipos y tablas de etiquetas a <repositorio>/<subcarpeta>/<proyecto>/<PLC>. Nunca se hace push. La carpeta exportada se reemplaza en cada exportación.";
            note.AutoSize = true;
            note.MaximumSize = new Size(690, 0);
            note.ForeColor = Color.FromArgb(100, 116, 139);
            note.Margin = new Padding(0, 12, 0, 8);
            root.Controls.Add(note, 0, 3);
            root.SetColumnSpan(note, 2);

            _stageCheck = new CheckBox();
            _stageCheck.Text = "Preparar cambios (git add)";
            _stageCheck.AutoSize = true;
            _stageCheck.Checked = true;
            _stageCheck.Margin = new Padding(0, 4, 0, 4);
            root.Controls.Add(_stageCheck, 0, 4);
            root.SetColumnSpan(_stageCheck, 2);

            _commitCheck = new CheckBox();
            _commitCheck.Text = "Crear commit con el mensaje (solo la carpeta exportada)";
            _commitCheck.AutoSize = true;
            _commitCheck.Margin = new Padding(0, 4, 0, 4);
            _commitCheck.CheckedChanged += delegate { if (_commitCheck.Checked) _stageCheck.Checked = true; };
            root.Controls.Add(_commitCheck, 0, 5);
            root.SetColumnSpan(_commitCheck, 2);

            Label msgLabel = new Label();
            msgLabel.Text = "Mensaje de commit:";
            msgLabel.AutoSize = true;
            msgLabel.Margin = new Padding(0, 6, 8, 6);
            root.Controls.Add(msgLabel, 0, 6);

            _messageBox = new TextBox();
            _messageBox.Dock = DockStyle.Fill;
            root.Controls.Add(_messageBox, 1, 6);

            _statusLabel = new Label();
            _statusLabel.Text = UiText.T("Cargando información de Git…");
            _statusLabel.AutoSize = true;
            _statusLabel.ForeColor = Color.FromArgb(100, 116, 139);
            _statusLabel.Margin = new Padding(0, 8, 0, 8);
            root.Controls.Add(_statusLabel, 0, 7);
            root.SetColumnSpan(_statusLabel, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.BackColor = BackColor;
            buttons.Margin = new Padding(0);
            _exportButton = new ModernButton();
            _exportButton.Text = "Exportar";
            _exportButton.Width = 120;
            _exportButton.Height = 34;
            _exportButton.Enabled = false;
            _exportButton.Click += async delegate { await ExportAsync(); };
            buttons.Controls.Add(_exportButton);
            FluentUi.Primary(_exportButton);
            _cancelButton = new ModernButton();
            _cancelButton.Text = "Cerrar";
            _cancelButton.Width = 90;
            _cancelButton.Height = 34;
            _cancelButton.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(_cancelButton);
            FluentUi.Secondary(_cancelButton);
            root.Controls.Add(buttons, 0, 8);
            root.SetColumnSpan(buttons, 2);
            Controls.Add(root);
            CancelButton = _cancelButton;
        }

        private async Task LoadInfoAsync()
        {
            SetWorking(true, "Cargando información de Git…");
            try
            {
                Dictionary<string, object> res = await _gateway.GetGitInfoAsync();
                _plcCombo.Items.Clear();
                List<string> software = JsonUtil.StringList(res.ContainsKey("software") ? res["software"] : null);
                foreach (string s in software) _plcCombo.Items.Add(s);
                if (_plcCombo.Items.Count > 0) _plcCombo.SelectedIndex = 0;
                Dictionary<string, object> git = JsonUtil.AsDict(res.ContainsKey("git") ? res["git"] : null);
                _gitAvailable = git != null && JsonUtil.Bool(git, "available", false);
                string version = git != null ? JsonUtil.Str(git, "version", "") : "";
                _statusLabel.Text = _gitAvailable
                    ? (version.Length > 0 ? "Git disponible: " + version : "Git disponible.")
                    : "No se encontró Git en el PATH.";
                _exportButton.Enabled = _gitAvailable && _plcCombo.Items.Count > 0 && !_working;
            }
            catch (Exception ex)
            {
                AddInLog.Write("GitForm load error: " + ex);
                _statusLabel.Text = UiText.T("No se pudo consultar Git.");
                MessageBox.Show(this, "No se pudo consultar Git: " + ex.Message, "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { SetWorking(false, null); }
        }

        private async Task ExportAsync()
        {
            if (_working) return;
            string repo = (_repoBox.Text ?? "").Trim();
            string subdir = (_subdirBox.Text ?? "").Trim();
            string software = _plcCombo.SelectedItem as string;
            if (software == null || software.Length == 0)
            {
                MessageBox.Show(this, "Selecciona un PLC.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (repo.Length == 0)
            {
                MessageBox.Show(this, "Selecciona la carpeta del repositorio Git.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (subdir.Length == 0)
            {
                MessageBox.Show(this, "Indica una subcarpeta de exportación.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_commitCheck.Checked && string.IsNullOrWhiteSpace(_messageBox.Text))
            {
                MessageBox.Show(this, "Escribe un mensaje para el commit.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetWorking(true, "Exportando y comparando con Git…");
            try
            {
                Dictionary<string, object> res = await _gateway.PostGitExportAsync(software, repo, subdir, _stageCheck.Checked, _commitCheck.Checked, (_messageBox.Text ?? "").Trim());
                ResultOk = JsonUtil.Bool(res, "ok", false);
                Dictionary<string, object> report = JsonUtil.AsDict(res.ContainsKey("report") ? res["report"] : null);
                ResultReport = report != null ? JsonUtil.Str(report, "text", "") : "La operación Git no devolvió informe.";
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                AddInLog.Write("GitForm export error: " + ex);
                _statusLabel.Text = UiText.T("La exportación Git falló.");
                MessageBox.Show(this, "No se pudo exportar: " + ex.Message, "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { if (!IsDisposed && Visible) SetWorking(false, null); }
        }

        private void SetWorking(bool working, string status)
        {
            _working = working;
            UseWaitCursor = working;
            if (_plcCombo != null) _plcCombo.Enabled = !working && _gitAvailable;
            if (_repoBox != null) _repoBox.Enabled = !working;
            if (_subdirBox != null) _subdirBox.Enabled = !working;
            if (_messageBox != null) _messageBox.Enabled = !working;
            if (_stageCheck != null) _stageCheck.Enabled = !working;
            if (_commitCheck != null) _commitCheck.Enabled = !working;
            if (_exportButton != null) _exportButton.Enabled = !working && _gitAvailable && _plcCombo != null && _plcCombo.Items.Count > 0;
            if (_cancelButton != null) _cancelButton.Enabled = !working;
            if (status != null && _statusLabel != null) _statusLabel.Text = status;
        }
    }
}
