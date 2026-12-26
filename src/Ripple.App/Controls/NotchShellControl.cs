using System.Windows;
using System.Windows.Media;
using Ripple.Core.Geometry;
using Ripple.Core.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfPen = System.Windows.Media.Pen;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace Ripple.App.Controls;

/// <summary>
/// GPU-composited custom FrameworkElement rendering the smooth concave-ear squircle notch shell,
/// dynamic theme/album-art glow aura, shimmer/aurora accents, and active Rest-state micro-indicators.
/// </summary>
public sealed class NotchShellControl : FrameworkElement
{
    private static readonly WpfPen GlassOuterShadowPen = CreateFrozenPen(
        new SolidColorBrush(WpfColor.FromArgb(68, 0, 0, 0)), 6.0);

    private static readonly LinearGradientBrush GlassTopSheenBrush = CreateFrozenLinear(
        new WpfPoint(0, 0),
        new WpfPoint(0, 1),
        new(WpfColor.FromArgb(0x10, 0xFF, 0xFF, 0xFF), 0.00),
        new(WpfColor.FromArgb(0x06, 0xFF, 0xFF, 0xFF), 0.08),
        new(WpfColor.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.18));

    private static readonly RadialGradientBrush GlassLensHighlightBrush = CreateFrozenRadial(
        new WpfPoint(0.20, 0.06),
        0.45,
        0.32,
        new(WpfColor.FromArgb(0x0B, 0xFF, 0xFF, 0xFF), 0.00),
        new(WpfColor.FromArgb(0x03, 0xE2, 0xEE, 0xFF), 0.50),
        new(WpfColor.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.00));

    private static readonly RadialGradientBrush GlassBottomRefractionBrush = CreateFrozenRadial(
        new WpfPoint(0.52, 1.04),
        0.65,
        0.32,
        new(WpfColor.FromArgb(0x12, 0xDC, 0xE8, 0xFF), 0.00),
        new(WpfColor.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.00));

    private static readonly WpfPen GlassInnerBevelPen = CreateFrozenPen(
        CreateFrozenLinear(
            new WpfPoint(0, 0),
            new WpfPoint(0.35, 1),
            new(WpfColor.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 0.00),
            new(WpfColor.FromArgb(0x08, 0xFF, 0xFF, 0xFF), 0.30),
            new(WpfColor.FromArgb(0x04, 0xFF, 0xFF, 0xFF), 0.72),
            new(WpfColor.FromArgb(0x18, 0xDC, 0xE8, 0xFF), 1.00)),
        2.0);

    private NotchGeometryResult? _lastGeometry;

    public double BodyWidth { get; set; } = 188;
    public double BodyHeight { get; set; } = 32;
    public double CornerRadius { get; set; } = 16;
    public double EarRadius { get; set; } = 12;
    public double ShellOffsetY { get; set; }
    public double PeekGlowIntensity { get; set; }
    public double PressScale { get; set; } = 1.0;
    public NotchLayoutMode LayoutMode { get; set; } = NotchLayoutMode.Notch;
    public RippleThemePreset Theme { get; set; } = RippleThemePreset.TrueBlackOled;
    public WpfBrush ShellFill { get; set; } = WpfBrushes.Black;
    public WpfBrush ShellBorderBrush { get; set; } = new SolidColorBrush(WpfColor.FromArgb(70, 120, 150, 255));
    public WpfColor GlowColor { get; set; } = WpfColor.FromRgb(108, 140, 255);
    public bool ShowGlowEdge { get; set; } = true;
    public bool ShowAuroraEffect { get; set; } = true;
    public double? RestProgressRing { get; set; }
    public bool IsRestState { get; set; } = true;

    public NotchGeometryResult? LastGeometry => _lastGeometry;

    public void InvalidateShell() => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var scaledW = BodyWidth * PressScale;
        var scaledH = BodyHeight * PressScale;

        var spec = new NotchGeometrySpec(
            CanvasWidth: ActualWidth,
            CanvasHeight: ActualHeight,
            BodyWidth: scaledW,
            BodyHeight: scaledH,
            CornerRadius: CornerRadius,
            EarRadius: EarRadius,
            OffsetY: ShellOffsetY,
            LayoutMode: LayoutMode);

        var geoResult = NotchGeometryBuilder.Build(spec);
        _lastGeometry = geoResult;

        var streamGeo = ToStreamGeometry(geoResult);

