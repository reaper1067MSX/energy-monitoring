namespace VoltTray.Core.Telemetry;

public interface IUserSettingsStore
{
    UserSettings Load();
    void Save(UserSettings settings);
    UpsModelPreset? LoadSelectedModel();
    void SaveSelectedModel(UpsModelPreset preset);
    TrayIconMode? LoadIconMode();
    void SaveIconMode(TrayIconMode mode);
    ThemePreference LoadThemePreference();
    void SaveThemePreference(ThemePreference preference);
}
