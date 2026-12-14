namespace HaloDeck.Core.Services;

public readonly record struct OverlayWindowLayout(
    double LeftDip,
    double TopDip,
    double WidthDip,
    double HeightDip,
    int PhysicalX,
    int PhysicalY,
    int PhysicalWidth,
    int PhysicalHeight);

/// <summary>
/// Pure DPI-aware display geometry helpers so QAM and MainWindow compute exact Per-Monitor V2 coordinates
/// across mixed-DPI external monitors without relying on boot-frozen SystemParameters metrics (Issue #15).
/// </summary>
public static class DisplayGeometryHelper
{
    public const double DefaultQamWidthDip = 440.0;

    public static double SanitizeScale(double scale) =>
        double.IsFinite(scale) && scale is >= 0.5 and <= 5.0 ? scale : 1.0;

    public static OverlayWindowLayout ComputeRightEdgeOverlayLayout(
        int monitorLeftPx,
        int monitorTopPx,
        int monitorWidthPx,
        int monitorHeightPx,
        double scaleX,
        double scaleY,
        double desiredPanelWidthDip = DefaultQamWidthDip)
    {
        double sx = SanitizeScale(scaleX);
        double sy = SanitizeScale(scaleY);

        int safeMonW = Math.Max(320, monitorWidthPx);
        int safeMonH = Math.Max(240, monitorHeightPx);

        double monLeftDip = monitorLeftPx / sx;
        double monTopDip = monitorTopPx / sy;
        double monWidthDip = safeMonW / sx;
        double monHeightDip = safeMonH / sy;

        double clampedWidthDip = Math.Clamp(desiredPanelWidthDip, 280.0, Math.Max(280.0, monWidthDip * 0.92));
        int pxW = Math.Clamp((int)Math.Round(clampedWidthDip * sx), 280, safeMonW);
        int pxH = safeMonH;
        int pxX = monitorLeftPx + safeMonW - pxW;
        int pxY = monitorTopPx;

        double leftDip = pxX / sx;
        double topDip = monTopDip;
        double widthDip = pxW / sx;
        double heightDip = monHeightDip;

        return new OverlayWindowLayout(leftDip, topDip, widthDip, heightDip, pxX, pxY, pxW, pxH);
    }

    public static (double LeftDip, double TopDip, double WidthDip, double HeightDip) ComputeWorkAreaDip(
        int workLeftPx,
        int workTopPx,
        int workWidthPx,
        int workHeightPx,
        double scaleX,
        double scaleY)
    {
        double sx = SanitizeScale(scaleX);
        double sy = SanitizeScale(scaleY);
        int safeW = Math.Max(320, workWidthPx);
        int safeH = Math.Max(240, workHeightPx);
        return (workLeftPx / sx, workTopPx / sy, safeW / sx, safeH / sy);
    }
}
