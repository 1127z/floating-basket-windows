using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using FloatingBasket.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FloatingBasket.App;

public partial class MainWindow : Window
{
    private const int WmNcHitTest = 0x0084;
    private const int WmHotKey = 0x0312;
    private const int HtTransparent = -1;
    private const int HtClient = 1;
    private const int HotKeyId = 0xB451;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Forms.NotifyIcon _tray;
    private readonly AppSettingsService _settingsService = new();
    private readonly StartupService _startupService = new();
    private readonly List<Line> _netLines = [];
    private readonly List<(int A, int B)> _netConnections = [];
    private readonly List<Ellipse> _aimDots = [];
    private BasketballGame? _game;
    private double _lastTime;
    private double _accumulator;
    private bool _draggingBall;
    private bool _draggingHoop;
    private IntPtr _windowHandle;
    private Forms.ToolStripMenuItem? _freeModeItem;
    private Forms.ToolStripMenuItem? _shotClockItem;
    private Forms.ToolStripMenuItem? _displayMenu;
    private string? _selectedDisplayDeviceName;
    private Forms.ToolStripMenuItem? _startupItem;
    private bool _renderingAttached;
    private bool _showScoreboard = true;
    private int _idleFrameCounter;

    public MainWindow()
    {
        InitializeComponent();
        _tray = BuildTrayIcon();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var settings = _settingsService.Load();

        var source = (HwndSource)PresentationSource.FromVisual(this);
        _windowHandle = source.Handle;
        source.AddHook(WindowProc);
        RegisterHotKey(_windowHandle, HotKeyId, ModControl | ModAlt, 0x42);
        _selectedDisplayDeviceName = settings.DisplayDeviceName;
        var screen = FindSelectedScreen() ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        ApplyScreenBounds(screen);
        UpdateLayout();
        _game = new BasketballGame(Math.Max(400, ActualWidth), Math.Max(300, ActualHeight));
        _game.MoveHoop(_game.Height * settings.HoopHeightFraction);
        _game.SetMode(settings.Mode);
        _game.ApplyGameplaySettings(settings.LaunchSensitivity, settings.Gravity);
        _showScoreboard = settings.ShowScoreboard;
        UpdateModeChecks();
        BuildNetMesh();
        BuildAimGuide();
        RebuildDisplayMenu();
        SaveSettings();
        MouseLeftButtonDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseUp;
        ResumeRendering();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        _lastTime = _clock.Elapsed.TotalSeconds;
        RenderScene();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        PauseRendering();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        if (_windowHandle != IntPtr.Zero) UnregisterHotKey(_windowHandle, HotKeyId);
        SaveSettings();
        _tray.Dispose();
    }

