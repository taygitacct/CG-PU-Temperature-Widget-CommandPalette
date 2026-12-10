using CGPUTemperatureWidget.Hardware;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CGPUTemperatureWidget;

public sealed partial class CgPuCommandsProvider : CommandProvider
{
    private readonly TemperatureService _service;
    private readonly TempOverviewPage _overviewPage;
    private readonly TempDockBandItem _cpuDockItem;
    private readonly TempDockBandItem _gpuDockItem;
    private readonly ICommandItem[] _commands;
    private readonly ICommandItem[] _dockBands;

    public CgPuCommandsProvider()
    {
        Id = "gemini.cgpu.temperature.widget";
        DisplayName = "CG-PU Temperature Widget";

        _service = new TemperatureService();
        _overviewPage = new TempOverviewPage(_service);
        _cpuDockItem = new TempDockBandItem(_service, _overviewPage, isCpu: true);
        _gpuDockItem = new TempDockBandItem(_service, _overviewPage, isCpu: false);

        _commands =
        [
            new CommandItem(_overviewPage)
            {
                Title = DisplayName,
                Subtitle = "Live CPU & GPU temperatures (PawnIO)",
            }
        ];

        var dockBand = new WrappedDockItem(
            [_cpuDockItem, _gpuDockItem],
            "gemini.cgpu.temperature.widget.dock",
            DisplayName);

        _dockBands = [dockBand];
        TemperatureService.Log("CgPuCommandsProvider initialized.");
    }

    public override ICommandItem[] TopLevelCommands()
    {
        TemperatureService.Log("TopLevelCommands() called.");
        return _commands;
    }

    public override ICommandItem[]? GetDockBands()
    {
        TemperatureService.Log($"GetDockBands() called -> returning {_dockBands.Length} band(s).");
        return _dockBands;
    }

    public override ICommandItem? GetCommandItem(string id)
    {
        if (id == "gemini.cgpu.temperature.widget.dock" || id == "gemini.cgpu.temperature.widget.dock.v2")
        {
            TemperatureService.Log($"GetCommandItem({id}) -> returning _dockBands[0]");
            return _dockBands[0];
        }
        var band = _dockBands.FirstOrDefault(b => b.Command?.Id == id);
        if (band is not null)
        {
            TemperatureService.Log($"GetCommandItem({id}) -> returning matching band");
            return band;
        }
        if (id == _cpuDockItem.Command?.Id)
        {
            TemperatureService.Log($"GetCommandItem({id}) -> returning _cpuDockItem");
            return _cpuDockItem;
        }
        var cmd = _commands.FirstOrDefault(c => c.Command?.Id == id);
        TemperatureService.Log($"GetCommandItem({id}) -> {(cmd is not null ? "returning _command" : "null")}");
        return cmd;
    }

    public override void Dispose()
    {
        _service.Dispose();
        base.Dispose();
    }
}

internal sealed partial class TempDockBandItem : ListItem
{
    private readonly TemperatureService _service;
    private readonly bool _isCpu;

    public TempDockBandItem(TemperatureService service, IPage overviewPage, bool isCpu)
        : base(overviewPage)
    {
        _service = service;
        _isCpu = isCpu;
        Icon = new IconInfo(isCpu ? "" : "");
        UpdateDisplay();
        _service.Updated += UpdateDisplay;
    }

    private void UpdateDisplay()
    {
        var snap = _service.Latest;
        Title = _isCpu
            ? $"CPU {_service.FormatTemp(snap.CpuCelsius)}"
            : $"GPU {_service.FormatTemp(snap.GpuCelsius)}";
    }
}

internal sealed partial class TempOverviewPage : ListPage
{
    private readonly TemperatureService _service;

    public TempOverviewPage(TemperatureService service)
    {
        _service = service;
        Id = "gemini.cgpu.temperature.widget.overview";
        Name = "CG-PU Temperature Widget";
        Title = "CG-PU Temperature Widget";
        _service.Updated += () => RaiseItemsChanged(0);
    }

    public override IListItem[] GetItems()
    {
        var snap = _service.Latest;
        string unitLabel = _service.UseFahrenheit ? "Switch to Celsius (°C)" : "Switch to Fahrenheit (°F)";

        return
        [
            new ListItem(new RefreshTempCommand(_service))
            {
                Title = $"CPU: {_service.FormatTemp(snap.CpuCelsius)}",
                Subtitle = snap.CpuCelsius is null
                    ? $"{snap.CpuName} (Run install-cpu-helper.ps1 as Admin for PawnIO CPU temps)"
                    : $"{snap.CpuName} • Updated {snap.UpdatedAt:HH:mm:ss}",
            },
            new ListItem(new RefreshTempCommand(_service))
            {
                Title = $"GPU: {_service.FormatTemp(snap.GpuCelsius)}",
                Subtitle = $"{snap.GpuName} • Updated {snap.UpdatedAt:HH:mm:ss}",
            },
            new ListItem(new ToggleUnitCommand(_service))
            {
                Title = unitLabel,
                Subtitle = "Toggle temperature unit for Dock and Command Palette",
            },
        ];
    }
}

internal sealed partial class RefreshTempCommand : InvokableCommand
{
    private readonly TemperatureService _service;

    public RefreshTempCommand(TemperatureService service)
    {
        _service = service;
        Id = "gemini.cgpu.temperature.widget.refresh";
        Name = "Refresh Temperatures";
    }

    public override ICommandResult Invoke()
    {
        _service.RefreshNow();
        return CommandResult.KeepOpen();
    }
}

internal sealed partial class ToggleUnitCommand : InvokableCommand
{
    private readonly TemperatureService _service;

    public ToggleUnitCommand(TemperatureService service)
    {
        _service = service;
        Id = "gemini.cgpu.temperature.widget.toggleunit";
        Name = "Toggle °C / °F";
    }

    public override ICommandResult Invoke()
    {
        _service.UseFahrenheit = !_service.UseFahrenheit;
        return CommandResult.KeepOpen();
    }
}
