using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Ventana de chat del Add-In. Solo habla con el gateway local.</summary>
    public sealed class ChatForm : Form
    {
        private static readonly object UiGate = new object();
        private static Thread _uiThread;
        private static volatile ChatForm _activeForm;
        private static string _pendingPrompt;
        private static bool _pendingAutoSend;

        private readonly AddInBootstrap _bootstrap;
        private readonly GatewayClient _gateway;
        private readonly List<ProviderInfo> _providers = new List<ProviderInfo>();

        private bool _uiReady;
        private bool _busy;
        private bool _settingUi;
        private bool _assistantStarted;
        private bool _lastWasNewline;
        private readonly StringBuilder _pendingAssistantText = new StringBuilder();
        private System.Windows.Forms.Timer _textFlushTimer;
        private bool _closing;
        private bool _tiaConnected;
        private bool _historyLoaded;
        private string _initialPrompt;
        private bool _initialAutoSend;

        private CancellationTokenSource _cts;
        private HttpResponseMessage _chatResponse;

        private ComboBox _providerCombo;
        private ComboBox _modelCombo;
        private Button _sendButton;
        private Button _settingsButton;
        private Button _newChatButton;
        private Button _refreshButton;
        private Button _rollbackButton;
        private Button _auditButton;
        private Button _documentButton;
        private Button _templateButton;
        private Button _gitButton;
        private Button _auditLogButton;
        private Button _moreButton;
        private ContextMenuStrip _moreMenu;
        private string _lastSearch = "";
        private CheckBox _allowWriteCheck;
        private TextBox _input;
        private Label _statusLabel;
        private Label _tiaLabel;
        private RichTextBox _transcript;

        private Font _baseFont;
        private Font _boldFont;
        private Font _monoFont;

        private readonly Color _bg = Color.FromArgb(243, 244, 246);
        private readonly Color _panel = Color.White;
        private readonly Color _inputBg = Color.White;
        private readonly Color _textColor = Color.FromArgb(15, 23, 42);
        private readonly Color _muted = Color.FromArgb(71, 85, 105);
        private readonly Color _roleColor = Color.FromArgb(0, 87, 163);
        private readonly Color _accent = Color.FromArgb(0, 120, 212);
        private readonly Color _accentText = Color.White;
        private readonly Color _okColor = Color.FromArgb(21, 128, 61);
        private readonly Color _errColor = Color.FromArgb(185, 28, 28);
        private readonly Color _borderColor = Color.FromArgb(203, 213, 225);

        public static void ShowSingleton()
        {
            ShowWindow(null, false);
        }

        public static void ShowWithPrompt(string prompt, bool autoSend)
        {
            ShowWindow(prompt, autoSend);
        }

        private static void ShowWindow(string prompt, bool autoSend)
        {
            lock (UiGate)
            {
                ChatForm existing = _activeForm;
                if (existing != null)
                {
                    try
                    {
                        existing.BeginInvoke(new Action(delegate
                        {
                            try
                            {
                                if (prompt == null)
                                {
                                    existing.Activate();
                                    existing.BringToFront();
                                }
                                else
                                {
                                    existing.PrepareContextPrompt(prompt, autoSend);
                                }
                            }
                            catch (Exception ex) { AddInLog.Write("Context prompt error: " + ex.Message); }
                        }));
                    }
                    catch { }
                    return;
                }
                if (_uiThread != null && _uiThread.IsAlive) return;
                _pendingPrompt = prompt;
                _pendingAutoSend = autoSend;
                _uiThread = new Thread(UiThreadMain);
                _uiThread.IsBackground = true;
                _uiThread.SetApartmentState(ApartmentState.STA);
                _uiThread.Start();
            }
        }

        private void PrepareContextPrompt(string prompt, bool autoSend)
        {
            if (_closing || _input == null) return;
            Activate();
            BringToFront();
            _input.Text = prompt ?? "";
            _input.SelectionStart = _input.Text.Length;
            _input.Focus();
            if (autoSend && _uiReady && !_busy)
            {
                _initialPrompt = null;
                _initialAutoSend = false;
                Task ignored = SendAsync();
            }
            else
            {
                SetStatus("Acción contextual preparada. Revisa el texto y pulsa Enviar.");
            }
        }

        private static void UiThreadMain()
        {
            try
            {
                AddInLog.Write("UiThreadMain: creando ventana en hilo STA");
                ChatForm form = new ChatForm();
                _activeForm = form;
                form.FormClosed += delegate { _activeForm = null; };
                Application.Run(form);
            }
            catch (Exception ex)
            {
                AddInLog.Write("UiThreadMain error: " + ex);
            }
            finally
            {
                _activeForm = null;
                lock (UiGate) { _uiThread = null; }
            }
        }

        public ChatForm()
        {
            AddInLog.Write("ChatForm constructor start");
            _bootstrap = AddInBootstrap.Load();
            _gateway = new GatewayClient(_bootstrap.GatewayUrl);
            _baseFont = new Font("Segoe UI", 9.75f);
            _boldFont = new Font("Segoe UI", 9.75f, FontStyle.Bold);
            _monoFont = new Font("Consolas", 9f);

            Text = "TIAgent AI · Agente IA para TIA Portal";
            BackColor = _bg;
            ForeColor = _textColor;
            Font = _baseFont;
            Width = 1000;
            Height = 720;
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            try { System.Drawing.Icon loaded = LoadIcon(Size.Empty); if (loaded != null) this.Icon = loaded; } catch { }

            BuildUi();
            lock (UiGate)
            {
                _initialPrompt = _pendingPrompt;
                _initialAutoSend = _pendingAutoSend;
                _pendingPrompt = null;
                _pendingAutoSend = false;
            }
            if (!string.IsNullOrEmpty(_initialPrompt) && _input != null)
            {
                _input.Text = _initialPrompt;
                _input.SelectionStart = _input.Text.Length;
            }
            AddInLog.Write("ChatForm UI built");
            _textFlushTimer = new System.Windows.Forms.Timer();
            _textFlushTimer.Interval = 60;
            _textFlushTimer.Tick += delegate
            {
                FlushAssistantText();
                if (_pendingAssistantText.Length == 0 && _textFlushTimer != null) _textFlushTimer.Stop();
            };
            AppendWelcome();
            UiText.Apply(this, UiText.IsEnglish);
            if (_moreMenu != null) UiText.ApplyMenu(_moreMenu.Items, UiText.IsEnglish);
            UpdateUiState();
            Shown += delegate
            {
                AddInLog.Write("ChatForm Shown");
                try { Activate(); BringToFront(); } catch { }
                try { BeginInvoke(new Action(delegate { Task ignored = InitializeAsync(); })); }
                catch (Exception ex) { AddInLog.Write("Shown BeginInvoke error: " + ex); }
            };
            FormClosing += OnFormClosing;
            FormClosed += delegate
            {
                try { if (_gateway != null) _gateway.Dispose(); } catch { }
            };
            AddInLog.Write("ChatForm creado. Gateway=" + _bootstrap.GatewayUrl + " dir=" + _bootstrap.GatewayDir);
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.BackColor = _bg;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 116f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96f));
            root.SuspendLayout();
            Controls.Add(root);

            // ---- Cabecera ----
            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = _panel;
            root.Controls.Add(header, 0, 0);

            PictureBox logo = new PictureBox();
            logo.Size = new Size(34, 34);
            logo.Location = new Point(10, 10);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = _panel;
            try
            {
                using (Stream s = typeof(ChatForm).Assembly.GetManifestResourceStream("TIAgentAI.icon.png"))
                {
                    if (s != null) logo.Image = new Bitmap(s);
                }
            }
            catch { }
            header.Controls.Add(logo);

            Label title = new Label();
            title.Text = "TIAgent AI";
            title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            title.ForeColor = _textColor;
            title.BackColor = _panel;
            title.AutoSize = true;
            title.Location = new Point(52, 10);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Agente IA para TIA Portal";
            subtitle.Font = new Font("Segoe UI", 8.25f);
            subtitle.ForeColor = _muted;
            subtitle.BackColor = _panel;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(54, 36);
            header.Controls.Add(subtitle);

            Label providerLabel = MakeHeaderLabel("Proveedor", 168, 14);
            header.Controls.Add(providerLabel);

            _providerCombo = new ComboBox();
            _providerCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _providerCombo.Width = 125;
            _providerCombo.Location = new Point(232, 10);
            _providerCombo.DisplayMember = "Label";
            _providerCombo.ValueMember = "Id";
            _providerCombo.BackColor = _inputBg;
            _providerCombo.ForeColor = _textColor;
            _providerCombo.FlatStyle = FlatStyle.Flat;
            _providerCombo.SelectedIndexChanged += ProviderCombo_SelectedIndexChanged;
            header.Controls.Add(_providerCombo);

            Label modelLabel = MakeHeaderLabel("Modelo", 370, 14);
            header.Controls.Add(modelLabel);

            _modelCombo = new ComboBox();
            _modelCombo.DropDownStyle = ComboBoxStyle.DropDown;
            _modelCombo.Width = 180;
            _modelCombo.Location = new Point(420, 10);
            _modelCombo.BackColor = _inputBg;
            _modelCombo.ForeColor = _textColor;
            _modelCombo.FlatStyle = FlatStyle.Flat;
            header.Controls.Add(_modelCombo);

            _newChatButton = MakeButton("Nuevo chat", 86);
            _newChatButton.Location = new Point(610, 8);
            _newChatButton.Click += async delegate { await ResetChatAsync(); };
            header.Controls.Add(_newChatButton);

            _settingsButton = MakeButton("Configurar claves", 132);
            _settingsButton.Location = new Point(700, 8);
            _settingsButton.Click += async delegate { await OpenSettingsAsync(); };
            header.Controls.Add(_settingsButton);

            _refreshButton = MakeButton("↻", 32);
            _refreshButton.Location = new Point(836, 8);
            _refreshButton.Click += async delegate { await RefreshAsync(); };
            header.Controls.Add(_refreshButton);

            _rollbackButton = MakeButton("Deshacer último cambio", 210);
            _rollbackButton.Location = new Point(12, 84);
            _rollbackButton.Click += async delegate { await RollbackLatestAsync(); };
            header.Controls.Add(_rollbackButton);

            _auditButton = MakeButton("Auditoría", 100);
            _auditButton.Location = new Point(230, 84);
            _auditButton.Click += async delegate { await AuditAsync(); };
            header.Controls.Add(_auditButton);

            _documentButton = MakeButton("Documentar", 100);
            _documentButton.Location = new Point(340, 84);
            _documentButton.Click += async delegate { await DocumentAsync(); };
            header.Controls.Add(_documentButton);

            _templateButton = MakeButton("Plantillas", 100);
            _templateButton.Location = new Point(450, 84);
            _templateButton.Click += async delegate { await OpenTemplatesAsync(); };
            header.Controls.Add(_templateButton);

            _gitButton = MakeButton("Git", 80);
            _gitButton.Location = new Point(560, 84);
            _gitButton.Click += async delegate { await OpenGitAsync(); };
            header.Controls.Add(_gitButton);

            _auditLogButton = MakeButton("Registro", 90);
            _auditLogButton.Location = new Point(650, 84);
            _auditLogButton.Click += async delegate { await OpenAuditLogAsync(); };
            header.Controls.Add(_auditLogButton);

            _moreButton = MakeButton("Más", 80);
            _moreButton.Location = new Point(750, 84);
            _moreButton.Click += delegate { ShowMoreMenu(); };
            header.Controls.Add(_moreButton);
            BuildMoreMenu();

            _allowWriteCheck = new CheckBox();
            _allowWriteCheck.Text = "Permitir cambios en el proyecto (con confirmación)";
            _allowWriteCheck.AutoSize = false;
            _allowWriteCheck.Size = new Size(350, 20);
            _allowWriteCheck.Location = new Point(12, 56);
            _allowWriteCheck.ForeColor = _textColor;
            _allowWriteCheck.BackColor = _panel;
            _allowWriteCheck.CheckedChanged += AllowWrite_CheckedChanged;
            header.Controls.Add(_allowWriteCheck);

            _tiaLabel = new Label();
            _tiaLabel.AutoSize = false;
            _tiaLabel.Size = new Size(230, 20);
            _tiaLabel.Location = new Point(380, 57);
            _tiaLabel.AutoEllipsis = true;
            _tiaLabel.TextAlign = ContentAlignment.MiddleLeft;
            _tiaLabel.ForeColor = _muted;
            _tiaLabel.BackColor = _panel;
            _tiaLabel.Text = "TIA: comprobando…";
            header.Controls.Add(_tiaLabel);

            _statusLabel = new Label();
            _statusLabel.AutoSize = false;
            _statusLabel.Size = new Size(260, 20);
            _statusLabel.Location = new Point(620, 57);
            _statusLabel.AutoEllipsis = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = _muted;
            _statusLabel.BackColor = _panel;
            _statusLabel.Text = "Iniciando…";
            header.Controls.Add(_statusLabel);

            // ---- Conversación ----
            _transcript = new RichTextBox();
            _transcript.Dock = DockStyle.Fill;
            _transcript.ReadOnly = true;
            _transcript.BorderStyle = BorderStyle.FixedSingle;
            _transcript.BackColor = Color.White;
            _transcript.ForeColor = _textColor;
            _transcript.Font = _baseFont;
            _transcript.DetectUrls = false;
            _transcript.WordWrap = true;
            _transcript.HideSelection = false;
            _transcript.ScrollBars = RichTextBoxScrollBars.Vertical;
            _transcript.Margin = new Padding(10, 8, 10, 8);
            _transcript.ShortcutsEnabled = true;
            root.Controls.Add(_transcript, 0, 1);

            // ---- Entrada ----
            TableLayoutPanel bottom = new TableLayoutPanel();
            bottom.Dock = DockStyle.Fill;
            bottom.ColumnCount = 2;
            bottom.RowCount = 1;
            bottom.BackColor = _bg;
            bottom.Padding = new Padding(8, 4, 8, 8);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104f));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _input = new TextBox();
            _input.Dock = DockStyle.Fill;
            _input.Multiline = true;
            _input.AcceptsReturn = true;
            _input.ScrollBars = ScrollBars.Vertical;
            _input.BackColor = _inputBg;
            _input.ForeColor = _textColor;
            _input.BorderStyle = BorderStyle.FixedSingle;
            _input.Font = _baseFont;
            _input.Margin = new Padding(0, 0, 8, 0);
            _input.KeyDown += Input_KeyDown;
            bottom.Controls.Add(_input, 0, 0);

            _sendButton = new Button();
            _sendButton.Text = "Enviar";
            _sendButton.Dock = DockStyle.Fill;
            _sendButton.FlatStyle = FlatStyle.Flat;
            _sendButton.FlatAppearance.BorderSize = 0;
            _sendButton.BackColor = _accent;
            _sendButton.ForeColor = _accentText;
            _sendButton.Font = _boldFont;
            _sendButton.Margin = new Padding(0);
            _sendButton.Click += async delegate { await SendAsync(); };
            bottom.Controls.Add(_sendButton, 1, 0);
            root.Controls.Add(bottom, 0, 2);
            root.ResumeLayout(false);
            root.PerformLayout();
        }

        private Label MakeHeaderLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = _muted;
            l.BackColor = _panel;
            l.Location = new Point(x, y);
            return l;
        }

        private Button MakeButton(string text, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = width;
            b.Height = 27;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = _borderColor;
            b.BackColor = Color.FromArgb(241, 245, 249);
            b.ForeColor = _textColor;
            b.Font = _baseFont;
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private static System.Drawing.Icon LoadIcon(Size size)
        {
            try
            {
                using (Stream s = typeof(ChatForm).Assembly.GetManifestResourceStream("TIAgentAI.icon.ico"))
                {
                    if (s == null)
                    {
                        AddInLog.Write("Icono no encontrado en los recursos del Add-In");
                        return null;
                    }
                    if (size.IsEmpty) return new System.Drawing.Icon(s);
                    return new System.Drawing.Icon(s, size);
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("Icon load error: " + ex.Message);
                return null;
            }
        }

        private async Task InitializeAsync()
        {
            try
            {
                AddInLog.Write("InitializeAsync: start");
                SetStatus("Iniciando gateway local…");
                bool healthy = await _gateway.IsHealthyAsync(1500);
                AddInLog.Write("InitializeAsync: health=" + healthy.ToString());
                if (!healthy)
                {
                    SetStatus("Arrancando gateway local…");
                    AddInLog.Write("InitializeAsync: launching gateway in background");
                    Task<GatewayStartOutcome> startTask = Task.Run(delegate
                    {
                        return GatewayLauncher.TryStartOutcome(_bootstrap);
                    });
                    for (int i = 0; i < 80; i++)
                    {
                        await Task.Delay(300);
                        if (await _gateway.IsHealthyAsync(1000)) { healthy = true; break; }
                        if (startTask.IsCompleted)
                        {
                            GatewayStartOutcome outcome = null;
                            try { outcome = startTask.Result; }
                            catch (Exception taskEx) { AddInLog.Write("InitializeAsync: startTask fault: " + taskEx.Message); }
                            if (outcome != null && !outcome.Started)
                            {
                                SetStatus("Gateway no disponible");
                                AppendError("No se pudo arrancar el gateway local: " + outcome.Error);
                                AddInLog.Write("InitializeAsync: gateway start failed: " + outcome.Error);
                                return;
                            }
                        }
                    }
                    if (!healthy)
                    {
                        AddInLog.Write("InitializeAsync: startTask status=" + startTask.Status.ToString());
                        try
                        {
                            if (startTask.IsCompleted)
                            {
                                GatewayStartOutcome outcome = startTask.Result;
                                AddInLog.Write("InitializeAsync: startTask completed started=" + outcome.Started + " error=" + (outcome.Error ?? ""));
                            }
                        }
                        catch (Exception readEx) { AddInLog.Write("InitializeAsync: startTask read error: " + readEx.Message); }
                    }
                }
                if (!healthy)
                {
                    SetStatus("Gateway no disponible");
                    AppendError("El gateway local no responde en " + _bootstrap.GatewayUrl +
                                ". Revisa el log " + AddInLog.FilePath + " y %LOCALAPPDATA%\\TIAgentAI\\logs.");
                    AddInLog.Write("InitializeAsync: gateway not healthy");
                    return;
                }
                AddInLog.Write("InitializeAsync: gateway healthy, loading config");
                await ReloadConfigAsync(true);
                await LoadHistoryAsync();
                if (!string.IsNullOrEmpty(_initialPrompt))
                {
                    string prompt = _initialPrompt;
                    bool autoSend = _initialAutoSend;
                    _initialPrompt = null;
                    _initialAutoSend = false;
                    _input.Text = prompt;
                    _input.SelectionStart = _input.Text.Length;
                    _input.Focus();
                    if (autoSend && _uiReady)
                    {
                        await SendAsync();
                    }
                    else
                    {
                        SetStatus("Acción contextual preparada. Revisa el texto y pulsa Enviar.");
                    }
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("InitializeAsync error: " + ex);
                SetStatus("Error");
                AppendError("Error inicializando TIAgent AI: " + ex.Message);
            }
        }

        private async Task ReloadConfigAsync(bool showErrors)
        {
            try
            {
                Dictionary<string, object> payload = await _gateway.GetConfigAsync();
                ApplyPayload(payload);
                SetStatus("Listo.");
            }
            catch (Exception ex)
            {
                AddInLog.Write("GetConfig error: " + ex.Message);
                if (showErrors)
                {
                    SetStatus("Sin conexión con el gateway");
                    AppendError("No se pudo leer la configuración del gateway: " + ex.Message);
                }
            }
        }

        private void ApplyPayload(Dictionary<string, object> payload)
        {
            Dictionary<string, object> cfg = JsonUtil.AsDict(payload != null && payload.ContainsKey("config") ? payload["config"] : null);
            if (cfg == null) cfg = new Dictionary<string, object>();

            string currentId = null;
            ProviderInfo current = CurrentProvider();
            if (current != null) currentId = current.Id;

            List<ProviderInfo> providers = new List<ProviderInfo>();
            object[] arr = JsonUtil.AsArray(cfg.ContainsKey("providers") ? cfg["providers"] : null);
            if (arr != null)
            {
                foreach (object item in arr)
                {
                    Dictionary<string, object> d = JsonUtil.AsDict(item);
                    if (d != null)
                    {
                        ProviderInfo p = ProviderInfo.FromDict(d);
                        if (!string.IsNullOrWhiteSpace(p.Id)) providers.Add(p);
                    }
                }
            }
            _providers.Clear();
            _providers.AddRange(providers);

            string defaultProvider = JsonUtil.Str(cfg, "defaultProvider", "");
            string targetId = currentId;
            if (FindProvider(targetId) == null) targetId = defaultProvider;
            if (FindProvider(targetId) == null && _providers.Count > 0) targetId = _providers[0].Id;

            _settingUi = true;
            try
            {
                _providerCombo.Items.Clear();
                foreach (ProviderInfo p in _providers) _providerCombo.Items.Add(p);
                ProviderInfo target = FindProvider(targetId);
                if (target != null) _providerCombo.SelectedItem = target;
                FillModels(target, target == null || target.Id != currentId);
                bool allowWrite = JsonUtil.Bool(payload, "allowWrite", false);
                _allowWriteCheck.Checked = allowWrite;
            }
            finally
            {
                _settingUi = false;
            }

            Dictionary<string, object> tia = JsonUtil.AsDict(payload != null && payload.ContainsKey("tia") ? payload["tia"] : null);
            UpdateTia(tia);
            _uiReady = true;
            UpdateUiState();
        }

        private ProviderInfo FindProvider(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (ProviderInfo p in _providers)
            {
                if (p.Id == id) return p;
            }
            return null;
        }

        private ProviderInfo CurrentProvider()
        {
            if (_providerCombo == null) return null;
            return _providerCombo.SelectedItem as ProviderInfo;
        }

        private void FillModels(ProviderInfo p, bool reset)
        {
            string keep = reset ? "" : _modelCombo.Text;
            _modelCombo.Items.Clear();
            if (p != null)
            {
                foreach (string m in p.Models) _modelCombo.Items.Add(m);
                if (!string.IsNullOrEmpty(keep)) _modelCombo.Text = keep;
                else _modelCombo.Text = p.DefaultModel;
            }
            else
            {
                _modelCombo.Text = "";
            }
        }

        private void ProviderCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_settingUi) return;
            FillModels(CurrentProvider(), true);
        }

        private void UpdateTia(Dictionary<string, object> tia)
        {
            bool connected = JsonUtil.Bool(tia, "connected", false);
            bool running = JsonUtil.Bool(tia, "running", false);
            string project = JsonUtil.Str(tia, "project", "");
            string reason = JsonUtil.Str(tia, "reason", "");
            _tiaConnected = connected;
            if (connected)
            {
                _tiaLabel.Text = UiText.T("● TIA conectado") + (project.Length > 0 ? " · " + project : " · " + UiText.T("sin proyecto"));
                _tiaLabel.ForeColor = _okColor;
            }
            else
            {
                _tiaLabel.Text = "● " + (running ? UiText.T("TIA no accesible") : UiText.T("TIA no abierto")) +
                                 (reason.Length > 0 ? " · " + reason : "");
                _tiaLabel.ForeColor = _errColor;
            }
        }

        private void UpdateUiState()
        {
            bool enabled = _uiReady && !_busy;
            if (_providerCombo != null) _providerCombo.Enabled = enabled;
            if (_modelCombo != null) _modelCombo.Enabled = enabled;
            if (_sendButton != null) _sendButton.Enabled = enabled;
            if (_input != null) _input.Enabled = enabled;
            if (_settingsButton != null) _settingsButton.Enabled = enabled;
            if (_newChatButton != null) _newChatButton.Enabled = enabled;
            if (_allowWriteCheck != null) _allowWriteCheck.Enabled = enabled;
            if (_refreshButton != null) _refreshButton.Enabled = !_busy;
            if (_rollbackButton != null) _rollbackButton.Enabled = enabled && _allowWriteCheck != null && _allowWriteCheck.Checked;
            if (_auditButton != null) _auditButton.Enabled = enabled;
            if (_documentButton != null) _documentButton.Enabled = enabled;
            if (_templateButton != null) _templateButton.Enabled = enabled && _allowWriteCheck != null && _allowWriteCheck.Checked;
            if (_gitButton != null) _gitButton.Enabled = enabled && _tiaConnected;
            if (_auditLogButton != null) _auditLogButton.Enabled = enabled;
            if (_moreButton != null) _moreButton.Enabled = enabled;
        }

        private void SetStatus(string text)
        {
            text = UiText.T(text);
            if (_statusLabel != null && !_closing) _statusLabel.Text = text ?? "";
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            UpdateUiState();
        }

        private async void AllowWrite_CheckedChanged(object sender, EventArgs e)
        {
            if (_settingUi || _busy || !_uiReady) return;
            bool value = _allowWriteCheck.Checked;
            try
            {
                await _gateway.PostModeAsync(value);
                SetStatus(value ? "Escritura permitida (con confirmación)" : "Solo lectura");
                UpdateUiState();
            }
            catch (Exception ex)
            {
                _settingUi = true;
                _allowWriteCheck.Checked = !value;
                _settingUi = false;
                UpdateUiState();
                MessageBox.Show(this, "No se pudo cambiar el modo: " + ex.Message, "TIAgent AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && e.Control)
            {
                e.SuppressKeyPress = true;
                await SendAsync();
            }
        }

        private async Task SendAsync()
        {
            if (_busy || !_uiReady) return;
            string text = _input.Text.Trim();
            if (text.Length == 0) return;
            ProviderInfo p = CurrentProvider();
            if (p == null)
            {
                MessageBox.Show(this, "Selecciona un proveedor.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!p.HasKey && p.RequiresApiKey)
            {
                MessageBox.Show(this, "El proveedor " + p.Label + " no tiene clave API. Configúrala en \"Configurar claves\".",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await OpenSettingsAsync();
                return;
            }
            if (!_tiaConnected)
            {
                MessageBox.Show(this, "No hay conexión con TIA Portal. Abre un proyecto y pulsa ↻ para reintentar.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string model = (_modelCombo.Text ?? "").Trim();
            if (model.Length == 0)
            {
                MessageBox.Show(this, "Selecciona o escribe un modelo.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _input.Text = "";
            _assistantStarted = false;
            AppendUser(text);
            SetBusy(true);
            SetStatus("Consultando a " + p.Label + " (" + model + ")…");
            _cts = new CancellationTokenSource();
            bool gotDone = false;
            try
            {
                HttpResponseMessage response = await _gateway.StartChatAsync(text, p.Id, model, _cts.Token);
                _chatResponse = response;
                if (!response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync();
                    AppendError(GatewayClient.ErrorMessage(response, body));
                    return;
                }
                using (Stream stream = await response.Content.ReadAsStreamAsync())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        if (_closing) break;
                        if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                        string data = line.Substring(5).Trim();
                        if (data.Length == 0) continue;
                        Dictionary<string, object> ev;
                        try { ev = JsonUtil.ParseObject(data); }
                        catch (Exception ex)
                        {
                            AddInLog.Write("SSE JSON error: " + ex.Message);
                            continue;
                        }
                        if (JsonUtil.Str(ev, "type", "") == "done") gotDone = true;
                        try { await HandleEventAsync(ev); }
                        catch (Exception ex)
                        {
                            AddInLog.Write("HandleEvent error: " + ex);
                            AppendError("Error procesando la respuesta: " + ex.Message);
                        }
                    }
                }
                if (!_closing && !gotDone)
                {
                    AppendError("La conexión con el gateway se cerró antes de terminar.");
                }
            }
            catch (OperationCanceledException)
            {
                // Cierre de la ventana.
            }
            catch (Exception ex)
            {
                if (!_closing)
                {
                    AddInLog.Write("SendAsync error: " + ex);
                    AppendError("Error de comunicación con el gateway: " + ex.Message);
                }
            }
            finally
            {
                if (_chatResponse != null)
                {
                    try { _chatResponse.Dispose(); } catch { }
                    _chatResponse = null;
                }
                if (_cts != null)
                {
                    try { _cts.Dispose(); } catch { }
                    _cts = null;
                }
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                    SetStatus("Listo.");
                }
            }
            if (!_closing) await RefreshStatusOnlyAsync();
        }

        private async Task RefreshStatusOnlyAsync()
        {
            try
            {
                Dictionary<string, object> payload = await _gateway.GetConfigAsync();
                if (_closing) return;
                Dictionary<string, object> tia = JsonUtil.AsDict(payload != null && payload.ContainsKey("tia") ? payload["tia"] : null);
                UpdateTia(tia);
                Dictionary<string, object> cfg = JsonUtil.AsDict(payload != null && payload.ContainsKey("config") ? payload["config"] : null);
                if (cfg != null)
                {
                    object[] arr = JsonUtil.AsArray(cfg.ContainsKey("providers") ? cfg["providers"] : null);
                    if (arr != null)
                    {
                        foreach (object item in arr)
                        {
                            Dictionary<string, object> d = JsonUtil.AsDict(item);
                            if (d == null) continue;
                            ProviderInfo p = ProviderInfo.FromDict(d);
                            ProviderInfo old = FindProvider(p.Id);
                            if (old != null) old.HasKey = p.HasKey;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private async Task HandleEventAsync(Dictionary<string, object> ev)
        {
            string type = JsonUtil.Str(ev, "type", "");
            if (type == "status")
            {
                SetStatus(JsonUtil.Str(ev, "text", ""));
            }
            else if (type == "text_delta")
            {
                AppendAssistantDelta(JsonUtil.Str(ev, "delta", ""));
            }
            else if (type == "thinking_delta")
            {
                SetStatus("Razonando…");
            }
            else if (type == "tool_call")
            {
                string argsJson = "";
                try { if (ev.ContainsKey("args")) argsJson = JsonUtil.ToJson(ev["args"]); } catch { }
                AppendToolCall(JsonUtil.Str(ev, "name", "herramienta"), argsJson);
                SetStatus("Ejecutando " + JsonUtil.Str(ev, "name", "herramienta") + "…");
            }
            else if (type == "tool_result")
            {
                bool ok = JsonUtil.Bool(ev, "ok", false);
                AppendToolResult(JsonUtil.Str(ev, "name", "herramienta"), JsonUtil.Str(ev, "summary", ""), ok);
                SetStatus("Listo.");
            }
            else if (type == "approval_request")
            {
                string id = JsonUtil.Str(ev, "id", "");
                string tool = JsonUtil.Str(ev, "tool", "");
                string argsJson = "";
                try
                {
                    object argsObj = ev.ContainsKey("args") ? ev["args"] : null;
                    argsJson = JsonUtil.ToJson(argsObj);
                }
                catch { argsJson = "{}"; }
                bool allow = false;
                bool remember = false;
                string preview = JsonUtil.Str(ev, "preview", "");
                using (ApprovalForm dlg = new ApprovalForm(tool, argsJson, preview))
                {
                    DialogResult dr = dlg.ShowDialog(this);
                    allow = dr == DialogResult.OK;
                    remember = dlg.Remember;
                }
                AddInLog.Write("Aprobación " + tool + " -> " + allow + " (recordar=" + remember + ")");
                try { await _gateway.PostApprovalAsync(id, allow, remember); }
                catch (Exception ex) { AppendError("No se pudo enviar la aprobación: " + ex.Message); }
            }
            else if (type == "change")
            {
                string checkpointId = JsonUtil.Str(ev, "checkpointId", "");
                string tool = JsonUtil.Str(ev, "tool", "");
                string text = JsonUtil.Str(ev, "text", "");
                string title = "Cambio aplicado";
                if (checkpointId.Length > 0) title += " · checkpoint " + checkpointId;
                if (tool.Length > 0) title += " · " + tool;
                AppendReport(title, text, true);
                SetStatus("Listo. Puedes deshacer el último cambio.");
            }
            else if (type == "error")
            {
                AppendError(JsonUtil.Str(ev, "message", "Error desconocido"));
                SetStatus("Error");
            }
            else if (type == "done")
            {
                FlushAssistantText();
                SetStatus("Listo.");
                NotifyResponseDone();
            }
        }

        [DllImport("user32.dll")]
        private static extern int GetScrollPos(IntPtr hWnd, int nBar);
        [DllImport("user32.dll")]
        private static extern bool GetScrollRange(IntPtr hWnd, int nBar, out int lpMinPos, out int lpMaxPos);
        private const int SbVert = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        private void NotifyResponseDone()
        {
            if (_closing) return;
            try
            {
                if (ContainsFocus && WindowState != FormWindowState.Minimized) return;
                FLASHWINFO info = new FLASHWINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO));
                info.hwnd = Handle;
                info.dwFlags = 3 | 12; // FLASHW_ALL | FLASHW_TIMERNOFG
                info.uCount = 3;
                info.dwTimeout = 0;
                FlashWindowEx(ref info);
            }
            catch { }
        }


        private bool IsTranscriptAtBottom()
        {
            try
            {
                if (_transcript == null || _transcript.IsDisposed) return true;
                int min;
                int max;
                if (!GetScrollRange(_transcript.Handle, SbVert, out min, out max)) return true;
                int pos = GetScrollPos(_transcript.Handle, SbVert);
                return pos >= max - 1;
            }
            catch
            {
                return true;
            }
        }

        private void ScrollTranscriptToEnd()
        {
            if (_closing || _transcript == null || _transcript.IsDisposed) return;
            try
            {
                _transcript.SelectionStart = _transcript.TextLength;
                _transcript.SelectionLength = 0;
                _transcript.ScrollToCaret();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void FlushAssistantText()
        {
            if (_pendingAssistantText.Length == 0) return;
            bool follow = IsTranscriptAtBottom();
            string chunk = _pendingAssistantText.ToString();
            _pendingAssistantText.Length = 0;
            AppendRich(chunk, _textColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendWelcome()
        {
            AppendRich("TIAgent AI", _roleColor, new Font("Segoe UI", 14f, FontStyle.Bold));
            AppendRich("\n" + UiText.T("Agente IA para TIA Portal") + " " + TiaBuildInfo.DisplayVersion + UiText.T(" con DeepSeek, Claude, OpenAI, Gemini, Ollama y LM Studio.") + "\n", _muted, _baseFont);
            AppendRich(UiText.T("Pregúntame por el proyecto abierto. La escritura está desactivada hasta que marques «Permitir cambios»; cada modificación pedirá confirmación.") + "\n", _muted, _baseFont);
            _lastWasNewline = true;
        }

        private void AppendRich(string text, Color color, Font font)
        {
            if (_closing || _transcript == null || _transcript.IsDisposed) return;
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                _transcript.SelectionStart = _transcript.TextLength;
                _transcript.SelectionLength = 0;
                _transcript.SelectionColor = color;
                _transcript.SelectionFont = font;
                _transcript.AppendText(text);
                _transcript.SelectionColor = _transcript.ForeColor;
                _transcript.SelectionFont = _baseFont;
                _lastWasNewline = text[text.Length - 1] == '\n';
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void EnsureBlankLine()
        {
            if (_transcript == null || _transcript.TextLength == 0) return;
            if (!_lastWasNewline) AppendRich("\n", _textColor, _baseFont);
            AppendRich("\n", _textColor, _baseFont);
        }

        private void AppendUser(string text)
        {
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich(UiText.T("Tú") + "\n", _roleColor, _boldFont);
            AppendRich(text + "\n", _textColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendAssistantDelta(string delta)
        {
            if (string.IsNullOrEmpty(delta)) return;
            if (!_assistantStarted)
            {
                FlushAssistantText();
                bool follow = IsTranscriptAtBottom();
                EnsureBlankLine();
                AppendRich("TIAgent AI\n", _roleColor, _boldFont);
                _assistantStarted = true;
                if (follow) ScrollTranscriptToEnd();
            }
            _pendingAssistantText.Append(delta);
            if (_textFlushTimer != null && !_textFlushTimer.Enabled) _textFlushTimer.Start();
        }

        private void AppendToolCall(string name, string argsJson)
        {
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            string a = argsJson ?? "";
            if (a.Length > 700) a = a.Substring(0, 700) + "…";
            AppendRich("▸ " + name + (a.Length > 0 ? " " + a : "") + "\n", _muted, _monoFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendToolResult(string name, string summary, bool ok)
        {
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            string s = summary ?? "";
            if (s.Length > 700) s = s.Substring(0, 700) + "…";
            AppendRich((ok ? "✓ " : "✗ ") + name + (s.Length > 0 ? ": " + s : "") + "\n", ok ? _okColor : _errColor, _monoFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendError(string message)
        {
            if (_closing) return;
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich("Error: " + message + "\n", _errColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
            AddInLog.Write("Error mostrado: " + message);
        }

        private void AppendReport(string title, string text, bool ok)
        {
            if (_closing) return;
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich(UiText.T(title) + "\n", ok ? _okColor : _errColor, _boldFont);
            string t = (text ?? "").TrimEnd();
            t = t.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
            if (t.Length > 16000) t = t.Substring(0, 16000) + "\r\n…";
            if (t.Length > 0) AppendRich(t + "\r\n", _textColor, _monoFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private async Task IndexContextAsync()
        {
            if (_busy || !_uiReady) return;
            SetBusy(true);
            try
            {
                Dictionary<string, object> res = await _gateway.PostContextIndexAsync();
                Dictionary<string, object> report = JsonUtil.AsDict(res.ContainsKey("report") ? res["report"] : null);
                string text = "Contexto local indexado.";
                if (report != null)
                {
                    text += "\n\nProyecto: " + JsonUtil.Str(report, "project", "") +
                        "\nFragmentos: " + JsonUtil.Int(report, "chunks", 0) +
                        " · " + JsonUtil.Int(report, "bytes", 0) + " bytes indexados." +
                        "\n\nEl agente puede usar SearchProjectContext en las próximas preguntas.";
                }
                AppendReport("Contexto del proyecto", text, true);
                SetStatus("Contexto local indexado.");
            }
            catch (Exception ex)
            {
                AddInLog.Write("IndexContextAsync error: " + ex);
                AppendError("No se pudo indexar el contexto del proyecto: " + ex.Message);
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
        }

        private async Task LoadHistoryAsync()
        {
            if (_historyLoaded || _closing) return;
            _historyLoaded = true;
            try
            {
                Dictionary<string, object> res = await _gateway.GetChatHistoryAsync();
                object[] messages = JsonUtil.AsArray(res.ContainsKey("messages") ? res["messages"] : null);
                if (messages == null || messages.Length == 0) return;
                bool markerAdded = false;
                int rendered = 0;
                foreach (object item in messages)
                {
                    Dictionary<string, object> m = JsonUtil.AsDict(item);
                    if (m == null) continue;
                    string role = JsonUtil.Str(m, "role", "");
                    string content = JsonUtil.Str(m, "content", "");
                    if (content.Length == 0) continue;
                    if (role != "user" && role != "assistant") continue;
                    if (!markerAdded)
                    {
                        FlushAssistantText();
                        bool follow = IsTranscriptAtBottom();
                        EnsureBlankLine();
                        AppendRich(UiText.T("──────── Historial anterior ────────") + "\n", _muted, _baseFont);
                        markerAdded = true;
                    }
                    if (role == "user") AppendUser(content);
                    else AppendHistoryAssistant(content);
                    rendered++;
                }
                if (rendered > 0) SetStatus("Historial anterior cargado.");
            }
            catch (Exception ex)
            {
                AddInLog.Write("LoadHistoryAsync error: " + ex);
            }
        }

        private void AppendHistoryAssistant(string content)
        {
            FlushAssistantText();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich("TIAgent AI\n", _roleColor, _boldFont);
            AppendRich((content ?? "").TrimEnd() + "\n", _textColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void ToggleLanguage()
        {
            bool toEnglish = !UiText.IsEnglish;
            UiText.SetEnglish(toEnglish);
            UiText.Apply(this, toEnglish);
            if (_moreMenu != null) UiText.ApplyMenu(_moreMenu.Items, toEnglish);
            UpdateUiState();
            SetStatus("Idioma cambiado.");
        }

        private void BuildMoreMenu()
        {
            _moreMenu = new ContextMenuStrip();
            _moreMenu.Font = _baseFont;

            ToolStripMenuItem export = new ToolStripMenuItem("Exportar conversación…  (Ctrl+E)");
            export.Click += delegate { ExportChat(); };
            _moreMenu.Items.Add(export);

            ToolStripMenuItem find = new ToolStripMenuItem("Buscar en la conversación…  (Ctrl+F)");
            find.Click += delegate { FindInChat(); };
            _moreMenu.Items.Add(find);

            ToolStripMenuItem next = new ToolStripMenuItem("Siguiente resultado  (F3)");
            next.Click += delegate { FindNext(); };
            _moreMenu.Items.Add(next);

            _moreMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem index = new ToolStripMenuItem("Indexar contexto del proyecto");
            index.Click += async delegate { await IndexContextAsync(); };
            _moreMenu.Items.Add(index);

            ToolStripMenuItem prompts = new ToolStripMenuItem("Plantillas de prompt");
            AddPrompt(prompts, "Resumen del proyecto", "Resume el proyecto abierto: PLC, bloques, etiquetas y estado.");
            AddPrompt(prompts, "Auditoría de solo lectura", "Haz una auditoría de solo lectura y explica los hallazgos.");
            AddPrompt(prompts, "Documentación en Markdown", "Genera la documentación del proyecto en Markdown.");
            AddPrompt(prompts, "Revisar compilación", "Revisa los errores de compilación y propón una corrección.");
            AddPrompt(prompts, "Plan de pruebas", "Propón un plan de pruebas para el bloque seleccionado.");
            _moreMenu.Items.Add(prompts);

            ToolStripMenuItem shortcuts = new ToolStripMenuItem("Atajos de teclado…");
            shortcuts.Click += delegate { ShowShortcuts(); };
            _moreMenu.Items.Add(shortcuts);

            _moreMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem language = new ToolStripMenuItem("Cambiar interfaz a inglés");
            language.Click += delegate { ToggleLanguage(); };
            _moreMenu.Items.Add(language);
        }

        private void AddPrompt(ToolStripMenuItem parent, string caption, string prompt)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(caption);
            item.Click += delegate { UsePrompt(prompt); };
            parent.DropDownItems.Add(item);
        }

        private void UsePrompt(string prompt)
        {
            if (_input == null) return;
            _input.Text = prompt;
            _input.SelectionStart = _input.Text.Length;
            _input.Focus();
        }

        private void ShowMoreMenu()
        {
            if (_moreMenu == null || _moreButton == null) return;
            _moreMenu.Show(_moreButton, new Point(0, _moreButton.Height));
        }

        private void ShowShortcuts()
        {
            MessageBox.Show(this,
                "Ctrl+Enter: enviar\nCtrl+N: nuevo chat\nCtrl+E: exportar conversación\nCtrl+F: buscar\nF3: siguiente resultado\nCtrl+L: ir al cuadro de texto",
                "Atajos de teclado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ExportChat()
        {
            if (_transcript == null) return;
            FlushAssistantText();
            string body = (_transcript.Text ?? "").Trim();
            if (body.Length == 0)
            {
                MessageBox.Show(this, "No hay conversación que exportar.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Exportar conversación";
                dialog.Filter = "Markdown (*.md)|*.md";
                dialog.DefaultExt = "md";
                dialog.AddExtension = true;
                dialog.FileName = "tiagent-chat-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md";
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ProviderInfo p = CurrentProvider();
                    string project = _tiaLabel != null ? _tiaLabel.Text : "";
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("# Conversación de TIAgent AI");
                    sb.AppendLine();
                    sb.AppendLine("- Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    if (project.Length > 0) sb.AppendLine("- " + project);
                    if (p != null) sb.AppendLine("- Proveedor: " + p.Label);
                    if (_modelCombo != null && !string.IsNullOrEmpty(_modelCombo.Text)) sb.AppendLine("- Modelo: " + _modelCombo.Text.Trim());
                    sb.AppendLine();
                    sb.AppendLine("```text");
                    sb.AppendLine(body);
                    sb.AppendLine("```");
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(false));
                    SetStatus("Conversación exportada.");
                }
                catch (Exception ex)
                {
                    AddInLog.Write("ExportChat error: " + ex);
                    MessageBox.Show(this, "No se pudo exportar la conversación: " + ex.Message, "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void FindInChat()
        {
            string query = PromptForm.Ask("Buscar en la conversación", "Texto a buscar:", _lastSearch);
            if (string.IsNullOrEmpty(query)) return;
            _lastSearch = query;
            FindNext();
        }

        private void FindNext()
        {
            if (_transcript == null || _transcript.TextLength == 0) return;
            if (string.IsNullOrEmpty(_lastSearch))
            {
                FindInChat();
                return;
            }
            string haystack = _transcript.Text ?? "";
            int start = _transcript.SelectionStart + _transcript.SelectionLength;
            if (start >= haystack.Length) start = 0;
            int index = haystack.IndexOf(_lastSearch, start, StringComparison.OrdinalIgnoreCase);
            if (index < 0 && start > 0) index = haystack.IndexOf(_lastSearch, 0, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                MessageBox.Show(this, "No se encontró \"" + _lastSearch + "\" en la conversación.", "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _transcript.Focus();
            _transcript.Select(index, _lastSearch.Length);
            _transcript.ScrollToCaret();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.E)) { ExportChat(); return true; }
            if (keyData == (Keys.Control | Keys.F)) { FindInChat(); return true; }
            if (keyData == Keys.F3) { FindNext(); return true; }
            if (keyData == (Keys.Control | Keys.N)) { Task ignored = ResetChatAsync(); return true; }
            if (keyData == (Keys.Control | Keys.L)) { if (_input != null) _input.Focus(); return true; }
            if (keyData == (Keys.Control | Keys.Enter)) { Task ignored = SendAsync(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async Task OpenSettingsAsync()
        {
            if (_busy) return;
            try
            {
                ProviderInfo current = CurrentProvider();
                string selectedId = current != null ? current.Id : "";
                using (SettingsForm dlg = new SettingsForm(new List<ProviderInfo>(_providers), selectedId, _gateway))
                {
                    DialogResult dr = dlg.ShowDialog(this);
                    if (dr == DialogResult.OK)
                    {
                        await ReloadConfigAsync(false);
                        SetStatus("Configuración guardada.");
                    }
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("Settings error: " + ex);
                MessageBox.Show(this, "Error abriendo la configuración: " + ex.Message, "TIAgent AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task RollbackLatestAsync()
        {
            if (_busy || !_uiReady) return;
            if (_allowWriteCheck == null || !_allowWriteCheck.Checked)
            {
                MessageBox.Show(this, "Activa «Permitir cambios en el proyecto (con confirmación)» para poder deshacer un cambio.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult dr = MessageBox.Show(this,
                "Se restaurará el estado anterior al último checkpoint del proyecto (bloques, tipos, tablas y etiquetas).\r\n\r\n" +
                "Los cambios posteriores del agente se perderán. ¿Continuar?",
                "TIAgent AI · Deshacer último cambio", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) return;

            SetBusy(true);
            SetStatus("Deshaciendo el último cambio…");
            try
            {
                Dictionary<string, object> res = await _gateway.PostRollbackAsync("");
                AppendReport("Cambio deshecho", JsonUtil.Str(res, "text", ""), true);
                SetStatus("Listo. Deshecho el último cambio.");
            }
            catch (Exception ex)
            {
                AppendError("No se pudo deshacer el último cambio: " + ex.Message);
                SetStatus("Error");
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
            if (!_closing) await RefreshStatusOnlyAsync();
        }

        private async Task AuditAsync()
        {
            if (_busy || !_uiReady) return;
            SetBusy(true);
            SetStatus("Auditando el proyecto…");
            try
            {
                Dictionary<string, object> res = await _gateway.PostAuditAsync();
                Dictionary<string, object> report = res.ContainsKey("report") ? JsonUtil.AsDict(res["report"]) : null;
                string text = report != null ? JsonUtil.Str(report, "text", "") : JsonUtil.Str(res, "text", "");
                AppendReport("Auditoría del proyecto", text, true);
                SetStatus("Listo. Auditoría completada.");
            }
            catch (Exception ex)
            {
                AppendError("No se pudo completar la auditoría: " + ex.Message);
                SetStatus("Error");
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
        }

        private async Task DocumentAsync()
        {
            if (_busy || !_uiReady) return;
            if (!_tiaConnected)
            {
                MessageBox.Show(this, "No hay conexión con TIA Portal. Abre un proyecto y pulsa » para reintentar.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SaveFileDialog dialog = new SaveFileDialog();
            dialog.Title = "Exportar documentación del proyecto";
            dialog.Filter = "Markdown (*.md)|*.md|HTML (*.html)|*.html|Excel (*.xlsx)|*.xlsx";
            dialog.FilterIndex = 1;
            dialog.AddExtension = true;
            dialog.FileName = "TIAgentAI_Documentacion";
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            string extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            string format = (extension == ".html" || extension == ".htm") ? "html" : (extension == ".xlsx" ? "xlsx" : "md");
            SetBusy(true);
            SetStatus("Generando documentación del proyecto…");
            try
            {
                Dictionary<string, object> res = await _gateway.PostDocumentationAsync(format);
                Dictionary<string, object> report = JsonUtil.AsDict(res.ContainsKey("report") ? res["report"] : null);
                string base64 = JsonUtil.Str(report, "contentBase64", "");
                if (string.IsNullOrEmpty(base64)) throw new Exception("El gateway no devolvió el documento.");
                byte[] bytes = Convert.FromBase64String(base64);
                File.WriteAllBytes(dialog.FileName, bytes);

                Dictionary<string, object> summary = JsonUtil.AsDict(report != null && report.ContainsKey("summary") ? report["summary"] : null);
                string summaryText = summary == null ? "" :
                    "Bloques: " + JsonUtil.Int(summary, "blocks", 0) +
                    " · UDTs: " + JsonUtil.Int(summary, "types", 0) +
                    " · Etiquetas: " + JsonUtil.Int(summary, "tags", 0) +
                    " · Referencias textuales: " + JsonUtil.Int(summary, "calls", 0) +
                    " · Avisos: " + JsonUtil.Int(summary, "warnings", 0);
                if (summary != null && JsonUtil.Int(summary, "hmis", 0) > 0)
                {
                    summaryText += " · HMI: " + JsonUtil.Int(summary, "hmis", 0) +
                        " programa(s), " + JsonUtil.Int(summary, "hmiScreens", 0) + " pantalla(s), " +
                        JsonUtil.Int(summary, "hmiTags", 0) + " tag(s), " +
                        JsonUtil.Int(summary, "hmiAlarms", 0) + " alarma(s)";
                }
                string reportText = "Guardada en:\n" + dialog.FileName + "\n\n" + summaryText;
                AppendReport("Documentación generada", reportText, true);
                SetStatus("Documentación guardada.");
            }
            catch (Exception ex)
            {
                AddInLog.Write("DocumentAsync error: " + ex);
                AppendError("No se pudo generar la documentación: " + ex.Message);
                SetStatus("Error");
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
        }

        private async Task OpenTemplatesAsync()
        {
            if (_busy || !_uiReady) return;
            if (!_tiaConnected)
            {
                MessageBox.Show(this, "No hay conexión con TIA Portal. Abre un proyecto y pulsa » para reintentar.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_allowWriteCheck == null || !_allowWriteCheck.Checked)
            {
                MessageBox.Show(this, "Activa «Permitir cambios en el proyecto» para aplicar plantillas.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetBusy(true);
            try
            {
                using (TemplateForm form = new TemplateForm(_gateway))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        AppendReport(form.ResultOk ? "Plantilla aplicada" : "Plantilla: error", form.ResultReport, form.ResultOk);
                        SetStatus(form.ResultOk ? "Plantilla aplicada." : "La plantilla no se aplicó completamente.");
                    }
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("OpenTemplatesAsync error: " + ex);
                AppendError("No se pudo abrir la biblioteca de plantillas: " + ex.Message);
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
            if (!_closing) await RefreshStatusOnlyAsync();
        }

        private async Task OpenAuditLogAsync()
        {
            if (_busy || !_uiReady) return;
            SetBusy(true);
            try
            {
                Dictionary<string, object> res = await _gateway.GetAuditLogAsync(80);
                string text = JsonUtil.Str(res, "text", "");
                if (string.IsNullOrEmpty(text)) text = "El registro de auditoría está vacío.";
                AppendReport("Registro de auditoría", text, true);
                SetStatus("Registro de auditoría cargado.");
            }
            catch (Exception ex)
            {
                AddInLog.Write("OpenAuditLogAsync error: " + ex);
                AppendError("No se pudo leer el registro de auditoría: " + ex.Message);
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
        }

        private async Task OpenGitAsync()
        {
            if (_busy || !_uiReady) return;
            if (!_tiaConnected)
            {
                MessageBox.Show(this, "No hay conexión con TIA Portal. Abre un proyecto y pulsa » para reintentar.",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetBusy(true);
            try
            {
                using (GitForm form = new GitForm(_gateway))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        AppendReport("Git", form.ResultReport, form.ResultOk);
                        SetStatus(form.ResultOk ? "Exportación Git completada." : "La exportación Git terminó con errores.");
                    }
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("OpenGitAsync error: " + ex);
                AppendError("No se pudo abrir Git: " + ex.Message);
            }
            finally
            {
                if (!_closing)
                {
                    FlushAssistantText();
                    SetBusy(false);
                }
            }
            if (!_closing) await RefreshStatusOnlyAsync();
        }

        private async Task ResetChatAsync()
        {
            if (_busy) return;
            try
            {
                await _gateway.PostResetAsync();
                if (_textFlushTimer != null) _textFlushTimer.Stop();
                _pendingAssistantText.Length = 0;
                _transcript.Clear();
                _lastWasNewline = false;
                _assistantStarted = false;
                AppendWelcome();
                SetStatus("Listo. Chat nuevo.");
            }
            catch (Exception ex)
            {
                AppendError("No se pudo iniciar un chat nuevo: " + ex.Message);
            }
        }

        private async Task RefreshAsync()
        {
            if (_busy) return;
            try
            {
                SetStatus("Comprobando gateway…");
                if (!await _gateway.IsHealthyAsync(1200))
                {
                    await InitializeAsync();
                    return;
                }
                await ReloadConfigAsync(true);
                SetStatus("Listo.");
            }
            catch (Exception ex)
            {
                AppendError("No se pudo actualizar el estado: " + ex.Message);
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            _closing = true;
            try { if (_textFlushTimer != null) _textFlushTimer.Stop(); } catch { }
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_chatResponse != null) _chatResponse.Dispose(); } catch { }
        }
    }
}
