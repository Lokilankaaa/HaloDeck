using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using HaloDeck.App.Bridge;
using HaloDeck.App.Native;
using HaloDeck.Core.Models;
using HaloDeck.Core.Services;

namespace HaloDeck.App;

public partial class QamWindow : Window
{
    private readonly WebUiBridge _bridge;
    private Task? _webViewInitTask;
    private nint _previousForegroundHwnd;
    private DateTime _shownAtUtc = DateTime.MinValue;
    private bool _isClosingShieldActive;
    private int _transitionVersion;
    private WindowBackdropMode _backdropMode = WindowBackdropMode.None;
    private bool _solidLightTone;
    private HwndSource? _hwndSource;
    private bool _everFocusedSinceShow;
    private long _lastGpuRecoveryTickMs;

    public bool WebViewInitialized { get; private set; }
    public bool EverFocusedSinceShow => _everFocusedSinceShow;
    public nint PreviousForegroundHwnd => _previousForegroundHwnd;
    public DateTime ShownAtUtc => _shownAtUtc;
    public bool IsClosingShieldActive => _isClosingShieldActive;
    public bool IsInteractiveVisible => IsVisible && !_isClosingShieldActive;
    public event Action? ClosingShieldChanged;

    public QamWindow(WebUiBridge bridge)
    {
        _bridge = bridge;
        InitializeComponent();
        _backdropMode = _bridge.CurrentWindowBackdrop;
        _solidLightTone = UiThemeCatalog.IsLight(_bridge.Settings.UiTheme);
        PositionOnRightEdge();
        Activated += (_, _) => _everFocusedSinceShow = true;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(NotifyDisplayOrDwmChanged);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        NotifyDisplayOrDwmChanged();
    }

    protected override void OnClosed(EventArgs e)
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _hwndSource?.RemoveHook(QamWndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(QamWndProc);
        Win32Interop.ApplyFocusableTopmostOverlayStyle(hwnd);
        Win32Interop.EnableRoundedCorners(hwnd);
        ApplyBackdrop(_bridge.CurrentWindowBackdrop, UiThemeCatalog.IsLight(_bridge.Settings.UiTheme));
    }

