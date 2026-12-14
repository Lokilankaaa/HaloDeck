using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using HaloDeck.App.Bridge;
using HaloDeck.App.Native;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;
using Microsoft.Win32;

namespace HaloDeck.App;

public partial class MainWindow : Window
{
    private readonly WebUiBridge _bridge;
    private Task? _webViewInitTask;
    private bool _allowClose;
    private bool _isFullscreen;
    private WindowStyle _savedStyle = WindowStyle.SingleBorderWindow;
    private WindowState _savedState = WindowState.Normal;
    private ResizeMode _savedResize = ResizeMode.CanResize;
    private WindowBackdropMode _backdropMode = WindowBackdropMode.None;
    private bool _solidLightTone;
    private HwndSource? _hwndSource;

    public bool WebViewInitialized { get; private set; }
    public event Action? CloseToTrayRequested;

    public MainWindow(WebUiBridge bridge)
    {
        _bridge = bridge;
        InitializeComponent();
        Title = _bridge.ResolveMainWindowTitle();
        _backdropMode = _bridge.CurrentWindowBackdrop;
        _solidLightTone = UiThemeCatalog.IsLight(_bridge.Settings.UiTheme);
        StateChanged += (_, _) => UpdateRootPaddingForWindowState();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        IsVisibleChanged += OnMainWindowIsVisibleChanged;

        UpdateRootPaddingForWindowState();
        ClampWindowToWorkArea();

        Loaded += async (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.EnableRoundedCorners(hwnd);
            ApplyBackdrop(_bridge.CurrentWindowBackdrop, UiThemeCatalog.IsLight(_bridge.Settings.UiTheme));
            ClampWindowToWorkArea();
            await EnsureInitializedOffscreenForVerifyAsync();
        };
    }