    private Forms.NotifyIcon BuildTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show / Hide   Ctrl+Alt+B", null, (_, _) => ToggleVisibility());
        menu.Items.Add("Restart", null, (_, _) => { _game?.Restart(); RenderScene(); });
        menu.Items.Add("Settings...", null, (_, _) => OpenSettings());
        menu.Items.Add(new Forms.ToolStripSeparator());
        _freeModeItem = new Forms.ToolStripMenuItem("Free Play", null, (_, _) => SetMode(PlayMode.FreePlay));
        _shotClockItem = new Forms.ToolStripMenuItem("24 Seconds (Silent)", null, (_, _) => SetMode(PlayMode.ShotClock24));
        menu.Items.Add(_freeModeItem);
        menu.Items.Add(_shotClockItem);
        _displayMenu = new Forms.ToolStripMenuItem("Display");
        menu.Items.Add(_displayMenu);
        menu.Items.Add(new Forms.ToolStripSeparator());
        _startupItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            Checked = SafeReadStartupState(),
            CheckOnClick = false
        };
        _startupItem.Click += (_, _) => ToggleStartup();
        menu.Items.Add(_startupItem);
        menu.Items.Add("Open data folder", null, (_, _) => OpenDataFolder());
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        menu.Items.Add(new Forms.ToolStripMenuItem($"Version {version}") { Enabled = false });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => System.Windows.Application.Current.Shutdown());
        var icon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "Floating Basket",
            Visible = true,
            ContextMenuStrip = menu
        };
        icon.DoubleClick += (_, _) => ToggleVisibility();
        return icon;
    }

    private void ToggleVisibility()
    {
        CancelDrag();
        if (IsVisible)
        {
            PauseRendering();
            Hide();
            return;
        }
        _lastTime = _clock.Elapsed.TotalSeconds;
        _accumulator = 0;
        Show();
        Topmost = true;
        ResumeRendering();
    }

    public void ShowFromExternalRequest()
    {
        if (!IsVisible) Show();
        _lastTime = _clock.Elapsed.TotalSeconds;
        _accumulator = 0;
        Topmost = true;
        ResumeRendering();
    }

    public void OpenSettingsFromExternalRequest()
    {
        ShowFromExternalRequest();
        OpenSettings();
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam.ToInt32() == HotKeyId)
        {
            ToggleVisibility();
            handled = true;
            return IntPtr.Zero;
        }
        if (message != WmNcHitTest || _game is null || _draggingBall || _draggingHoop)
            return IntPtr.Zero;

        var packed = lParam.ToInt64();
        var screenPoint = new System.Windows.Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff));
        var point = PointFromScreen(screenPoint);
        var gamePoint = new Vec2(point.X, point.Y);
        handled = true;
        return (_game.IsPointOnBall(gamePoint) || _game.IsPointOnHoop(gamePoint))
            ? new IntPtr(HtClient)
            : new IntPtr(HtTransparent);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_game is null) return;
        var point = ToVec(e.GetPosition(Arena));
        if (_game.BeginAim(point))
        {
            _draggingBall = true;
            Mouse.Capture(this);
            e.Handled = true;
        }
        else if (_game.IsPointOnHoop(point))
        {
            _draggingHoop = true;
            Mouse.Capture(this);
            e.Handled = true;
        }
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_game is null) return;
        var point = ToVec(e.GetPosition(Arena));
        if (_draggingBall) _game.UpdateAim(point);
        if (_draggingHoop) _game.MoveHoop(point.Y);
        if (_draggingBall || _draggingHoop) RenderScene();
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_game is null) return;
        if (_draggingBall) _game.ReleaseAim(ToVec(e.GetPosition(Arena)));
        var movedHoop = _draggingHoop;
        CancelDrag();
        if (movedHoop) SaveSettings();
        RenderScene();
    }

    private void CancelDrag()
    {
        _draggingBall = false;
        _draggingHoop = false;
        Mouse.Capture(null);
    }

    private void OnRenderFrame(object? sender, EventArgs e)
    {
        if (_game is null || !IsVisible) return;
        var needsFullRate = _game.State is BallState.Aiming or BallState.Flying or BallState.Scored ||
                            _draggingBall || _draggingHoop;
        if (!needsFullRate && _idleFrameCounter++ % 4 != 0) return;
        if (needsFullRate) _idleFrameCounter = 0;
        var now = _clock.Elapsed.TotalSeconds;
        var elapsed = Math.Min(now - _lastTime, 0.1);
        _lastTime = now;
        _accumulator += elapsed;
        var steps = 0;
        while (_accumulator >= GameTuning.FixedStep && steps++ < 12)
        {
            _game.Step(GameTuning.FixedStep);
            _accumulator -= GameTuning.FixedStep;
        }
        RenderScene();
    }

    private void ResumeRendering()
    {
        if (_renderingAttached) return;
        _lastTime = _clock.Elapsed.TotalSeconds;
        _accumulator = 0;
        CompositionTarget.Rendering += OnRenderFrame;
        _renderingAttached = true;
    }

    private void PauseRendering()
    {
        if (!_renderingAttached) return;
        CompositionTarget.Rendering -= OnRenderFrame;
        _renderingAttached = false;
    }

    private void RenderScene()
    {
        if (_game is null) return;
        var radius = GameTuning.BallRadius;
        Canvas.SetLeft(BallVisual, _game.BallPosition.X - radius);
        Canvas.SetTop(BallVisual, _game.BallPosition.Y - radius);
        BallRotationTransform.Angle = _game.BallRotationDegrees;

        var hoop = _game.HoopCenter;
        Backboard.Width = 14;
        Backboard.Height = 140;
        Canvas.SetLeft(Backboard, hoop.X + 62);
        Canvas.SetTop(Backboard, hoop.Y - 82);
        SupportArm.X1 = hoop.X + 68; SupportArm.Y1 = hoop.Y + 38;
        SupportArm.X2 = hoop.X + 22; SupportArm.Y2 = hoop.Y + 10;
        Canvas.SetLeft(RimBackVisual, hoop.X - 54);
        Canvas.SetTop(RimBackVisual, hoop.Y - 9);
        Canvas.SetLeft(RimFrontVisual, hoop.X - 54);
        Canvas.SetTop(RimFrontVisual, hoop.Y - 5);
        ThreePointMark.X1 = ThreePointMark.X2 = _game.ThreePointLineX;
        ThreePointMark.Y1 = _game.Height - 22;
        ThreePointMark.Y2 = _game.Height;
        RenderNet(hoop, _game.NetPoints);

        ScoreText.Text = _game.Mode == PlayMode.ShotClock24
            ? $"{_game.ShotClockRemaining,4:0.0}     SCORE  {_game.Score}"
            : $"SCORE  {_game.Score}     SHOTS  {_game.Attempts}";
        ScorePanel.Background = new SolidColorBrush(_game.ViolationFlash > 0
            ? System.Windows.Media.Color.FromArgb(220, 168, 28, 28)
            : System.Windows.Media.Color.FromArgb(184, 32, 32, 32));
        ScorePanel.Visibility = _showScoreboard ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(ScorePanel, Math.Max(12, hoop.X - 220));
        Canvas.SetTop(ScorePanel, Math.Max(12, hoop.Y - 125));

        RenderAimGuide(_game.AimPreviewPoints);
    }

    private void BuildNetMesh()
    {
        for (var row = 0; row < NetSimulation.Rows; row++)
        for (var column = 0; column < NetSimulation.Columns; column++)
        {
            if (column + 1 < NetSimulation.Columns) AddNetLine(column, row, column + 1, row, 1.15);
            if (row + 1 < NetSimulation.Rows)
            {
                AddNetLine(column, row, column, row + 1, 1.35);
                if ((row + column) % 2 == 0 && column + 1 < NetSimulation.Columns)
                    AddNetLine(column, row, column + 1, row + 1, 1.05);
                else if (column > 0)
                    AddNetLine(column, row, column - 1, row + 1, 1.05);
            }
        }
    }

    private void BuildAimGuide()
    {
        for (var i = 0; i < ShotController.PreviewPointCount; i++)
        {
            var size = Math.Max(3.2, 6.5 - i * 0.2);
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(
                (byte)Math.Max(78, 230 - i * 10), 88, 210, 196));
            brush.Freeze();
            var dot = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = brush,
                IsHitTestVisible = false
            };
            _aimDots.Add(dot);
            AimGuide.Children.Add(dot);
        }
    }

    private void RenderAimGuide(IReadOnlyList<Vec2> points)
    {
        var visible = _game?.State == BallState.Aiming && points.Count > 0;
        AimGuide.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible) return;

        for (var i = 0; i < _aimDots.Count; i++)
        {
            var dot = _aimDots[i];
            if (i >= points.Count)
            {
                dot.Visibility = Visibility.Collapsed;
                continue;
            }
            dot.Visibility = Visibility.Visible;
            Canvas.SetLeft(dot, points[i].X - dot.Width / 2);
            Canvas.SetTop(dot, points[i].Y - dot.Height / 2);
        }
    }

    private void AddNetLine(int ax, int ay, int bx, int by, double thickness)
    {
        var line = new Line
        {
            Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(205, 242, 242, 242)),
            StrokeThickness = thickness,
            IsHitTestVisible = false
        };
        _netConnections.Add((ay * NetSimulation.Columns + ax, by * NetSimulation.Columns + bx));
        _netLines.Add(line);
        NetLayer.Children.Add(line);
    }

    private void RenderNet(Vec2 hoop, IReadOnlyList<Vec2> points)
    {
        for (var i = 0; i < _netConnections.Count; i++)
        {
            var connection = _netConnections[i];
            var a = points[connection.A] + hoop;
            var b = points[connection.B] + hoop;
            SetLine(_netLines[i], a.X, a.Y, b.X, b.Y);
        }
    }

    private static void SetLine(Line line, double x1, double y1, double x2, double y2)
    {
        line.X1 = x1; line.Y1 = y1; line.X2 = x2; line.Y2 = y2;
    }

    private void SetMode(PlayMode mode)
    {
        _game?.SetMode(mode);
        UpdateModeChecks();
        SaveSettings();
        RenderScene();
    }

    private void UpdateModeChecks()
    {
        if (_game is null) return;
        if (_freeModeItem is not null) _freeModeItem.Checked = _game.Mode == PlayMode.FreePlay;
        if (_shotClockItem is not null) _shotClockItem.Checked = _game.Mode == PlayMode.ShotClock24;
    }

    private void SaveSettings()
    {
        if (_game is null || _game.Height <= 0) return;
        try
        {
            _settingsService.Save(new AppSettings(
                _game.HoopCenter.Y / _game.Height,
                _game.Mode,
                _selectedDisplayDeviceName,
                _game.LaunchSensitivity,
                _game.Gravity,
                _showScoreboard));
        }
        catch (IOException)
        {
            // The game remains usable when local settings cannot be written.
        }
        catch (UnauthorizedAccessException)
        {
            // The game remains usable when local settings cannot be written.
        }
    }

    private void OpenSettings()
    {
        if (_game is null) return;
        PauseRendering();
        try
        {
            var window = new SettingsWindow(_game.LaunchSensitivity, _game.Gravity, _showScoreboard);
            if (window.ShowDialog() != true) return;
            _game.ApplyGameplaySettings(window.LaunchSensitivity, window.Gravity);
            _showScoreboard = window.ShowScoreboard;
            SaveSettings();
            RenderScene();
        }
        finally
        {
            if (IsVisible) ResumeRendering();
        }
    }

    private bool SafeReadStartupState()
    {
        try { return _startupService.IsEnabled(); }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException)
        {
            DiagnosticsService.Log(exception, "Unable to read startup setting.");
            return false;
        }
    }

    private void ToggleStartup()
    {
        if (_startupItem is null) return;
        try
        {
            var enabled = !_startupService.IsEnabled();
            _startupService.SetEnabled(enabled);
            _startupItem.Checked = enabled;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            DiagnosticsService.Log(exception, "Unable to update startup setting.");
            Forms.MessageBox.Show(
                "Windows startup setting could not be changed. See the local log for details.",
                "Floating Basket",
                Forms.MessageBoxButtons.OK,
                Forms.MessageBoxIcon.Error);
        }
    }

    private static void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(DiagnosticsService.DataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{DiagnosticsService.DataDirectory}\"",
                UseShellExecute = true
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            DiagnosticsService.Log(exception, "Unable to open data folder.");
        }
    }

    private Forms.Screen? FindSelectedScreen() => Forms.Screen.AllScreens.FirstOrDefault(
        screen => string.Equals(screen.DeviceName, _selectedDisplayDeviceName, StringComparison.OrdinalIgnoreCase));

    private void RebuildDisplayMenu()
    {
        if (_displayMenu is null) return;
        _displayMenu.DropDownItems.Clear();
        foreach (var screen in Forms.Screen.AllScreens)
        {
            var label = screen.Primary ? $"{screen.DeviceName} (Primary)" : screen.DeviceName;
            var item = new Forms.ToolStripMenuItem(label)
            {
                Checked = string.Equals(screen.DeviceName, _selectedDisplayDeviceName, StringComparison.OrdinalIgnoreCase),
                Tag = screen.DeviceName
            };
            item.Click += (_, _) => SelectDisplay((string)item.Tag);
            _displayMenu.DropDownItems.Add(item);
        }
    }

    private void SelectDisplay(string deviceName)
    {
        var screen = Forms.Screen.AllScreens.FirstOrDefault(item =>
            string.Equals(item.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
        if (screen is null) return;
        var hoopFraction = _game is null ? 0.35 : _game.HoopCenter.Y / _game.Height;
        _selectedDisplayDeviceName = screen.DeviceName;
        ApplyScreenBounds(screen);
        UpdateLayout();
        _game?.Resize(Math.Max(400, ActualWidth), Math.Max(300, ActualHeight));
        _game?.MoveHoop((_game?.Height ?? ActualHeight) * hoopFraction);
        RebuildDisplayMenu();
        SaveSettings();
        RenderScene();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var screen = FindSelectedScreen() ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
            SelectDisplay(screen.DeviceName);
        });
    }

    private void ApplyScreenBounds(Forms.Screen screen)
    {
        var area = screen.WorkingArea;
        SetWindowPos(_windowHandle, IntPtr.Zero, area.Left, area.Top, area.Width, area.Height, SwpNoActivate);
        _selectedDisplayDeviceName = screen.DeviceName;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr window, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    private static Vec2 ToVec(System.Windows.Point point) => new(point.X, point.Y);
}