    private nint QamWndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg is Win32Interop.WM_DWMCOMPOSITIONCHANGED
            or Win32Interop.WM_DISPLAYCHANGE
            or Win32Interop.WM_DPICHANGED)
        {
            Dispatcher.BeginInvoke(NotifyDisplayOrDwmChanged);
        }
        return 0;
    }

    public void NotifyDisplayOrDwmChanged()
    {
        PositionOnRightEdge();
        ApplyBackdrop(_backdropMode, _solidLightTone);
        if (IsVisible)
        {
            RefreshWebViewCompositorSurface();
        }
    }

    public void RefreshWebViewCompositorSurface()
    {
        try
        {
            if (QamWebView.CoreWebView2 is not null && Math.Abs(QamWebView.ZoomFactor - 1.0) > 0.01)
            {
                QamWebView.ZoomFactor = 1.0;
            }
            UpdateLayout();
            QamWebView.InvalidateMeasure();
            QamWebView.InvalidateArrange();
            QamWebView.InvalidateVisual();

            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != 0)
            {
                Win32Interop.NudgeWindowPosChanged(hwnd);
                Win32Interop.RefreshWindowSurface(hwnd);
            }

            if (QamWebView.CoreWebView2 is { } core)
            {
                _ = core.ExecuteScriptAsync("window.__hoForceRepaint && window.__hoForceRepaint()");
            }
        }
        catch
        {
            // Ignore transient surface invalidation errors while hidden or shutting down
        }
    }

    public void RecoverFromWebViewProcessFailure(bool browserExited)
    {
        long now = Environment.TickCount64;
        if (now - _lastGpuRecoveryTickMs < 1500)
        {
            return;
        }
        _lastGpuRecoveryTickMs = now;

        Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                if (browserExited)
                {
                    WebViewInitialized = false;
                    _webViewInitTask = null;
                    if (IsVisible)
                    {
                        await (_webViewInitTask ??= InitializeWebViewCoreAsync());
                    }
                }
                else
                {
                    ApplyBackdrop(_backdropMode, _solidLightTone);
                    PositionOnRightEdge();
                    RefreshWebViewCompositorSurface();
                    if (QamWebView.CoreWebView2 is { } core)
                    {
                        core.Reload();
                    }
                }
            }
            catch
            {
                // Ignore recovery errors during shutdown
            }
        });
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
                    : (solidLightTone ? System.Windows.Media.Color.FromRgb(0xEB, 0xF1, 0xF9) : System.Windows.Media.Color.FromRgb(0x0E, 0x10, 0x14));
            }
        }

        if (isGlass)
        {
            bool lightGlass = mode is WindowBackdropMode.AcrylicLight or WindowBackdropMode.MicaLight;
            Background = System.Windows.Media.Brushes.Transparent;
            RootBorder.Background = System.Windows.Media.Brushes.Transparent;
            RootBorder.BorderBrush = new SolidColorBrush(lightGlass
                ? System.Windows.Media.Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)
                : System.Windows.Media.Color.FromArgb(0x45, 0xFF, 0xFF, 0xFF));
            QamWebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        }
        else
        {
            var bgBrush = solidLightTone
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xEB, 0xF1, 0xF9))
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0E, 0x10, 0x14));
            Background = bgBrush;
            RootBorder.Background = bgBrush;
            RootBorder.BorderBrush = new SolidColorBrush(solidLightTone
                ? System.Windows.Media.Color.FromRgb(0xCB, 0xD5, 0xE1)
                : System.Windows.Media.Color.FromRgb(0x23, 0x27, 0x30));
            QamWebView.DefaultBackgroundColor = solidLightTone
                ? System.Drawing.Color.FromArgb(0xFF, 0xEB, 0xF1, 0xF9)
                : System.Drawing.Color.FromArgb(0xFF, 0x0E, 0x10, 0x14);
        }
    }

    public void EnsureTopmostAboveGame(nint hudHwnd, bool forceReband = false)
    {
        if (!IsInteractiveVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0) return;

        Win32Interop.ApplyFocusableTopmostOverlayStyle(hwnd);
        if (forceReband || Win32Interop.HasVisibleWindowAbove(hwnd, allowedAboveHwnd: hudHwnd))
        {
            Win32Interop.RaiseTopmostNoActivate(hwnd, forceReband, allowedAboveHwnd: hudHwnd);
        }

        if (FrontendFocusArbitrator.ShouldReassertQamForeground(
                IsInteractiveVisible,
                (DateTime.UtcNow - _shownAtUtc).TotalMilliseconds,
                Win32Interop.GetForegroundWindow(),
                Win32Interop.IsWindowOrChildForeground(hwnd)))
        {
            if (Win32Interop.ForceForegroundOverlay(hwnd))
            {
                _everFocusedSinceShow = true;
            }
            QamWebView.Focus();
        }
    }

    public async Task ToggleOverlayAsync()
    {
        if (IsInteractiveVisible)
        {
            await HideAndRestoreGameFocusAsync();
            return;
        }

        await ShowOverlayAsync();
    }

    public async Task ShowOverlayAsync()
    {
        int ver = ++_transitionVersion;
        _isClosingShieldActive = false;
        Opacity = 1.0;
        IsHitTestVisible = true;

        var fg = Win32Interop.GetForegroundWindow();
        var selfMain = System.Windows.Application.Current.MainWindow is Window mw
            ? new WindowInteropHelper(mw).Handle
            : 0;
        var selfQam = new WindowInteropHelper(this).Handle;

        if (fg != 0 && fg != selfMain && fg != selfQam)
        {
            Win32Interop.GetWindowThreadProcessId(fg, out uint fgPid);
            if (fgPid != (uint)Environment.ProcessId)
            {
                _previousForegroundHwnd = fg;
            }
        }

        _shownAtUtc = DateTime.UtcNow;
        _everFocusedSinceShow = false;
        _bridge.RefreshActiveGameForOverlay();
        var prevHwnd = _previousForegroundHwnd;
        _ = Task.Run(() => _bridge.MuteActiveGameControllerInput(prevHwnd));

        PositionOnRightEdge();
        Topmost = true;
        Show();
        PositionOnRightEdge();
        ApplyBackdrop(_backdropMode, _solidLightTone);
        Activate();

        var qamHwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.ApplyFocusableTopmostOverlayStyle(qamHwnd);
        if (Win32Interop.ForceForegroundOverlay(qamHwnd))
        {
            _everFocusedSinceShow = true;
        }

        await EnsureWebViewInitializedSafeAsync();
        if (!IsVisible || ver != _transitionVersion) return;

        _shownAtUtc = DateTime.UtcNow;
        PositionOnRightEdge();
        ApplyBackdrop(_backdropMode, _solidLightTone);
        Activate();
        if (Win32Interop.ForceForegroundOverlay(qamHwnd))
        {
            _everFocusedSinceShow = true;
        }
        QamWebView.Focus();
        RefreshWebViewCompositorSurface();
        ClosingShieldChanged?.Invoke();

        // Post-show compositor nudge ensures DirectComposition / Win11 Acrylic paints cleanly after cold boot or DPI switch
        _ = Dispatcher.InvokeAsync(async () =>
        {
            await Task.Delay(180);
            if (!IsVisible || ver != _transitionVersion) return;
            PositionOnRightEdge();
            RefreshWebViewCompositorSurface();
            if (Win32Interop.IsWindowOrChildForeground(qamHwnd))
            {
                _everFocusedSinceShow = true;
            }
        });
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
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Interop.EnableRoundedCorners(hwnd);
        // Set DefaultBackgroundColor BEFORE EnsureCoreWebView2Async to avoid black/white surface flash during cold boot
        ApplyBackdrop(_backdropMode, _solidLightTone);
        await _bridge.AttachWebViewAsync(
            QamWebView,
            "qam",
            onProcessFailed: RecoverFromWebViewProcessFailure,
            onNavigationCompleted: () => Dispatcher.BeginInvoke(RefreshWebViewCompositorSurface));
        WebViewInitialized = true;
        RefreshWebViewCompositorSurface();
    }

    public void HideWithoutRestoringGame(bool restoreController = true)
    {
        ++_transitionVersion;
        _isClosingShieldActive = false;
        Opacity = 1.0;
        IsHitTestVisible = true;
        if (IsVisible)
        {
            Hide();
        }
        PositionOnRightEdge();
        if (restoreController)
        {
            _bridge.RestoreMutedGameControllerInput();
        }
        ClosingShieldChanged?.Invoke();
    }

    public void HideAndRestoreGameFocus()
    {
        _ = HideAndRestoreGameFocusAsync();
    }

    public async Task HideAndRestoreGameFocusAsync(
        Func<bool>? isButtonHeldOverride = null,
        bool forceShield = false,
        nint preferredRestoreHwnd = 0)
    {
        if (!IsVisible || _isClosingShieldActive) return;

        int ver = ++_transitionVersion;
        var holdCheck = isButtonHeldOverride ?? (() =>
            XInputInterop.HasAnyActiveButtonOrTrigger() ||
            (Win32Interop.GetAsyncKeyState(0x1B /* VK_ESCAPE */) & 0x8000) != 0);

        bool shouldShield = forceShield || FrontendFocusArbitrator.ShouldEngageCloseFocusShield(
            holdCheck(),
            XInputInterop.MillisecondsSinceLastButtonOrTrigger(),
            (Win32Interop.GetAsyncKeyState(0x1B) & 0x8000) != 0);

        if (shouldShield)
        {
            _isClosingShieldActive = true;
            IsHitTestVisible = false;

            // Instantly park native HWND + WebView2 child HWND offscreen in 0ms while keeping WS_VISIBLE
            // and retaining Win32 foreground focus on QamWindow so the game sees neither press nor release.
            var qamHwnd = new WindowInteropHelper(this).Handle;
            Left = -32000;
            Top = -32000;
            Win32Interop.ParkWindowOffscreenNoActivate(qamHwnd);
            ClosingShieldChanged?.Invoke();

            var maxDeadline = DateTime.UtcNow.AddMilliseconds(FrontendFocusArbitrator.MaxCloseReleaseWaitMs);
            int cleanMs = 0;
            while (DateTime.UtcNow < maxDeadline && ver == _transitionVersion)
            {
                if (holdCheck())
                {
                    cleanMs = 0;
                }
                else
                {
                    cleanMs += 10;
                    if (cleanMs >= FrontendFocusArbitrator.PostReleaseDrainMs)
                    {
                        break;
                    }
                }
                await Task.Delay(10);
            }

            if (ver != _transitionVersion) return;
        }

        _isClosingShieldActive = false;
        Opacity = 1.0;
        IsHitTestVisible = true;
        Hide();
        PositionOnRightEdge();
        _bridge.RestoreMutedGameControllerInput();

        nint restoreHwnd = preferredRestoreHwnd != 0 && Win32Interop.IsWindow(preferredRestoreHwnd)
            ? preferredRestoreHwnd
            : _previousForegroundHwnd;
        if (restoreHwnd != 0 && Win32Interop.IsWindow(restoreHwnd))
        {
            Win32Interop.RestoreWindowFocusIfValid(restoreHwnd);
        }
        ClosingShieldChanged?.Invoke();
    }

    public void RepositionOnRightEdge() => PositionOnRightEdge();

    private void PositionOnRightEdge()
    {
        const double panelWidth = DisplayGeometryHelper.DefaultQamWidthDip;
        var hwnd = new WindowInteropHelper(this).Handle;

        // Prefer the monitor currently hosting the active game/foreground window so QAM docks cleanly on
        // external monitors with mixed DPI scales instead of using boot-frozen SystemParameters metrics (Issue #15).
        nint targetMonitorAnchor = _previousForegroundHwnd != 0 && Win32Interop.IsWindow(_previousForegroundHwnd)
            ? _previousForegroundHwnd
            : 0;

        if (Win32Interop.TryGetMonitorBoundsAndDpi(targetMonitorAnchor, out var monPx, out _, out double scaleX, out double scaleY))
        {
            var layout = DisplayGeometryHelper.ComputeRightEdgeOverlayLayout(
                monPx.Left,
                monPx.Top,
                monPx.Right - monPx.Left,
                monPx.Bottom - monPx.Top,
                scaleX,
                scaleY,
                panelWidth);

            Width = layout.WidthDip;
            Height = layout.HeightDip;
            Left = layout.LeftDip;
            Top = layout.TopDip;

            if (hwnd != 0)
            {
                Win32Interop.SetWindowPos(
                    hwnd,
                    Win32Interop.HWND_TOPMOST,
                    layout.PhysicalX,
                    layout.PhysicalY,
                    layout.PhysicalWidth,
                    layout.PhysicalHeight,
                    Win32Interop.SWP_NOACTIVATE | Win32Interop.SWP_NOOWNERZORDER);
            }
            return;
        }

        var screenWidth = SystemParameters.PrimaryScreenWidth;
        var screenHeight = SystemParameters.PrimaryScreenHeight;
        double targetLeft = Math.Max(0, screenWidth - panelWidth);

        Width = panelWidth;
        Height = screenHeight;
        Left = targetLeft;
        Top = 0;

        if (hwnd != 0 && PresentationSource.FromVisual(this)?.CompositionTarget is { } ct)
        {
            int pxX = (int)Math.Round(targetLeft * ct.TransformToDevice.M11);
            int pxW = (int)Math.Round(panelWidth * ct.TransformToDevice.M11);
            int pxH = (int)Math.Round(screenHeight * ct.TransformToDevice.M22);
            Win32Interop.SetWindowPos(
                hwnd,
                Win32Interop.HWND_TOPMOST,
                pxX,
                0,
                pxW,
                pxH,
                Win32Interop.SWP_NOACTIVATE | Win32Interop.SWP_NOOWNERZORDER);
        }
    }
}