    private void UpdateRootPaddingForWindowState()
    {
        if (WindowState == WindowState.Maximized)
        {
            // Compensate for WindowChrome 7px resize overhang when maximized (unless true borderless fullscreen)
            RootGrid.Margin = _isFullscreen ? new Thickness(0) : new Thickness(7);
            ConsoleWebView.Margin = new Thickness(0);
        }
        else
        {
            // Preserve a subtle 4px WPF border around the Win32 WebView2 HWND in Normal mode so
            // WindowChrome's ResizeBorderThickness receives WM_NCHITTEST on all 4 edges and corners.
            RootGrid.Margin = new Thickness(0);
            ConsoleWebView.Margin = _isFullscreen ? new Thickness(0) : new Thickness(4);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        _ = Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                await Task.Delay(120);
                ClampWindowToWorkArea();
                if (IsVisible)
                {
                    RefreshWebViewCompositorSurface();
                }
            }
            catch { }
        });
    }

    private void OnMainWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _ = Dispatcher.BeginInvoke(async () =>
            {
                try
                {
                    NotifyDisplayOrDwmChanged();
                    await Task.Delay(160);
                    if (IsVisible)
                    {
                        RefreshWebViewCompositorSurface();
                    }
                }
                catch { }
            });
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        NotifyDisplayOrDwmChanged();
    }

    private Rect ResolveCurrentWorkAreaDip()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (Win32Interop.TryGetMonitorBoundsAndDpi(hwnd, out _, out var workPx, out double scaleX, out double scaleY))
            {
                var (leftDip, topDip, widthDip, heightDip) = DisplayGeometryHelper.ComputeWorkAreaDip(
                    workPx.Left,
                    workPx.Top,
                    workPx.Right - workPx.Left,
                    workPx.Bottom - workPx.Top,
                    scaleX,
                    scaleY);
                return new Rect(leftDip, topDip, widthDip, heightDip);
            }
        }
        catch { }

        return SystemParameters.WorkArea;
    }

    public void ClampWindowToWorkArea()
    {
        if (_isFullscreen || WindowState == WindowState.Maximized || WindowState == WindowState.Minimized)
        {
            return;
        }

        Rect workArea = ResolveCurrentWorkAreaDip();
        if (workArea.Width < 320 || workArea.Height < 240)
        {
            return;
        }

        double maxW = Math.Max(320, workArea.Width - 20);
        double maxH = Math.Max(240, workArea.Height - 20);
        double effMinW = Math.Min(MinWidth, maxW);
        double effMinH = Math.Min(MinHeight, maxH);

        double curW = double.IsNaN(Width) ? 1200 : Width;
        double curH = double.IsNaN(Height) ? 640 : Height;
        double targetW = Math.Clamp(curW, effMinW, maxW);
        double targetH = Math.Clamp(curH, effMinH, maxH);

        if (Math.Abs(targetW - curW) > 0.5) Width = targetW;
        if (Math.Abs(targetH - curH) > 0.5) Height = targetH;

        if (!double.IsNaN(Left) && !double.IsNaN(Top))
        {
            double maxLeft = workArea.Right - targetW;
            double maxTop = workArea.Bottom - targetH;
            double targetLeft = Math.Clamp(Left, workArea.Left, Math.Max(workArea.Left, maxLeft));
            double targetTop = Math.Clamp(Top, workArea.Top, Math.Max(workArea.Top, maxTop));
            if (Math.Abs(targetLeft - Left) > 0.5) Left = targetLeft;
            if (Math.Abs(targetTop - Top) > 0.5) Top = targetTop;
        }
    }

    public void BeginDragMove()
    {
        if (_isFullscreen) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.BeginWindowDrag(hwnd);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(MainWndProc);
        ApplyBackdrop(_bridge.CurrentWindowBackdrop, UiThemeCatalog.IsLight(_bridge.Settings.UiTheme));
    }

    private nint MainWndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg is Win32Interop.WM_DWMCOMPOSITIONCHANGED
            or Win32Interop.WM_DISPLAYCHANGE
            or Win32Interop.WM_DPICHANGED)
        {
            Dispatcher.BeginInvoke(NotifyDisplayOrDwmChanged);
        }
        return 0;
    }

    public void ApplyBackdrop(WindowBackdropMode mode, bool solidLightTone = false)
    {
        _backdropMode = mode;
        _solidLightTone = solidLightTone;
        bool isGlass = mode != WindowBackdropMode.None && Win32Interop.IsWin11BackdropSupported();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != 0)
        {
            Win32Interop.HideNativeCaptionButtons(hwnd);
            Win32Interop.EnableRoundedCorners(hwnd);
            isGlass = Win32Interop.ApplyWindowBackdrop(hwnd, mode);
            if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is HwndTarget target)
            {
                target.BackgroundColor = isGlass
                    ? Colors.Transparent
                    : (solidLightTone ? System.Windows.Media.Color.FromRgb(0xEB, 0xF1, 0xF9) : System.Windows.Media.Color.FromRgb(0x09, 0x0D, 0x16));
            }
        }

        if (isGlass)
        {
            Background = System.Windows.Media.Brushes.Transparent;
            RootGrid.Background = System.Windows.Media.Brushes.Transparent;
            ConsoleWebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        }
        else
        {
            var wpfBrush = solidLightTone
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xEB, 0xF1, 0xF9))
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x09, 0x0D, 0x16));
            Background = wpfBrush;
            RootGrid.Background = wpfBrush;
            ConsoleWebView.DefaultBackgroundColor = solidLightTone
                ? System.Drawing.Color.FromArgb(0xFF, 0xEB, 0xF1, 0xF9)
                : System.Drawing.Color.FromArgb(0xFF, 0x09, 0x0D, 0x16);
        }
    }

    public void NotifyDisplayOrDwmChanged()
    {
        ApplyBackdrop(_backdropMode, _solidLightTone);
        ClampWindowToWorkArea();
        if (IsVisible)
        {
            RefreshWebViewCompositorSurface();
        }
    }

    public void RefreshWebViewCompositorSurface()
    {
        try
        {
            if (ConsoleWebView.CoreWebView2 is not null && Math.Abs(ConsoleWebView.ZoomFactor - 1.0) > 0.01)
            {
                ConsoleWebView.ZoomFactor = 1.0;
            }
            UpdateLayout();
            ConsoleWebView.InvalidateMeasure();
            ConsoleWebView.InvalidateArrange();
            ConsoleWebView.InvalidateVisual();
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != 0)
            {
                Win32Interop.NudgeWindowPosChanged(hwnd);
                Win32Interop.RefreshWindowSurface(hwnd);
            }
            if (ConsoleWebView.CoreWebView2 is { } core)
            {
                _ = core.ExecuteScriptAsync("window.__hoForceRepaint && window.__hoForceRepaint()");
            }
        }
        catch
        {
            // Ignore transient surface invalidation errors
        }
    }

    public Task EnsureInitializedOffscreenForVerifyAsync()
    {
        return EnsureWebViewInitializedSafeAsync();
    }

    private async Task EnsureWebViewInitializedSafeAsync()
    {
        var task = _webViewInitTask ??= InitializeWebViewCoreAsync();
        try
        {
            await task;
        }
        catch
        {
            if (ReferenceEquals(_webViewInitTask, task))
            {
                _webViewInitTask = null;
            }
            throw;
        }
    }

    private async Task InitializeWebViewCoreAsync()
    {
        ApplyBackdrop(_backdropMode, _solidLightTone);
        await _bridge.AttachWebViewAsync(
            ConsoleWebView,
            "console",
            onProcessFailed: browserExited =>
            {
                Dispatcher.BeginInvoke(async () =>
                {
                    try
                    {
                        if (browserExited)
                        {
                            WebViewInitialized = false;
                            _webViewInitTask = null;
                            if (IsVisible) await EnsureWebViewInitializedSafeAsync();
                        }
                        else
                        {
                            ApplyBackdrop(_backdropMode, _solidLightTone);
                            RefreshWebViewCompositorSurface();
                            ConsoleWebView.CoreWebView2?.Reload();
                        }
                    }
                    catch { }
                });
            },
            onNavigationCompleted: () => Dispatcher.BeginInvoke(RefreshWebViewCompositorSurface));
        WebViewInitialized = true;
        RefreshWebViewCompositorSurface();
    }

    public void SetFullscreenMode(bool fullscreen)
    {
        if (_isFullscreen == fullscreen) return;
        _isFullscreen = fullscreen;

        if (fullscreen)
        {
            _savedStyle = WindowStyle;
            _savedState = WindowState;
            _savedResize = ResizeMode;

            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = _savedStyle;
            ResizeMode = _savedResize;
            WindowState = _savedState;
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.HideNativeCaptionButtons(hwnd);
        }
        UpdateRootPaddingForWindowState();
    }

    public void ToggleFullscreen() => SetFullscreenMode(!_isFullscreen);

    public void AllowRealClose() => _allowClose = true;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            if (CloseToTrayRequested is not null)
            {
                CloseToTrayRequested.Invoke();
            }
            else
            {
                Hide();
            }
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        IsVisibleChanged -= OnMainWindowIsVisibleChanged;
        _hwndSource?.RemoveHook(MainWndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }
}
