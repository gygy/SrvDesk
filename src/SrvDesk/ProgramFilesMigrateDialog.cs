namespace SrvDesk;

/// <summary>勾选 C 盘 Program Files 下的目录，迁到所选盘并保留原路径联接。</summary>
internal sealed class ProgramFilesMigrateDialog : Form
{
    private readonly ComboBox _drive = new();
    private readonly CheckedListBox _list = new();
    private readonly Label _status = new();
    private readonly Button _migrate;
    private IReadOnlyList<ProgramFilesMigrateHelper.FolderItem> _items = [];

    public ProgramFilesMigrateDialog()
    {
        Text = AppLang.L("迁移已安装软件", "Move installed programs");
        AppBrand.ApplyWindowIcon(this);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = UiFit.UiFont;
        BackColor = AppTheme.Surface;
        ClientSize = UiScale.Size(720, 560);
        MinimumSize = UiScale.Size(640, 480);

        var body = ThemedSettingsChrome.CreateBodyPanel();
        body.AutoScroll = false;

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            Height = UiFit.ControlHeight() + UiScale.S(12),
            Padding = new Padding(0, 0, 0, UiScale.S(8)),
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiScale.S(108)));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        _drive.DropDownStyle = ComboBoxStyle.DropDownList;
        _drive.Dock = DockStyle.Fill;
        UiFit.FitCombo(_drive);
        var driveLbl = new Label
        {
            Text = AppLang.L("迁到磁盘", "Move to"),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = AppTheme.TextHeader,
        };
        top.Controls.Add(driveLbl, 0, 0);
        top.Controls.Add(_drive, 1, 0);

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, UiScale.S(8)),
        };
        UiBuffer.ConfigureNoScrollRow(bar);
        var all = ThemedSettingsChrome.CreateButton(AppLang.L("全选可迁项", "Select movable"), false);
        UiFit.FitButton(all, padding: 20);
        all.Click += (_, _) => SetChecks(movableOnly: true);
        var none = ThemedSettingsChrome.CreateButton(AppLang.L("全不选", "Select none"), false);
        UiFit.FitButton(none, padding: 20);
        none.Margin = new Padding(UiScale.S(8), 0, 0, 0);
        none.Click += (_, _) => SetChecks(movableOnly: false, none: true);
        bar.Controls.Add(all);
        bar.Controls.Add(none);

        _list.Dock = DockStyle.Fill;
        _list.CheckOnClick = true;
        _list.IntegralHeight = false;
        _list.BorderStyle = BorderStyle.FixedSingle;
        _list.BackColor = AppTheme.SurfaceCard;
        _list.ForeColor = AppTheme.TextMain;
        UiBuffer.Enable(_list);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, UiScale.S(8), 0, 0),
        };
        UiBuffer.ConfigureNoScrollRow(actions);
        _migrate = ThemedSettingsChrome.CreateButton(AppLang.L("迁移勾选项", "Move selected"), true);
        UiFit.FitButton(_migrate, padding: 24);
        _migrate.Click += (_, _) => RunMigrate();
        actions.Controls.Add(_migrate);

        _status.Dock = DockStyle.Bottom;
        _status.AutoSize = false;
        _status.Height = Math.Max(UiScale.S(40), UiFit.ControlHeight(UiFit.UiFontSmall) * 2);
        _status.ForeColor = AppTheme.TextMute;
        _status.Font = UiFit.UiFontSmall;
        _status.TextAlign = ContentAlignment.TopLeft;

        var host = ThemedSettingsChrome.CreateSoftBorderHost(_list);
        body.Controls.Add(host);
        body.Controls.Add(actions);
        body.Controls.Add(_status);
        body.Controls.Add(bar);
        body.Controls.Add(top);

        ThemedSettingsChrome.MountModal(this, Text, "", body, footerHint: "", onRefresh: Reload);
        Reload();
    }

    private void Reload()
    {
        _drive.Items.Clear();
        foreach (var d in DefaultInstallPathHelper.ListCandidateDrives())
        {
            string free;
            try { free = FormatBytes(d.AvailableFreeSpace); }
            catch { free = "—"; }
            _drive.Items.Add(new DriveItem(d.RootDirectory.FullName, $"{d.Name.TrimEnd('\\')}  ({free})"));
        }
        if (_drive.Items.Count > 0)
            _drive.SelectedIndex = 0;
        _migrate.Enabled = _drive.Items.Count > 0;

        _items = ProgramFilesMigrateHelper.ListOnSystemDrive();
        _list.Items.Clear();
        foreach (var it in _items)
        {
            var flag = it.IsJunction
                ? AppLang.L("已联接", "junction")
                : it.SkipSuggested
                    ? AppLang.L("系统", "system")
                    : FormatBytes(it.Bytes);
            var line = it.RootLabel + " \\ " + it.Name + "  (" + flag + ")";
            var idx = _list.Items.Add(line);
            _list.SetItemChecked(idx, !it.SkipSuggested && !it.IsJunction);
        }

        _status.Text = _drive.Items.Count == 0
            ? AppLang.L("没有可用的非系统盘。", "No non-system fixed drive available.")
            : AppLang.L("勾选要搬走的目录。先完整复制再留联接；请先退出对应软件。个别带服务/驱动的软件仍可能迁后异常，需重装。",
                "Check folders to move. Full copy then junction; close those apps first. Some service/driver apps may still break and need reinstall.");
    }

    private void SetChecks(bool movableOnly, bool none = false)
    {
        for (var i = 0; i < _items.Count && i < _list.Items.Count; i++)
        {
            var on = !none && movableOnly && !_items[i].SkipSuggested && !_items[i].IsJunction;
            _list.SetItemChecked(i, on);
        }
    }

    private void RunMigrate()
    {
        if (_drive.SelectedItem is not DriveItem drive)
        {
            MessageBox.Show(this,
                AppLang.L("请选择目标磁盘。", "Select a target drive."),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var picked = new List<ProgramFilesMigrateHelper.FolderItem>();
        for (var i = 0; i < _items.Count && i < _list.Items.Count; i++)
        {
            if (!_list.GetItemChecked(i)) continue;
            if (_items[i].SkipSuggested || _items[i].IsJunction) continue;
            picked.Add(_items[i]);
        }

        if (picked.Count == 0)
        {
            MessageBox.Show(this,
                AppLang.L("没有可迁移的勾选项。", "Nothing movable is checked."),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            this,
            AppLang.L(
                "将把 " + picked.Count + " 个目录迁到 " + drive.Root.TrimEnd('\\') +
                "，并在 C 盘原路径建立目录联接。\r\n请先彻底退出对应软件（含托盘）。\r\n若联接失败会尝试回滚；迁后仍打不开的请重装到目标盘。",
                "Move " + picked.Count + " folders to " + drive.Root.TrimEnd('\\') +
                " and leave junctions on C:.\r\nFully quit those apps first.\r\nFailed junctions roll back; reinstall to the target drive if an app still won't start."),
            Text,
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.OK) return;

        try
        {
            UseWaitCursor = true;
            _migrate.Enabled = false;
            ProgramFilesMigrateHelper.MoveResult result;
            using (ApplyLog.PushContext(AppLang.L("迁移已安装软件", "Move installed programs")))
            {
                result = ProgramFilesMigrateHelper.MoveSelected(picked, drive.Root, name =>
                {
                    _status.Text = AppLang.L("正在迁移：", "Moving: ") + name;
                    _status.Update();
                });
            }

            try
            {
                DefaultInstallPathHelper.Apply(
                    DefaultInstallPathHelper.BuildForDrive(drive.Root), createFolders: true);
            }
            catch
            {
                /* 迁目录成功仍应改默认路径；失败不挡结果 */
            }

            Reload();
            var msg = AppLang.L(
                $"完成：迁走 {result.Moved}，跳过 {result.Skipped}，失败 {result.Failed}。",
                $"Done: moved {result.Moved}, skipped {result.Skipped}, failed {result.Failed}.");
            if (result.Errors.Count > 0)
                msg += "\r\n" + string.Join("\r\n", result.Errors.Take(8));
            _status.Text = msg.Replace("\r\n", "  ");
            MessageBox.Show(this, msg, Text,
                MessageBoxButtons.OK,
                result.Failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _status.Text = AppLang.L("迁移失败。", "Move failed.");
        }
        finally
        {
            UseWaitCursor = false;
            _migrate.Enabled = _drive.Items.Count > 0;
        }
    }

    private static string FormatBytes(long bytes)
    {
        const double kb = 1024, mb = kb * 1024, gb = mb * 1024, tb = gb * 1024;
        if (bytes >= tb) return (bytes / tb).ToString("0.#") + " TB";
        if (bytes >= gb) return (bytes / gb).ToString("0.#") + " GB";
        if (bytes >= mb) return (bytes / mb).ToString("0.#") + " MB";
        if (bytes >= kb) return (bytes / kb).ToString("0") + " KB";
        return bytes + " B";
    }

    private sealed class DriveItem
    {
        public string Root { get; }
        public string Display { get; }
        public DriveItem(string root, string display)
        {
            Root = root;
            Display = display;
        }

        public override string ToString() => Display;
    }
}
