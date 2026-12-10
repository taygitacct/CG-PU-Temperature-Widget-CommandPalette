using CGPUTemperatureWidget.Hardware;
using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;

namespace CGPUTemperatureWidget;

public class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            TemperatureService.Log("COM server starting...");
            ComServer server = new();
            using ManualResetEvent extensionDisposedEvent = new(false);

            CgPuExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<CgPuExtension, IExtension>(() => extensionInstance);
            server.Start();
            TemperatureService.Log("COM server started.");

            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
            TemperatureService.Log("COM server stopped.");
        }
        else if (args.Length > 0 && args[0] == "--sensor-helper")
        {
            TemperatureService.RunElevatedHelper();
        }
        else
        {
            Console.WriteLine("CG-PU Temperature Widget is a PowerToys Command Palette extension.");
            Console.WriteLine("Install and enable it in PowerToys Command Palette -> Dock.");
        }
    }
}
