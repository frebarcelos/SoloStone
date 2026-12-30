using System;
using BepInEx.Logging;

// The Ascension plank in SoloStone Options. It opens the page in NativeProfileMenu, as Custom Format does; its rules and text
// live in AscensionMenu (client-free).
internal static class NativeOptionsAscension
{
    internal const string Id = AscensionMenu.OptionsId, ObjectName = AscensionMenu.OptionsObject;
    private static ManualLogSource log;
    private static UIBButton button;

    internal static UIBButton OptionsButton => NativeOptionsPanels.OnScreen(button) ? button : null;
    internal static bool Available => log != null;
    internal static bool Wanted() => NativeOptionsPace.Wanted();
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
        try { if (button != null && Wanted()) button.SetText(AscensionMenu.OptionsLabel(LocalLadder.Profile)); }
        catch (Exception error) { log?.LogWarning("OPTIONS_ASCENSION sync: " + error.Message); }
    }

    private static void Open()
    {
        try
        {
            Sync();
            if (!Wanted()) return;
            NativeOptionsPanels.LeaveForPace();
            NativeProfileSelector.OpenAscension();
        }
        catch (Exception error) { log?.LogWarning("OPTIONS_ASCENSION open: " + error.Message); }
    }

    // Ascends, then republishes the medals so the menus show the new rank at once.
    internal static void Ascend(string format)
    {
        LocalLadder.Profile.Ascend(format);
        log?.LogInfo("ASCENSION format=" + format + " level=" + LocalLadder.Profile.AscensionLevel(format));
        LocalLadder.ForgetRematchOffer();
        Sync();
        try { NativeUIProbe.PublishResultsMedal(); }
        catch (Exception error) { log?.LogWarning("OPTIONS_ASCENSION medal: " + error.Message); }
    }
}
