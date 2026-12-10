using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;

namespace CGPUTemperatureWidget;

[ComVisible(true)]
[Guid("E7A4B210-9F4C-4B8E-A123-7C9D0E8F1A01")]
[ComDefaultInterface(typeof(IExtension))]
public sealed partial class CgPuExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;
    private readonly CgPuCommandsProvider _provider = new();

    public CgPuExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType)
    {
        CGPUTemperatureWidget.Hardware.TemperatureService.Log($"GetProvider({providerType})");
        return providerType switch
        {
            ProviderType.Commands => _provider,
            _ => null,
        };
    }

    public void Dispose()
    {
        _provider.Dispose();
        _extensionDisposedEvent.Set();
    }
}
