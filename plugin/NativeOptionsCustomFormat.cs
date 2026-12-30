using System;
using BepInEx.Logging;

// Options > SoloStone Options > "Custom Format: <name>" (#221). NativeOptionsPanels owns the plank and its layout, like Difficulty;
// a press opens the Custom Formats page of the save menu (NativeProfileMenu), whose Back returns to the panel. The menu's rules
// and text live in CustomFormatMenu (client-free).
internal static class NativeOptionsCustomFormat
{
    internal const string Id = CustomFormatMenu.OptionsId, ObjectName = CustomFormatMenu.OptionsObject;
    private static ManualLogSource log;
    private static UIBButton button;

    internal static UIBButton OptionsButton => NativeOptionsPanels.OnScreen(button) ? button : null;
    // Startup read the formats file (ClientBridge.InstallNpcWorld): without it there is nothing to save to.
    internal static bool Available => log != null;
    internal static bool Wanted() => CustomFormats.StorePath != null && LocalDecks.WildEnabled;
    internal static void Initialize(ManualLogSource logger) { log = logger; }

    internal static void Attach(UIBButton plank)
    {
        NativeButtonKit.Fit(plank, 1f);
        plank.AddEventListener(UIEventType.RELEASE, _ => Open());
        button = plank;
        Sync();
    }

    internal static void Sync()
    {
        try { if (button != null && Wanted()) button.SetText(CustomFormatMenu.OptionsLabel()); }
        catch (Exception error) { log?.LogWarning("OPTIONS_CUSTOM_FORMAT sync: " + error.Message); }
    }

    private static void Open()
    {
        try
        {
            Sync();
            if (!Wanted()) return;
            NativeOptionsPanels.LeaveForPace();
            NativeProfileSelector.OpenCustomFormats();
        }
        catch (Exception error) { log?.LogWarning("OPTIONS_CUSTOM_FORMAT open: " + error.Message); }
    }

    internal static void Log(string line) => log?.LogInfo("CUSTOM_FORMAT " + line);
}
