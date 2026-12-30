using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WhatsApp4BusinessLite
{
    public sealed class MainForm : Form
    {
        private const string WhatsAppUrl = "https://web.whatsapp.com";
        private const string ChromeUserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        private const string LowRamBrowserArgs =
            "--disable-extensions --disable-sync --disable-translate --disable-background-networking " +
            "--disable-component-update --disable-default-apps --no-first-run --no-default-browser-check " +
            "--disable-gpu-shader-disk-cache --renderer-process-limit=2 " +
            "--disable-features=Translate,OptimizationHints,MediaRouter,CalculateNativeWinOcclusion";

        private static readonly Color BgDark = Color.FromArgb(11, 20, 26);
        private static readonly Color BarDark = Color.FromArgb(17, 27, 33);
        private static readonly Color HeaderDark = Color.FromArgb(24, 34, 41);
        private static readonly Color BtnDark = Color.FromArgb(32, 44, 51);
        private static readonly Color BorderColor = Color.FromArgb(42, 57, 66);
        private static readonly Color Emerald = Color.FromArgb(0, 168, 132);
        private static readonly Color TextLight = Color.FromArgb(233, 237, 239);
        private static readonly Color TextMuted = Color.FromArgb(174, 186, 193);
        private static readonly Color DangerRed = Color.FromArgb(185, 45, 55);

        private sealed class SlotContext
        {
            public int Index;
            public Panel Container;
            public Panel WebHost;
            public Label SleepOverlay;
            public Label StatusDot;
            public TextBox NameBox;
            public Label UnreadBadge;
            public Button TopTabBtn;
            public Button SleepBtn;
            public Button MuteBtn;
            public Button FocusBtn;
            public WebView2 WebView;
            public CoreWebView2Environment Environment;
            public bool IsSleeping;
            public bool IsMuted;
            public bool IsInitializing;
        }

        private readonly SlotContext[] _slots = new SlotContext[4];
        private readonly Dictionary<string, string> _settings = new Dictionary<string, string>();
        private string _settingsPath;

        private TableLayoutPanel _grid;
        private Button _btnGridMode;
        private ComboBox _zoomCombo;
        private double _gridZoom = 0.75;
        private int _focusedSlot = 0; // 0 = 2x2 grid, 1..4 = single slot maximized

        public MainForm()
        {
            _settingsPath = Path.Combine(Program.BaseAppDataDir, "settings.ini");
            LoadSettings();

            Text = "WhatsApp 4 Business Lite — نسخة خفيفة وسريعة (4 شاشات واتساب بيزنس)";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(920, 600);
            BackColor = BgDark;
            ForeColor = TextLight;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false;

            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) Icon = exeIcon;
            }
            catch { }

            BuildUI();
            Shown += OnFormShown;
        }

        private void LoadSettings()
        {
            if (!File.Exists(_settingsPath)) return;
            try
            {
                foreach (string line in File.ReadAllLines(_settingsPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        _settings[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
                if (_settings.TryGetValue("zoom", out string zStr) &&
                    double.TryParse(zStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double z))
                {
                    if (z >= 0.5 && z <= 1.25) _gridZoom = z;
                }
            }
            catch { }
        }

        private void SaveSetting(string key, string value)
        {
            _settings[key] = value;
            try
            {
                var lines = new List<string>();
                foreach (var kv in _settings) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(_settingsPath, lines.ToArray());
            }
            catch { }
        }

        private void BuildUI()
        {
            // Top bar
            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = BarDark,
                Padding = new Padding(10, 5, 10, 5)
            };

            var flowRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var badgeLite = new Label
            {
                Text = "4×WA LITE ⚡",
                AutoSize = true,
                BackColor = Emerald,
                ForeColor = BgDark,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Padding = new Padding(6, 4, 6, 4),
                Margin = new Padding(0, 2, 6, 0)
            };

            _btnGridMode = CreateFlatButton("شبكة الـ 4 معاً (2×2)", true);
            _btnGridMode.Click += (s, e) => SetLayoutMode(0);

            flowRight.Controls.Add(badgeLite);
            flowRight.Controls.Add(_btnGridMode);

            for (int i = 0; i < 4; i++)
            {
                int slotNum = i + 1;
                string savedName = _settings.ContainsKey("name_" + slotNum)
                    ? _settings["name_" + slotNum]
                    : "واتساب " + slotNum;

                var tabBtn = CreateFlatButton(savedName, false);
                tabBtn.Click += (s, e) => SetLayoutMode(slotNum);
                flowRight.Controls.Add(tabBtn);

                _slots[i] = new SlotContext
                {
                    Index = slotNum,
                    TopTabBtn = tabBtn,
                    IsMuted = _settings.ContainsKey("mute_" + slotNum) && _settings["mute_" + slotNum] == "1",
                    IsSleeping = _settings.ContainsKey("sleep_" + slotNum) && _settings["sleep_" + slotNum] == "1"
                };
            }

            var flowLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var btnReloadAll = CreateFlatButton("🔄 تحديث النشط", false);
            btnReloadAll.Click += (s, e) =>
            {
                foreach (var sl in _slots)
                {
                    if (sl.WebView?.CoreWebView2 != null) sl.WebView.CoreWebView2.Reload();
                }
            };

            _zoomCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = BtnDark,
                ForeColor = TextLight,
                FlatStyle = FlatStyle.Flat,
                Width = 105,
                Margin = new Padding(4, 3, 4, 0)
            };
            _zoomCombo.Items.AddRange(new object[] { "65%", "75% (مثالي)", "85%", "100%" });
            _zoomCombo.SelectedIndex = _gridZoom <= 0.66 ? 0 : (_gridZoom <= 0.76 ? 1 : (_gridZoom <= 0.86 ? 2 : 3));
            _zoomCombo.SelectedIndexChanged += (s, e) =>
            {
                double[] vals = { 0.65, 0.75, 0.85, 1.0 };
                _gridZoom = vals[_zoomCombo.SelectedIndex];
                SaveSetting("zoom", _gridZoom.ToString(System.Globalization.CultureInfo.InvariantCulture));
                ApplyZoomAll();
            };

            var lblRam = new Label
            {
                Text = "وضع توفير الرام مفعل ✓",
                AutoSize = true,
                ForeColor = Emerald,
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                Margin = new Padding(6, 6, 6, 0)
            };

            flowLeft.Controls.Add(btnReloadAll);
            flowLeft.Controls.Add(_zoomCombo);
            flowLeft.Controls.Add(lblRam);

            topBar.Controls.Add(flowLeft);
            topBar.Controls.Add(flowRight);

            // 2x2 Grid
            _grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = BgDark,
                Padding = new Padding(3)
            };
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            _grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

            for (int i = 0; i < 4; i++)
            {
                BuildSlotPanel(_slots[i]);
                _grid.Controls.Add(_slots[i].Container, i % 2 == 0 ? 1 : 0, i / 2); // RTL visual order: 1 top-right, 2 top-left
            }

            Controls.Add(_grid);
            Controls.Add(topBar);
        }

        private void BuildSlotPanel(SlotContext slot)
        {
            int n = slot.Index;
            string savedName = _settings.ContainsKey("name_" + n)
                ? _settings["name_" + n]
                : "واتساب بيزنس " + n;

            var card = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(2),
                BackColor = HeaderDark,
                Padding = new Padding(1)
            };

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = HeaderDark,
                Padding = new Padding(6, 2, 6, 2)
            };

            slot.StatusDot = new Label
            {
                Text = "●",
                AutoSize = true,
                ForeColor = Color.Orange,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Dock = DockStyle.Right,
                Padding = new Padding(0, 3, 0, 0)
            };

            slot.NameBox = new TextBox
            {
                Text = savedName,
                BorderStyle = BorderStyle.None,
                BackColor = HeaderDark,
                ForeColor = TextLight,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Width = 130,
                Dock = DockStyle.Right,
                TextAlign = HorizontalAlignment.Right
            };
            slot.NameBox.TextChanged += (s, e) =>
            {
                string val = string.IsNullOrWhiteSpace(slot.NameBox.Text) ? ("واتساب " + n) : slot.NameBox.Text.Trim();
                SaveSetting("name_" + n, val);
                UpdateTabTitle(slot, 0);
            };

            slot.UnreadBadge = new Label
            {
                Text = "",
                AutoSize = true,
                Visible = false,
                BackColor = Emerald,
                ForeColor = BgDark,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Padding = new Padding(5, 1, 5, 1),
                Dock = DockStyle.Right
            };

            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var btnReset = CreateMiniButton("QR جديد", DangerRed);
            btnReset.Click += async (s, e) => await ResetSlotSessionAsync(slot);

            slot.FocusBtn = CreateMiniButton("⛶ تكبير", BtnDark);
            slot.FocusBtn.Click += (s, e) => SetLayoutMode(_focusedSlot == n ? 0 : n);

            var btnReload = CreateMiniButton("🔄", BtnDark);
            btnReload.Click += (s, e) =>
            {
                if (slot.IsSleeping) _ = WakeSlotAsync(slot);
                else slot.WebView?.CoreWebView2?.Reload();
            };

            slot.MuteBtn = CreateMiniButton(slot.IsMuted ? "🔕" : "🔔", BtnDark);
            slot.MuteBtn.Click += (s, e) =>
            {
                slot.IsMuted = !slot.IsMuted;
                SaveSetting("mute_" + n, slot.IsMuted ? "1" : "0");
                slot.MuteBtn.Text = slot.IsMuted ? "🔕" : "🔔";
                if (slot.WebView?.CoreWebView2 != null) slot.WebView.CoreWebView2.IsMuted = slot.IsMuted;
            };

            slot.SleepBtn = CreateMiniButton(slot.IsSleeping ? "▶ تشغيل" : "💤 رام", BtnDark);
            slot.SleepBtn.Click += async (s, e) =>
            {
                if (slot.IsSleeping) await WakeSlotAsync(slot);
                else SleepSlot(slot);
            };

            actionsFlow.Controls.Add(btnReset);
            actionsFlow.Controls.Add(slot.FocusBtn);
            actionsFlow.Controls.Add(btnReload);
            actionsFlow.Controls.Add(slot.MuteBtn);
            actionsFlow.Controls.Add(slot.SleepBtn);

            header.Controls.Add(actionsFlow);
            header.Controls.Add(slot.UnreadBadge);
            header.Controls.Add(slot.NameBox);
            header.Controls.Add(slot.StatusDot);

            slot.WebHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgDark
            };

            slot.SleepOverlay = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = TextMuted,
                BackColor = BgDark,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Text = "جاري التحميل التدريجي الخفيف..."
            };
            slot.SleepOverlay.Click += async (s, e) =>
            {
                if (slot.IsSleeping) await WakeSlotAsync(slot);
            };

            slot.WebHost.Controls.Add(slot.SleepOverlay);
            card.Controls.Add(slot.WebHost);
            card.Controls.Add(header);
            slot.Container = card;
        }

        private async void OnFormShown(object sender, EventArgs e)
        {
            // Staggered boot so 4 Chromium engines never hit CPU/disk at the same millisecond
            for (int i = 0; i < 4; i++)
            {
                var slot = _slots[i];
                if (slot.IsSleeping)
                {
                    ShowSleepMessage(slot);
                    continue;
                }
                await InitializeSlotWebViewAsync(slot);
                if (i < 3) await Task.Delay(950);
            }
        }

        private async Task InitializeSlotWebViewAsync(SlotContext slot)
        {
            if (slot.IsInitializing || slot.WebView != null || IsDisposed) return;
            slot.IsInitializing = true;
            slot.StatusDot.ForeColor = Color.Orange;
            slot.SleepOverlay.Text = $"جاري فتح ({slot.NameBox.Text}) بوضع توفير الرام...";
            slot.SleepOverlay.Visible = true;

            try
            {
                if (slot.Environment == null)
                {
                    string slotDir = Path.Combine(Program.BaseAppDataDir, "Profiles", "Slot_" + slot.Index);
                    Directory.CreateDirectory(slotDir);
                    var options = new CoreWebView2EnvironmentOptions(LowRamBrowserArgs);
                    slot.Environment = await CoreWebView2Environment.CreateAsync(null, slotDir, options);
                }

                var wv = new WebView2
                {
                    Dock = DockStyle.Fill,
                    DefaultBackgroundColor = BgDark
                };
                slot.WebHost.Controls.Add(wv);
                wv.BringToFront();

                await wv.EnsureCoreWebView2Async(slot.Environment);

                // Ultra-lightweight WebView2 configuration
                wv.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                wv.CoreWebView2.Settings.UserAgent = ChromeUserAgent;
                wv.CoreWebView2.Settings.AreDevToolsEnabled = false;
                wv.CoreWebView2.Settings.IsStatusBarEnabled = false;
                wv.CoreWebView2.Settings.IsPasswordAutosaveEnabled = false;
                wv.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
                wv.CoreWebView2.IsMuted = slot.IsMuted;

                wv.CoreWebView2.PermissionRequested += (s, args) =>
                {
                    if (args.PermissionKind == CoreWebView2PermissionKind.Notifications ||
                        args.PermissionKind == CoreWebView2PermissionKind.Microphone ||
                        args.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
                    {
                        args.State = CoreWebView2PermissionState.Allow;
                    }
                };

                wv.CoreWebView2.NewWindowRequested += (s, args) =>
                {
                    args.Handled = true;
                    if (!string.IsNullOrEmpty(args.Uri) &&
                        (args.Uri.StartsWith("https://") || args.Uri.StartsWith("http://")))
                    {
                        try { Process.Start(new ProcessStartInfo(args.Uri) { UseShellExecute = true }); } catch { }
                    }
                };

                wv.CoreWebView2.NavigationCompleted += (s, args) =>
                {
                    if (IsDisposed) return;
                    slot.StatusDot.ForeColor = Emerald;
                    slot.SleepOverlay.Visible = false;
                    ApplyZoomToSlot(slot);
                };

                wv.CoreWebView2.DocumentTitleChanged += (s, args) =>
                {
                    if (IsDisposed || wv.CoreWebView2 == null) return;
                    string title = wv.CoreWebView2.DocumentTitle ?? "";
                    Match m = Regex.Match(title, @"^\((\d+)\)");
                    int unread = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                    if (unread > 0)
                    {
                        slot.UnreadBadge.Text = unread.ToString();
                        slot.UnreadBadge.Visible = true;
                    }
                    else
                    {
                        slot.UnreadBadge.Visible = false;
                    }
                    UpdateTabTitle(slot, unread);
                };

                slot.WebView = wv;
                ApplyZoomToSlot(slot);
                wv.CoreWebView2.Navigate(WhatsAppUrl);
            }
            catch (Exception ex)
            {
                slot.StatusDot.ForeColor = DangerRed;
                slot.SleepOverlay.Visible = true;
                slot.SleepOverlay.Text = "حدث خطأ أثناء فتح المحرك: " + ex.Message;
            }
            finally
            {
                slot.IsInitializing = false;
            }
        }

        private void SleepSlot(SlotContext slot)
        {
            slot.IsSleeping = true;
            SaveSetting("sleep_" + slot.Index, "1");
            slot.SleepBtn.Text = "▶ تشغيل";

            if (slot.WebView != null)
            {
                try
                {
                    slot.WebHost.Controls.Remove(slot.WebView);
                    slot.WebView.Dispose();
                }
                catch { }
                slot.WebView = null;
            }
            slot.UnreadBadge.Visible = false;
            UpdateTabTitle(slot, 0);
            ShowSleepMessage(slot);
            GC.Collect();
        }

        private void ShowSleepMessage(SlotContext slot)
        {
            slot.StatusDot.ForeColor = TextMuted;
            slot.SleepOverlay.Text = $"💤 ({slot.NameBox.Text}) متوقف مؤقتاً لتوفير 100% من الرام\n(تسجيل الدخول محفوظ — اضغط هنا أو على ▶ تشغيل للفتح فوراً)";
            slot.SleepOverlay.Visible = true;
            slot.SleepOverlay.BringToFront();
        }

        private async Task WakeSlotAsync(SlotContext slot)
        {
            slot.IsSleeping = false;
            SaveSetting("sleep_" + slot.Index, "0");
            slot.SleepBtn.Text = "💤 رام";
            await InitializeSlotWebViewAsync(slot);
        }

        private async Task ResetSlotSessionAsync(SlotContext slot)
        {
            DialogResult dr = MessageBox.Show(
                $"هل تريد تسجيل الخروج من ({slot.NameBox.Text}) ومسح جلسته لإظهار كود QR جديد؟\n(باقي الحسابات الثلاثة لن تتأثر)",
                "تأكيد مسح الجلسة — QR جديد",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2,
                MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign
            );
            if (dr != DialogResult.Yes) return;

            if (slot.WebView?.CoreWebView2 != null)
            {
                try
                {
                    await slot.WebView.CoreWebView2.Profile.ClearBrowsingDataAsync();
                    slot.WebView.CoreWebView2.Navigate(WhatsAppUrl);
                    return;
                }
                catch { }
            }

            // If sleeping, wipe its folder directly
            SleepSlot(slot);
            string slotDir = Path.Combine(Program.BaseAppDataDir, "Profiles", "Slot_" + slot.Index);
            try { if (Directory.Exists(slotDir)) Directory.Delete(slotDir, true); } catch { }
            slot.Environment = null;
            await WakeSlotAsync(slot);
        }

        private void SetLayoutMode(int focusSlot)
        {
            _focusedSlot = focusSlot;
            StyleTabButton(_btnGridMode, focusSlot == 0);
            for (int i = 0; i < 4; i++)
            {
                StyleTabButton(_slots[i].TopTabBtn, focusSlot == (i + 1));
                _slots[i].FocusBtn.Text = focusSlot == (i + 1) ? "⊞ الـ 4" : "⛶ تكبير";
            }

            _grid.SuspendLayout();
            if (focusSlot == 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    _grid.ColumnStyles[i].SizeType = SizeType.Percent;
                    _grid.ColumnStyles[i].Width = 50F;
                    _grid.RowStyles[i].SizeType = SizeType.Percent;
                    _grid.RowStyles[i].Height = 50F;
                }
                foreach (var sl in _slots) sl.Container.Visible = true;
            }
            else
            {
                int idx = focusSlot - 1;
                int targetCol = idx % 2 == 0 ? 1 : 0;
                int targetRow = idx / 2;

                for (int c = 0; c < 2; c++)
                {
                    _grid.ColumnStyles[c].SizeType = SizeType.Percent;
                    _grid.ColumnStyles[c].Width = (c == targetCol) ? 100F : 0F;
                }
                for (int r = 0; r < 2; r++)
                {
                    _grid.RowStyles[r].SizeType = SizeType.Percent;
                    _grid.RowStyles[r].Height = (r == targetRow) ? 100F : 0F;
                }
                for (int i = 0; i < 4; i++)
                {
                    _slots[i].Container.Visible = (i == idx);
                }
            }
            _grid.ResumeLayout(true);
            ApplyZoomAll();
        }

        private void ApplyZoomAll()
        {
            foreach (var sl in _slots) ApplyZoomToSlot(sl);
        }

        private void ApplyZoomToSlot(SlotContext slot)
        {
            if (slot.WebView == null) return;
            try
            {
                slot.WebView.ZoomFactor = (_focusedSlot == slot.Index) ? Math.Max(_gridZoom, 0.95) : _gridZoom;
            }
            catch { }
        }

        private void UpdateTabTitle(SlotContext slot, int unread)
        {
            string baseName = string.IsNullOrWhiteSpace(slot.NameBox.Text) ? ("واتساب " + slot.Index) : slot.NameBox.Text.Trim();
            slot.TopTabBtn.Text = unread > 0 ? $"{baseName} ({unread})" : baseName;
        }

        private Button CreateFlatButton(string text, bool active)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Margin = new Padding(2, 1, 2, 0),
                Padding = new Padding(6, 1, 6, 1)
            };
            btn.FlatAppearance.BorderSize = 1;
            StyleTabButton(btn, active);
            return btn;
        }

        private void StyleTabButton(Button btn, bool active)
        {
            if (active)
            {
                btn.BackColor = Emerald;
                btn.ForeColor = BgDark;
                btn.FlatAppearance.BorderColor = Emerald;
            }
            else
            {
                btn.BackColor = BtnDark;
                btn.ForeColor = TextLight;
                btn.FlatAppearance.BorderColor = BorderColor;
            }
        }

        private Button CreateMiniButton(string text, Color bg)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 22,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = TextLight,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                Margin = new Padding(2, 0, 2, 0),
                Padding = new Padding(3, 0, 3, 0)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = BorderColor;
            return btn;
        }
    }
}
