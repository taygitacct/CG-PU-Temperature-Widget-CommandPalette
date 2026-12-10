using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace CGPUTemperatureWidget.Hardware;

public sealed class TemperatureSnapshot
{
    public double? CpuCelsius { get; init; }
    public double? GpuCelsius { get; init; }
    public string CpuName { get; init; } = "CPU";
    public string GpuName { get; init; } = "GPU";
    public DateTime UpdatedAt { get; init; } = DateTime.Now;
}

internal sealed class BridgePayload
{
    public double? CpuCelsius { get; set; }
    public double? GpuCelsius { get; set; }
    public string? CpuName { get; set; }
    public string? GpuName { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class TemperatureService : IDisposable
{
    private static readonly string BridgeDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "CGPUTemperatureWidget");
    private static readonly string BridgePath = Path.Combine(BridgeDir, "temps.json");
    private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "cgpu_cmdpal_ext.log");

    private readonly Computer _computer;
    private readonly object _lock = new();
    private readonly CancellationTokenSource _cts = new();
    private TemperatureSnapshot _latest = new();
    private bool _useFahrenheit;

    public event Action? Updated;

    public static void Log(string msg)
    {
        try
        {
            File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss} {msg}{Environment.NewLine}");
        }
        catch
        {
        }
    }

    public bool UseFahrenheit
    {
        get => _useFahrenheit;
        set
        {
            _useFahrenheit = value;
            Updated?.Invoke();
        }
    }

    public TemperatureSnapshot Latest
    {
        get
        {
            lock (_lock)
            {
                return _latest;
            }
        }
    }

    public TemperatureService()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
        };
        try
        {
            _computer.Open();
        }
        catch (Exception ex)
        {
            Log($"Computer.Open() failed: {ex.Message}");
        }
        RefreshNow();
        _ = Task.Run(PollLoopAsync);
    }

    public static void RunElevatedHelper()
    {
        Directory.CreateDirectory(BridgeDir);
        var computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
        };
        computer.Open();

        try
        {
            while (true)
            {
                try
                {
                    var snap = ReadHardware(computer);
                    var payload = new BridgePayload
                    {
                        CpuCelsius = snap.CpuCelsius,
                        GpuCelsius = snap.GpuCelsius,
                        CpuName = snap.CpuName,
                        GpuName = snap.GpuName,
                        UpdatedUtc = DateTime.UtcNow,
                    };
                    string json = JsonSerializer.Serialize(payload);
                    string tmp = BridgePath + ".tmp";
                    File.WriteAllText(tmp, json);
                    File.Move(tmp, BridgePath, overwrite: true);
                }
                catch (Exception ex)
                {
                    Log($"Helper loop error: {ex.Message}");
                }
                Thread.Sleep(2000);
            }
        }
        finally
        {
            computer.Close();
        }
    }

    public void RefreshNow()
    {
        try
        {
            var snap = ReadHardware(_computer);

            if (snap.CpuCelsius is null || snap.GpuCelsius is null)
            {
                var bridged = TryReadBridge();
                if (bridged is not null)
                {
                    snap = new TemperatureSnapshot
                    {
                        CpuCelsius = snap.CpuCelsius ?? bridged.CpuCelsius,
                        GpuCelsius = snap.GpuCelsius ?? bridged.GpuCelsius,
                        CpuName = snap.CpuCelsius is null && bridged.CpuName is not null ? bridged.CpuName : snap.CpuName,
                        GpuName = snap.GpuCelsius is null && bridged.GpuName is not null ? bridged.GpuName : snap.GpuName,
                        UpdatedAt = DateTime.Now,
                    };
                }
            }

            lock (_lock)
            {
                _latest = snap;
            }

            Updated?.Invoke();
        }
        catch (Exception ex)
        {
            Log($"RefreshNow error: {ex.Message}");
        }
    }

    private static TemperatureSnapshot? TryReadBridge()
    {
        try
        {
            if (!File.Exists(BridgePath)) return null;
            using var fs = new FileStream(BridgePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            string json = sr.ReadToEnd();
            var payload = JsonSerializer.Deserialize<BridgePayload>(json);
            if (payload is null) return null;
            if ((DateTime.UtcNow - payload.UpdatedUtc).TotalSeconds > 15) return null;

            return new TemperatureSnapshot
            {
                CpuCelsius = payload.CpuCelsius,
                GpuCelsius = payload.GpuCelsius,
                CpuName = payload.CpuName ?? "CPU",
                GpuName = payload.GpuName ?? "GPU",
                UpdatedAt = DateTime.Now,
            };
        }
        catch
        {
            return null;
        }
    }

    private static TemperatureSnapshot ReadHardware(Computer computer)
    {
        double? cpuTemp = null;
        double? gpuTemp = null;
        string cpuName = "CPU";
        string gpuName = "GPU";
        int gpuPriority = -1;

        foreach (IHardware hw in computer.Hardware)
        {
            hw.Update();
            foreach (IHardware sub in hw.SubHardware)
            {
                sub.Update();
            }

            if (hw.HardwareType == HardwareType.Cpu)
            {
                cpuName = hw.Name;
                cpuTemp = PickCpuTemp(hw);
            }
            else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            {
                double? temp = PickGpuTemp(hw);
                if (temp is not null)
                {
                    int prio = hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd ? 2 : 1;
                    if (prio > gpuPriority)
                    {
                        gpuTemp = temp;
                        gpuName = hw.Name;
                        gpuPriority = prio;
                    }
                }
            }
        }

        return new TemperatureSnapshot
        {
            CpuCelsius = cpuTemp,
            GpuCelsius = gpuTemp,
            CpuName = cpuName,
            GpuName = gpuName,
            UpdatedAt = DateTime.Now,
        };
    }

    public string FormatTemp(double? celsius)
    {
        if (celsius is null)
        {
            return _useFahrenheit ? "--°F" : "--°C";
        }
        if (_useFahrenheit)
        {
            double f = celsius.Value * 9.0 / 5.0 + 32.0;
            return $"{f:F0}°F";
        }
        return $"{celsius.Value:F0}°C";
    }

    private async Task PollLoopAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(_cts.Token))
            {
                RefreshNow();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static List<ISensor> GetTempSensors(IHardware hw)
    {
        var list = new List<ISensor>();
        foreach (ISensor s in hw.Sensors)
        {
            if (s.SensorType == SensorType.Temperature && s.Value.HasValue)
            {
                list.Add(s);
            }
        }
        foreach (IHardware sub in hw.SubHardware)
        {
            foreach (ISensor s in sub.Sensors)
            {
                if (s.SensorType == SensorType.Temperature && s.Value.HasValue)
                {
                    list.Add(s);
                }
            }
        }
        return list;
    }

    private static double? PickCpuTemp(IHardware hw)
    {
        var sensors = GetTempSensors(hw);
        if (sensors.Count == 0) return null;

        string[] preferred =
        [
            "Core (Tctl/Tdie)",
            "Tctl/Tdie",
            "CPU Package",
            "Package",
            "Core Max",
            "CCD1 (Tdie)"
        ];

        foreach (string name in preferred)
        {
            var match = sensors.FirstOrDefault(s => s.Name == name);
            if (match?.Value is not null)
            {
                return match.Value.Value;
            }
        }

        var coreSensors = sensors.Where(s => s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)).ToList();
        if (coreSensors.Count > 0)
        {
            return coreSensors.Average(s => (double)s.Value!.Value);
        }

        return sensors[0].Value;
    }

    private static double? PickGpuTemp(IHardware hw)
    {
        var sensors = GetTempSensors(hw);
        if (sensors.Count == 0) return null;

        string[] preferred = ["GPU Core", "GPU Hot Spot", "GPU Memory Junction"];
        foreach (string name in preferred)
        {
            var match = sensors.FirstOrDefault(s => s.Name == name);
            if (match?.Value is not null)
            {
                return match.Value.Value;
            }
        }

        return sensors[0].Value;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        try
        {
            _computer.Close();
        }
        catch
        {
        }
    }
}
