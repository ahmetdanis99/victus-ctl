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
}
