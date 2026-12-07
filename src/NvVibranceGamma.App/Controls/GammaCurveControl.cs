using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using NvVibranceGamma.Core.Gamma;
using Windows.UI;

namespace NvVibranceGamma.App.Controls;

/// <summary>Draws the transfer curves for the current parameters (R/G/B plus a master curve).</summary>
public sealed class GammaCurveControl : UserControl
{
    private static readonly Color GridColor = Color.FromArgb(48, 140, 140, 140);
    private static readonly Color DiagonalColor = Color.FromArgb(96, 140, 140, 140);
    private static readonly Color RedColor = Color.FromArgb(210, 229, 72, 77);
    private static readonly Color GreenColor = Color.FromArgb(210, 70, 167, 88);
    private static readonly Color BlueColor = Color.FromArgb(210, 62, 99, 221);
    private static readonly Color MasterColor = Color.FromArgb(255, 0, 120, 212);

    private readonly Canvas _canvas = new();
    private GammaSettings _settings = GammaSettings.Default;

    public GammaCurveControl()
    {
        _canvas.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        Content = _canvas;
        SizeChanged += (_, _) => Redraw();
    }

    public void SetSettings(GammaSettings settings)
    {
        _settings = (settings ?? GammaSettings.Default).Normalized();
        Redraw();
    }

    private void Redraw()
    {
        _canvas.Children.Clear();

        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 8 || height < 8)
        {
            return;
        }

        for (int step = 1; step < 4; step++)
        {
            double x = width * step / 4.0;
            double y = height * step / 4.0;
            AddLine(0, y, width, y, GridColor, 1);
            AddLine(x, 0, x, height, GridColor, 1);
        }

        AddLine(0, height, width, 0, DiagonalColor, 1);

        AddCurve(0, RedColor, 1.4, width, height);
        AddCurve(1, GreenColor, 1.4, width, height);
        AddCurve(2, BlueColor, 1.4, width, height);
        AddCurve(1, MasterColor, 2.4, width, height, useMasterOnly: true);
    }

    private void AddCurve(int channel, Color color, double thickness, double width, double height, bool useMasterOnly = false)
    {
        var polyline = new Polyline
        {
            Stroke = new SolidColorBrush(color),
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
        };

        const int samples = 64;
        for (int index = 0; index <= samples; index++)
        {
            double x = index / (double)samples;
            GammaSettings settings = useMasterOnly ? _settings with { RedGamma = 1, GreenGamma = 1, BlueGamma = 1 } : _settings;
            double y = GammaCurve.Evaluate(settings, channel, x);
            polyline.Points.Add(new Windows.Foundation.Point(x * width, (1 - y) * height));
        }

        _canvas.Children.Add(polyline);
    }

    private void AddLine(double x1, double y1, double x2, double y2, Color color, double thickness)
    {
        _canvas.Children.Add(new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = new SolidColorBrush(color),
            StrokeThickness = thickness,
        });
    }
}
