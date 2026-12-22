namespace VictusCtl.Core;

public static class KeyMap
{
    /// <summary>
    /// Ctrl+Alt+OMEN: fan Max ↔ Auto. Not "hold OMEN": the key sends one WMI event per press, with no repeat,
    /// no release and no keyboard event (measured 2026-12-22), so a hold can't be told from a tap.
    /// </summary>
    public static bool IsFanToggle(Modifiers mods) => mods.HasFlag(Modifiers.Ctrl | Modifiers.Alt);

    public static Mode Next(Mode current, Modifiers mods) =>
        mods.HasFlag(Modifiers.Ctrl) ? Mode.Eco
        : mods.HasFlag(Modifiers.Shift) ? Mode.Quiet
        : current == Mode.Default ? Mode.Performance
        : Mode.Default;
}
