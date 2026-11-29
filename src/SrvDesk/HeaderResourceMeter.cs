using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace SrvDesk;

/// <summary>本机 IP · CPU / 内存 / 系统盘占用（纯文字，单行不换行）。</summary>
internal sealed class HeaderResourceMeter : Panel
{
    private readonly SingleLineLabel _text = new()
    {
        Dock = DockStyle.Fill,
        ForeColor = AppTheme.TextMute,
        Font = UiFit.UiFont,
        TextAlign = ContentAlignment.MiddleLeft,
        BackColor = Color.Transparent,
        Text = "…",
        AutoEllipsis = false,
    };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private PerformanceCounter? _cpu;
    private bool _cpuPrimed;
    private readonly string _systemDrive;
    private ToolTip? _toolTip;
    private bool _disposed;
    private bool _refreshing;
    private bool _cpuInitialized;
    private string _ipText = "…";
    private string _ipTip = "";
    private int _ipRefreshCountdown;

    public HeaderResourceMeter()
    {
        Width = 480;
        Height = UiFit.ControlHeight(UiFit.UiFont);
        BackColor = Color.Transparent;
        DoubleBuffered = true;

        _systemDrive = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? "C:";
        Controls.Add(_text);

        _timer.Tick += (_, _) => RefreshValues();
        HandleCreated += (_, _) =>
        {
            RefreshValues();
            _timer.Start();
        };
        Disposed += (_, _) => Cleanup();
    }

    /// <summary>按底栏单行高度垂直居中；从左侧 left 起排，右侧不超过 rightLimit。</summary>
    public void LayoutInBottomBar(Control host, int left, int rightLimit)
    {
        if (host is null) return;
        Height = UiFit.ControlHeight(_text.Font);
        var maxW = Math.Max(UiScale.S(160), rightLimit - left);
        if (Width > maxW)
            Width = maxW;
        Left = Math.Max(0, left);
        Top = Math.Max(0, (host.ClientSize.Height - Height) / 2);
        Anchor = AnchorStyles.Top | AnchorStyles.Left;
        Tag = rightLimit;
    }

    /// <summary>兼容旧调用：靠右预留 rightReserve。</summary>
    public void LayoutInBottomBar(Control host, int rightReserve) =>
        LayoutInBottomBar(host, Math.Max(8, host.ClientSize.Width - Width - Math.Max(0, rightReserve)), host.ClientSize.Width - Math.Max(0, rightReserve));

