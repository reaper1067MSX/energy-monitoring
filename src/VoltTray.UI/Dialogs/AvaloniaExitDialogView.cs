using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

internal sealed class AvaloniaExitDialogView : IExitDialogView
{
    private readonly IThemeResourceCoordinator _resourceCoordinator;
    private readonly Func<CultureInfo> _cultureProvider;
    private readonly bool _enableNativeDialog;

    public AvaloniaExitDialogView(
        IThemeResourceCoordinator resourceCoordinator,
        Func<CultureInfo>? cultureProvider = null,
        bool enableNativeDialog = false)
    {
        _resourceCoordinator = resourceCoordinator ?? throw new ArgumentNullException(nameof(resourceCoordinator));
        _cultureProvider = cultureProvider ?? (() => UiLocalizationCatalog.ResolvePreferredCulture());
        _enableNativeDialog = enableNativeDialog;
    }

    public Func<UITheme, ExitDialogResult>? MockDialogHandler { get; set; }

    public ExitDialogResult Show(UITheme theme, nint ownerHandle = 0)
        => Show(theme, ownerHandle, upsStateSummary: null);

    public ExitDialogResult Show(UITheme theme, nint ownerHandle, string? upsStateSummary)
    {
        if (MockDialogHandler != null)
        {
            return MockDialogHandler(theme);
        }

        if (!_enableNativeDialog)
        {
            return ExitDialogResult.Cancel;
        }

        return Dispatcher.UIThread.CheckAccess()
            ? ShowCore(theme, upsStateSummary)
            : Dispatcher.UIThread.Invoke(() => ShowCore(theme, upsStateSummary));
    }

    internal ExitDialogWindow CreateWindow(UITheme theme, string? upsStateSummary = null)
    {
        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, theme);
        }

        ExitDialogCopy copy = ExitDialogLocalizationProvider.GetCopy(_cultureProvider(), upsStateSummary);
        return new ExitDialogWindow(copy);
    }

    private ExitDialogResult ShowCore(UITheme theme, string? upsStateSummary)
    {
        ExitDialogWindow window = CreateWindow(theme, upsStateSummary);
        var frame = new DispatcherFrame();
        window.Closed += (_, _) => frame.Continue = false;

        window.Show();
        window.Activate();
        Dispatcher.UIThread.PushFrame(frame);
        return window.Result;
    }
}
