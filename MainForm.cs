using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace QianniuFoodHelper
{
    public class MainForm : Form
    {
        private const int HOTKEY_ALT_1 = 1001;
        private const int HOTKEY_ALT_2 = 1002;
        private const int HOTKEY_ALT_3 = 1003;
        private const int HOTKEY_ALT_Q = 1004;

        private AppSettings settings;
        private List<PhraseItem> allPhrases;
        private List<PhraseItem> currentFilteredPhrases = new List<PhraseItem>();
        private List<MatchResult> currentRecommendations = new List<MatchResult>();
        private string selectedCategory = "全部";
        private string lastBuyerQuestion = "";

        private IntPtr lastExternalHwnd = IntPtr.Zero;
        private string lastExternalTitle = "";

        // 屏蔽自身写入剪贴板导致的循环推荐
        private string selfCopiedText = "";
        private DateTime selfCopiedAt = DateTime.MinValue;

        private System.Windows.Forms.Timer fgTrackTimer;
        private ToolTip toolTip;
        private NotifyIcon trayIcon;
        private Icon appIcon;

        // 共享字体缓存，避免重复创建引发 GDI/内存占用
        private readonly Font fontRegular8 = new Font("Microsoft YaHei UI", 8f);
        private readonly Font fontBold8 = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold);
        private readonly Font fontRegular82 = new Font("Microsoft YaHei UI", 8.2f);
        private readonly Font fontRegular85 = new Font("Microsoft YaHei UI", 8.5f);
        private readonly Font fontBold85 = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
        private readonly Font fontBold9 = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);

        // UI 控件
        private CheckBox chkTopMost;
        private CheckBox chkAutoWatch;
        private ComboBox cmbSendMode;

        private Panel pnlRecommendContainer;
        private Label lblRecommendTitle;
        private Button btnClearRecommend;
        private Panel pnlRecommendItems;

        private TextBox txtSearch;
        private Button btnClearSearch;
        private FlowLayoutPanel pnlCategories;
        private FlowLayoutPanel pnlPhraseList;

        private Button btnAddPhrase;
        private Button btnImportExport;
        private Button btnHelp;
        private ContextMenuStrip menuImportExport;

        private Label lblTargetWindow;
        private Label lblStatus;

        public MainForm()
        {
            settings = PhraseStore.LoadSettings();
            allPhrases = PhraseStore.LoadPhrases();

            appIcon = CreateAppIcon();
            Icon = appIcon;

            InitializeUI();
            ApplySettingsToUI();
            RefreshCategories();
            RefreshPhraseList();
            RenderRecommendations();
            InitializeTrayIcon();

            fgTrackTimer = new System.Windows.Forms.Timer();
            fgTrackTimer.Interval = 250;
            fgTrackTimer.Tick += FgTrackTimer_Tick;
            fgTrackTimer.Start();
        }

        private Icon CreateAppIcon()
        {
            IntPtr hIcon = IntPtr.Zero;
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(22, 119, 255)))
                        {
                            g.FillEllipse(bg, 1, 1, 30, 30);
                        }
                        using (Font f = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (SolidBrush fg = new SolidBrush(Color.White))
                        using (StringFormat sf = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center
                        })
                        {
                            g.DrawString("客", f, fg, new RectangleF(0, 1, 32, 31), sf);
                        }
                    }
                    hIcon = bmp.GetHicon();
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
            }
            catch
            {
                return (Icon)SystemIcons.Application.Clone();
            }
            finally
            {
                if (hIcon != IntPtr.Zero)
                {
                    Win32Helper.DestroyIcon(hIcon);
                }
            }
        }

        private static void ClearControlsSafely(Control.ControlCollection controls)
        {
            while (controls.Count > 0)
            {
                Control ctrl = controls[controls.Count - 1];
                controls.RemoveAt(controls.Count - 1);
                ctrl.Dispose();
            }
        }

        private void InitializeUI()
        {
            Text = "千牛食品客服快捷回复助手";
            MinimumSize = new Size(360, 560);
            Size = new Size(
                Math.Max(360, settings.WindowWidth),
                Math.Max(560, settings.WindowHeight));
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Microsoft YaHei UI", 9f);
            DoubleBuffered = true;

            // 默认停靠屏幕右侧，方便紧贴千牛窗口
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            if (settings.WindowX >= workArea.Left - 50 && settings.WindowX <= workArea.Right - 100 &&
                settings.WindowY >= workArea.Top - 20 && settings.WindowY <= workArea.Bottom - 100)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(settings.WindowX, settings.WindowY);
            }
            else
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(
                    Math.Max(workArea.Left, workArea.Right - Width - 16),
                    Math.Max(workArea.Top, workArea.Top + (workArea.Height - Height) / 2));
            }

            toolTip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 300,
                ReshowDelay = 150,
                ShowAlways = true
            };

            // 1. 顶部栏
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 88,
                BackColor = Color.FromArgb(22, 119, 255),
                Padding = new Padding(12, 8, 12, 8)
            };

            Label lblBrand = new Label
            {
                Text = "千牛食品客服助手",
                ForeColor = Color.White,
                Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 10)
            };

            Label lblBadge = new Label
            {
                Text = "0 Token 离线",
                ForeColor = Color.FromArgb(220, 238, 255),
                BackColor = Color.FromArgb(14, 92, 208),
                Font = new Font("Microsoft YaHei UI", 7.8f),
                AutoSize = true,
                Padding = new Padding(5, 2, 5, 2),
                Location = new Point(156, 12)
            };

            chkTopMost = new CheckBox
            {
                Text = "置顶",
                ForeColor = Color.White,
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(Width - 155, 12),
                Cursor = Cursors.Hand
            };
            chkTopMost.CheckedChanged += delegate
            {
                TopMost = chkTopMost.Checked;
                settings.TopMost = chkTopMost.Checked;
                PhraseStore.SaveSettings(settings);
            };

            chkAutoWatch = new CheckBox
            {
                Text = "复制推荐",
                ForeColor = Color.White,
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(Width - 96, 12),
                Cursor = Cursors.Hand
            };
            chkAutoWatch.CheckedChanged += delegate
            {
                settings.AutoWatchClipboard = chkAutoWatch.Checked;
                PhraseStore.SaveSettings(settings);
                SetStatus(chkAutoWatch.Checked ? "已开启：在千牛复制买家问题将自动推荐话术" : "已关闭复制自动推荐");
            };

            Label lblMode = new Label
            {
                Text = "点击效果：",
                ForeColor = Color.FromArgb(230, 240, 255),
                AutoSize = true,
                Location = new Point(12, 51)
            };

            cmbSendMode = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(82, 47),
                Width = Width - 110,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.White
            };
            cmbSendMode.Items.Add("粘贴到千牛（推荐 · 手动按回车发送）");
            cmbSendMode.Items.Add("粘贴并自动发送（按 Enter）");
            cmbSendMode.Items.Add("粘贴并自动发送（按 Ctrl+Enter）");
            cmbSendMode.Items.Add("仅复制到剪贴板（自己按 Ctrl+V）");
            cmbSendMode.SelectedIndexChanged += delegate
            {
                if (cmbSendMode.SelectedIndex >= 0)
                {
                    settings.SendMode = cmbSendMode.SelectedIndex;
                    PhraseStore.SaveSettings(settings);
                }
            };

            pnlHeader.Controls.Add(lblBrand);
            pnlHeader.Controls.Add(lblBadge);
            pnlHeader.Controls.Add(chkTopMost);
            pnlHeader.Controls.Add(chkAutoWatch);
            pnlHeader.Controls.Add(lblMode);
            pnlHeader.Controls.Add(cmbSendMode);

            // 2. 智能推荐区
            pnlRecommendContainer = new Panel
            {
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(255, 250, 235),
                Padding = new Padding(10, 8, 10, 8),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            pnlRecommendContainer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(245, 217, 150)))
                {
                    e.Graphics.DrawLine(p, 0, pnlRecommendContainer.Height - 1, pnlRecommendContainer.Width, pnlRecommendContainer.Height - 1);
                }
            };

            Panel pnlRecHead = new Panel
            {
                Dock = DockStyle.Top,
                Height = 24,
                BackColor = Color.Transparent
            };

            lblRecommendTitle = new Label
            {
                Text = "智能推荐：在千牛复制买家问题(Ctrl+C)将自动匹配话术",
                ForeColor = Color.FromArgb(148, 92, 0),
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            btnClearRecommend = new Button
            {
                Text = "清空",
                Dock = DockStyle.Right,
                Width = 46,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(255, 240, 200),
                ForeColor = Color.FromArgb(148, 92, 0),
                Font = new Font("Microsoft YaHei UI", 8f),
                Cursor = Cursors.Hand,
                Visible = false
            };
            btnClearRecommend.FlatAppearance.BorderSize = 0;
            btnClearRecommend.Click += delegate
            {
                lastBuyerQuestion = "";
                currentRecommendations.Clear();
                RenderRecommendations();
            };

            pnlRecHead.Controls.Add(lblRecommendTitle);
            pnlRecHead.Controls.Add(btnClearRecommend);

            pnlRecommendItems = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            pnlRecommendContainer.Controls.Add(pnlRecommendItems);
            pnlRecommendContainer.Controls.Add(pnlRecHead);

            // 3. 搜索与分类栏
            Panel pnlSearchCat = new Panel
            {
                Dock = DockStyle.Top,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            pnlSearchCat.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(228, 232, 238)))
                {
                    e.Graphics.DrawLine(p, 0, pnlSearchCat.Height - 1, pnlSearchCat.Width, pnlSearchCat.Height - 1);
                }
            };

            Panel pnlSearchRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30
            };

            Label lblSearchIcon = new Label
            {
                Text = "搜索：",
                Dock = DockStyle.Left,
                Width = 46,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(90, 98, 110)
            };

            txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Microsoft YaHei UI", 9.5f)
            };
            txtSearch.TextChanged += delegate { RefreshPhraseList(); };

            btnClearSearch = new Button
            {
                Text = "×",
                Dock = DockStyle.Right,
                Width = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(240, 242, 245),
                ForeColor = Color.FromArgb(100, 108, 120),
                Cursor = Cursors.Hand
            };
            btnClearSearch.FlatAppearance.BorderSize = 0;
            btnClearSearch.Click += delegate
            {
                txtSearch.Text = "";
                txtSearch.Focus();
            };

            pnlSearchRow.Controls.Add(txtSearch);
            pnlSearchRow.Controls.Add(btnClearSearch);
            pnlSearchRow.Controls.Add(lblSearchIcon);

            pnlCategories = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 0),
                BackColor = Color.White
            };

            pnlSearchCat.Controls.Add(pnlCategories);
            pnlSearchCat.Controls.Add(pnlSearchRow);

            // 4. 底部工具栏 + 状态栏
            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 90,
                BackColor = Color.White
            };
            pnlFooter.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(228, 232, 238)))
                {
                    e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
                }
            };

            Panel pnlButtons = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(10, 7, 10, 5)
            };

            btnAddPhrase = new Button
            {
                Text = "+ 新增话术",
                Location = new Point(10, 7),
                Size = new Size(102, 30),
                BackColor = Color.FromArgb(22, 119, 255),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnAddPhrase.FlatAppearance.BorderSize = 0;
            btnAddPhrase.Click += BtnAddPhrase_Click;

            btnImportExport = new Button
            {
                Text = "导入 / 导出 ▾",
                Location = new Point(120, 7),
                Size = new Size(106, 30),
                BackColor = Color.FromArgb(240, 244, 250),
                ForeColor = Color.FromArgb(40, 60, 90),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnImportExport.FlatAppearance.BorderSize = 0;
            btnImportExport.Click += delegate
            {
                menuImportExport.Show(btnImportExport, new Point(0, btnImportExport.Height));
            };

            btnHelp = new Button
            {
                Text = "使用说明",
                Location = new Point(234, 7),
                Size = new Size(78, 30),
                BackColor = Color.FromArgb(245, 247, 250),
                ForeColor = Color.FromArgb(80, 90, 105),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btnHelp.FlatAppearance.BorderSize = 0;
            btnHelp.Click += BtnHelp_Click;

            menuImportExport = new ContextMenuStrip();
            menuImportExport.Items.Add("导出话术到 Excel/CSV 表格...", null, MenuExportCsv_Click);
            menuImportExport.Items.Add("从 Excel/CSV 表格导入话术...", null, MenuImportCsv_Click);
            menuImportExport.Items.Add(new ToolStripSeparator());
            menuImportExport.Items.Add("打开本地数据文件夹", null, delegate
            {
                try { Process.Start("explorer.exe", PhraseStore.DataDir); } catch { }
            });
            menuImportExport.Items.Add("恢复默认食品客服话术", null, MenuResetDefaults_Click);

            pnlButtons.Controls.Add(btnAddPhrase);
            pnlButtons.Controls.Add(btnImportExport);
            pnlButtons.Controls.Add(btnHelp);

            Panel pnlStatusBar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(246, 248, 252),
                Padding = new Padding(10, 3, 10, 4)
            };

            lblTargetWindow = new Label
            {
                Text = "锁定窗口：请先点一下千牛聊天窗口",
                Dock = DockStyle.Top,
                Height = 19,
                AutoEllipsis = true,
                ForeColor = Color.FromArgb(22, 119, 255),
                Font = new Font("Microsoft YaHei UI", 8.2f)
            };

            lblStatus = new Label
            {
                Text = "就绪 | 快捷键：Alt+1/2/3 上屏，Alt+Q 显示/隐藏",
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                ForeColor = Color.FromArgb(100, 110, 125),
                Font = new Font("Microsoft YaHei UI", 8.2f)
            };

            pnlStatusBar.Controls.Add(lblStatus);
            pnlStatusBar.Controls.Add(lblTargetWindow);

            pnlFooter.Controls.Add(pnlStatusBar);
            pnlFooter.Controls.Add(pnlButtons);

            // 5. 中间话术卡片列表
            pnlPhraseList = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(10, 8, 10, 8),
                BackColor = Color.FromArgb(245, 247, 250)
            };
            pnlPhraseList.SizeChanged += delegate { ResizePhraseCards(); };

            // 注意 WinForms Dock 顺序：Fill 先加，然后 Bottom，然后 Top（自底向上）
            Controls.Add(pnlPhraseList);
            Controls.Add(pnlFooter);
            Controls.Add(pnlSearchCat);
            Controls.Add(pnlRecommendContainer);
            Controls.Add(pnlHeader);

            Resize += delegate
            {
                chkTopMost.Location = new Point(ClientSize.Width - 148, 12);
                chkAutoWatch.Location = new Point(ClientSize.Width - 88, 12);
                cmbSendMode.Width = Math.Max(120, ClientSize.Width - 96);
                ResizePhraseCards();
            };
        }

        private void InitializeTrayIcon()
        {
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("显示 / 隐藏主窗口 (Alt+Q)", null, delegate { ToggleShowHide(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出助手", null, delegate
            {
                trayIcon.Visible = false;
                Application.Exit();
            });

            trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "千牛食品客服快捷回复助手",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            trayIcon.DoubleClick += delegate { ToggleShowHide(); };
        }

        private void ToggleShowHide()
        {
            if (Visible && WindowState != FormWindowState.Minimized)
            {
                Hide();
            }
            else
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            }
        }

        private void ApplySettingsToUI()
        {
            chkTopMost.Checked = settings.TopMost;
            TopMost = settings.TopMost;
            chkAutoWatch.Checked = settings.AutoWatchClipboard;
            if (settings.SendMode >= 0 && settings.SendMode < cmbSendMode.Items.Count)
            {
                cmbSendMode.SelectedIndex = settings.SendMode;
            }
            else
            {
                cmbSendMode.SelectedIndex = 0;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win32Helper.AddClipboardFormatListener(Handle);
            if (settings.EnableHotkeys)
            {
                Win32Helper.RegisterHotKey(Handle, HOTKEY_ALT_1, Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, (uint)Keys.D1);
                Win32Helper.RegisterHotKey(Handle, HOTKEY_ALT_2, Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, (uint)Keys.D2);
                Win32Helper.RegisterHotKey(Handle, HOTKEY_ALT_3, Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, (uint)Keys.D3);
                Win32Helper.RegisterHotKey(Handle, HOTKEY_ALT_Q, Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, (uint)Keys.Q);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (WindowState == FormWindowState.Normal)
            {
                settings.WindowX = Location.X;
                settings.WindowY = Location.Y;
                settings.WindowWidth = Width;
                settings.WindowHeight = Height;
                PhraseStore.SaveSettings(settings);
            }

            try { Win32Helper.RemoveClipboardFormatListener(Handle); } catch { }
            try
            {
                Win32Helper.UnregisterHotKey(Handle, HOTKEY_ALT_1);
                Win32Helper.UnregisterHotKey(Handle, HOTKEY_ALT_2);
                Win32Helper.UnregisterHotKey(Handle, HOTKEY_ALT_3);
                Win32Helper.UnregisterHotKey(Handle, HOTKEY_ALT_Q);
            }
            catch { }

            if (fgTrackTimer != null)
            {
                fgTrackTimer.Stop();
                fgTrackTimer.Dispose();
            }
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
            }
            if (appIcon != null) appIcon.Dispose();
            fontRegular8.Dispose();
            fontBold8.Dispose();
            fontRegular82.Dispose();
            fontRegular85.Dispose();
            fontBold85.Dispose();
            fontBold9.Dispose();
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Helper.WM_CLIPBOARDUPDATE)
            {
                OnClipboardUpdated();
            }
            else if (m.Msg == Win32Helper.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                HandleGlobalHotkey(id);
            }
            base.WndProc(ref m);
        }

        private void HandleGlobalHotkey(int id)
        {
            if (id == HOTKEY_ALT_Q)
            {
                ToggleShowHide();
                return;
            }

            int index = -1;
            if (id == HOTKEY_ALT_1) index = 0;
            else if (id == HOTKEY_ALT_2) index = 1;
            else if (id == HOTKEY_ALT_3) index = 2;

            if (index >= 0)
            {
                PhraseItem target = null;
                if (currentRecommendations.Count > index)
                {
                    target = currentRecommendations[index].Item;
                }
                else if (currentFilteredPhrases.Count > index)
                {
                    target = currentFilteredPhrases[index];
                }

                if (target != null)
                {
                    SendPhrase(target, true);
                }
            }
        }

        private void FgTrackTimer_Tick(object sender, EventArgs e)
        {
            IntPtr fg = Win32Helper.GetForegroundWindow();
            if (Win32Helper.IsExternalTargetWindow(fg))
            {
                string title = Win32Helper.GetWindowTitle(fg);
                if (fg != lastExternalHwnd || title != lastExternalTitle)
                {
                    lastExternalHwnd = fg;
                    lastExternalTitle = title;
                    lblTargetWindow.Text = "锁定窗口：" + title;
                }
            }
        }

        private void OnClipboardUpdated()
        {
            if (!settings.AutoWatchClipboard)
            {
                return;
            }

            string text = Win32Helper.TryGetClipboardText();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string trimmed = text.Trim();

            // 忽略本程序刚发送上屏的话术，防止自己触发自己
            if (trimmed == selfCopiedText && (DateTime.Now - selfCopiedAt).TotalSeconds < 5)
            {
                return;
            }

            // 忽略明显过长的大段文章（例如客服在复制表格或长文档）
            if (trimmed.Length > 260)
            {
                return;
            }

            // 忽略和自己话术库完全一模一样的正文（避免误触发）
            foreach (PhraseItem p in allPhrases)
            {
                if (string.Equals(p.Content.Trim(), trimmed, StringComparison.Ordinal))
                {
                    return;
                }
            }

            lastBuyerQuestion = trimmed.Replace("\r", " ").Replace("\n", " ");
            currentRecommendations = PhraseStore.MatchBuyerMessage(lastBuyerQuestion, allPhrases, 3);
            RenderRecommendations();

            if (currentRecommendations.Count > 0)
            {
                SetStatus(string.Format("已根据买家问题推荐 {0} 条话术（点卡片或按 Alt+1 上屏）", currentRecommendations.Count));
            }
            else
            {
                SetStatus("已捕获买家问题，但未匹配到预设关键词，可在下方搜索或新增");
            }
        }

        private void RenderRecommendations()
        {
            pnlRecommendItems.SuspendLayout();
            ClearControlsSafely(pnlRecommendItems.Controls);

            if (string.IsNullOrEmpty(lastBuyerQuestion))
            {
                lblRecommendTitle.Text = "智能推荐：在千牛复制买家问题(Ctrl+C)将自动匹配话术";
                btnClearRecommend.Visible = false;
                pnlRecommendItems.Visible = false;
                pnlRecommendItems.ResumeLayout();
                return;
            }

            string shortQ = lastBuyerQuestion.Length > 24 ? lastBuyerQuestion.Substring(0, 24) + "..." : lastBuyerQuestion;
            lblRecommendTitle.Text = "买家问：“" + shortQ + "”";
            btnClearRecommend.Visible = true;
            pnlRecommendItems.Visible = true;

            if (currentRecommendations.Count == 0)
            {
                Label lblNone = new Label
                {
                    Text = "未匹配到关键词，可在下方搜索，或点底部“+ 新增话术”补充此场景。",
                    ForeColor = Color.FromArgb(145, 110, 50),
                    Font = fontRegular82,
                    AutoSize = false,
                    Height = 24,
                    Dock = DockStyle.Top,
                    TextAlign = ContentAlignment.MiddleLeft
                };
                pnlRecommendItems.Controls.Add(lblNone);
            }
            else
            {
                // Dock=Top 需要倒序添加以保持 1,2,3 顺序
                for (int i = currentRecommendations.Count - 1; i >= 0; i--)
                {
                    MatchResult mr = currentRecommendations[i];
                    int rank = i + 1;
                    PhraseItem item = mr.Item;

                    Panel card = new Panel
                    {
                        Dock = DockStyle.Top,
                        Height = 46,
                        BackColor = Color.White,
                        Padding = new Padding(8, 5, 8, 5),
                        Cursor = Cursors.Hand
                    };

                    Panel spacer = new Panel
                    {
                        Dock = DockStyle.Top,
                        Height = 5,
                        BackColor = Color.Transparent
                    };

                    card.Paint += delegate(object s, PaintEventArgs pe)
                    {
                        using (Pen pen = new Pen(Color.FromArgb(245, 200, 100)))
                        {
                            pe.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                        }
                    };

                    string hitInfo = mr.HitKeywords.Count > 0 ? "  命中: " + string.Join("/", mr.HitKeywords.Take(3).ToArray()) : "";
                    Label lblTop = new Label
                    {
                        Text = string.Format("[Alt+{0}] {1}{2}", rank, item.Title, hitInfo),
                        ForeColor = Color.FromArgb(22, 119, 255),
                        Font = fontBold85,
                        Dock = DockStyle.Top,
                        Height = 18,
                        AutoEllipsis = true,
                        Cursor = Cursors.Hand
                    };

                    Label lblPreview = new Label
                    {
                        Text = item.Content.Replace("\r", " ").Replace("\n", " "),
                        ForeColor = Color.FromArgb(75, 85, 98),
                        Font = fontRegular82,
                        Dock = DockStyle.Fill,
                        AutoEllipsis = true,
                        Cursor = Cursors.Hand
                    };

                    EventHandler clickHandler = delegate { SendPhrase(item, false); };
                    card.Click += clickHandler;
                    lblTop.Click += clickHandler;
                    lblPreview.Click += clickHandler;

                    EventHandler enterHandler = delegate { card.BackColor = Color.FromArgb(238, 246, 255); };
                    EventHandler leaveHandler = delegate { card.BackColor = Color.White; };
                    card.MouseEnter += enterHandler;
                    lblTop.MouseEnter += enterHandler;
                    lblPreview.MouseEnter += enterHandler;
                    card.MouseLeave += leaveHandler;
                    lblTop.MouseLeave += leaveHandler;
                    lblPreview.MouseLeave += leaveHandler;

                    toolTip.SetToolTip(card, item.Content);
                    toolTip.SetToolTip(lblTop, item.Content);
                    toolTip.SetToolTip(lblPreview, item.Content);

                    card.Controls.Add(lblPreview);
                    card.Controls.Add(lblTop);

                    pnlRecommendItems.Controls.Add(card);
                    if (i > 0)
                    {
                        pnlRecommendItems.Controls.Add(spacer);
                    }
                }
            }

            pnlRecommendItems.ResumeLayout(true);
        }

        private List<string> GetAllCategories()
        {
            List<string> cats = new List<string>();
            foreach (PhraseItem item in allPhrases)
            {
                if (!string.IsNullOrWhiteSpace(item.Category) && !cats.Contains(item.Category))
                {
                    cats.Add(item.Category);
                }
            }
            return cats;
        }

        private void RefreshCategories()
        {
            pnlCategories.SuspendLayout();
            ClearControlsSafely(pnlCategories.Controls);

            List<string> categories = new List<string>();
            categories.Add("全部");
            categories.AddRange(GetAllCategories());

            if (!categories.Contains(selectedCategory))
            {
                selectedCategory = "全部";
            }

            foreach (string cat in categories)
            {
                string currentCat = cat;
                bool active = (currentCat == selectedCategory);
                Button btn = new Button
                {
                    Text = currentCat,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Padding = new Padding(6, 2, 6, 2),
                    Margin = new Padding(0, 0, 5, 5),
                    FlatStyle = FlatStyle.Flat,
                    Font = active ? fontBold85 : fontRegular85,
                    BackColor = active ? Color.FromArgb(22, 119, 255) : Color.FromArgb(242, 244, 248),
                    ForeColor = active ? Color.White : Color.FromArgb(65, 75, 90),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.Click += delegate
                {
                    selectedCategory = currentCat;
                    RefreshCategories();
                    RefreshPhraseList();
                };
                pnlCategories.Controls.Add(btn);
            }

            pnlCategories.ResumeLayout(true);
        }

        private void RefreshPhraseList()
        {
            string query = txtSearch.Text.Trim().ToLowerInvariant();

            currentFilteredPhrases = allPhrases.Where(p =>
            {
                if (selectedCategory != "全部" && p.Category != selectedCategory)
                {
                    return false;
                }
                if (!string.IsNullOrEmpty(query))
                {
                    bool hit = (p.Title != null && p.Title.ToLowerInvariant().Contains(query)) ||
                               (p.Keywords != null && p.Keywords.ToLowerInvariant().Contains(query)) ||
                               (p.Content != null && p.Content.ToLowerInvariant().Contains(query)) ||
                               (p.Category != null && p.Category.ToLowerInvariant().Contains(query));
                    if (!hit) return false;
                }
                return true;
            }).ToList();

            pnlPhraseList.SuspendLayout();
            ClearControlsSafely(pnlPhraseList.Controls);

            int cardWidth = GetCardWidth();

            if (currentFilteredPhrases.Count == 0)
            {
                Label emptyLbl = new Label
                {
                    Text = "没有找到匹配的话术，点击下方“+ 新增话术”添加一条吧~",
                    ForeColor = Color.FromArgb(130, 140, 155),
                    Width = cardWidth,
                    Height = 60,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                pnlPhraseList.Controls.Add(emptyLbl);
            }
            else
            {
                foreach (PhraseItem item in currentFilteredPhrases)
                {
                    pnlPhraseList.Controls.Add(CreatePhraseCard(item, cardWidth));
                }
            }

            pnlPhraseList.ResumeLayout(true);
        }

        private int GetCardWidth()
        {
            int w = pnlPhraseList.ClientSize.Width - pnlPhraseList.Padding.Left - pnlPhraseList.Padding.Right - 22;
            return Math.Max(260, w);
        }

        private void ResizePhraseCards()
        {
            int cardWidth = GetCardWidth();
            foreach (Control ctrl in pnlPhraseList.Controls)
            {
                ctrl.Width = cardWidth;
            }
        }

        private Panel CreatePhraseCard(PhraseItem item, int width)
        {
            Panel card = new Panel
            {
                Width = width,
                Height = 82,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(10, 8, 10, 8),
                Cursor = Cursors.Hand
            };

            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen borderPen = new Pen(Color.FromArgb(225, 230, 238)))
                {
                    e.Graphics.DrawRectangle(borderPen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };

            // 顶部行：标题 + 操作按钮
            Panel topRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 24,
                BackColor = Color.Transparent
            };

            Button btnDel = new Button
            {
                Text = "删",
                Dock = DockStyle.Right,
                Width = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(255, 241, 240),
                ForeColor = Color.FromArgb(207, 19, 34),
                Font = fontRegular8,
                Cursor = Cursors.Hand
            };
            btnDel.FlatAppearance.BorderSize = 0;
            btnDel.Click += delegate { DeletePhrase(item); };

            Panel gap1 = new Panel { Dock = DockStyle.Right, Width = 4, BackColor = Color.Transparent };

            Button btnEdit = new Button
            {
                Text = "改",
                Dock = DockStyle.Right,
                Width = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(242, 244, 248),
                ForeColor = Color.FromArgb(70, 80, 95),
                Font = fontRegular8,
                Cursor = Cursors.Hand
            };
            btnEdit.FlatAppearance.BorderSize = 0;
            btnEdit.Click += delegate { EditPhrase(item); };

            Panel gap2 = new Panel { Dock = DockStyle.Right, Width = 4, BackColor = Color.Transparent };

            Button btnSend = new Button
            {
                Text = "上屏",
                Dock = DockStyle.Right,
                Width = 44,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(230, 244, 255),
                ForeColor = Color.FromArgb(22, 119, 255),
                Font = fontBold8,
                Cursor = Cursors.Hand
            };
            btnSend.FlatAppearance.BorderSize = 0;
            btnSend.Click += delegate { SendPhrase(item, false); };

            string titleText = string.Format("【{0}】{1}", item.Category, item.Title);
            Label lblTitle = new Label
            {
                Text = titleText,
                Dock = DockStyle.Fill,
                Font = fontBold9,
                ForeColor = Color.FromArgb(30, 38, 50),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand
            };

            topRow.Controls.Add(lblTitle);
            topRow.Controls.Add(btnSend);
            topRow.Controls.Add(gap2);
            topRow.Controls.Add(btnEdit);
            topRow.Controls.Add(gap1);
            topRow.Controls.Add(btnDel);

            // 正文预览
            Label lblContent = new Label
            {
                Text = item.Content.Replace("\r", " ").Replace("\n", " "),
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(92, 102, 116),
                Font = fontRegular85,
                Padding = new Padding(0, 4, 0, 0),
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };

            EventHandler sendClick = delegate { SendPhrase(item, false); };
            card.Click += sendClick;
            lblTitle.Click += sendClick;
            lblContent.Click += sendClick;

            EventHandler onEnter = delegate { card.BackColor = Color.FromArgb(242, 248, 255); };
            EventHandler onLeave = delegate { card.BackColor = Color.White; };
            card.MouseEnter += onEnter;
            lblTitle.MouseEnter += onEnter;
            lblContent.MouseEnter += onEnter;
            card.MouseLeave += onLeave;
            lblTitle.MouseLeave += onLeave;
            lblContent.MouseLeave += onLeave;

            string tipText = item.Content;
            if (!string.IsNullOrWhiteSpace(item.Keywords))
            {
                tipText += "\n\n[触发关键词] " + item.Keywords;
            }
            toolTip.SetToolTip(card, tipText);
            toolTip.SetToolTip(lblTitle, tipText);
            toolTip.SetToolTip(lblContent, tipText);
            toolTip.SetToolTip(btnSend, "点击立即将此话术发送到千牛");

            card.Controls.Add(lblContent);
            card.Controls.Add(topRow);

            return card;
        }

        private void SendPhrase(PhraseItem item, bool triggeredByHotkey)
        {
            if (item == null || string.IsNullOrEmpty(item.Content))
            {
                return;
            }

            // 标记本次剪贴板内容由本软件写入，避免重复触发推荐
            selfCopiedText = item.Content.Trim();
            selfCopiedAt = DateTime.Now;

            if (!Win32Helper.TrySetClipboardText(item.Content))
            {
                SetStatus("写入剪贴板失败，请重试一次");
                return;
            }

            // 统计常用频次
            item.UseCount++;
            PhraseStore.SavePhrases(allPhrases);

            // 模式 3：仅复制
            if (settings.SendMode == 3)
            {
                SetStatus("已复制【" + item.Title + "】，请到千牛按 Ctrl+V 粘贴");
                return;
            }

            // 确定目标窗口：如果热键触发时前台本来就是外部窗口（如千牛），直接往当前窗口贴
            IntPtr targetHwnd = lastExternalHwnd;
            IntPtr currentFg = Win32Helper.GetForegroundWindow();
            if (triggeredByHotkey && Win32Helper.IsExternalTargetWindow(currentFg))
            {
                targetHwnd = currentFg;
                lastExternalHwnd = currentFg;
                lastExternalTitle = Win32Helper.GetWindowTitle(currentFg);
                lblTargetWindow.Text = "锁定窗口：" + lastExternalTitle;
            }

            if (targetHwnd == IntPtr.Zero || !Win32Helper.IsWindow(targetHwnd))
            {
                SetStatus("已复制【" + item.Title + "】（请先点一下千牛聊天框以锁定窗口）");
                return;
            }

            // 切回千牛窗口并粘贴
            Win32Helper.FocusWindow(targetHwnd);
            Thread.Sleep(85);
            Win32Helper.SendCtrlV();

            if (settings.SendMode == 1)
            {
                Thread.Sleep(75);
                Win32Helper.SendEnter(false);
                SetStatus("已自动发送【" + item.Title + "】到目标窗口");
            }
            else if (settings.SendMode == 2)
            {
                Thread.Sleep(75);
                Win32Helper.SendEnter(true);
                SetStatus("已自动发送(Ctrl+Enter)【" + item.Title + "】到目标窗口");
            }
            else
            {
                SetStatus("已粘贴【" + item.Title + "】到千牛输入框，按回车即可发出");
            }
        }

        private void BtnAddPhrase_Click(object sender, EventArgs e)
        {
            using (PhraseEditDialog dlg = new PhraseEditDialog(null, GetAllCategories()))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultItem != null)
                {
                    allPhrases.Insert(0, dlg.ResultItem);
                    PhraseStore.SavePhrases(allPhrases);
                    RefreshCategories();
                    RefreshPhraseList();
                    SetStatus("已新增话术【" + dlg.ResultItem.Title + "】");
                }
            }
        }

        private void EditPhrase(PhraseItem item)
        {
            using (PhraseEditDialog dlg = new PhraseEditDialog(item, GetAllCategories()))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultItem != null)
                {
                    item.Category = dlg.ResultItem.Category;
                    item.Title = dlg.ResultItem.Title;
                    item.Keywords = dlg.ResultItem.Keywords;
                    item.Content = dlg.ResultItem.Content;
                    PhraseStore.SavePhrases(allPhrases);
                    RefreshCategories();
                    RefreshPhraseList();
                    if (!string.IsNullOrEmpty(lastBuyerQuestion))
                    {
                        currentRecommendations = PhraseStore.MatchBuyerMessage(lastBuyerQuestion, allPhrases, 3);
                        RenderRecommendations();
                    }
                    SetStatus("已更新话术【" + item.Title + "】");
                }
            }
        }

        private void DeletePhrase(PhraseItem item)
        {
            DialogResult dr = MessageBox.Show(
                string.Format("确定要删除话术【{0}】吗？", item.Title),
                "确认删除",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (dr == DialogResult.Yes)
            {
                allPhrases.Remove(item);
                PhraseStore.SavePhrases(allPhrases);
                RefreshCategories();
                RefreshPhraseList();
                if (!string.IsNullOrEmpty(lastBuyerQuestion))
                {
                    currentRecommendations = PhraseStore.MatchBuyerMessage(lastBuyerQuestion, allPhrases, 3);
                    RenderRecommendations();
                }
                SetStatus("已删除话术【" + item.Title + "】");
            }
        }

        private void MenuExportCsv_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "导出话术表格（可用 Excel 打开编辑）";
                sfd.Filter = "CSV 表格文件 (*.csv)|*.csv";
                sfd.FileName = "食品客服话术库_" + DateTime.Now.ToString("yyyyMMdd") + ".csv";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        PhraseStore.ExportToCsv(sfd.FileName, allPhrases);
                        SetStatus("成功导出 " + allPhrases.Count + " 条话术到 CSV");
                        MessageBox.Show("导出成功！\n你可以直接用 Excel 或 WPS 打开这个表格批量修改话术，改完后再点“从 CSV 导入”即可。",
                            "导出完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void MenuImportCsv_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "选择要导入的 CSV 话术表格";
                ofd.Filter = "CSV 表格文件 (*.csv)|*.csv|所有文件 (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        List<PhraseItem> imported = PhraseStore.ImportFromCsv(ofd.FileName);
                        if (imported.Count == 0)
                        {
                            MessageBox.Show("未在文件中识别到有效话术，请先导出一个模板 CSV 参考格式（4列：分类、标题、触发关键词、回复内容）。",
                                "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        DialogResult dr = MessageBox.Show(
                            string.Format("识别到 {0} 条话术！\n\n选【是】：追加到现有话术库中\n选【否】：清空现有话术并用导入的替换\n选【取消】：放弃导入", imported.Count),
                            "选择导入方式",
                            MessageBoxButtons.YesNoCancel,
                            MessageBoxIcon.Question);

                        if (dr == DialogResult.Cancel) return;

                        if (dr == DialogResult.No)
                        {
                            allPhrases = imported;
                        }
                        else
                        {
                            allPhrases.AddRange(imported);
                        }

                        PhraseStore.SavePhrases(allPhrases);
                        RefreshCategories();
                        RefreshPhraseList();
                        SetStatus("成功导入 " + imported.Count + " 条话术");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("导入失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void MenuResetDefaults_Click(object sender, EventArgs e)
        {
            DialogResult dr = MessageBox.Show(
                "确定要恢复默认的食品客服预设话术吗？\n（注意：这会覆盖当前的话术修改，建议先点导出备份）",
                "恢复默认话术",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (dr == DialogResult.Yes)
            {
                allPhrases = PhraseStore.GetDefaultFoodPhrases();
                PhraseStore.SavePhrases(allPhrases);
                selectedCategory = "全部";
                RefreshCategories();
                RefreshPhraseList();
                SetStatus("已恢复默认食品客服话术库");
            }
        }

        private void BtnHelp_Click(object sender, EventArgs e)
        {
            string help =
                "【千牛食品客服快捷回复助手 - 使用指南】\n\n" +
                "1. 最快半自动回复流程（0 Token · 安全不封号）：\n" +
                "   ① 先打开千牛聊天窗口，把光标点在聊天输入框里（本助手底部会自动显示“锁定窗口：千牛...”）。\n" +
                "   ② 看到买家提问，选中买家的话按一下 Ctrl+C 复制。\n" +
                "   ③ 助手顶部黄色【智能推荐】区会自动弹出最匹配的 1~3 条回复。\n" +
                "   ④ 点一下推荐话术（或者直接按快捷键 Alt+1 / Alt+2 / Alt+3），话术就会自动粘贴进千牛输入框！\n\n" +
                "2. 关于“自动发送”开关：\n" +
                "   · 默认模式为【粘贴到千牛（推荐·手动按回车）】，你可以扫一眼确认没错再按回车，食品售后最稳妥。\n" +
                "   · 熟练后可在顶部下拉框切换为【粘贴并自动发送（Enter / Ctrl+Enter）】。\n\n" +
                "3. 管理自己的话术：\n" +
                "   · 点“+ 新增话术”或卡片上的“改 / 删”即可自由编辑。\n" +
                "   · 点“导入/导出”可以把话术导出为 CSV 表格，用 Excel 批量整理后再导入。\n\n" +
                "4. 全局快捷键：\n" +
                "   · Alt + 1 / 2 / 3：一键上屏第 1/2/3 条推荐话术\n" +
                "   · Alt + Q：快速隐藏或呼出助手窗口\n\n" +
                "5. 安全说明：\n" +
                "   本工具 100% 本地离线运行，不消耗任何 Token，不读取千牛内存、不需要主账号店铺权限。";

            MessageBox.Show(help, "使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void SetStatus(string msg)
        {
            lblStatus.Text = msg;
        }
    }
}
