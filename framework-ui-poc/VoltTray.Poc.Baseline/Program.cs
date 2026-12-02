using VoltTray.Poc.Baseline.Hosting;

namespace VoltTray.Poc.Baseline;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args) => BaselineApplication.Run(args);
}
