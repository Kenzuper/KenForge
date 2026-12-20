using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KenForge.Services;

namespace KenForge;

public record ProcRow(string Name, string Pid, string Ram, string Extra);

public partial class MainWindow : Window
{
    private const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    private static readonly Brush MutedBrush = new SolidColorBrush(Color.FromRgb(0x8B, 0x94, 0x9E));
    private static readonly Brush LightBrush = new SolidColorBrush(Color.FromRgb(0xE6, 0xED, 0xF3));
    private static readonly Brush LineBrush = new SolidColorBrush(Color.FromRgb(0x21, 0x26, 0x2D));
    private static readonly Brush AccentBrush = new SolidColorBrush(Color.FromRgb(0x00, 0xD0, 0x84));

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
    private readonly AppState _st = AppState.Load();
    private readonly HashSet<int> _autoDone = new();
    private PerformanceCounter? _cpu;
    private int _tick;
    private bool _ready;

    public MainWindow()
    {
        InitializeComponent();

        try { _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); _cpu.NextValue(); }
        catch { _cpu = null; }

        CpuGraph.Stroke = AccentBrush;
        CpuGraph.Capacity = 60;
        RamGraph.Stroke = new SolidColorBrush(Color.FromRgb(0x58, 0xA6, 0xFF));
        RamGraph.Capacity = 60;

        ChkAuto.IsChecked = _st.AutoPriority;
        BsPath.Text = BlueStacksConf.Find() ?? "BlueStacks 5 tidak ditemukan di komputer ini.";
        StatusAdmin.Text = Native.IsAdmin() ? "Administrator" : "Tanpa hak Administrator";

