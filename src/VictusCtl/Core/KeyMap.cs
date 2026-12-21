namespace VictusCtl.Core;

public static class KeyMap
{
    public static Mode Next(Mode current, Modifiers mods) =>
        mods.HasFlag(Modifiers.Ctrl) ? Mode.Eco
        : mods.HasFlag(Modifiers.Shift) ? Mode.Quiet
        : current == Mode.Default ? Mode.Performance
        : Mode.Default;
}
