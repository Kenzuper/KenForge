using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KenForge.Services;

namespace KenForge;

public partial class MainWindow : Window
{
    private const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
    private PerformanceCounter? _cpu;
    private readonly AppState _state = AppState.Load();

    public MainWindow()
    {
        InitializeComponent();
        try { _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); _cpu.NextValue(); }
        catch { _cpu = null; }
        _timer.Tick += (_, _) => RefreshStatus();
        _timer.Start();
        Log("KenForge siap. Buka emulator, lalu tekan BOOST.");
        RefreshStatus();
    }

    private void Log(string msg)
    {
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        LogBox.ScrollToEnd();
    }

    private void RefreshStatus()
    {
        var emus = Emulators.Find();
        EmuText.Text = emus.Count == 0
            ? "Emulator: tidak terdeteksi"
            : "Emulator: " + string.Join(", ", emus.Select(e => e.Name).Distinct()) + $"  ({emus.Count} proses)";
        foreach (var e in emus) e.Proc.Dispose();

        double cpu = _cpu?.NextValue() ?? 0;
        CpuBar.Value = Math.Min(100, cpu);
        CpuText.Text = $"CPU  {cpu:0}%";
        var (used, total, pct) = Native.Memory();
        RamBar.Value = pct;
        RamText.Text = $"RAM  {pct:0}%   ({used:0.0} / {total:0.0} GB)";
    }

    private int SelectedFps() =>
        int.Parse(FpsPanel.Children.OfType<RadioButton>().First(r => r.IsChecked == true).Tag.ToString()!);

    private void Boost_Click(object sender, RoutedEventArgs e)
    {
        if (ChkPower.IsChecked == true)
        {
            var cur = Native.ActivePowerGuid();
            if (cur != null && cur != HighPerf && _state.PrevPower == null) _state.PrevPower = cur;
            var (code, _) = Native.Run("powercfg", "/setactive SCHEME_MIN");
            Log(code == 0 ? "Power plan: High Performance aktif." : "Power plan gagal diubah.");
        }

        if (ChkPrio.IsChecked == true)
        {
            var emus = Emulators.Find();
            if (emus.Count == 0) Log("Prioritas: tidak ada emulator berjalan.");
            int ok = 0;
            foreach (var (proc, _) in emus)
            {
                try { proc.PriorityClass = ProcessPriorityClass.High; _state.PrioPids.Add(proc.Id); ok++; }
                catch (Exception ex) { Log($"Prioritas PID {proc.Id} ditolak ({ex.GetType().Name})."); }
                proc.Dispose();
            }
            if (ok > 0) Log($"Prioritas High diterapkan ke {ok} proses.");
        }

        if (ChkConf.IsChecked == true)
        {
            var conf = BlueStacksConf.Find();
            if (conf == null) Log("BlueStacks 5 tidak ditemukan, batas FPS dilewati.");
            else if (Emulators.Find().Any(x => x.Name == "BlueStacks"))
                Log("Tutup BlueStacks dulu agar bluestacks.conf bisa diubah, lalu BOOST lagi.");
            else
            {
                try
                {
                    var (backup, n) = BlueStacksConf.SetFps(conf, SelectedFps());
                    if (backup == null) Log("Tidak ada key fps di bluestacks.conf; tidak ada yang diubah.");
                    else
                    {
                        _state.Conf = conf; _state.ConfBackup = backup;
                        Log($"Batas FPS {SelectedFps()} diterapkan ke {n} instance. Backup dibuat.");
                        Log("Nyalakan ulang BlueStacks agar berlaku.");
                    }
                }
                catch (Exception ex) { Log("Gagal ubah conf: " + ex.Message); }
            }
        }
        _state.Save();
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_state.PrevPower != null)
        {
            Native.Run("powercfg", "/setactive " + _state.PrevPower);
            Log("Power plan dikembalikan.");
            _state.PrevPower = null;
        }

        foreach (int pid in _state.PrioPids)
        {
            try { using var p = Process.GetProcessById(pid); p.PriorityClass = ProcessPriorityClass.Normal; }
            catch { }
        }
        _state.PrioPids.Clear();
        Log("Prioritas proses dikembalikan ke Normal.");

        if (_state.Conf != null && _state.ConfBackup != null && File.Exists(_state.ConfBackup))
        {
            if (Emulators.Find().Any(x => x.Name == "BlueStacks"))
                Log("Tutup BlueStacks, lalu RESTORE lagi untuk mengembalikan conf.");
            else
            {
                try
                {
                    File.Copy(_state.ConfBackup, _state.Conf, true);
                    Log("bluestacks.conf dikembalikan dari backup.");
                    _state.Conf = null; _state.ConfBackup = null;
                }
                catch (Exception ex) { Log("Gagal restore conf: " + ex.Message); }
            }
        }
        _state.Save();
    }
}
