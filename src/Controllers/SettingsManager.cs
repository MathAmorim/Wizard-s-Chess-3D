using System;
using Godot;
using WizardsChess.AI;
using WizardsChess.UI;

namespace WizardsChess.Controllers;

public sealed class UserSettings
{
    public DisplayScreenMode ScreenMode { get; set; } = DisplayScreenMode.Windowed;
    public bool ShowFps { get; set; } = false;
    public bool ShowHints { get; set; } = true;
    public AiDifficulty Difficulty { get; set; } = AiDifficulty.Medium;
    public bool AudioEnabled { get; set; } = true;
    public float MasterVolume { get; set; } = 1.0f;
    public float AmbientVolume { get; set; } = 0.65f;
    public float SfxVolume { get; set; } = 0.90f;
}

public static class SettingsManager
{
    private const string SettingsPath = "user://settings.cfg";

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok)
        {
            return settings;
        }

        string modeStr = cfg.GetValue("display", "screen_mode", settings.ScreenMode.ToString()).AsString();
        if (Enum.TryParse(modeStr, out DisplayScreenMode parsedMode))
            settings.ScreenMode = parsedMode;

        settings.ShowFps = cfg.GetValue("display", "show_fps", settings.ShowFps).AsBool();
        settings.ShowHints = cfg.GetValue("display", "show_hints", settings.ShowHints).AsBool();

        string diffStr = cfg.GetValue("game", "ai_difficulty", settings.Difficulty.ToString()).AsString();
        if (Enum.TryParse(diffStr, out AiDifficulty parsedDiff))
            settings.Difficulty = parsedDiff;

        settings.AudioEnabled = cfg.GetValue("audio", "enabled", settings.AudioEnabled).AsBool();
        settings.MasterVolume = Math.Clamp((float)cfg.GetValue("audio", "master_volume", settings.MasterVolume).AsDouble(), 0f, 1f);
        settings.AmbientVolume = Math.Clamp((float)cfg.GetValue("audio", "ambient_volume", settings.AmbientVolume).AsDouble(), 0f, 1f);
        settings.SfxVolume = Math.Clamp((float)cfg.GetValue("audio", "sfx_volume", settings.SfxVolume).AsDouble(), 0f, 1f);

        return settings;
    }

    public static void Save(UserSettings settings)
    {
        var cfg = new ConfigFile();
        cfg.SetValue("display", "screen_mode", settings.ScreenMode.ToString());
        cfg.SetValue("display", "show_fps", settings.ShowFps);
        cfg.SetValue("display", "show_hints", settings.ShowHints);

        cfg.SetValue("game", "ai_difficulty", settings.Difficulty.ToString());

        cfg.SetValue("audio", "enabled", settings.AudioEnabled);
        cfg.SetValue("audio", "master_volume", settings.MasterVolume);
        cfg.SetValue("audio", "ambient_volume", settings.AmbientVolume);
        cfg.SetValue("audio", "sfx_volume", settings.SfxVolume);

        cfg.Save(SettingsPath);
    }
}
