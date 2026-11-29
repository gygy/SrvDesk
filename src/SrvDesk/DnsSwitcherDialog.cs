using System.Management;

namespace SrvDesk;

internal sealed class DnsSwitcherDialog : Form, IEmbeddedSettingsPage
{
    private readonly ComboBox _preset = new();
    private readonly TextBox _primary = new();
    private readonly TextBox _secondary = new();
    private readonly CheckedListBox _adapters = new();
    private readonly Label _hint = new();

    private static readonly (string Name, string Dns1, string Dns2)[] Presets =
    [
        ("DHCP（自动获取）", "", ""),
        ("Cloudflare", "1.1.1.1", "1.0.0.1"),
        ("Cloudflare 恶意软件拦截", "1.1.1.2", "1.0.0.2"),
        ("Cloudflare 家庭（恶意+成人）", "1.1.1.3", "1.0.0.3"),
        ("Google", "8.8.8.8", "8.8.4.4"),
        ("Quad9", "9.9.9.9", "149.112.112.112"),
        ("Quad9 ECS", "9.9.9.11", "149.112.112.11"),
        ("阿里 DNS", "223.5.5.5", "223.6.6.6"),
        ("腾讯 DNS", "119.29.29.29", "182.254.116.116"),
        ("114 DNS", "114.114.114.114", "114.114.115.115"),
        ("AdGuard", "94.140.14.14", "94.140.15.15"),
        ("AdGuard 家庭", "94.140.14.15", "94.140.15.16"),
        ("Mullvad Base", "194.242.2.2", "194.242.2.3"),
        ("Mullvad Adblock", "194.242.2.9", "194.242.2.9"),
    ];

