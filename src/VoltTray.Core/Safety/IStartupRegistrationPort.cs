using VoltTray.Shared;

namespace VoltTray.Core.Safety;

public interface IStartupRegistrationPort
{
    bool IsEnabled();
    Result SetEnabled(bool enabled, string? executablePath = null);
}
