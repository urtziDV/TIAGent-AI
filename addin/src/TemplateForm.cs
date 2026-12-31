using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Biblioteca de plantillas de bloques: parámetros, vista previa SCL, aprobación y aplicación con checkpoint.</summary>
    internal sealed class TemplateForm : Form
    {
        private sealed class TemplateChoice
        {
            public string Id;
            public string Name;
            public Dictionary<string, object> Meta;
            public override string ToString() { return Name; }
        }

        private readonly GatewayClient _gateway;
        private readonly List<TemplateChoice> _choices = new List<TemplateChoice>();
        private readonly Dictionary<string, TextBox> _boxes = new Dictionary<string, TextBox>();

        private ComboBox _templateCombo;
        private ComboBox _plcCombo;
        private Label _descriptionLabel;
        private Label _statusLabel;
        private TableLayoutPanel _fieldsTable;
        private Button _applyButton;
        private Button _cancelButton;
        private bool _working;

        public string ResultReport = "";
        public bool ResultOk;

        public TemplateForm(GatewayClient gateway)
        {
            _gateway = gateway;
            Text = "TIAgent AI · Plantillas de bloques";
            Width = 760;
            Height = 620;
            MinimumSize = new Size(680, 520);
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
            Shown += async delegate { await LoadTemplatesAsync(); };
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.Padding = new Padding(14);
            root.BackColor = BackColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            FlowLayoutPanel top = new FlowLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.AutoSize = true;
            top.WrapContents = false;
            top.BackColor = BackColor;
            top.Margin = new Padding(0, 0, 0, 8);

            Label templateLabel = new Label();
            templateLabel.Text = "Plantilla:";
            templateLabel.AutoSize = true;
            templateLabel.Margin = new Padding(0, 6, 6, 0);
            top.Controls.Add(templateLabel);

            _templateCombo = new ComboBox();
            _templateCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _templateCombo.Width = 360;
            _templateCombo.SelectedIndexChanged += delegate { TemplateChanged(); };
            top.Controls.Add(_templateCombo);

            Label plcLabel = new Label();
            plcLabel.Text = "PLC:";
            plcLabel.AutoSize = true;
            plcLabel.Margin = new Padding(18, 6, 6, 0);
            top.Controls.Add(plcLabel);

            _plcCombo = new ComboBox();
            _plcCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _plcCombo.Width = 160;
            top.Controls.Add(_plcCombo);
            root.Controls.Add(top, 0, 0);

            _descriptionLabel = new Label();
            _descriptionLabel.Text = "";
            _descriptionLabel.AutoSize = true;
            _descriptionLabel.MaximumSize = new Size(700, 0);
            _descriptionLabel.ForeColor = Color.FromArgb(100, 116, 139);
            _descriptionLabel.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(_descriptionLabel, 0, 1);

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.AutoScroll = true;
            host.BorderStyle = BorderStyle.FixedSingle;
            host.BackColor = Color.White;
            host.Padding = new Padding(8);

            _fieldsTable = new TableLayoutPanel();
            _fieldsTable.Dock = DockStyle.Top;
            _fieldsTable.AutoSize = true;
            _fieldsTable.ColumnCount = 2;
            _fieldsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250f));
            _fieldsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _fieldsTable.BackColor = Color.White;
            host.Controls.Add(_fieldsTable);
            root.Controls.Add(host, 0, 2);

            _statusLabel = new Label();
            _statusLabel.Text = "Cargando plantillas…";
            _statusLabel.AutoSize = true;
            _statusLabel.ForeColor = Color.FromArgb(100, 116, 139);
            _statusLabel.Margin = new Padding(0, 8, 0, 8);
            root.Controls.Add(_statusLabel, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.BackColor = BackColor;
            buttons.Margin = new Padding(0);

            _applyButton = new ModernButton();
            _applyButton.Text = "Previsualizar y aplicar…";
            _applyButton.Width = 190;
            _applyButton.Height = 34;
            _applyButton.Enabled = false;
            _applyButton.Click += async delegate { await ApplyAsync(); };
            buttons.Controls.Add(_applyButton);
            FluentUi.Primary(_applyButton);

            _cancelButton = new ModernButton();
            _cancelButton.Text = "Cerrar";
            _cancelButton.Width = 90;
            _cancelButton.Height = 34;
            _cancelButton.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(_cancelButton);
            FluentUi.Secondary(_cancelButton);

            root.Controls.Add(buttons, 0, 4);
            Controls.Add(root);
            CancelButton = _cancelButton;
        }

        private async Task LoadTemplatesAsync()
        {
            SetWorking(true, "Cargando plantillas…");
            try
            {
                Dictionary<string, object> res = await _gateway.GetTemplatesAsync();
                object[] arr = JsonUtil.AsArray(res.ContainsKey("templates") ? res["templates"] : null);
                _choices.Clear();
                _templateCombo.Items.Clear();
                if (arr != null)
                {
                    foreach (object item in arr)
                    {
                        Dictionary<string, object> d = JsonUtil.AsDict(item);
                        if (d == null) continue;
                        TemplateChoice choice = new TemplateChoice();
                        choice.Id = JsonUtil.Str(d, "id", "");
                        choice.Name = JsonUtil.Str(d, "name", choice.Id);
                        choice.Meta = d;
                        _choices.Add(choice);
                        _templateCombo.Items.Add(choice);
                    }
                }
                _plcCombo.Items.Clear();
                List<string> software = JsonUtil.StringList(res.ContainsKey("software") ? res["software"] : null);
                foreach (string s in software) _plcCombo.Items.Add(s);
                if (_plcCombo.Items.Count > 0) _plcCombo.SelectedIndex = 0;
                if (_templateCombo.Items.Count > 0) _templateCombo.SelectedIndex = 0;
                if (_choices.Count == 0)
                {
                    _statusLabel.Text = UiText.T("No hay plantillas disponibles.");
                }
                else
                {
                    TemplateChanged();
                    _statusLabel.Text = UiText.T("Elige una plantilla, revisa la vista previa SCL y aprueba la escritura.");
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("TemplateForm load error: " + ex);
                _statusLabel.Text = UiText.T("No se pudieron cargar las plantillas.");
                MessageBox.Show(this, "No se pudieron cargar las plantillas: " + ex.Message,
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetWorking(false, null);
            }
        }

        private void TemplateChanged()
        {
            TemplateChoice choice = _templateCombo.SelectedItem as TemplateChoice;
            _fieldsTable.SuspendLayout();
            _fieldsTable.Controls.Clear();
            _fieldsTable.RowStyles.Clear();
            _fieldsTable.RowCount = 0;
            _boxes.Clear();
            if (choice != null)
            {
                _descriptionLabel.Text = JsonUtil.Str(choice.Meta, "description", "");
                object[] fields = JsonUtil.AsArray(choice.Meta.ContainsKey("fields") ? choice.Meta["fields"] : null);
                if (fields != null)
                {
                    foreach (object item in fields)
                    {
                        Dictionary<string, object> f = JsonUtil.AsDict(item);
                        if (f == null) continue;
                        string key = JsonUtil.Str(f, "key", "");
                        string label = JsonUtil.Str(f, "label", key);
                        Label l = new Label();
                        l.Text = label;
                        l.AutoSize = true;
                        l.Margin = new Padding(0, 6, 10, 6);
                        TextBox box = new TextBox();
                        box.Text = JsonUtil.Str(f, "default", "");
                        box.Width = 350;
                        box.Margin = new Padding(0, 4, 0, 4);
                        _fieldsTable.RowCount++;
                        _fieldsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        _fieldsTable.Controls.Add(l, 0, _fieldsTable.RowCount - 1);
                        _fieldsTable.Controls.Add(box, 1, _fieldsTable.RowCount - 1);
                        _boxes[key] = box;
                    }
                }
            }
            else
            {
                _descriptionLabel.Text = "";
            }
            _fieldsTable.ResumeLayout();
            _applyButton.Enabled = !_working && choice != null && _plcCombo.Items.Count > 0;
        }

        private Dictionary<string, object> CollectParameters()
        {
            Dictionary<string, object> parameters = new Dictionary<string, object>();
            foreach (KeyValuePair<string, TextBox> pair in _boxes)
            {
                parameters[pair.Key] = (pair.Value.Text ?? "").Trim();
            }
            return parameters;
        }

        private async Task ApplyAsync()
        {
            if (_working) return;
            TemplateChoice choice = _templateCombo.SelectedItem as TemplateChoice;
            if (choice == null) return;
            string software = _plcCombo.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(software))
            {
                MessageBox.Show(this, "No hay un PLC de destino seleccionado.", "TIAgent AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Dictionary<string, object> parameters = CollectParameters();
            SetWorking(true, "Generando la vista previa…");
            try
            {
                Dictionary<string, object> previewRes = await _gateway.PostTemplatePreviewAsync(choice.Id, parameters, software);
                Dictionary<string, object> preview = JsonUtil.AsDict(previewRes.ContainsKey("preview") ? previewRes["preview"] : null);
                if (preview == null) throw new Exception("El gateway no devolvió la vista previa.");
                string scl = JsonUtil.Str(preview, "scl", "");
                string toolName = JsonUtil.Str(preview, "toolName", "PlcBuildAndImport");
                string argsJson = JsonUtil.ToJson(preview.ContainsKey("args") ? preview["args"] : new Dictionary<string, object>());
                string intro = "TIAgent AI va a aplicar una plantilla de bloque en el proyecto abierto. Revisa la vista previa SCL; se creará un checkpoint antes de importar y podrás deshacer el último cambio.";
                bool approved = false;
                using (ApprovalForm approval = new ApprovalForm(toolName, argsJson, scl, intro, false))
                {
                    approved = approval.ShowDialog(this) == DialogResult.OK;
                }
                if (!approved)
                {
                    _statusLabel.Text = UiText.T("Aplicación cancelada.");
                    return;
                }
                _statusLabel.Text = UiText.T("Importando el bloque y creando el checkpoint…");
                Dictionary<string, object> applied = await _gateway.PostTemplateApplyAsync(choice.Id, parameters, software);
                bool ok = JsonUtil.Bool(applied, "ok", false);
                Dictionary<string, object> report = JsonUtil.AsDict(applied.ContainsKey("report") ? applied["report"] : null);
                ResultReport = BuildReport(choice, report, ok);
                ResultOk = ok;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                AddInLog.Write("TemplateForm apply error: " + ex);
                _statusLabel.Text = UiText.T("No se pudo aplicar la plantilla.");
                MessageBox.Show(this, "No se pudo aplicar la plantilla: " + ex.Message,
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed && Visible) SetWorking(false, null);
            }
        }

        private string BuildReport(TemplateChoice choice, Dictionary<string, object> report, bool ok)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Plantilla: " + choice.Name);
            if (report != null)
            {
                sb.AppendLine("Bloque: " + JsonUtil.Str(report, "blockName", "") + " (nº " + JsonUtil.Str(report, "blockNumber", "") + ")");
                string cp = JsonUtil.Str(report, "checkpointId", "");
                if (cp.Length > 0) sb.AppendLine("Checkpoint: " + cp);
                string archive = JsonUtil.Str(report, "archivePath", "");
                if (archive.Length > 0) sb.AppendLine("Archivo .zap: " + archive);
                List<string> warnings = JsonUtil.StringList(report.ContainsKey("warnings") ? report["warnings"] : null);
                foreach (string w in warnings) sb.AppendLine("Aviso: " + w);
                string toolText = JsonUtil.Str(report, "toolText", "");
                if (toolText.Length > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine(toolText.Length > 2500 ? toolText.Substring(0, 2500) + "…" : toolText);
                }
                string diff = JsonUtil.Str(report, "diff", "");
                if (diff.Length > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine(diff.Length > 10000 ? diff.Substring(0, 10000) + "…" : diff);
                }
                if (!ok) sb.AppendLine();
                sb.AppendLine(ok ? "Resultado: importación completada." : "Resultado: la importación devolvió un error. Revisa el detalle o deshaz el último cambio.");
            }
            return sb.ToString();
        }

        private void SetWorking(bool working, string status)
        {
            _working = working;
            UseWaitCursor = working;
            if (_templateCombo != null) _templateCombo.Enabled = !working;
            if (_plcCombo != null) _plcCombo.Enabled = !working;
            if (_applyButton != null) _applyButton.Enabled = !working && _templateCombo != null && _templateCombo.SelectedItem != null && _plcCombo != null && _plcCombo.Items.Count > 0;
            if (_cancelButton != null) _cancelButton.Enabled = !working;
            if (status != null && _statusLabel != null) _statusLabel.Text = status;
        }
    }
}