        SourceInitialized += (_, _) => Native.DarkTitleBar(new WindowInteropHelper(this).Handle);

        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        _ready = true;
        ShowPage("Dash");
        Log("KenForge siap. Buka emulator, lalu jalankan Boost.");
        Tick();
    }

    // ---------- navigasi ----------

    private void ShowPage(string tag)
    {
        var map = new Dictionary<string, FrameworkElement>
        {
            ["Dash"] = PageDash, ["Boost"] = PageBoost, ["Emu"] = PageEmu,
            ["Clean"] = PageClean, ["Sys"] = PageSys, ["Log"] = PageLog
        };
        foreach (var kv in map)
            kv.Value.Visibility = kv.Key == tag ? Visibility.Visible : Visibility.Collapsed;
        if (tag == "Sys") BuildSys();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        ShowPage((string)((RadioButton)sender).Tag);
    }

    private void Log(string msg)
    {
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        LogBox.ScrollToEnd();
        StatusMsg.Text = msg;
    }

    // ---------- pembaruan berkala ----------

    private void Tick()
    {
        _tick++;

        double cpu = 0;
        try { cpu = _cpu?.NextValue() ?? 0; } catch { }
        var (used, total, pct) = Native.Memory();
        CpuGraph.Push(cpu);
        RamGraph.Push(pct);
        StatCpu.Text = $"{cpu:0}%";
        StatCpuSub.Text = $"{Environment.ProcessorCount} core logis";
        StatRam.Text = $"{pct:0}%";
        StatRamSub.Text = $"{used:0.0} / {total:0.0} GB";

        var emus = Emulators.Find();
        var rows = new List<ProcRow>();
        foreach (var (p, name) in emus)
        {
            string prio = "-";
            try { prio = p.PriorityClass.ToString(); } catch { }

            if (_st.AutoPriority && !_autoDone.Contains(p.Id))
            {
                try
                {
                    if (p.PriorityClass != ProcessPriorityClass.High) p.PriorityClass = ProcessPriorityClass.High;
                    if (!_st.PrioPids.Contains(p.Id)) _st.PrioPids.Add(p.Id);
                    prio = "High";
                    Log($"Auto: prioritas {name} (PID {p.Id}) dinaikkan ke High.");
                }
                catch { }
                _autoDone.Add(p.Id);
            }

            long ramMb = 0;
            try { ramMb = p.WorkingSet64 / 1048576; } catch { }
            rows.Add(new ProcRow($"{name}  ({p.ProcessName})", p.Id.ToString(), ramMb + " MB", prio));
            p.Dispose();
        }
        EmuList.ItemsSource = rows;
        EmuEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var names = rows.Count == 0 ? new List<string>() : emus.Select(x => x.Name).Distinct().ToList();
        StatEmu.Text = names.Count.ToString();
        StatEmuSub.Text = names.Count == 0 ? "tidak terdeteksi" : string.Join(", ", names);

        StatBoost.Text = _st.Boosted ? "ON" : "OFF";
        StatBoost.Foreground = _st.Boosted ? AccentBrush : MutedBrush;
        StatBoostSub.Text = _st.Boosted ? "tweak aktif" : "belum dijalankan";

        if (_tick % 2 == 1 && PageDash.Visibility == Visibility.Visible)
        {
            var list = new List<(long ws, ProcRow row)>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    long ws = p.WorkingSet64;
                    string pr = "-";
                    try { pr = p.PriorityClass.ToString(); } catch { }
                    list.Add((ws, new ProcRow(p.ProcessName, p.Id.ToString(), (ws / 1048576) + " MB", pr)));
                }
                catch { }
                finally { p.Dispose(); }
            }
            TopList.ItemsSource = list.OrderByDescending(x => x.ws).Take(8).Select(x => x.row).ToList();
        }
    }

    // ---------- boost ----------

    private int SetEmuPriority(ProcessPriorityClass cls)
    {
        int ok = 0;
        foreach (var (p, _) in Emulators.Find())
        {
            try
            {
                p.PriorityClass = cls;
                ok++;
                if (cls == ProcessPriorityClass.High && !_st.PrioPids.Contains(p.Id)) _st.PrioPids.Add(p.Id);
            }
            catch (Exception ex) { Log($"PID {p.Id}: prioritas ditolak ({ex.GetType().Name}). Jalankan sebagai Administrator."); }
            p.Dispose();
        }
        return ok;
    }

    private async Task<string> TrimRam()
    {
        var before = Native.Memory();
        int count = await Task.Run(() =>
        {
            int c = 0;
            int me = Environment.ProcessId;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id > 4 && p.Id != me && !Emulators.IsEmulator(p.ProcessName) && Native.Trim(p)) c++;
                }
                catch { }
                finally { p.Dispose(); }
            }
            return c;
        });
        await Task.Delay(600);
        var after = Native.Memory();
        double freedMb = Math.Max(0, (before.usedGb - after.usedGb) * 1024);
        return $"{count} proses dirapikan, sekitar {freedMb:0} MB dilepas";
    }

    private async void Boost_Click(object sender, RoutedEventArgs e)
    {
        BoostBtn.IsEnabled = false;
        try
        {
            if (OptRam.IsChecked == true)
                Log("RAM: " + await TrimRam());

            if (OptPower.IsChecked == true)
            {
                var cur = Native.ActivePowerGuid();
                if (cur != null && cur != HighPerf && _st.PrevPower == null) _st.PrevPower = cur;
                var (code, _) = Native.Run("powercfg", "/setactive SCHEME_MIN");
                Log(code == 0 ? "Power plan: High Performance aktif." : "Power plan gagal diubah.");
            }

            if (OptPrio.IsChecked == true)
            {
                int n = SetEmuPriority(ProcessPriorityClass.High);
                Log(n > 0 ? $"Prioritas High diterapkan ke {n} proses emulator." : "Prioritas: tidak ada emulator berjalan.");
            }

            if (OptGpu.IsChecked == true)
            {
                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (p, _) in Emulators.Find())
                {
                    try { var f = p.MainModule?.FileName; if (!string.IsNullOrEmpty(f)) paths.Add(f); } catch { }
                    p.Dispose();
                }
                foreach (var f in paths)
                    RegTweaks.Set(_st, @"Software\Microsoft\DirectX\UserGpuPreferences", f, "GpuPreference=2;");
                Log(paths.Count > 0
                    ? $"GPU performa tinggi diatur untuk {paths.Count} aplikasi emulator. Mulai ulang emulator agar berlaku."
                    : "GPU: tidak ada emulator berjalan, dilewati.");
            }

            if (OptGameMode.IsChecked == true)
            {
                RegTweaks.Set(_st, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
                RegTweaks.Set(_st, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1);
                Log("Game Mode Windows diaktifkan.");
            }

            if (OptDvr.IsChecked == true)
            {
                RegTweaks.Set(_st, @"System\GameConfigStore", "GameDVR_Enabled", 0);
                RegTweaks.Set(_st, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
                Log("Xbox Game DVR dimatikan.");
            }

            _st.Boosted = true;
            _st.Save();
            Log("Boost selesai.");
        }
        catch (Exception ex) { Log("Error: " + ex.Message); }
        finally { BoostBtn.IsEnabled = true; }
    }

    private void RestoreAll_Click(object sender, RoutedEventArgs e)
    {
        if (_st.PrevPower != null)
        {
            Native.Run("powercfg", "/setactive " + _st.PrevPower);
            Log("Power plan dikembalikan.");
            _st.PrevPower = null;
        }

        foreach (int pid in _st.PrioPids)
        {
            try { using var p = Process.GetProcessById(pid); p.PriorityClass = ProcessPriorityClass.Normal; }
            catch { }
        }
        _st.PrioPids.Clear();
        _autoDone.Clear();
        Log("Prioritas proses dikembalikan ke Normal.");

        int reg = RegTweaks.RestoreAll(_st);
        if (reg > 0) Log($"{reg} pengaturan registry dikembalikan ke nilai asli.");

        RestoreConf();
        _st.Boosted = false;
        _st.Save();
    }

    // ---------- emulator ----------

    private void EmuHigh_Click(object sender, RoutedEventArgs e)
    {
        int n = SetEmuPriority(ProcessPriorityClass.High);
        Log(n > 0 ? $"Prioritas High diterapkan ke {n} proses." : "Tidak ada emulator berjalan.");
        _st.Save();
    }

    private void EmuNormal_Click(object sender, RoutedEventArgs e)
    {
        int n = SetEmuPriority(ProcessPriorityClass.Normal);
        Log(n > 0 ? $"Prioritas Normal dikembalikan untuk {n} proses." : "Tidak ada emulator berjalan.");
    }

    private void AutoPrio_Click(object sender, RoutedEventArgs e)
    {
        _st.AutoPriority = ChkAuto.IsChecked == true;
        _autoDone.Clear();
        _st.Save();
        Log(_st.AutoPriority ? "Auto prioritas: aktif." : "Auto prioritas: nonaktif.");
    }

    private int SelectedFps() =>
        int.Parse(FpsPanel.Children.OfType<RadioButton>().First(r => r.IsChecked == true).Tag.ToString()!);

    private void BsApply_Click(object sender, RoutedEventArgs e)
    {
        var conf = BlueStacksConf.Find();
        if (conf == null) { Log("BlueStacks 5 tidak ditemukan."); return; }
        if (Emulators.Find().Any(x => x.Name == "BlueStacks"))
        {
            Log("Tutup BlueStacks dulu agar bluestacks.conf bisa diubah, lalu coba lagi.");
            return;
        }
        try
        {
            int fps = SelectedFps();
            var (backup, n) = BlueStacksConf.SetFps(conf, fps);
            if (backup == null) { Log("Tidak ada key fps di bluestacks.conf, tidak ada yang diubah."); return; }
            _st.Conf = conf;
            _st.ConfBackup = backup;
            _st.Save();
            Log($"Batas FPS {fps} diterapkan ke {n} instance. Backup dibuat. Jalankan ulang BlueStacks.");
        }
        catch (Exception ex) { Log("Gagal mengubah conf: " + ex.Message); }
    }

    private void BsRestore_Click(object sender, RoutedEventArgs e)
    {
        if (!RestoreConf()) Log("Tidak ada backup bluestacks.conf yang bisa dikembalikan.");
    }

    private bool RestoreConf()
    {
        if (_st.Conf == null || _st.ConfBackup == null || !File.Exists(_st.ConfBackup)) return false;
        if (Emulators.Find().Any(x => x.Name == "BlueStacks"))
        {
            Log("Tutup BlueStacks, lalu kembalikan conf lagi.");
            return true;
        }
        try
        {
            File.Copy(_st.ConfBackup, _st.Conf, true);
            Log("bluestacks.conf dikembalikan dari backup.");
            _st.Conf = null;
            _st.ConfBackup = null;
            _st.Save();
        }
        catch (Exception ex) { Log("Gagal restore conf: " + ex.Message); }
        return true;
    }

    // ---------- pembersih ----------

    private static string Fmt(long b) =>
        b >= (1L << 30) ? $"{b / (double)(1L << 30):0.00} GB" : $"{b / (double)(1L << 20):0.0} MB";

    private async void CleanRam_Click(object sender, RoutedEventArgs e)
    {
        RamBtn.IsEnabled = false;
        RamResult.Text = "membersihkan...";
        try
        {
            string r = await TrimRam();
            RamResult.Text = r;
            Log("RAM: " + r);
        }
        catch (Exception ex) { RamResult.Text = "gagal: " + ex.Message; }
        finally { RamBtn.IsEnabled = true; }
    }

    private async void TempScan_Click(object sender, RoutedEventArgs e)
    {
        ScanBtn.IsEnabled = false;
        TempResult.Text = "menghitung...";
        long size = await Task.Run(() => Cleaner.Scan());
        TempResult.Text = "File sementara: " + Fmt(size);
        ScanBtn.IsEnabled = true;
    }

    private async void TempClean_Click(object sender, RoutedEventArgs e)
    {
        TempBtn.IsEnabled = false;
        TempResult.Text = "menghapus...";
        long freed = await Task.Run(() => Cleaner.Clean());
        TempResult.Text = "Terhapus: " + Fmt(freed);
        Log("File sementara terhapus: " + Fmt(freed));
        TempBtn.IsEnabled = true;
    }

    // ---------- sistem ----------

    private void SysRefresh_Click(object sender, RoutedEventArgs e) => BuildSys();

    private void BuildSys()
    {
        SysPanel.Children.Clear();

        void Row(string k, string v)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var a = new TextBlock { Text = k, Foreground = MutedBrush, Margin = new Thickness(0, 8, 0, 8) };
            var b = new TextBlock
            {
                Text = v, Foreground = LightBrush, FontFamily = new FontFamily("Consolas"),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8)
            };
            Grid.SetColumn(b, 1);
            g.Children.Add(a);
            g.Children.Add(b);
            SysPanel.Children.Add(new Border
            {
                BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = g
            });
        }

        var (_, total, _) = Native.Memory();
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        Row("Prosesor", Native.CpuName());
        Row("Core logis", Environment.ProcessorCount.ToString());
        Row("Kartu grafis", Native.GpuNames());
        Row("RAM terpasang", $"{total:0.0} GB");
        Row("Sistem operasi", RuntimeInformation.OSDescription);
        Row("Power plan aktif", Native.ActivePlanName());
        Row("Hak akses", Native.IsAdmin() ? "Administrator" : "Pengguna biasa");
        Row("Waktu menyala", $"{(int)up.TotalHours} jam {up.Minutes} menit");
        Row("Folder data KenForge", AppState.Dir);
    }

    // ---------- log ----------

    private void LogCopy_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(LogBox.Text); } catch { }
    }

    private void LogClear_Click(object sender, RoutedEventArgs e) => LogBox.Clear();
}
