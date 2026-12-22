using VictusCtl.Core;

namespace VictusCtl.Tests;

public class KeyMapTests
{
    [Theory]
    [InlineData(Mode.Default, Modifiers.None, Mode.Performance)]
    [InlineData(Mode.Performance, Modifiers.None, Mode.Default)]
    [InlineData(Mode.Eco, Modifiers.None, Mode.Default)]
    [InlineData(Mode.Quiet, Modifiers.None, Mode.Default)]
    [InlineData(Mode.Performance, Modifiers.Shift, Mode.Quiet)]
    [InlineData(Mode.Default, Modifiers.Ctrl, Mode.Eco)]
    [InlineData(Mode.Default, Modifiers.Ctrl | Modifiers.Shift, Mode.Eco)] // Ctrl wins
    public void Next_MapsKeys(Mode cur, Modifiers m, Mode expected) => Assert.Equal(expected, KeyMap.Next(cur, m));

    [Theory]
    [InlineData(Modifiers.NumDivide, true)]
    [InlineData(Modifiers.NumDivide | Modifiers.Shift, true)] // the fan key wins
    [InlineData(Modifiers.Ctrl, false)] // Eco
    [InlineData(Modifiers.Alt, false)]  // HUD
    [InlineData(Modifiers.None, false)]
    public void FanToggle_NeedsNumpadDivide(Modifiers m, bool expected) => Assert.Equal(expected, KeyMap.IsFanToggle(m));
}
