using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Configuración de proveedor: clave, endpoint y modelos (se guarda en el gateway).</summary>
    internal sealed class SettingsForm : Form
    {
        private readonly List<ProviderInfo> _providers;
        private readonly GatewayClient _gateway;
        private readonly ComboBox _providerCombo;
        private readonly TextBox _keyBox;
        private readonly CheckBox _clearKeyCheck;
        private readonly Label _keyStatus;
        private readonly TextBox _baseUrlBox;
        private readonly TextBox _modelsBox;
        private readonly TextBox _defaultModelBox;
        private readonly Button _saveButton;
        private readonly Button _cancelButton;
        private bool _settingUi;
        private string _selectedProviderId;

        public string SelectedProviderId
        {
            get { return _selectedProviderId; }
        }

        public SettingsForm(List<ProviderInfo> providers, string selectedId, GatewayClient gateway)
        {
            _providers = providers ?? new List<ProviderInfo>();
            _gateway = gateway;
            _selectedProviderId = selectedId;

            Text = "TIAgent AI · Configurar proveedor";
            Width = 660;
            Height = 500;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = Color.FromArgb(15, 23, 42);
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 9;
            root.Padding = new Padding(14);
            root.BackColor = BackColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 9; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles[1] = new RowStyle(SizeType.AutoSize);
            Controls.Add(root);

            Label title = new Label();
            title.Text = "Configurar proveedor";
            title.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            title.AutoSize = true;
            title.Margin = new Padding(0, 0, 0, 10);
            root.Controls.Add(title, 0, 0);
            root.SetColumnSpan(title, 2);

            Label provLabel = FieldLabel("Proveedor");
            root.Controls.Add(provLabel, 0, 1);
            _providerCombo = new ComboBox();
            _providerCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _providerCombo.DisplayMember = "Label";
            _providerCombo.ValueMember = "Id";
            _providerCombo.Dock = DockStyle.Fill;
            _providerCombo.BackColor = Color.White;
            _providerCombo.ForeColor = Color.FromArgb(15, 23, 42);
            _providerCombo.FlatStyle = FlatStyle.Flat;
            _providerCombo.SelectedIndexChanged += delegate { if (!_settingUi) LoadSelectedProvider(); };
            root.Controls.Add(_providerCombo, 1, 1);

            root.Controls.Add(FieldLabel("Clave API"), 0, 2);
            _keyBox = new TextBox();
            _keyBox.Dock = DockStyle.Fill;
            _keyBox.UseSystemPasswordChar = true;
            _keyBox.BackColor = Color.White;
            _keyBox.ForeColor = Color.FromArgb(15, 23, 42);
            _keyBox.BorderStyle = BorderStyle.FixedSingle;
            _keyBox.Text = "";
            root.Controls.Add(_keyBox, 1, 2);

            root.Controls.Add(FieldLabel(""), 0, 3);
            FlowLayoutPanel keyRow = new FlowLayoutPanel();
            keyRow.Dock = DockStyle.Fill;
            keyRow.AutoSize = true;
            keyRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            keyRow.WrapContents = true;
            keyRow.BackColor = BackColor;
            keyRow.Margin = new Padding(0);
            _clearKeyCheck = new CheckBox();
            _clearKeyCheck.Text = "Borrar la clave guardada";
            _clearKeyCheck.AutoSize = true;
            _clearKeyCheck.ForeColor = Color.FromArgb(15, 23, 42);
            _clearKeyCheck.BackColor = BackColor;
            _clearKeyCheck.CheckedChanged += ClearKey_CheckedChanged;
            keyRow.Controls.Add(_clearKeyCheck);
            _keyStatus = new Label();
            _keyStatus.AutoSize = true;
            _keyStatus.ForeColor = Color.FromArgb(100, 116, 139);
            _keyStatus.Margin = new Padding(12, 4, 0, 0);
            keyRow.Controls.Add(_keyStatus);
            root.Controls.Add(keyRow, 1, 3);

            root.Controls.Add(FieldLabel("Base URL"), 0, 4);
            _baseUrlBox = new TextBox();
            _baseUrlBox.Dock = DockStyle.Fill;
            _baseUrlBox.BackColor = Color.White;
            _baseUrlBox.ForeColor = Color.FromArgb(15, 23, 42);
            _baseUrlBox.BorderStyle = BorderStyle.FixedSingle;
            root.Controls.Add(_baseUrlBox, 1, 4);

            root.Controls.Add(FieldLabel("Modelos (coma)"), 0, 5);
            _modelsBox = new TextBox();
            _modelsBox.Dock = DockStyle.Fill;
            _modelsBox.BackColor = Color.White;
            _modelsBox.ForeColor = Color.FromArgb(15, 23, 42);
            _modelsBox.BorderStyle = BorderStyle.FixedSingle;
            root.Controls.Add(_modelsBox, 1, 5);

            root.Controls.Add(FieldLabel("Modelo por defecto"), 0, 6);
            _defaultModelBox = new TextBox();
            _defaultModelBox.Dock = DockStyle.Fill;
            _defaultModelBox.BackColor = Color.White;
            _defaultModelBox.ForeColor = Color.FromArgb(15, 23, 42);
            _defaultModelBox.BorderStyle = BorderStyle.FixedSingle;
            root.Controls.Add(_defaultModelBox, 1, 6);

            Label hint = new Label();
            hint.Text = "Las claves se guardan cifradas con DPAPI (Windows) en config.json; solo salen hacia el proveedor que elijas. Deja la clave vacía para conservar la actual. Ollama y LM Studio no necesitan clave: el modelo debe estar cargado en el servidor local.";
            hint.AutoSize = true;
            hint.MaximumSize = new Size(600, 0);
            hint.ForeColor = Color.FromArgb(100, 116, 139);
            hint.Margin = new Padding(0, 10, 0, 10);
            root.Controls.Add(hint, 0, 7);
            root.SetColumnSpan(hint, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttons.BackColor = BackColor;
            buttons.Margin = new Padding(0);

            _saveButton = new ModernButton();
            _saveButton.Text = "Guardar";
            _saveButton.Width = 100;
            _saveButton.Height = 32;
            _saveButton.FlatStyle = FlatStyle.Flat;
            _saveButton.FlatAppearance.BorderSize = 0;
            _saveButton.BackColor = Color.FromArgb(37, 99, 235);
            _saveButton.ForeColor = Color.White;
            _saveButton.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
            _saveButton.Margin = new Padding(6, 0, 0, 0);
            _saveButton.Click += async delegate { await SaveAsync(); };
            buttons.Controls.Add(_saveButton);
            FluentUi.Primary(_saveButton);

            _cancelButton = new ModernButton();
            _cancelButton.Text = "Cancelar";
            _cancelButton.Width = 100;
            _cancelButton.Height = 32;
            _cancelButton.FlatStyle = FlatStyle.Flat;
            _cancelButton.FlatAppearance.BorderSize = 1;
            _cancelButton.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            _cancelButton.BackColor = Color.FromArgb(241, 245, 249);
            _cancelButton.ForeColor = Color.FromArgb(15, 23, 42);
            _cancelButton.Font = new Font("Segoe UI", 9.75f);
            _cancelButton.Margin = new Padding(6, 0, 0, 0);
            _cancelButton.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(_cancelButton);
            FluentUi.Secondary(_cancelButton);
            root.Controls.Add(buttons, 0, 8);
            root.SetColumnSpan(buttons, 2);
            CancelButton = _cancelButton;
            AcceptButton = _saveButton;

            _settingUi = true;
            foreach (ProviderInfo p in _providers) _providerCombo.Items.Add(p);
            ProviderInfo selected = Find(selectedId);
            if (selected == null && _providers.Count > 0) selected = _providers[0];
            if (selected != null) _providerCombo.SelectedItem = selected;
            _settingUi = false;
            LoadSelectedProvider();
            UiText.Apply(this, UiText.IsEnglish);
        }

        private Label FieldLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = Color.FromArgb(100, 116, 139);
            l.Margin = new Padding(0, 6, 10, 6);
            return l;
        }

        private ProviderInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (ProviderInfo p in _providers) if (p.Id == id) return p;
            return null;
        }

        private ProviderInfo Current()
        {
            return _providerCombo.SelectedItem as ProviderInfo;
        }

        private void LoadSelectedProvider()
        {
            ProviderInfo p = Current();
            if (p == null) return;
            _selectedProviderId = p.Id;
            _keyBox.Text = "";
            _clearKeyCheck.Checked = false;
            _baseUrlBox.Text = p.BaseUrl ?? "";
            _modelsBox.Text = string.Join(", ", p.Models.ToArray());
            _defaultModelBox.Text = p.DefaultModel ?? "";
            _keyBox.Enabled = p.RequiresApiKey && !_clearKeyCheck.Checked;
            _clearKeyCheck.Enabled = p.RequiresApiKey;
            UpdateKeyStatus(p);
        }

        private void UpdateKeyStatus(ProviderInfo p)
        {
            if (p != null && !p.RequiresApiKey)
            {
                _keyStatus.Text = UiText.T("No requiere clave (modelo local)");
                _keyStatus.ForeColor = Color.FromArgb(100, 116, 139);
            }
            else if (_clearKeyCheck.Checked)
            {
                _keyStatus.Text = UiText.T("Se borrará al guardar");
                _keyStatus.ForeColor = Color.FromArgb(220, 38, 38);
            }
            else if (p != null && p.HasKey)
            {
                _keyStatus.Text = UiText.T("Clave configurada") + (string.IsNullOrEmpty(p.ApiKeyEnv) ? "" : UiText.T(" (o variable ") + p.ApiKeyEnv + ")");
                _keyStatus.ForeColor = Color.FromArgb(21, 128, 61);
            }
            else
            {
                _keyStatus.Text = UiText.T("Sin clave");
                _keyStatus.ForeColor = Color.FromArgb(220, 38, 38);
            }
        }

        private void ClearKey_CheckedChanged(object sender, EventArgs e)
        {
            ProviderInfo current = Current();
            _keyBox.Enabled = !_clearKeyCheck.Checked && (current == null || current.RequiresApiKey);
            UpdateKeyStatus(current);
        }

        private async Task SaveAsync()
        {
            ProviderInfo p = Current();
            if (p == null) return;
            string baseUrl = (_baseUrlBox.Text ?? "").Trim();
            if (!(baseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                  baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "La Base URL debe empezar por http:// o https://.", "TIAgent AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            List<string> models = new List<string>();
            foreach (string s in (_modelsBox.Text ?? "").Split(','))
            {
                string m = s.Trim();
                if (m.Length > 0) models.Add(m);
            }
            if (models.Count == 0)
            {
                MessageBox.Show(this, "Indica al menos un modelo.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string defaultModel = (_defaultModelBox.Text ?? "").Trim();
            if (defaultModel.Length == 0) defaultModel = models[0];
            bool clearKey = _clearKeyCheck.Checked;
            string newKey = (_keyBox.Text ?? "").Trim();

            Dictionary<string, object> body = new Dictionary<string, object>();
            body["provider"] = p.Id;
            body["baseUrl"] = baseUrl;
            body["models"] = models;
            body["defaultModel"] = defaultModel;
            body["clearKey"] = p.RequiresApiKey && clearKey;
            if (p.RequiresApiKey && !clearKey && newKey.Length > 0) body["apiKey"] = newKey;

            _saveButton.Enabled = false;
            try
            {
                await _gateway.PostSettingsAsync(body);
                _selectedProviderId = p.Id;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _saveButton.Enabled = true;
                MessageBox.Show(this, "No se pudo guardar: " + ex.Message, "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