        if (Theme == RippleThemePreset.BlackLiquidGlass)
        {
            // Soft outer depth shadow so smoked glass stays legible over light windows
            dc.DrawGeometry(null, GlassOuterShadowPen, streamGeo);

            if (ShowGlowEdge && PeekGlowIntensity > 0.02)
            {
                var haloAlpha = (byte)Math.Clamp(PeekGlowIntensity * 55, 0, 70);
                var haloPen = new WpfPen(
                    new SolidColorBrush(WpfColor.FromArgb(haloAlpha, GlowColor.R, GlowColor.G, GlowColor.B)),
                    2.5);
                haloPen.Freeze();
                dc.DrawGeometry(null, haloPen, streamGeo);
            }

            // Smoked obsidian translucent fill
            dc.DrawGeometry(ShellFill, null, streamGeo);

            // Clipped internal optical layers: meniscus reflection, lens highlight, bottom refraction, inner bevel
            dc.PushClip(streamGeo);
            dc.DrawGeometry(GlassTopSheenBrush, null, streamGeo);
            dc.DrawGeometry(GlassLensHighlightBrush, null, streamGeo);
            if (!IsRestState)
            {
                dc.DrawGeometry(GlassBottomRefractionBrush, null, streamGeo);
            }
            dc.DrawGeometry(null, GlassInnerBevelPen, streamGeo);
            dc.Pop();

            // Crisp prismatic outer specular rim
            var rimPen = new WpfPen(ShellBorderBrush, 1.1);
            rimPen.Freeze();
            dc.DrawGeometry(null, rimPen, streamGeo);
        }
        else
        {
            // Soft outer peek/album-art aura glow
            if (ShowGlowEdge && (PeekGlowIntensity > 0.02 || !IsRestState))
            {
                var auraAlpha = (byte)Math.Clamp((PeekGlowIntensity * 75) + (IsRestState ? 10 : 42), 0, 120);
                var auraPen = new WpfPen(
                    new SolidColorBrush(WpfColor.FromArgb(auraAlpha, GlowColor.R, GlowColor.G, GlowColor.B)),
                    IsRestState ? 3.5 : 5.0);
                auraPen.Freeze();
                dc.DrawGeometry(null, auraPen, streamGeo);
            }

            // Main shell fill
            dc.DrawGeometry(ShellFill, null, streamGeo);

            // Subtle aurora shimmer overlay when enabled and expanded/active
            if (ShowAuroraEffect && !IsRestState)
            {
                var aurora = new RadialGradientBrush(
                    WpfColor.FromArgb(42, GlowColor.R, GlowColor.G, GlowColor.B),
                    WpfColor.FromArgb(0, GlowColor.R, GlowColor.G, GlowColor.B))
                {
                    Center = new WpfPoint(0.25, 0.15),
                    RadiusX = 0.75,
                    RadiusY = 0.85
                };
                aurora.Freeze();
                dc.DrawGeometry(aurora, null, streamGeo);
            }

            // Crisp 1px inner border rim
            var borderPen = new WpfPen(ShellBorderBrush, 1.0);
            borderPen.Freeze();
            dc.DrawGeometry(null, borderPen, streamGeo);
        }

        // Optional perimeter focus timer progress line along bottom edge at rest
        if (IsRestState && RestProgressRing is { } prog && prog > 0.005)
        {
            var b = geoResult.BodyBounds;
            var barLeft = b.Left + 16;
            var barMaxW = Math.Max(10, b.Width - 32);
            var barW = barMaxW * Math.Clamp(prog, 0, 1);
            var progPen = new WpfPen(new SolidColorBrush(GlowColor), 2.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            progPen.Freeze();
            dc.DrawLine(progPen, new WpfPoint(barLeft, b.Bottom - 2.5), new WpfPoint(barLeft + barW, b.Bottom - 2.5));
        }
    }

    private static WpfPen CreateFrozenPen(WpfBrush brush, double thickness)
    {
        if (brush.CanFreeze) brush.Freeze();
        var pen = new WpfPen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static LinearGradientBrush CreateFrozenLinear(WpfPoint start, WpfPoint end, params GradientStop[] stops)
    {
        var brush = new LinearGradientBrush(new GradientStopCollection(stops), start, end);
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateFrozenRadial(WpfPoint center, double rx, double ry, params GradientStop[] stops)
    {
        var brush = new RadialGradientBrush(new GradientStopCollection(stops))
        {
            Center = center,
            GradientOrigin = center,
            RadiusX = rx,
            RadiusY = ry
        };
        brush.Freeze();
        return brush;
    }

    private static StreamGeometry ToStreamGeometry(NotchGeometryResult result)
    {
        var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new WpfPoint(result.StartPoint.X, result.StartPoint.Y), isFilled: true, isClosed: true);
            foreach (var seg in result.Segments)
            {
                if (seg.Kind == PathCommandKind.LineTo)
                {
                    ctx.LineTo(new WpfPoint(seg.P1.X, seg.P1.Y), isStroked: true, isSmoothJoin: true);
                }
                else
                {
                    ctx.BezierTo(
                        new WpfPoint(seg.P1.X, seg.P1.Y),
                        new WpfPoint(seg.P2.X, seg.P2.Y),
                        new WpfPoint(seg.P3.X, seg.P3.Y),
                        isStroked: true,
                        isSmoothJoin: true);
                }
            }
        }
        geo.Freeze();
        return geo;
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => availableSize;
}