    private void TryCreateCpuCounter()
    {
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true);
            _ = _cpu.NextValue();
            _cpuPrimed = false;
        }
        catch
        {
            _cpu = null;
        }
    }

    private async void RefreshValues()
    {
        if (_disposed || !IsHandleCreated || _refreshing || !Visible ||
            FindForm()?.WindowState == FormWindowState.Minimized) return;
        _refreshing = true;
        try
        {
            var sample = await Task.Run(() =>
            {
                if (!_cpuInitialized)
                {
                    _cpuInitialized = true;
                    TryCreateCpuCounter();
                }

                if (--_ipRefreshCountdown <= 0)
                    RefreshIp(force: false);

                float cpu = 0;
                if (_cpu is not null)
                {
                    try
                    {
                        var v = _cpu.NextValue();
                        if (!_cpuPrimed)
                        {
                            _cpuPrimed = true;
                            v = 0;
                        }
                        cpu = Math.Max(0, Math.Min(100, v));
                    }
                    catch
                    {
                        cpu = 0;
                    }
                }

                GetMemory(out var memLoad, out var usedGb, out var totalGb, out var freeGbMem);
                GetDisk(out var diskLoad, out var freeGb, out var diskTotalGb);

                var cpuUse = (int)Math.Round(Math.Max(0, Math.Min(100, cpu)));
                var cpuFree = Math.Max(0, Math.Min(100, 100 - cpu));
                var memFreePct = totalGb > 0
                    ? Math.Max(0, Math.Min(100, (int)Math.Round(freeGbMem * 100 / totalGb)))
                    : Math.Max(0, 100 - (int)memLoad);

                // 短行：CPU 用占用%；内存/盘用剩余。悬停看完整信息。
                var line =
                    $"{_ipText}  CPU {cpuUse}%  内存剩{freeGbMem:0.0}G  {_systemDrive}剩{freeGb:0.#}G";
                var tip =
                    (_ipTip.Length > 0 ? _ipTip + "\r\n" : "") +
                    $"CPU：占用 {cpu:0.0}% · 空闲 {cpuFree:0.0}%\r\n" +
                    $"内存：剩余 {freeGbMem:0.00} GB（{memFreePct}%）· 已用 {usedGb:0.00} GB / 共 {totalGb:0.00} GB\r\n" +
                    $"系统盘 {_systemDrive}：剩余 {freeGb:0.00} GB / 共 {diskTotalGb:0.00} GB（已用 {diskLoad:0}%）";
                return (Line: line, Tip: tip);
            });
            if (_disposed || !IsHandleCreated) return;
            _text.Text = sample.Line;
            FitWidthToText(sample.Line);
            _toolTip ??= new ToolTip { ShowAlways = true, AutoPopDelay = 8000 };
            _toolTip.SetToolTip(this, sample.Tip);
            _toolTip.SetToolTip(_text, sample.Tip);
        }
        catch
        {
            if (!_disposed) _text.Text = "—";
        }
        finally
        {
            _refreshing = false;
            if (_disposed)
            {
                try { _cpu?.Dispose(); } catch { /* ignore */ }
                _cpu = null;
            }
        }
    }

    private void FitWidthToText(string line)
    {
        try
        {
            const TextFormatFlags flags =
                TextFormatFlags.NoPrefix
                | TextFormatFlags.NoPadding
                | TextFormatFlags.SingleLine;
            var need = TextRenderer.MeasureText(line, _text.Font, new Size(int.MaxValue, int.MaxValue), flags).Width
                       + UiScale.S(16);
            // 短文案约 260；仍按实测加宽，避免裁成省略号
            var next = Math.Max(UiScale.S(260), need);
            if (Parent is not null)
            {
                var rightLimit = Tag is int lim ? lim : Parent.ClientSize.Width - UiScale.S(28);
                var left = (Anchor & AnchorStyles.Left) != 0 ? Left : UiScale.S(12);
                var maxW = Math.Max(UiScale.S(160), rightLimit - left);
                next = Math.Min(next, maxW);
            }

            if (Math.Abs(Width - next) >= 2)
                Width = next;

            if (Parent is not null && (Anchor & AnchorStyles.Left) != 0)
            {
                var rightLimit = Tag is int lim ? lim : Parent.ClientSize.Width - UiScale.S(28);
                var maxW = Math.Max(UiScale.S(160), rightLimit - Left);
                if (Width > maxW)
                    Width = maxW;
            }
            else if (Parent is not null && (Anchor & AnchorStyles.Right) != 0)
            {
                var rightPad = Tag is int reserve ? reserve : UiScale.S(28);
                Left = Math.Max(0, Parent.ClientSize.Width - Width - rightPad);
            }
        }
        catch { /* ignore */ }
    }

    private void RefreshIp(bool force)
    {
        _ipRefreshCountdown = 5; // 约每 5 秒刷新一次
        try
        {
            var primary = "";
            var primaryScore = -1;
            var lines = new List<string>();
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;

                var ips = nic.GetIPProperties().UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .Where(ip => !ip.StartsWith("169.254.", StringComparison.Ordinal))
                    .ToList();
                if (ips.Count == 0) continue;

                lines.Add(nic.Name + "：" + string.Join(" / ", ips));
                var score = nic.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Ethernet => 30,
                    NetworkInterfaceType.GigabitEthernet => 30,
                    NetworkInterfaceType.Wireless80211 => 20,
                    _ => 10,
                };
                // 降低 Tailscale/CGNAT(100.64/10)、常见虚拟网段权重，优先局域网地址
                var candidate = ips[0];
                if (candidate.StartsWith("100.", StringComparison.Ordinal))
                    score -= 15;
                else if (candidate.StartsWith("172.1", StringComparison.Ordinal) ||
                         candidate.StartsWith("172.2", StringComparison.Ordinal) ||
                         candidate.StartsWith("172.3", StringComparison.Ordinal))
                    score -= 5;
                if (score > primaryScore)
                {
                    primaryScore = score;
                    primary = candidate;
                }
            }

            if (primary.Length == 0)
            {
                _ipText = "—";
                _ipTip = "本机 IP：未检测到可用 IPv4";
            }
            else
            {
                _ipText = primary;
                _ipTip = "本机 IP（已连接）：\r\n" + string.Join("\r\n", lines);
            }
        }
        catch
        {
            if (force || _ipText == "…")
            {
                _ipText = "—";
                _ipTip = "本机 IP：读取失败";
            }
        }
    }

    private static void GetMemory(out float loadPct, out double usedGb, out double totalGb, out double freeGb)
    {
        loadPct = 0;
        usedGb = 0;
        totalGb = 0;
        freeGb = 0;
        try
        {
            var st = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (!GlobalMemoryStatusEx(ref st) || st.TotalPhys == 0) return;
            totalGb = st.TotalPhys / (1024d * 1024d * 1024d);
            freeGb = st.AvailPhys / (1024d * 1024d * 1024d);
            usedGb = Math.Max(0, totalGb - freeGb);
            loadPct = st.MemoryLoad;
        }
        catch { /* ignore */ }
    }

    private void GetDisk(out float usedPct, out double freeGb, out double totalGb)
    {
        usedPct = 0;
        freeGb = 0;
        totalGb = 0;
        try
        {
            var root = _systemDrive.EndsWith(":") ? _systemDrive + "\\" : _systemDrive;
            var di = new DriveInfo(root);
            if (!di.IsReady) return;
            totalGb = di.TotalSize / (1024d * 1024d * 1024d);
            freeGb = di.AvailableFreeSpace / (1024d * 1024d * 1024d);
            if (di.TotalSize > 0)
                usedPct = (float)((di.TotalSize - di.AvailableFreeSpace) * 100d / di.TotalSize);
        }
        catch { /* ignore */ }
    }

    private void Cleanup()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Dispose();
        _toolTip?.Dispose();
        if (!_refreshing)
        {
            try { _cpu?.Dispose(); } catch { /* ignore */ }
            _cpu = null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}
