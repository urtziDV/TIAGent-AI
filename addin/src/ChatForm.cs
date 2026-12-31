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
        private bool _showToolDetails;
        private bool _assistantNeedsGap;
        private int _lastToolLineStart = -1;
        private int _lastToolLineLength;
        private string _lastToolCallId = "";
        private string _lastToolCallName = "";
        private string _lastToolCallArgs = "";
        private readonly StringBuilder _pendingAssistantText = new StringBuilder();
        private readonly StringBuilder _assistantSegmentMarkdown = new StringBuilder();
        private MarkdownRenderer _markdownRenderer;
        private int _assistantSegmentStart = -1;
        private int _assistantSegmentLength;
        private System.Windows.Forms.Timer _textFlushTimer;
        private bool _closing;
        private bool _tiaConnected;
        private bool _tiaStateKnown;
        private bool _tiaRunning;
        private string _tiaProject = "";
        private string _tiaReason = "";
        private bool _historyLoaded;
        private string _initialPrompt;
        private bool _initialAutoSend;

        private CancellationTokenSource _cts;
        private HttpResponseMessage _chatResponse;

        private ComboBox _providerCombo;
        private ComboBox _modelCombo;
        private Button _sendButton;
        private ModernButton _voiceButton;
        private VoiceInput _voiceInput;
        private bool _voiceListening;
        private bool _voiceAvailable;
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
        private ModernButton _modeButton;
        private ContextMenuStrip _modeMenu;
        private ToolStripMenuItem _modeReadItem;
        private ToolStripMenuItem _modeConfirmItem;
        private ToolStripMenuItem _modeFullItem;
        private string _accessMode = "read";
        private TextBox _input;
        private Label _statusLabel;
        private Label _tiaLabel;
        private RichTextBox _transcript;

        private Font _baseFont;
        private Font _boldFont;
        private Font _monoFont;
        private Font _smallFont;
        private Font _captionFont;
        private Font _titleFont;
        private Font _welcomeFont;
        private Label _inputPlaceholder;
        private Panel _welcomePanel;
        private ToolTip _toolTip;

        private readonly Color _bg = Color.FromArgb(244, 246, 250);
        private readonly Color _panel = Color.White;
        private readonly Color _inputBg = Color.White;
        private readonly Color _textColor = Color.FromArgb(15, 23, 42);
        private readonly Color _muted = Color.FromArgb(71, 85, 105);
        private readonly Color _roleColor = Color.FromArgb(37, 99, 235);
        private readonly Color _accent = Color.FromArgb(37, 99, 235);
        private readonly Color _accentText = Color.White;
        private readonly Color _okColor = Color.FromArgb(21, 128, 61);
        private readonly Color _errColor = Color.FromArgb(220, 38, 38);
        private readonly Color _borderColor = Color.FromArgb(226, 232, 240);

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
            string uiFamily = PickFont("Segoe UI Variable Text", "Segoe UI");
            string displayFamily = PickFont("Segoe UI Variable Display", "Segoe UI");
            string monoFamily = PickFont("Cascadia Mono", "Consolas");
            _baseFont = new Font(uiFamily, 10f);
            _boldFont = new Font(uiFamily, 10f, FontStyle.Bold);
            _monoFont = new Font(monoFamily, 9.5f);
            _smallFont = new Font(uiFamily, 8.75f);
            _captionFont = new Font(uiFamily, 7.5f, FontStyle.Bold);
            _titleFont = new Font(displayFamily, 15f, FontStyle.Bold);
            _welcomeFont = new Font(displayFamily, 22f, FontStyle.Bold);
            _markdownRenderer = new MarkdownRenderer(_baseFont, _monoFont, _textColor, _muted, _accent);
            _voiceInput = new VoiceInput();
            _voiceInput.PhraseRecognized += OnVoicePhrase;
            _voiceInput.Stopped += OnVoiceStopped;
            _voiceInput.Failed += OnVoiceFailed;

            Text = "TIAgent AI";
            BackColor = _bg;
            ForeColor = _textColor;
            Font = _baseFont;
            Width = 1240;
            Height = 740;
            MinimumSize = new Size(1120, 660);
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
            UpdateModeUi();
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
                try { if (_markdownRenderer != null) _markdownRenderer.Dispose(); } catch { }
                try { if (_gateway != null) _gateway.Dispose(); } catch { }
            };
            AddInLog.Write("ChatForm creado. Gateway=" + _bootstrap.GatewayUrl + " dir=" + _bootstrap.GatewayDir);
        }

        private static string PickFont(string preferred, string fallback)
        {
            try
            {
                using (Font f = new Font(preferred, 10f))
                {
                    if (string.Equals(f.Name, preferred, StringComparison.OrdinalIgnoreCase)) return preferred;
                }
            }
            catch { }
            return fallback;
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.BackColor = _bg;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 256f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.SuspendLayout();
            Controls.Add(root);

            // ---- Barra lateral ----
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Fill;
            sidebar.BackColor = FluentPalette.Sidebar;
            root.Controls.Add(sidebar, 0, 0);

            TableLayoutPanel side = new TableLayoutPanel();
            side.Dock = DockStyle.Fill;
            side.ColumnCount = 1;
            side.RowCount = 5;
            side.BackColor = FluentPalette.Sidebar;
            side.Padding = new Padding(14, 16, 14, 12);
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 70f));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 118f));
            sidebar.Controls.Add(side);

            TableLayoutPanel brand = new TableLayoutPanel();
            brand.Dock = DockStyle.Fill;
            brand.BackColor = FluentPalette.Sidebar;
            brand.ColumnCount = 2;
            brand.RowCount = 2;
            brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46f));
            brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            brand.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            brand.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));

            PictureBox logo = new PictureBox();
            logo.Dock = DockStyle.Fill;
            logo.Margin = new Padding(0, 4, 8, 4);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = FluentPalette.Sidebar;
            try
            {
                using (Stream s = typeof(ChatForm).Assembly.GetManifestResourceStream("TIAgentAI.icon.png"))
                {
                    if (s != null) logo.Image = new Bitmap(s);
                }
            }
            catch { }
            brand.Controls.Add(logo, 0, 0);
            brand.SetRowSpan(logo, 2);

            Label brandTitle = new Label();
            brandTitle.Text = "TIAgent AI";
            brandTitle.Font = _titleFont;
            brandTitle.ForeColor = Color.White;
            brandTitle.BackColor = FluentPalette.Sidebar;
            brandTitle.AutoSize = true;
            brandTitle.Margin = new Padding(0, 2, 0, 0);
            brandTitle.UseMnemonic = false;
            brand.Controls.Add(brandTitle, 1, 0);

            Label brandSubtitle = new Label();
            brandSubtitle.Text = "Agente IA para TIA Portal";
            brandSubtitle.Font = _smallFont;
            brandSubtitle.ForeColor = FluentPalette.SidebarMuted;
            brandSubtitle.BackColor = FluentPalette.Sidebar;
            brandSubtitle.AutoSize = true;
            brandSubtitle.Margin = new Padding(0, 0, 0, 0);
            brandSubtitle.UseMnemonic = false;
            brand.Controls.Add(brandSubtitle, 1, 1);
            side.Controls.Add(brand, 0, 0);

            Label section = new Label();
            section.Text = "HERRAMIENTAS";
            section.Font = _captionFont;
            section.ForeColor = FluentPalette.SidebarMuted;
            section.BackColor = FluentPalette.Sidebar;
            section.AutoSize = true;
            section.Margin = new Padding(6, 10, 0, 0);
            section.UseMnemonic = false;
            side.Controls.Add(section, 0, 1);

            _newChatButton = MakeSidebarButton("Nuevo chat", "\uE710", true);
            _newChatButton.Dock = DockStyle.Fill;
            _newChatButton.Margin = new Padding(0, 4, 0, 6);
            _newChatButton.Click += async delegate { await ResetChatAsync(); };
            side.Controls.Add(_newChatButton, 0, 2);

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Fill;
            nav.FlowDirection = FlowDirection.TopDown;
            nav.WrapContents = false;
            nav.BackColor = FluentPalette.Sidebar;
            nav.Padding = new Padding(0);
            nav.AutoScroll = false;

            _auditButton = MakeSidebarButton("Auditoría", "\uE9D9", false);
            _auditButton.Click += async delegate { await AuditAsync(); };
            nav.Controls.Add(_auditButton);

            _documentButton = MakeSidebarButton("Documentar", "\uE8A5", false);
            _documentButton.Click += async delegate { await DocumentAsync(); };
            nav.Controls.Add(_documentButton);

            _templateButton = MakeSidebarButton("Plantillas", "\uE8F1", false);
            _templateButton.Click += async delegate { await OpenTemplatesAsync(); };
            nav.Controls.Add(_templateButton);

            _gitButton = MakeSidebarButton("Git", "\uE943", false);
            _gitButton.Click += async delegate { await OpenGitAsync(); };
            nav.Controls.Add(_gitButton);

            _auditLogButton = MakeSidebarButton("Registro", "\uE81C", false);
            _auditLogButton.Click += async delegate { await OpenAuditLogAsync(); };
            nav.Controls.Add(_auditLogButton);

            _rollbackButton = MakeSidebarButton("Deshacer último cambio", "\uE7A7", false);
            _rollbackButton.Click += async delegate { await RollbackLatestAsync(); };
            nav.Controls.Add(_rollbackButton);
            side.Controls.Add(nav, 0, 3);

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Fill;
            bottom.FlowDirection = FlowDirection.TopDown;
            bottom.WrapContents = false;
            bottom.BackColor = FluentPalette.Sidebar;
            bottom.Padding = new Padding(0);
            bottom.AutoScroll = false;

            _settingsButton = MakeSidebarButton("Configurar claves", "\uE713", false);
            _settingsButton.Click += async delegate { await OpenSettingsAsync(); };
            bottom.Controls.Add(_settingsButton);

            _moreButton = MakeSidebarButton("Más", "\uE712", false);
            _moreButton.Click += delegate { ShowMoreMenu(); };
            bottom.Controls.Add(_moreButton);

            Label version = new Label();
            version.Text = "v" + TiaBuildInfo.ProductVersion;
            version.Font = _smallFont;
            version.ForeColor = FluentPalette.SidebarMuted;
            version.BackColor = FluentPalette.Sidebar;
            version.AutoSize = true;
            version.Margin = new Padding(6, 5, 0, 0);
            version.UseMnemonic = false;
            bottom.Controls.Add(version);
            side.Controls.Add(bottom, 0, 4);
            BuildMoreMenu();

            // ---- Área principal ----
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.ColumnCount = 1;
            main.RowCount = 3;
            main.BackColor = _bg;
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 100f));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 104f));
            root.Controls.Add(main, 1, 0);

            // ---- Topbar ----
            TableLayoutPanel topbar = new TableLayoutPanel();
            topbar.Dock = DockStyle.Fill;
            topbar.ColumnCount = 1;
            topbar.RowCount = 2;
            topbar.BackColor = _panel;
            topbar.Padding = new Padding(0);
            topbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            topbar.RowStyles.Add(new RowStyle(SizeType.Absolute, 54f));
            topbar.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
            topbar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(FluentPalette.Border, 1f))
                    e.Graphics.DrawLine(pen, 0, topbar.Height - 1, topbar.Width, topbar.Height - 1);
            };
            main.Controls.Add(topbar, 0, 0);

            TableLayoutPanel selectors = new TableLayoutPanel();
            selectors.Dock = DockStyle.Fill;
            selectors.BackColor = _panel;
            selectors.ColumnCount = 3;
            selectors.RowCount = 2;
            selectors.Padding = new Padding(20, 8, 20, 0);
            selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66f));
            selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46f));
            selectors.RowStyles.Add(new RowStyle(SizeType.Absolute, 18f));
            selectors.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
            topbar.Controls.Add(selectors, 0, 0);

            Label providerLabel = new Label();
            providerLabel.Text = "Proveedor";
            providerLabel.Font = _smallFont;
            providerLabel.ForeColor = _muted;
            providerLabel.BackColor = _panel;
            providerLabel.AutoSize = true;
            providerLabel.Margin = new Padding(0, 0, 0, 0);
            providerLabel.UseMnemonic = false;
            selectors.Controls.Add(providerLabel, 0, 0);

            _providerCombo = new ComboBox();
            _providerCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _providerCombo.DisplayMember = "Label";
            _providerCombo.ValueMember = "Id";
            _providerCombo.Dock = DockStyle.Fill;
            _providerCombo.Margin = new Padding(0, 0, 16, 0);
            _providerCombo.BackColor = _inputBg;
            _providerCombo.ForeColor = _textColor;
            _providerCombo.FlatStyle = FlatStyle.Flat;
            _providerCombo.Font = _baseFont;
            _providerCombo.SelectedIndexChanged += ProviderCombo_SelectedIndexChanged;
            selectors.Controls.Add(_providerCombo, 0, 1);

            Label modelLabel = new Label();
            modelLabel.Text = "Modelo";
            modelLabel.Font = _smallFont;
            modelLabel.ForeColor = _muted;
            modelLabel.BackColor = _panel;
            modelLabel.AutoSize = true;
            modelLabel.Margin = new Padding(0, 0, 0, 0);
            modelLabel.UseMnemonic = false;
            selectors.Controls.Add(modelLabel, 1, 0);

            _modelCombo = new ComboBox();
            _modelCombo.DropDownStyle = ComboBoxStyle.DropDown;
            _modelCombo.Dock = DockStyle.Fill;
            _modelCombo.Margin = new Padding(0, 0, 12, 0);
            _modelCombo.BackColor = _inputBg;
            _modelCombo.ForeColor = _textColor;
            _modelCombo.FlatStyle = FlatStyle.Flat;
            _modelCombo.Font = _baseFont;
            selectors.Controls.Add(_modelCombo, 1, 1);

            _refreshButton = MakeIconButton("\uE72C");
            _refreshButton.Dock = DockStyle.Fill;
            _refreshButton.Margin = new Padding(4, 0, 0, 2);
            _refreshButton.Click += async delegate { await RefreshAsync(); };
            selectors.Controls.Add(_refreshButton, 2, 1);

            TableLayoutPanel stateRow = new TableLayoutPanel();
            stateRow.Dock = DockStyle.Fill;
            stateRow.BackColor = _panel;
            stateRow.ColumnCount = 3;
            stateRow.RowCount = 1;
            stateRow.Padding = new Padding(20, 4, 20, 6);
            stateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            stateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280f));
            stateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230f));
            topbar.Controls.Add(stateRow, 0, 1);

            _modeButton = new ModernButton();
            _modeButton.Dock = DockStyle.Left;
            _modeButton.Width = 250;
            _modeButton.Margin = new Padding(0, 2, 8, 2);
            _modeButton.Font = _smallFont;
            _modeButton.UseMnemonic = false;
            _modeButton.TextAlign = ContentAlignment.MiddleLeft;
            _modeButton.CornerRadius = 12;
            _modeButton.BorderWidth = 1;
            _modeButton.Click += delegate { ShowModeMenu(); };
            stateRow.Controls.Add(_modeButton, 0, 0);

            PillLabel tiaPill = new PillLabel();
            tiaPill.PillColor = FluentPalette.SurfaceMuted;
            tiaPill.Dock = DockStyle.Fill;
            tiaPill.Margin = new Padding(6, 3, 8, 3);
            tiaPill.Font = _smallFont;
            tiaPill.ForeColor = _muted;
            tiaPill.Text = "TIA: comprobando…";
            tiaPill.TextAlign = ContentAlignment.MiddleLeft;
            tiaPill.AutoEllipsis = true;
            _tiaLabel = tiaPill;
            stateRow.Controls.Add(_tiaLabel, 1, 0);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Fill;
            _statusLabel.AutoEllipsis = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = _muted;
            _statusLabel.BackColor = _panel;
            _statusLabel.Font = _smallFont;
            _statusLabel.Text = "Iniciando…";
            _statusLabel.Margin = new Padding(0);
            _statusLabel.UseMnemonic = false;
            stateRow.Controls.Add(_statusLabel, 2, 0);
            _toolTip = new ToolTip();
            _toolTip.SetToolTip(_tiaLabel, "TIA");
            BuildModeMenu();

            // ---- Tarjeta de conversación ----
            Panel chatWrap = new Panel();
            chatWrap.Dock = DockStyle.Fill;
            chatWrap.BackColor = _bg;
            chatWrap.Padding = new Padding(20, 12, 20, 8);
            main.Controls.Add(chatWrap, 0, 1);

            RoundedPanel chatCard = new RoundedPanel();
            chatCard.Dock = DockStyle.Fill;
            chatCard.FillColor = Color.White;
            chatCard.BorderColor = FluentPalette.Border;
            chatCard.BorderWidth = 1;
            chatCard.CornerRadius = 16;
            chatCard.Padding = new Padding(14, 10, 14, 10);
            chatWrap.Controls.Add(chatCard);

            _transcript = new RichTextBox();
            _transcript.Dock = DockStyle.Fill;
            _transcript.ReadOnly = true;
            _transcript.BorderStyle = BorderStyle.None;
            _transcript.BackColor = Color.White;
            _transcript.ForeColor = _textColor;
            _transcript.Font = _baseFont;
            _transcript.DetectUrls = false;
            _transcript.WordWrap = true;
            _transcript.HideSelection = false;
            _transcript.ScrollBars = RichTextBoxScrollBars.Vertical;
            _transcript.ShortcutsEnabled = true;
            _transcript.Margin = new Padding(0);
            chatCard.Controls.Add(_transcript);

            _welcomePanel = BuildWelcome();
            _welcomePanel.Visible = false;
            chatCard.Controls.Add(_welcomePanel);
            _welcomePanel.BringToFront();

            // ---- Compositor ----
            Panel composerWrap = new Panel();
            composerWrap.Dock = DockStyle.Fill;
            composerWrap.BackColor = _bg;
            composerWrap.Padding = new Padding(20, 6, 20, 18);
            main.Controls.Add(composerWrap, 0, 2);

            RoundedPanel composer = new RoundedPanel();
            composer.Dock = DockStyle.Fill;
            composer.FillColor = Color.White;
            composer.BorderColor = FluentPalette.Border;
            composer.BorderWidth = 1;
            composer.CornerRadius = 16;
            composer.Padding = new Padding(10, 8, 8, 8);
            composerWrap.Controls.Add(composer);

            TableLayoutPanel composerLayout = new TableLayoutPanel();
            composerLayout.Dock = DockStyle.Fill;
            composerLayout.BackColor = Color.White;
            composerLayout.ColumnCount = 3;
            composerLayout.RowCount = 1;
            composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44f));
            composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124f));
            composerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            composer.Controls.Add(composerLayout);

            Panel inputHost = new Panel();
            inputHost.Dock = DockStyle.Fill;
            inputHost.BackColor = Color.White;
            inputHost.Margin = new Padding(0);
            composerLayout.Controls.Add(inputHost, 0, 0);

            _input = new TextBox();
            _input.Dock = DockStyle.Fill;
            _input.Multiline = true;
            _input.AcceptsReturn = true;
            _input.ScrollBars = ScrollBars.Vertical;
            _input.BackColor = Color.White;
            _input.ForeColor = _textColor;
            _input.BorderStyle = BorderStyle.None;
            _input.Font = new Font(_baseFont.FontFamily, 10.5f);
            _input.Margin = new Padding(0);
            _input.KeyDown += Input_KeyDown;
            _input.TextChanged += delegate { UpdateInputPlaceholder(); };
            _input.Enter += delegate { UpdateInputPlaceholder(); };
            _input.Leave += delegate { UpdateInputPlaceholder(); };
            inputHost.Controls.Add(_input);

            _inputPlaceholder = new Label();
            _inputPlaceholder.Dock = DockStyle.Fill;
            _inputPlaceholder.BackColor = Color.White;
            _inputPlaceholder.ForeColor = _muted;
            _inputPlaceholder.Font = new Font(_baseFont.FontFamily, 10.5f);
            _inputPlaceholder.Text = "Escribe una instrucción…  (Enter envía · Shift+Enter nueva línea)";
            _inputPlaceholder.TextAlign = ContentAlignment.TopLeft;
            _inputPlaceholder.Padding = new Padding(3, 1, 0, 0);
            _inputPlaceholder.Cursor = Cursors.IBeam;
            _inputPlaceholder.Click += delegate { _input.Focus(); };
            inputHost.Controls.Add(_inputPlaceholder);
            _inputPlaceholder.BringToFront();

            _voiceButton = MakeIconButton("\uE720");
            _voiceButton.Dock = DockStyle.Fill;
            _voiceButton.Margin = new Padding(8, 0, 0, 0);
            _voiceButton.GlyphSize = 12f;
            _voiceButton.Click += delegate { ToggleVoice(); };
            composerLayout.Controls.Add(_voiceButton, 1, 0);
            _voiceAvailable = VoiceInput.PreferredCultureName(UiText.IsEnglish).Length > 0;

            _sendButton = MakeSendButton("Enviar", "\uE724");
            _sendButton.Dock = DockStyle.Fill;
            _sendButton.Margin = new Padding(10, 0, 0, 0);
            _sendButton.Click += async delegate { await SendAsync(); };
            composerLayout.Controls.Add(_sendButton, 2, 0);

            root.ResumeLayout(false);
            root.PerformLayout();
            UpdateInputPlaceholder();
            UpdateVoiceUi();
            UpdateModeUi();
        }

        private ModernButton MakeSidebarButton(string text, string glyph, bool primary)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Glyph = glyph;
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Width = 228;
            b.Height = 40;
            b.Margin = new Padding(0, 3, 0, 3);
            b.Font = primary ? _boldFont : _baseFont;
            b.CornerRadius = 9;
            b.BorderWidth = 0;
            b.UseMnemonic = false;
            if (primary)
            {
                b.FillColor = FluentPalette.Accent;
                b.HoverColor = FluentPalette.AccentHover;
                b.PressedColor = FluentPalette.AccentPressed;
                b.ForeColor = Color.White;
                b.GlyphColor = Color.White;
                b.DisabledFillColor = Color.FromArgb(30, 58, 138);
                b.DisabledTextColor = Color.FromArgb(191, 219, 254);
            }
            else
            {
                b.FillColor = FluentPalette.Sidebar;
                b.HoverColor = FluentPalette.SidebarHover;
                b.PressedColor = FluentPalette.SidebarPressed;
                b.ForeColor = FluentPalette.SidebarText;
                b.GlyphColor = FluentPalette.SidebarMuted;
                b.DisabledFillColor = FluentPalette.Sidebar;
                b.DisabledTextColor = Color.FromArgb(100, 116, 139);
            }
            return b;
        }

        private ModernButton MakeIconButton(string glyph)
        {
            ModernButton b = new ModernButton();
            b.Glyph = glyph;
            b.Text = "";
            b.Font = _baseFont;
            b.CornerRadius = 9;
            b.BorderWidth = 1;
            b.BorderColor = FluentPalette.Border;
            b.FillColor = Color.White;
            b.HoverColor = FluentPalette.SurfaceMuted;
            b.PressedColor = Color.FromArgb(226, 232, 240);
            b.GlyphColor = FluentPalette.Muted;
            b.ForeColor = FluentPalette.Text;
            b.UseMnemonic = false;
            return b;
        }

        private ModernButton MakeSendButton(string text, string glyph)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Glyph = glyph;
            b.Font = _boldFont;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.CornerRadius = 11;
            b.BorderWidth = 0;
            b.FillColor = FluentPalette.Accent;
            b.HoverColor = FluentPalette.AccentHover;
            b.PressedColor = FluentPalette.AccentPressed;
            b.ForeColor = Color.White;
            b.GlyphColor = Color.White;
            b.DisabledFillColor = Color.FromArgb(147, 197, 253);
            b.DisabledTextColor = Color.White;
            b.UseMnemonic = false;
            return b;
        }

        private void UpdateInputPlaceholder()
        {
            if (_inputPlaceholder == null || _input == null) return;
            bool show = _input.TextLength == 0 && !_input.Focused && _input.Enabled;
            if (_inputPlaceholder.Visible != show) _inputPlaceholder.Visible = show;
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
                string mode = JsonUtil.Str(payload, "mode", "");
                if (mode.Length == 0) mode = JsonUtil.Bool(payload, "allowWrite", false) ? "confirm" : "read";
                _accessMode = NormalizeAccessMode(mode);
                UpdateModeUi();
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
            _tiaConnected = JsonUtil.Bool(tia, "connected", false);
            _tiaRunning = JsonUtil.Bool(tia, "running", false);
            _tiaProject = JsonUtil.Str(tia, "project", "");
            _tiaReason = JsonUtil.Str(tia, "reason", "");
            _tiaStateKnown = true;
            RefreshTiaLabel();
        }

        private void RefreshTiaLabel()
        {
            if (_tiaLabel == null) return;
            string full;
            if (!_tiaStateKnown)
            {
                _tiaLabel.Text = UiText.T("TIA: comprobando…");
                _tiaLabel.ForeColor = _muted;
                full = "TIA";
            }
            else if (_tiaConnected)
            {
                full = UiText.T("\u25cf TIA conectado") + (_tiaProject.Length > 0 ? " · " + _tiaProject : " · " + UiText.T("sin proyecto"));
                _tiaLabel.Text = full;
                _tiaLabel.ForeColor = _okColor;
            }
            else
            {
                _tiaLabel.Text = "\u25cf " + (_tiaRunning ? UiText.T("TIA no accesible") : UiText.T("TIA no abierto"));
                _tiaLabel.ForeColor = _errColor;
                full = _tiaReason.Length > 0 ? UiText.T(_tiaReason) : "";
            }
            if (_toolTip != null) _toolTip.SetToolTip(_tiaLabel, full);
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
            if (_modeButton != null) _modeButton.Enabled = enabled;
            if (_refreshButton != null) _refreshButton.Enabled = !_busy;
            if (_rollbackButton != null) _rollbackButton.Enabled = enabled && IsWriteMode;
            if (_auditButton != null) _auditButton.Enabled = enabled;
            if (_documentButton != null) _documentButton.Enabled = enabled;
            if (_templateButton != null) _templateButton.Enabled = enabled && IsWriteMode;
            if (_gitButton != null) _gitButton.Enabled = enabled && _tiaConnected;
            if (_auditLogButton != null) _auditLogButton.Enabled = enabled;
            if (_moreButton != null) _moreButton.Enabled = enabled;
            if (_voiceButton != null) _voiceButton.Enabled = enabled;
        }

        private void SetStatus(string text)
        {
            text = UiText.T(text);
            if (_statusLabel != null && !_closing) _statusLabel.Text = text ?? "";
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            if (busy) StopVoice();
            UpdateUiState();
            UpdateInputPlaceholder();
        }

        private bool IsWriteMode
        {
            get { return _accessMode == "confirm" || _accessMode == "full"; }
        }

        private static string NormalizeAccessMode(string mode)
        {
            mode = (mode ?? "").Trim().ToLowerInvariant();
            if (mode == "full") return "full";
            if (mode == "confirm" || mode == "write") return "confirm";
            return "read";
        }

        private static string ModeLabel(string mode)
        {
            if (mode == "full") return UiText.T("Acceso completo");
            if (mode == "confirm") return UiText.T("Permiso con confirmación");
            return UiText.T("Solo lectura");
        }

        private static string ModeStatusText(string mode)
        {
            if (mode == "full") return UiText.T("Acceso completo: sin confirmaciones");
            if (mode == "confirm") return UiText.T("Permiso con confirmación");
            return UiText.T("Solo lectura");
        }

        private static string ModeTooltip(string mode)
        {
            if (mode == "full") return UiText.T("Acceso completo: aplica cambios sin preguntar; cada cambio crea un checkpoint para deshacerlo.");
            if (mode == "confirm") return UiText.T("Permiso con confirmación: pide confirmación antes de cada cambio.");
            return UiText.T("Solo lectura: el agente no modificará el proyecto.");
        }

        private void BuildModeMenu()
        {
            _modeMenu = new ContextMenuStrip();
            _modeMenu.Font = _baseFont;
            _modeMenu.BackColor = FluentPalette.Surface;
            _modeMenu.ForeColor = FluentPalette.Text;
            _modeMenu.ShowImageMargin = false;
            _modeMenu.ShowCheckMargin = true;
            _modeMenu.ShowItemToolTips = true;
            _modeMenu.Renderer = new ToolStripProfessionalRenderer(new FluentMenuColorTable());

            _modeReadItem = new ToolStripMenuItem();
            _modeReadItem.Click += async delegate { await ChangeModeAsync("read"); };
            _modeConfirmItem = new ToolStripMenuItem();
            _modeConfirmItem.Click += async delegate { await ChangeModeAsync("confirm"); };
            _modeFullItem = new ToolStripMenuItem();
            _modeFullItem.Click += async delegate { await ChangeModeAsync("full"); };

            _modeMenu.Items.Add(_modeReadItem);
            _modeMenu.Items.Add(_modeConfirmItem);
            _modeMenu.Items.Add(_modeFullItem);
        }

        private void ShowModeMenu()
        {
            if (_modeMenu == null || _modeButton == null) return;
            UpdateModeUi();
            _modeMenu.Show(_modeButton, new Point(0, _modeButton.Height));
        }

        private void UpdateModeUi()
        {
            if (_modeButton == null) return;
            string label = ModeLabel(_accessMode);
            _modeButton.Text = label + "  \u25BE";
            _modeButton.AccessibleName = UiText.T("Modo de acceso: ") + label;

            if (_accessMode == "full")
            {
                _modeButton.FillColor = Color.FromArgb(255, 247, 237);
                _modeButton.HoverColor = Color.FromArgb(254, 243, 199);
                _modeButton.PressedColor = Color.FromArgb(253, 230, 138);
                _modeButton.BorderColor = Color.FromArgb(253, 186, 116);
                _modeButton.ForeColor = Color.FromArgb(154, 52, 18);
            }
            else if (_accessMode == "confirm")
            {
                _modeButton.FillColor = FluentPalette.AccentSoft;
                _modeButton.HoverColor = Color.FromArgb(219, 234, 254);
                _modeButton.PressedColor = Color.FromArgb(191, 219, 254);
                _modeButton.BorderColor = Color.FromArgb(191, 219, 254);
                _modeButton.ForeColor = _accent;
            }
            else
            {
                _modeButton.FillColor = FluentPalette.SurfaceMuted;
                _modeButton.HoverColor = Color.FromArgb(226, 232, 240);
                _modeButton.PressedColor = Color.FromArgb(203, 213, 225);
                _modeButton.BorderColor = FluentPalette.Border;
                _modeButton.ForeColor = _muted;
            }
            _modeButton.Invalidate();

            if (_modeMenu != null)
            {
                _modeReadItem.Text = ModeLabel("read");
                _modeConfirmItem.Text = ModeLabel("confirm");
                _modeFullItem.Text = ModeLabel("full");
                _modeReadItem.ToolTipText = UiText.T("No modifica el proyecto.");
                _modeConfirmItem.ToolTipText = UiText.T("Pide confirmación antes de cada cambio.");
                _modeFullItem.ToolTipText = UiText.T("Aplica cambios sin preguntar; cada cambio crea un checkpoint para deshacerlo.");
                _modeReadItem.Checked = _accessMode == "read";
                _modeConfirmItem.Checked = _accessMode == "confirm";
                _modeFullItem.Checked = _accessMode == "full";
            }
            if (_toolTip != null) _toolTip.SetToolTip(_modeButton, ModeTooltip(_accessMode));
        }

        private async Task ChangeModeAsync(string mode)
        {
            mode = NormalizeAccessMode(mode);
            if (_busy || !_uiReady) return;
            if (mode == _accessMode)
            {
                UpdateModeUi();
                return;
            }
            string previous = _accessMode;
            _accessMode = mode;
            UpdateModeUi();
            UpdateUiState();
            try
            {
                Dictionary<string, object> res = await _gateway.PostModeAsync(mode);
                string reported = JsonUtil.Str(res, "mode", "");
                if (reported.Length == 0) reported = JsonUtil.Bool(res, "allowWrite", mode != "read") ? "confirm" : "read";
                _accessMode = NormalizeAccessMode(reported);
                UpdateModeUi();
                UpdateUiState();
                SetStatus(ModeStatusText(_accessMode));
            }
            catch (Exception ex)
            {
                _accessMode = previous;
                UpdateModeUi();
                UpdateUiState();
                MessageBox.Show(this, "No se pudo cambiar el modo: " + ex.Message, "TIAgent AI",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ToggleVoice()
        {
            if (_closing || _busy || !_uiReady) return;
            if (_voiceListening)
            {
                StopVoice();
                return;
            }
            if (!_voiceAvailable || _voiceInput == null)
            {
                SetStatus("Dictado no disponible.");
                MessageBox.Show(this,
                    "Dictado no disponible: instala un paquete de voz de Windows (Configuración > Hora e idioma > Voz).",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                _voiceInput.Start(UiText.IsEnglish);
                _voiceListening = true;
                UpdateVoiceUi();
                SetStatus("Escuchando…");
                if (_input != null) _input.Focus();
            }
            catch (Exception ex)
            {
                _voiceListening = false;
                UpdateVoiceUi();
                AddInLog.Write("Voice start failed: " + ex);
                SetStatus("No se pudo iniciar el dictado.");
                MessageBox.Show(this,
                    "No se pudo iniciar el dictado. Comprueba que Windows tenga un micrófono y un paquete de voz instalado (Configuración > Hora e idioma > Voz).",
                    "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void StopVoice()
        {
            bool was = _voiceListening;
            _voiceListening = false;
            try { if (_voiceInput != null) _voiceInput.Stop(); } catch { }
            UpdateVoiceUi();
            if (was && !_closing)
            {
                if (!_busy) SetStatus("Listo.");
                if (_input != null && _input.Enabled) _input.Focus();
            }
        }

        private void UpdateVoiceUi()
        {
            if (_voiceButton == null) return;
            if (_voiceListening)
            {
                _voiceButton.Glyph = "\uE71A";
                _voiceButton.FillColor = _accent;
                _voiceButton.HoverColor = FluentPalette.AccentHover;
                _voiceButton.PressedColor = FluentPalette.AccentPressed;
                _voiceButton.BorderColor = _accent;
                _voiceButton.GlyphColor = Color.White;
                _voiceButton.ForeColor = Color.White;
                _voiceButton.AccessibleName = UiText.T("Detener dictado");
            }
            else
            {
                _voiceButton.Glyph = "\uE720";
                _voiceButton.FillColor = Color.White;
                _voiceButton.HoverColor = FluentPalette.SurfaceMuted;
                _voiceButton.PressedColor = Color.FromArgb(226, 232, 240);
                _voiceButton.BorderColor = FluentPalette.Border;
                _voiceButton.GlyphColor = FluentPalette.Muted;
                _voiceButton.ForeColor = FluentPalette.Text;
                _voiceButton.AccessibleName = UiText.T("Dictar por voz");
            }
            _voiceButton.Invalidate();
            UpdateVoiceTooltip();
        }

        private void UpdateVoiceTooltip()
        {
            if (_toolTip == null || _voiceButton == null) return;
            string label;
            if (!_voiceAvailable)
            {
                label = UiText.T("Dictado no disponible: instala un paquete de voz de Windows.");
            }
            else if (_voiceListening)
            {
                label = UiText.T("Detener dictado");
            }
            else
            {
                label = UiText.T("Dictar por voz");
                string culture = VoiceInput.PreferredCultureName(UiText.IsEnglish);
                if (culture.Length > 0) label += " (" + culture + ")";
            }
            _toolTip.SetToolTip(_voiceButton, label);
        }

        private void OnVoicePhrase(string text)
        {
            if (_closing || string.IsNullOrEmpty(text)) return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate { AppendVoiceText(text); }));
            }
            catch { }
        }

        private void OnVoiceStopped()
        {
            if (_closing) return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate { if (_voiceListening) StopVoice(); }));
            }
            catch { }
        }

        private void OnVoiceFailed(string detail)
        {
            if (_closing) return;
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate
                    {
                        if (_closing) return;
                        if (_voiceListening) StopVoice();
                        AddInLog.Write("Voice stopped: " + (detail ?? ""));
                        SetStatus("El dictado se detuvo.");
                        MessageBox.Show(this,
                            "El dictado se detuvo por un problema con el micrófono. Comprueba que esté conectado y disponible.",
                            "TIAgent AI", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
            }
            catch { }
        }

        private void AppendVoiceText(string text)
        {
            if (_closing || _busy || !_voiceListening || _input == null) return;
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            string existing = _input.Text ?? "";
            if (existing.Length > 0 && !char.IsWhiteSpace(existing[existing.Length - 1])) existing += " ";
            _input.Text = existing + text;
            _input.SelectionStart = _input.Text.Length;
            _input.SelectionLength = 0;
            UpdateInputPlaceholder();
            if (_input.Enabled) _input.Focus();
        }

        private async void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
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
                string id = JsonUtil.Str(ev, "id", "");
                string name = JsonUtil.Str(ev, "name", "herramienta");
                string argsJson = "";
                try { if (ev.ContainsKey("args")) argsJson = JsonUtil.ToJson(ev["args"]); } catch { }
                AppendToolCall(id, name, argsJson);
                SetStatus(ToolActivity.Call(name, argsJson, UiText.IsEnglish));
            }
            else if (type == "tool_result")
            {
                string id = JsonUtil.Str(ev, "id", "");
                bool ok = JsonUtil.Bool(ev, "ok", false);
                AppendToolResult(id, JsonUtil.Str(ev, "name", "herramienta"), JsonUtil.Str(ev, "summary", ""), ok);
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
                if (_showToolDetails) AppendReport(title, text, true);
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

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int preference = 2;
                DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
            }
            catch { }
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
            _assistantSegmentMarkdown.Append(_pendingAssistantText.ToString());
            _pendingAssistantText.Length = 0;
            RenderAssistantSegment(follow);
        }

        private void RenderAssistantSegment(bool follow)
        {
            if (_markdownRenderer == null || _transcript == null || _transcript.IsDisposed || _closing) return;
            if (_assistantSegmentMarkdown.Length == 0) return;
            try
            {
                if (_assistantSegmentStart < 0 || _assistantSegmentStart > _transcript.TextLength)
                    _assistantSegmentStart = _transcript.TextLength;
                _transcript.SuspendLayout();
                try
                {
                    if (_assistantSegmentLength > 0 && _assistantSegmentStart + _assistantSegmentLength <= _transcript.TextLength)
                    {
                        bool wasReadOnly = _transcript.ReadOnly;
                        _transcript.ReadOnly = false;
                        _transcript.Select(_assistantSegmentStart, _assistantSegmentLength);
                        _transcript.SelectedText = "";
                        _transcript.ReadOnly = wasReadOnly;
                    }
                    _transcript.Select(_transcript.TextLength, 0);
                    _markdownRenderer.Render(_transcript, _assistantSegmentMarkdown.ToString());
                    _assistantSegmentLength = _transcript.TextLength - _assistantSegmentStart;
                    _lastWasNewline = _transcript.TextLength == 0 || _transcript.Text[_transcript.TextLength - 1] == '\n';
                    _transcript.Select(_transcript.TextLength, 0);
                    _transcript.SelectionFont = _baseFont;
                    _transcript.SelectionColor = _textColor;
                    if (follow) ScrollTranscriptToEnd();
                }
                finally
                {
                    _transcript.ResumeLayout(false);
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        private void FinishAssistantSegment()
        {
            FlushAssistantText();
            _assistantSegmentMarkdown.Length = 0;
            _assistantSegmentStart = -1;
            _assistantSegmentLength = 0;
        }

        private void AppendWelcome()
        {
            if (_welcomePanel != null)
            {
                _welcomePanel.Visible = true;
                _welcomePanel.BringToFront();
            }
            _lastWasNewline = true;
        }

        private Panel BuildWelcome()
        {
            Panel welcome = new Panel();
            welcome.Dock = DockStyle.Fill;
            welcome.BackColor = Color.White;

            TableLayoutPanel center = new TableLayoutPanel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Color.White;
            center.ColumnCount = 3;
            center.RowCount = 3;
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            center.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            TableLayoutPanel content = new TableLayoutPanel();
            content.AutoSize = true;
            content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            content.BackColor = Color.White;
            content.ColumnCount = 1;
            content.RowCount = 4;
            content.Anchor = AnchorStyles.None;
            content.Margin = new Padding(0);
            content.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            PictureBox logo = new PictureBox();
            logo.Size = new Size(64, 64);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Color.White;
            logo.Anchor = AnchorStyles.None;
            logo.Margin = new Padding(0, 0, 0, 12);
            try
            {
                using (Stream s = typeof(ChatForm).Assembly.GetManifestResourceStream("TIAgentAI.icon.png"))
                {
                    if (s != null) logo.Image = new Bitmap(s);
                }
            }
            catch { }
            content.Controls.Add(logo, 0, 0);

            Label title = new Label();
            title.Text = "¿En qué puedo ayudarte?";
            title.Font = _welcomeFont;
            title.ForeColor = _textColor;
            title.BackColor = Color.White;
            title.AutoSize = true;
            title.Anchor = AnchorStyles.None;
            title.Margin = new Padding(0, 0, 0, 4);
            title.UseMnemonic = false;
            content.Controls.Add(title, 0, 1);

            Label subtitle = new Label();
            subtitle.Text = "Pregúntame por el proyecto abierto de TIA Portal.";
            subtitle.Font = _baseFont;
            subtitle.ForeColor = _muted;
            subtitle.BackColor = Color.White;
            subtitle.AutoSize = true;
            subtitle.Anchor = AnchorStyles.None;
            subtitle.Margin = new Padding(0, 0, 0, 18);
            subtitle.UseMnemonic = false;
            content.Controls.Add(subtitle, 0, 2);

            FlowLayoutPanel suggestions = new FlowLayoutPanel();
            suggestions.AutoSize = true;
            suggestions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            suggestions.WrapContents = false;
            suggestions.FlowDirection = FlowDirection.LeftToRight;
            suggestions.BackColor = Color.White;
            suggestions.Anchor = AnchorStyles.None;
            suggestions.Margin = new Padding(0);
            suggestions.Controls.Add(MakeSuggestion("Resumir proyecto", "\uE8BD", "Resume el proyecto abierto: estructura, bloques principales y riesgos."));
            suggestions.Controls.Add(MakeSuggestion("Auditar", "\uE9D9", "Audita el proyecto abierto y dime los riesgos principales."));
            suggestions.Controls.Add(MakeSuggestion("Documentar", "\uE8A5", "Documenta el proyecto abierto: estructura, bloques, tags y alarmas."));
            content.Controls.Add(suggestions, 0, 3);

            center.Controls.Add(content, 1, 1);
            welcome.Controls.Add(center);
            return welcome;
        }

        private ModernButton MakeSuggestion(string text, string glyph, string prompt)
        {
            Size textSize = TextRenderer.MeasureText(text, _smallFont);
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Glyph = glyph;
            b.Font = _smallFont;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.Height = 38;
            b.Width = Math.Max(132, textSize.Width + 80);
            b.Margin = new Padding(0, 0, 8, 0);
            b.CornerRadius = 19;
            b.BorderWidth = 0;
            b.FillColor = FluentPalette.AccentSoft;
            b.HoverColor = Color.FromArgb(219, 234, 254);
            b.PressedColor = Color.FromArgb(191, 219, 254);
            b.ForeColor = FluentPalette.Accent;
            b.GlyphColor = FluentPalette.Accent;
            b.UseMnemonic = false;
            b.Click += delegate
            {
                if (_input == null) return;
                _input.Text = UiText.T(prompt);
                _input.SelectionStart = _input.Text.Length;
                _input.Focus();
            };
            return b;
        }

        private void HideWelcome()
        {
            if (_welcomePanel != null && _welcomePanel.Visible) _welcomePanel.Visible = false;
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
            HideWelcome();
            FinishAssistantSegment();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich(UiText.T("Tú") + "\n", _roleColor, _boldFont);
            AppendRich(text + "\n", _textColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendAssistantDelta(string delta)
        {
            HideWelcome();
            if (string.IsNullOrEmpty(delta)) return;
            if (_assistantNeedsGap)
            {
                _assistantNeedsGap = false;
                if (_assistantStarted) EnsureBlankLine();
            }
            if (!_assistantStarted)
            {
                FinishAssistantSegment();
                bool follow = IsTranscriptAtBottom();
                EnsureBlankLine();
                AppendRich("TIAgent AI\n", _roleColor, _boldFont);
                _assistantStarted = true;
                if (follow) ScrollTranscriptToEnd();
            }
            _pendingAssistantText.Append(delta);
            if (_textFlushTimer != null && !_textFlushTimer.Enabled) _textFlushTimer.Start();
        }

        private void AppendToolCall(string id, string name, string argsJson)
        {
            if (_closing) return;
            HideWelcome();
            FinishAssistantSegment();
            _assistantNeedsGap = false;
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            int start = _transcript.TextLength;
            _lastToolLineStart = -1;
            _lastToolLineLength = 0;
            _lastToolCallId = id ?? "";
            _lastToolCallName = name ?? "";
            _lastToolCallArgs = argsJson ?? "";
            if (_showToolDetails)
            {
                string a = argsJson ?? "";
                if (a.Length > 700) a = a.Substring(0, 700) + "…";
                AppendRich("▸ " + name + (a.Length > 0 ? " " + a : "") + "\n", _muted, _monoFont);
                _lastToolCallId = "";
                _lastToolCallName = "";
                _lastToolCallArgs = "";
            }
            else
            {
                AppendRich("▸ " + ToolActivity.Call(name, argsJson, UiText.IsEnglish) + "\n", _muted, _smallFont);
                _lastToolLineStart = start;
                _lastToolLineLength = _transcript.TextLength - start;
            }
            if (follow) ScrollTranscriptToEnd();
        }

        private void AppendToolResult(string id, string name, string summary, bool ok)
        {
            if (_closing) return;
            HideWelcome();
            FinishAssistantSegment();
            bool follow = IsTranscriptAtBottom();
            bool detail = _showToolDetails;
            string args = _lastToolCallArgs ?? "";
            string line;
            if (detail)
            {
                string s = summary ?? "";
                if (s.Length > 700) s = s.Substring(0, 700) + "…";
                EnsureBlankLine();
                AppendRich((ok ? "✓ " : "✗ ") + name + (s.Length > 0 ? ": " + s : "") + "\n", ok ? _okColor : _errColor, _monoFont);
            }
            else
            {
                line = (ok ? "✓ " : "✗ ") + (ok
                    ? ToolActivity.Done(name, args, UiText.IsEnglish)
                    : ToolActivity.Failed(name, args, UiText.IsEnglish)) + "\n";
                bool sameTool = _lastToolLineStart >= 0 && _lastToolLineLength > 0 &&
                    (id.Length == 0 || _lastToolCallId.Length == 0 || id == _lastToolCallId) &&
                    string.Equals(name, _lastToolCallName, StringComparison.Ordinal);
                if (sameTool && TryReplaceTail(_lastToolLineStart, _lastToolLineLength, line, ok ? _okColor : _errColor, _smallFont)) { }
                else
                {
                    EnsureBlankLine();
                    AppendRich(line, ok ? _okColor : _errColor, _smallFont);
                }
            }
            _lastToolLineStart = -1;
            _lastToolLineLength = 0;
            _lastToolCallId = "";
            _lastToolCallName = "";
            _lastToolCallArgs = "";
            _assistantNeedsGap = true;
            if (follow) ScrollTranscriptToEnd();
        }

        private bool TryReplaceTail(int start, int length, string text, Color color, Font font)
        {
            if (_transcript == null || _transcript.IsDisposed) return false;
            if (start < 0 || length <= 0 || start + length > _transcript.TextLength) return false;
            if (start + length != _transcript.TextLength) return false;
            bool readOnly = _transcript.ReadOnly;
            try
            {
                _transcript.ReadOnly = false;
                _transcript.Select(start, length);
                _transcript.SelectedText = "";
                _transcript.ReadOnly = readOnly;
                AppendRich(text, color, font);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { if (!_transcript.IsDisposed) _transcript.ReadOnly = readOnly; } catch { }
            }
        }

        private void AppendError(string message)
        {
            HideWelcome();
            if (_closing) return;
            FinishAssistantSegment();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich("Error: " + message + "\n", _errColor, _baseFont);
            if (follow) ScrollTranscriptToEnd();
            AddInLog.Write("Error mostrado: " + message);
        }

        private void AppendReport(string title, string text, bool ok)
        {
            HideWelcome();
            if (_closing) return;
            FinishAssistantSegment();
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
                HideWelcome();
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
            HideWelcome();
            FinishAssistantSegment();
            bool follow = IsTranscriptAtBottom();
            EnsureBlankLine();
            AppendRich("TIAgent AI\n", _roleColor, _boldFont);
            _assistantSegmentStart = _transcript.TextLength;
            _assistantSegmentLength = 0;
            _assistantSegmentMarkdown.Length = 0;
            _assistantSegmentMarkdown.Append((content ?? "").TrimEnd());
            RenderAssistantSegment(follow);
            FinishAssistantSegment();
            if (follow) ScrollTranscriptToEnd();
        }

        private void ToggleLanguage()
        {
            if (_voiceListening) StopVoice();
            bool toEnglish = !UiText.IsEnglish;
            UiText.SetEnglish(toEnglish);
            UiText.Apply(this, toEnglish);
            if (_moreMenu != null) UiText.ApplyMenu(_moreMenu.Items, toEnglish);
            RefreshTiaLabel();
            _voiceAvailable = VoiceInput.PreferredCultureName(toEnglish).Length > 0;
            UpdateVoiceUi();
            UpdateModeUi();
            UpdateUiState();
            SetStatus("Idioma cambiado.");
        }

        private void BuildMoreMenu()
        {
            _moreMenu = new ContextMenuStrip();
            _moreMenu.Font = _baseFont;
            _moreMenu.BackColor = FluentPalette.Surface;
            _moreMenu.ForeColor = FluentPalette.Text;
            _moreMenu.ShowImageMargin = false;
            _moreMenu.ShowCheckMargin = true;
            _moreMenu.Renderer = new ToolStripProfessionalRenderer(new FluentMenuColorTable());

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

            ToolStripMenuItem details = new ToolStripMenuItem("Mostrar detalles técnicos");
            details.CheckOnClick = true;
            details.Checked = _showToolDetails;
            details.Click += delegate
            {
                _showToolDetails = details.Checked;
                SetStatus(_showToolDetails ? "Detalles técnicos activados." : "Detalles técnicos desactivados.");
            };
            _moreMenu.Items.Add(details);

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
                "Enter: enviar\nShift+Enter: nueva línea\nCtrl+Enter: enviar\nCtrl+N: nuevo chat\nCtrl+E: exportar conversación\nCtrl+F: buscar\nF3: siguiente resultado\nCtrl+L: ir al cuadro de texto",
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
            if (!IsWriteMode)
            {
                MessageBox.Show(this, "Selecciona «Permiso con confirmación» o «Acceso completo» para poder deshacer un cambio.",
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
            if (!IsWriteMode)
            {
                MessageBox.Show(this, "Selecciona «Permiso con confirmación» o «Acceso completo» para aplicar plantillas.",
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
            StopVoice();
            try
            {
                await _gateway.PostResetAsync();
                if (_textFlushTimer != null) _textFlushTimer.Stop();
                _pendingAssistantText.Length = 0;
                _transcript.Clear();
                _lastWasNewline = false;
                _assistantStarted = false;
                _assistantSegmentMarkdown.Length = 0;
                _assistantSegmentStart = -1;
                _assistantSegmentLength = 0;
                _lastToolLineStart = -1;
                _lastToolLineLength = 0;
                _lastToolCallId = "";
                _lastToolCallName = "";
                _lastToolCallArgs = "";
                _assistantNeedsGap = false;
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
            _voiceListening = false;
            try { if (_voiceInput != null) _voiceInput.Dispose(); } catch { }
            try { if (_textFlushTimer != null) _textFlushTimer.Stop(); } catch { }
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_chatResponse != null) _chatResponse.Dispose(); } catch { }
        }
    }
}