    public DnsSwitcherDialog()
    {
        Text = "DNS 设置";
        AppBrand.ApplyWindowIcon(this);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(780, 560);
        MinimumSize = UiScale.Size(780, 520);

        var body = ThemedSettingsChrome.CreateBodyPanel();
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SurfaceCard,
            Padding = new Padding(16),
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderLight);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, UiFit.ControlHeight() + 4));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, UiFit.ControlHeight() + 4));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, UiFit.ControlHeight() + 4));
        form.Height = (UiFit.ControlHeight() + 4) * 3;

        _preset.DropDownStyle = ComboBoxStyle.DropDownList;
        _preset.Dock = DockStyle.Fill;
        foreach (var p in Presets) _preset.Items.Add(p.Name);
        _preset.SelectedIndex = 0;
        _preset.SelectedIndexChanged += (_, _) =>
        {
            var p = Presets[_preset.SelectedIndex];
            _primary.Text = p.Dns1;
            _secondary.Text = p.Dns2;
            _primary.Enabled = _preset.SelectedIndex != 0;
            _secondary.Enabled = _preset.SelectedIndex != 0;
        };
        _primary.Dock = DockStyle.Fill;
        _secondary.Dock = DockStyle.Fill;
        form.Controls.Add(new Label { Text = "预设", AutoSize = true, Padding = new Padding(0, 8, 0, 0), ForeColor = AppTheme.TextHeader }, 0, 0);
        form.Controls.Add(_preset, 1, 0);
        form.Controls.Add(new Label { Text = "首选", AutoSize = true, Padding = new Padding(0, 8, 0, 0), ForeColor = AppTheme.TextHeader }, 0, 1);
        form.Controls.Add(_primary, 1, 1);
        form.Controls.Add(new Label { Text = "备选", AutoSize = true, Padding = new Padding(0, 8, 0, 0), ForeColor = AppTheme.TextHeader }, 0, 2);
        form.Controls.Add(_secondary, 1, 2);

        _hint.Dock = DockStyle.Top;
        _hint.AutoSize = false;
        _hint.Height = 44;
        _hint.ForeColor = AppTheme.TextMute;
        _hint.AutoEllipsis = true;
        _hint.Text = "勾选要改的网卡（虚拟网卡默认不选）";

        var listCap = new Label
        {
            Text = "选择网卡",
            Dock = DockStyle.Top,
            Height = 24,
            Font = UiFit.UiFontButton,
            ForeColor = AppTheme.TextHeader,
        };

        _adapters.Dock = DockStyle.Fill;
        _adapters.CheckOnClick = true;
        _adapters.IntegralHeight = false;
        _adapters.BorderStyle = BorderStyle.FixedSingle;
        _adapters.BackColor = AppTheme.Surface;
        UiBuffer.Enable(_adapters);
        _adapters.HorizontalScrollbar = true;
        _adapters.ItemCheck += (_, _) => _userCheckedAdapters = true;

        var apply = ThemedSettingsChrome.CreateButton("应用到勾选网卡", true);
        UiFit.FitButton(apply, padding: 24);
        apply.Click += (_, _) => ApplyDns();
        var flush = ThemedSettingsChrome.CreateButton("仅刷新缓存", false);
        UiFit.FitButton(flush, padding: 24);
        flush.Margin = new Padding(8, 0, 0, 0);
        flush.Click += (_, _) =>
        {
            HostsFileHelper.FlushDns();
            MessageBox.Show(this, "已刷新 DNS 缓存。", "DNS", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        var more = ThemedSettingsChrome.CreateButton("选择 ▾", false);
        UiFit.FitButton(more, padding: 24);
        more.Margin = new Padding(8, 0, 0, 0);
        var selectMenu = new ContextMenuStrip();
        selectMenu.Items.Add("仅勾选已连接", null, (_, _) => SelectConnectedOnly());
        selectMenu.Items.Add("全选", null, (_, _) => SetAllChecked(true));
        selectMenu.Items.Add("全不选", null, (_, _) => SetAllChecked(false));
        more.Click += (_, _) => selectMenu.Show(more, new Point(0, more.Height));
        var btnH = Math.Max(apply.Height, Math.Max(flush.Height, more.Height));
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = btnH + UiScale.S(16),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            Padding = new Padding(0, 8, 0, 0),
        };
        UiBuffer.ConfigureNoScrollRow(actions);
        actions.Controls.AddRange([apply, flush, more]);

        card.Controls.Add(_adapters);
        card.Controls.Add(actions);
        card.Controls.Add(listCap);
        card.Controls.Add(_hint);
        card.Controls.Add(form);
        body.Controls.Add(card);

        ThemedSettingsChrome.MountEmbedded(
            this,
            "DNS 设置",
            "",
            body,
            "",
            () => RefreshAdapters(preserveChecks: _userCheckedAdapters || _adapters.Items.Count > 0));

        Shown += (_, _) =>
        {
            if (_adapters.Items.Count == 0) RefreshAdapters();
        };
    }

    private bool _userCheckedAdapters;
    private bool _warmLoadSkip;
    private bool _loading;
    private bool _reloadPending;

    public bool ConsumeWarmLoadSkip()
    {
        if (!_warmLoadSkip) return false;
        _warmLoadSkip = false;
        return true;
    }

    public bool SupportsApplyToSystem => false;
    public void ApplyToSystem() { }

    public void RefreshFromSystem()
    {
        RefreshAdapters(preserveChecks: _userCheckedAdapters);
        _warmLoadSkip = true;
    }

    private async void RefreshAdapters(bool preserveChecks = false)
    {
        if (_loading)
        {
            _reloadPending = true;
            return;
        }
        _loading = true;
        _hint.Text = "正在读取网卡…";
        try
        {
            var adapters = await Task.Run(DnsAdapterHelper.ListIpEnabledAdapters);
            if (IsDisposed) return;
            preserveChecks |= _userCheckedAdapters;
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (preserveChecks)
            {
                for (var i = 0; i < _adapters.Items.Count; i++)
                {
                    if (!_adapters.GetItemChecked(i)) continue;
                    if (_adapters.Items[i] is DnsAdapterInfo a && a.SettingId.Length > 0)
                        keep.Add(a.SettingId);
                }
            }

            _adapters.BeginUpdate();
            try
            {
                _adapters.Items.Clear();
                foreach (var a in adapters)
                {
                    var i = _adapters.Items.Add(a);
                    var check = preserveChecks && a.SettingId.Length > 0
                        ? keep.Contains(a.SettingId)
                        : a.IsUp && a.IpEnabled && !a.LikelyVirtual;
                    _adapters.SetItemChecked(i, check);
                }
                if (_adapters.Items.Count == 0)
                    _hint.Text = "未找到已启用 IP 的网卡。";
                else if (preserveChecks)
                    _hint.Text = $"共 {_adapters.Items.Count} 块网卡（已保留你的勾选）。";
                else
                    _hint.Text = $"共 {_adapters.Items.Count} 块网卡。默认勾选已连接的物理网卡；可改选后点「应用到勾选网卡」。";
            }
            finally
            {
                _adapters.EndUpdate();
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed) _hint.Text = "读取网卡失败：" + ex.Message;
        }
        finally
        {
            _loading = false;
            if (_reloadPending && !IsDisposed)
            {
                _reloadPending = false;
                RefreshAdapters(preserveChecks: true);
            }
        }
    }

    private void SelectConnectedOnly()
    {
        _userCheckedAdapters = true;
        for (var i = 0; i < _adapters.Items.Count; i++)
        {
            if (_adapters.Items[i] is DnsAdapterInfo a)
                _adapters.SetItemChecked(i, a.IsUp && a.IpEnabled && !a.LikelyVirtual);
        }
    }

    private void SetAllChecked(bool on)
    {
        _userCheckedAdapters = true;
        for (var i = 0; i < _adapters.Items.Count; i++)
            _adapters.SetItemChecked(i, on);
    }

    private void ApplyDns()
    {
        try
        {
            var indexes = new List<int>();
            var settingIds = new List<string>();
            var names = new List<string>();
            for (var i = 0; i < _adapters.Items.Count; i++)
            {
                if (!_adapters.GetItemChecked(i)) continue;
                if (_adapters.Items[i] is not DnsAdapterInfo a) continue;
                if (!a.IpEnabled)
                    throw new InvalidOperationException($"「{a.Name}」未启用 IP，无法设置 DNS。请先在网络连接中启用该网卡。");
                indexes.Add(a.ConfigIndex);
                if (a.SettingId.Length > 0) settingIds.Add(a.SettingId);
                names.Add(a.Name);
            }

            if (indexes.Count == 0 && settingIds.Count == 0)
                throw new InvalidOperationException("请先勾选要修改的网卡。");

            string[]? servers = null;
            if (_preset.SelectedIndex != 0)
            {
                servers = new[] { _primary.Text.Trim(), _secondary.Text.Trim() }
                    .Where(x => x.Length > 0)
                    .ToArray();
                if (servers.Length == 0) throw new InvalidOperationException("请填写 DNS 地址。");
                foreach (var ip in servers)
                {
                    if (!System.Net.IPAddress.TryParse(ip, out _))
                        throw new InvalidOperationException($"DNS 地址无效：{ip}");
                }
            }

            var dnsText = servers is null ? "自动获取（DHCP）" : string.Join(", ", servers);
            ApplyLog.BeginBatch("DNS 切换");
            using (ApplyLog.PushContext("DNS 设置"))
            {
                ApplyLog.SystemChange(
                    "网卡 DNS（WMI Win32_NetworkAdapterConfiguration.SetDNSServerSearchOrder）",
                    $"预设={_preset.Text}；网卡={string.Join("、", names)}",
                    oldValue: null,
                    newValue: dnsText);
            }
            var count = DnsAdapterHelper.ApplyDns(indexes, settingIds, servers);
            HostsFileHelper.FlushDns();
            RefreshAdapters();
            ApplyLog.WriteApply("DNS 切换", Array.Empty<string>());
            MessageBox.Show(this,
                $"已应用到 {count} 块网卡：\r\n" + string.Join("\r\n", names),
                "DNS 切换", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (ManagementException ex)
        {
            MessageBox.Show(this, "WMI 操作失败：" + ex.Message, "DNS 切换", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "DNS 切换", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
