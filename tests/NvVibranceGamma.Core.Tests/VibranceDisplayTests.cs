using NvVibranceGamma.Core.Vibrance;
using Xunit;

namespace NvVibranceGamma.Core.Tests;

public class VibranceDisplayTests
{
    private static VibranceDisplay Display(int min = 0, int max = 63, int def = 0) =>
        new(@"\\.\DISPLAY1", new IntPtr(0x1234), min, max, def);

    [Fact]
    public void ZeroLevelMapsToDriverDefault()
    {
        VibranceDisplay display = Display();
        Assert.Equal(50, display.LevelToPercent(0), 3);
        Assert.Equal(0, display.PercentToLevel(50));
    }

    [Fact]
    public void MaximumLevelMapsToHundredPercent()
    {
        VibranceDisplay display = Display();
        Assert.Equal(100, display.LevelToPercent(63), 3);
        Assert.Equal(63, display.PercentToLevel(100));
    }

    [Theory]
    [InlineData(50)]
    [InlineData(65)]
    [InlineData(80)]
    [InlineData(100)]
    public void PercentRoundTripsThroughLevel(double percent)
    {
        VibranceDisplay display = Display();
        int level = display.PercentToLevel(percent);
        Assert.Equal(percent, display.LevelToPercent(level), 0);
    }

    [Fact]
    public void ValuesAreClampedToTheDriverRange()
    {
        VibranceDisplay display = Display();
        Assert.Equal(0, display.PercentToLevel(-500));
        Assert.Equal(63, display.PercentToLevel(500));
        Assert.Equal(50, display.LevelToPercent(-500), 3);
        Assert.Equal(100, display.LevelToPercent(500), 3);
    }

    [Fact]
    public void RangeLabelDescribesTheDriverRange()
    {
        Assert.Contains("50%", Display().RangeLabel);
        Assert.Contains("100%", Display().RangeLabel);
        Assert.Contains("0–63", Display().RangeLabel);
    }

    [Fact]
    public void DegenerateRangeIsHandled()
    {
        VibranceDisplay display = Display(min: 10, max: 10);
        Assert.Equal(50, display.LevelToPercent(10));
        Assert.Equal(10, display.PercentToLevel(80));
    }
}
