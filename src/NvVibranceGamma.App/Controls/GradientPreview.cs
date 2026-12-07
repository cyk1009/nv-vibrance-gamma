using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using NvVibranceGamma.Core.Gamma;

namespace NvVibranceGamma.App.Controls;

/// <summary>
/// Renders two strips: the untouched ramp and the ramp produced by the current parameters.
/// Pixels are built from the actual LUT, so per-channel color casts are visible.
/// </summary>
public sealed class GradientPreview : UserControl
{
    private const int StripWidth = 256;
    private const int StripHeight = 24;

    private readonly Image _before = new() { Stretch = Microsoft.UI.Xaml.Media.Stretch.Fill };
    private readonly Image _after = new() { Stretch = Microsoft.UI.Xaml.Media.Stretch.Fill };

    public GradientPreview()
    {
        Content = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                _before,
                _after,
            },
        };

        _before.Source = CreateBitmap(GammaRamp.Identity());
        _after.Source = CreateBitmap(GammaRamp.Identity());
    }

    public void SetRamp(GammaRamp ramp) => SetRamps(GammaRamp.Identity(), ramp);

    public void SetRamps(GammaRamp before, GammaRamp after)
    {
        _before.Source = CreateBitmap(before ?? GammaRamp.Identity());
        _after.Source = CreateBitmap(after ?? GammaRamp.Identity());
    }

    private static WriteableBitmap CreateBitmap(GammaRamp ramp)
    {
        byte[] pixels = new byte[StripWidth * StripHeight * 4];
        for (int y = 0; y < StripHeight; y++)
        {
            for (int x = 0; x < StripWidth; x++)
            {
                int offset = (y * StripWidth + x) * 4;
                pixels[offset + 0] = (byte)(ramp[2, x] >> 8); // B
                pixels[offset + 1] = (byte)(ramp[1, x] >> 8); // G
                pixels[offset + 2] = (byte)(ramp[0, x] >> 8); // R
                pixels[offset + 3] = 255;
            }
        }

        var bitmap = new WriteableBitmap(StripWidth, StripHeight);
        using (Stream stream = bitmap.PixelBuffer.AsStream())
        {
            stream.Write(pixels, 0, pixels.Length);
        }

        return bitmap;
    }
}
