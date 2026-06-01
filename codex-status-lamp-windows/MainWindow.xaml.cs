using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace codex_status_lamp_windows;

public partial class MainWindow : Window
{
    private const double BaseExpandedWidth = 220;
    private const double BaseExpandedHeight = 258;

    private const double MinScale = 0.68;
    private const double MaxScale = 1.65;

    private const double BaseDockedShortSize = 34;
    private const double BaseDockedLongSize = 82;

    private const double EdgeMargin = 6;

    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _pulseTimer;

    private string _lastRawJson = "";
    private string _currentColor = "green";

    private bool _isDocked;
    private bool _isRedPulseHigh;
    private bool _isUiReady;

    private bool _isDockedDragging;
    private Point _dockDragStartScreenPointDip;
    private double _dockDragStartLeft;
    private double _dockDragStartTop;

    private double _scale = 1.0;

    private LampDockMode _dockMode = LampDockMode.Free;

    private double? _expandedLeft;
    private double? _expandedTop;

    private double? _dockedLeft;
    private double? _dockedTop;

    public MainWindow()
    {
        InitializeComponent();

        _statusTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _statusTimer.Tick += (_, _) => LoadStatus();

        _pulseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(650)
        };
        _pulseTimer.Tick += (_, _) => UpdatePulse();

        LoadSettings();

        _isUiReady = true;
        ApplyScaleToMenu();

        Loaded += (_, _) =>
        {
            if (_isDocked && _dockMode != LampDockMode.Free)
            {
                ShowDockedMode(_dockMode, rememberExpandedWindow: false);
            }
            else
            {
                ShowExpandedMode(restoreSavedPosition: true);
            }
        };

        LoadStatus();

        _statusTimer.Start();
        _pulseTimer.Start();
    }

    private void LoadStatus()
    {
        try
        {
            string statusFilePath = GetStatusFilePath();

            if (!File.Exists(statusFilePath))
            {
                ApplyVisualStatus("gray", "", "");
                return;
            }

            string rawJson = File.ReadAllText(statusFilePath);

            if (rawJson == _lastRawJson)
            {
                return;
            }

            _lastRawJson = rawJson;

            LampStatusPayload? payload = JsonSerializer.Deserialize<LampStatusPayload>(
                rawJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            );

            if (payload == null)
            {
                ApplyVisualStatus("gray", "", "");
                return;
            }

            ApplyVisualStatus(
                payload.Color ?? "gray",
                payload.Workspace ?? "",
                payload.UpdatedAt ?? ""
            );
        }
        catch
        {
            ApplyVisualStatus("gray", "", "");
        }
    }

    private static string GetStatusFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "CodexStatusLamp", "status.json");
    }

    private static string GetSettingsFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "CodexStatusLamp", "lamp-settings.json");
    }

    private void ApplyVisualStatus(string color, string workspace, string updatedAt)
    {
        _currentColor = color;

        LampColorSet colors = GetColorSet(color);

        StatusLight.Fill = CreateLampBrush(
            colors.Highlight,
            colors.Main,
            colors.Dark
        );

        OuterGlow.Fill = new SolidColorBrush(Color.FromArgb(
            42,
            colors.Main.R,
            colors.Main.G,
            colors.Main.B
        ));

        LightShadow.Color = colors.Main;
        OuterGlowShadow.Color = colors.Main;

        InfoPanel.BorderBrush = new SolidColorBrush(Color.FromArgb(
            42,
            colors.Main.R,
            colors.Main.G,
            colors.Main.B
        ));

        WorkspaceText.Text = string.IsNullOrWhiteSpace(workspace)
            ? "工作区：未检测到"
            : $"工作区：{workspace}";

        UpdatedAtText.Text = string.IsNullOrWhiteSpace(updatedAt)
            ? "更新时间：未知"
            : $"更新时间：{updatedAt}";

        UpdateTrafficLights();
    }

    private static LampColorSet GetColorSet(string color)
    {
        if (color.Equals("red", StringComparison.OrdinalIgnoreCase))
        {
            return new LampColorSet(
                Highlight: Color.FromRgb(255, 198, 192),
                Main: Color.FromRgb(244, 67, 54),
                Dark: Color.FromRgb(145, 27, 22)
            );
        }

        if (color.Equals("yellow", StringComparison.OrdinalIgnoreCase))
        {
            return new LampColorSet(
                Highlight: Color.FromRgb(255, 245, 190),
                Main: Color.FromRgb(255, 193, 7),
                Dark: Color.FromRgb(190, 125, 0)
            );
        }

        if (color.Equals("green", StringComparison.OrdinalIgnoreCase))
        {
            return new LampColorSet(
                Highlight: Color.FromRgb(194, 255, 214),
                Main: Color.FromRgb(76, 175, 80),
                Dark: Color.FromRgb(27, 104, 46)
            );
        }

        return new LampColorSet(
            Highlight: Color.FromRgb(225, 232, 240),
            Main: Color.FromRgb(140, 150, 164),
            Dark: Color.FromRgb(70, 77, 88)
        );
    }

    private static RadialGradientBrush CreateLampBrush(Color highlight, Color main, Color dark)
    {
        return new RadialGradientBrush
        {
            GradientOrigin = new Point(0.34, 0.27),
            Center = new Point(0.45, 0.42),
            RadiusX = 0.72,
            RadiusY = 0.72,
            GradientStops =
            {
                new GradientStop(highlight, 0),
                new GradientStop(main, 0.54),
                new GradientStop(dark, 1)
            }
        };
    }

    private void UpdateTrafficLights()
    {
        LampColorSet red = GetColorSet("red");
        LampColorSet yellow = GetColorSet("yellow");
        LampColorSet green = GetColorSet("green");

        bool redActive = _currentColor.Equals("red", StringComparison.OrdinalIgnoreCase);
        bool yellowActive = _currentColor.Equals("yellow", StringComparison.OrdinalIgnoreCase);
        bool greenActive = _currentColor.Equals("green", StringComparison.OrdinalIgnoreCase);

        SetTrafficLight(RedTrafficLight, RedTrafficShadow, redActive, red);
        SetTrafficLight(YellowTrafficLight, YellowTrafficShadow, yellowActive, yellow);
        SetTrafficLight(GreenTrafficLight, GreenTrafficShadow, greenActive, green);
    }

    private static void SetTrafficLight(
        System.Windows.Shapes.Ellipse lamp,
        System.Windows.Media.Effects.DropShadowEffect shadow,
        bool active,
        LampColorSet activeColors
    )
    {
        if (active)
        {
            lamp.Fill = CreateLampBrush(
                activeColors.Highlight,
                activeColors.Main,
                activeColors.Dark
            );

            shadow.Color = activeColors.Main;
            shadow.BlurRadius = 18;
            shadow.Opacity = 0.95;
        }
        else
        {
            lamp.Fill = CreateLampBrush(
                Color.FromRgb(117, 122, 130),
                Color.FromRgb(68, 73, 80),
                Color.FromRgb(31, 34, 39)
            );

            shadow.Color = Color.FromRgb(54, 58, 64);
            shadow.BlurRadius = 4;
            shadow.Opacity = 0.20;
        }
    }

    private void UpdatePulse()
    {
        if (_isDocked)
        {
            return;
        }

        if (_currentColor.Equals("red", StringComparison.OrdinalIgnoreCase))
        {
            _isRedPulseHigh = !_isRedPulseHigh;

            OuterGlow.Opacity = _isRedPulseHigh ? 0.64 : 0.28;
            LightShadow.Opacity = _isRedPulseHigh ? 1.0 : 0.70;
            OuterGlowShadow.BlurRadius = _isRedPulseHigh ? 56 : 38;
            return;
        }

        if (_currentColor.Equals("yellow", StringComparison.OrdinalIgnoreCase))
        {
            OuterGlow.Opacity = 0.42;
            LightShadow.Opacity = 0.95;
            OuterGlowShadow.BlurRadius = 48;
            return;
        }

        OuterGlow.Opacity = 0.34;
        LightShadow.Opacity = 0.95;
        OuterGlowShadow.BlurRadius = 52;
    }

    private void RootSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isDocked || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch
        {
            return;
        }

        KeepInsideCurrentMonitor();

        _expandedLeft = Left;
        _expandedTop = Top;

        SaveSettings();
    }

    private void DockedPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isDocked || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _isDockedDragging = true;
        _dockDragStartScreenPointDip = GetMouseScreenPointDip(e);
        _dockDragStartLeft = Left;
        _dockDragStartTop = Top;

        DockedPanel.CaptureMouse();
        e.Handled = true;
    }

    private void DockedPanel_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDocked || !_isDockedDragging)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            StopDockedDragging();
            return;
        }

        Point currentPoint = GetMouseScreenPointDip(e);

        double deltaX = currentPoint.X - _dockDragStartScreenPointDip.X;
        double deltaY = currentPoint.Y - _dockDragStartScreenPointDip.Y;

        Rect workArea = GetMonitorWorkAreaByMouse(e);

        switch (_dockMode)
        {
            case LampDockMode.Top:
                Top = workArea.Top + EdgeMargin;
                Left = Clamp(
                    _dockDragStartLeft + deltaX,
                    workArea.Left + EdgeMargin,
                    workArea.Right - Width - EdgeMargin
                );
                break;

            case LampDockMode.Left:
                Left = workArea.Left + EdgeMargin;
                Top = Clamp(
                    _dockDragStartTop + deltaY,
                    workArea.Top + EdgeMargin,
                    workArea.Bottom - Height - EdgeMargin
                );
                break;

            case LampDockMode.Right:
                Left = workArea.Right - Width - EdgeMargin;
                Top = Clamp(
                    _dockDragStartTop + deltaY,
                    workArea.Top + EdgeMargin,
                    workArea.Bottom - Height - EdgeMargin
                );
                break;
        }

        _dockedLeft = Left;
        _dockedTop = Top;

        e.Handled = true;
    }

    private void DockedPanel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        StopDockedDragging();
        SaveSettings();
        e.Handled = true;
    }

    private void StopDockedDragging()
    {
        if (!_isDockedDragging)
        {
            return;
        }

        _isDockedDragging = false;
        DockedPanel.ReleaseMouseCapture();

        _dockedLeft = Left;
        _dockedTop = Top;
    }

    private void ShowDockedMode(LampDockMode mode, bool rememberExpandedWindow)
    {
        if (rememberExpandedWindow)
        {
            _expandedLeft = Left;
            _expandedTop = Top;
            _dockedLeft = Left;
            _dockedTop = Top;
        }

        _isDocked = true;
        _dockMode = mode;

        MinWidth = 1;
        MinHeight = 1;

        ExpandedPanel.Visibility = Visibility.Collapsed;
        DockedPanel.Visibility = Visibility.Visible;

        TrafficStack.Orientation = mode == LampDockMode.Top
            ? System.Windows.Controls.Orientation.Horizontal
            : System.Windows.Controls.Orientation.Vertical;

        Rect dockedRect = GetDockedRect(mode);

        Width = dockedRect.Width;
        Height = dockedRect.Height;
        Left = dockedRect.Left;
        Top = dockedRect.Top;

        _dockedLeft = Left;
        _dockedTop = Top;

        UpdateTrafficLights();
        SaveSettings();
    }

    private void ShowExpandedMode(bool restoreSavedPosition)
    {
        _isDocked = false;
        _dockMode = LampDockMode.Free;

        MinWidth = BaseExpandedWidth * MinScale;
        MinHeight = BaseExpandedHeight * MinScale;

        DockedPanel.Visibility = Visibility.Collapsed;
        ExpandedPanel.Visibility = Visibility.Visible;

        Width = BaseExpandedWidth * _scale;
        Height = BaseExpandedHeight * _scale;

        if (restoreSavedPosition && HasSavedPoint(_expandedLeft, _expandedTop))
        {
            Left = _expandedLeft!.Value;
            Top = _expandedTop!.Value;
        }

        KeepInsideCurrentMonitor();

        _expandedLeft = Left;
        _expandedTop = Top;

        SaveSettings();
    }

    private Rect GetDockedRect(LampDockMode mode)
    {
        double shortSize = BaseDockedShortSize * _scale;
        double longSize = BaseDockedLongSize * _scale;

        double baseLeft = PickSavedValue(_dockedLeft, _expandedLeft, Left);
        double baseTop = PickSavedValue(_dockedTop, _expandedTop, Top);

        Rect workArea = GetMonitorWorkAreaAtDip(
            baseLeft + 10,
            baseTop + 10
        );

        if (mode == LampDockMode.Top)
        {
            double left = Clamp(
                baseLeft,
                workArea.Left + EdgeMargin,
                workArea.Right - longSize - EdgeMargin
            );

            return new Rect(
                left,
                workArea.Top + EdgeMargin,
                longSize,
                shortSize
            );
        }

        if (mode == LampDockMode.Left)
        {
            double top = Clamp(
                baseTop,
                workArea.Top + EdgeMargin,
                workArea.Bottom - longSize - EdgeMargin
            );

            return new Rect(
                workArea.Left + EdgeMargin,
                top,
                shortSize,
                longSize
            );
        }

        if (mode == LampDockMode.Right)
        {
            double top = Clamp(
                baseTop,
                workArea.Top + EdgeMargin,
                workArea.Bottom - longSize - EdgeMargin
            );

            return new Rect(
                workArea.Right - shortSize - EdgeMargin,
                top,
                shortSize,
                longSize
            );
        }

        return new Rect(
            Left,
            Top,
            BaseExpandedWidth * _scale,
            BaseExpandedHeight * _scale
        );
    }

    private void MenuSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isUiReady)
        {
            return;
        }

        _scale = Math.Round(MenuSizeSlider.Value, 2);
        ApplyScaleToMenu();

        if (_isDocked && _dockMode != LampDockMode.Free)
        {
            Rect dockedRect = GetDockedRect(_dockMode);

            Width = dockedRect.Width;
            Height = dockedRect.Height;
            Left = dockedRect.Left;
            Top = dockedRect.Top;

            _dockedLeft = Left;
            _dockedTop = Top;
        }
        else
        {
            Width = BaseExpandedWidth * _scale;
            Height = BaseExpandedHeight * _scale;

            KeepInsideCurrentMonitor();

            _expandedLeft = Left;
            _expandedTop = Top;
        }

        SaveSettings();
    }

    private void ApplyScaleToMenu()
    {
        if (MenuSizeSlider != null)
        {
            MenuSizeSlider.Value = _scale;
        }

        if (ScaleText != null)
        {
            ScaleText.Text = $"{Math.Round(_scale * 100)}%";
        }
    }

    private void ResetSizeButton_Click(object sender, RoutedEventArgs e)
    {
        _scale = 1.0;
        ApplyScaleToMenu();

        if (_isDocked && _dockMode != LampDockMode.Free)
        {
            Rect dockedRect = GetDockedRect(_dockMode);

            Width = dockedRect.Width;
            Height = dockedRect.Height;
            Left = dockedRect.Left;
            Top = dockedRect.Top;

            _dockedLeft = Left;
            _dockedTop = Top;
        }
        else
        {
            Width = BaseExpandedWidth;
            Height = BaseExpandedHeight;

            KeepInsideCurrentMonitor();

            _expandedLeft = Left;
            _expandedTop = Top;
        }

        SaveSettings();
    }

    private void SnapTopButton_Click(object sender, RoutedEventArgs e)
    {
        ShowDockedMode(LampDockMode.Top, rememberExpandedWindow: !_isDocked);
    }

    private void SnapLeftButton_Click(object sender, RoutedEventArgs e)
    {
        ShowDockedMode(LampDockMode.Left, rememberExpandedWindow: !_isDocked);
    }

    private void SnapRightButton_Click(object sender, RoutedEventArgs e)
    {
        ShowDockedMode(LampDockMode.Right, rememberExpandedWindow: !_isDocked);
    }

    private void FreeModeButton_Click(object sender, RoutedEventArgs e)
    {
        ShowExpandedMode(restoreSavedPosition: true);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        Close();
    }

    private void KeepInsideCurrentMonitor()
    {
        Rect workArea = GetMonitorWorkAreaAtDip(
            Left + Math.Max(Width, 1) / 2,
            Top + Math.Max(Height, 1) / 2
        );

        Left = Clamp(
            Left,
            workArea.Left + EdgeMargin,
            workArea.Right - Width - EdgeMargin
        );

        Top = Clamp(
            Top,
            workArea.Top + EdgeMargin,
            workArea.Bottom - Height - EdgeMargin
        );
    }

    private Rect GetMonitorWorkAreaByMouse(MouseEventArgs e)
    {
        Point devicePoint = PointToScreen(e.GetPosition(this));
        return GetMonitorWorkAreaAtDevice(devicePoint.X, devicePoint.Y);
    }

    private Rect GetMonitorWorkAreaAtDip(double dipX, double dipY)
    {
        Point devicePoint = DipToDevice(new Point(dipX, dipY));
        return GetMonitorWorkAreaAtDevice(devicePoint.X, devicePoint.Y);
    }

    private Rect GetMonitorWorkAreaAtDevice(double deviceX, double deviceY)
    {
        IntPtr monitor = MonitorFromPoint(
            new NativePoint
            {
                X = (int)Math.Round(deviceX),
                Y = (int)Math.Round(deviceY)
            },
            2
        );

        MonitorInfo info = new()
        {
            CbSize = Marshal.SizeOf<MonitorInfo>()
        };

        if (!GetMonitorInfo(monitor, ref info))
        {
            return new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight
            );
        }

        Point topLeftDip = DeviceToDip(new Point(info.Work.Left, info.Work.Top));
        Point bottomRightDip = DeviceToDip(new Point(info.Work.Right, info.Work.Bottom));

        return new Rect(
            topLeftDip.X,
            topLeftDip.Y,
            bottomRightDip.X - topLeftDip.X,
            bottomRightDip.Y - topLeftDip.Y
        );
    }

    private Point GetMouseScreenPointDip(MouseEventArgs e)
    {
        Point devicePoint = PointToScreen(e.GetPosition(this));
        return DeviceToDip(devicePoint);
    }

    private Point DipToDevice(Point point)
    {
        HwndSource? source = PresentationSource.FromVisual(this) as HwndSource;

        if (source?.CompositionTarget == null)
        {
            return point;
        }

        return source.CompositionTarget.TransformToDevice.Transform(point);
    }

    private Point DeviceToDip(Point point)
    {
        HwndSource? source = PresentationSource.FromVisual(this) as HwndSource;

        if (source?.CompositionTarget == null)
        {
            return point;
        }

        return source.CompositionTarget.TransformFromDevice.Transform(point);
    }

    private static double Clamp(double value, double min, double max)
    {
        if (max < min)
        {
            return min;
        }

        return Math.Max(min, Math.Min(value, max));
    }

    private static bool HasSavedPoint(double? left, double? top)
    {
        if (left == null || top == null)
        {
            return false;
        }

        if (double.IsNaN(left.Value) || double.IsNaN(top.Value))
        {
            return false;
        }

        if (double.IsInfinity(left.Value) || double.IsInfinity(top.Value))
        {
            return false;
        }

        return true;
    }

    private static double PickSavedValue(
        double? first,
        double? second,
        double fallback
    )
    {
        if (first != null && !double.IsNaN(first.Value) && !double.IsInfinity(first.Value))
        {
            return first.Value;
        }

        if (second != null && !double.IsNaN(second.Value) && !double.IsInfinity(second.Value))
        {
            return second.Value;
        }

        return fallback;
    }

    private void LoadSettings()
    {
        try
        {
            string settingsFilePath = GetSettingsFilePath();

            if (!File.Exists(settingsFilePath))
            {
                return;
            }

            string rawJson = File.ReadAllText(settingsFilePath);

            LampSettings? settings = JsonSerializer.Deserialize<LampSettings>(
                rawJson,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            );

            if (settings == null)
            {
                return;
            }

            _scale = settings.Scale;

            if (_scale < MinScale || _scale > MaxScale)
            {
                _scale = 1.0;
            }

            _expandedLeft = settings.ExpandedLeft;
            _expandedTop = settings.ExpandedTop;
            _dockedLeft = settings.DockedLeft;
            _dockedTop = settings.DockedTop;

            if (Enum.TryParse(settings.DockMode, out LampDockMode mode))
            {
                _dockMode = mode;
            }

            _isDocked = settings.IsDocked && _dockMode != LampDockMode.Free;
        }
        catch
        {
            _scale = 1.0;
            _dockMode = LampDockMode.Free;
            _isDocked = false;
        }
    }

    private void SaveSettings()
    {
        try
        {
            if (_isDocked)
            {
                _dockedLeft = Left;
                _dockedTop = Top;
            }
            else
            {
                _expandedLeft = Left;
                _expandedTop = Top;
            }

            string settingsFilePath = GetSettingsFilePath();
            string? settingsDir = Path.GetDirectoryName(settingsFilePath);

            if (!string.IsNullOrWhiteSpace(settingsDir) && !Directory.Exists(settingsDir))
            {
                Directory.CreateDirectory(settingsDir);
            }

            LampSettings settings = new()
            {
                IsDocked = _isDocked,
                DockMode = _dockMode.ToString(),
                Scale = _scale,
                ExpandedLeft = _expandedLeft,
                ExpandedTop = _expandedTop,
                DockedLeft = _dockedLeft,
                DockedTop = _dockedTop
            };

            File.WriteAllText(
                settingsFilePath,
                JsonSerializer.Serialize(settings, new JsonSerializerOptions
                {
                    WriteIndented = true
                })
            );
        }
        catch
        {
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint pt, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int CbSize;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }
}

public class LampStatusPayload
{
    public string? Status { get; set; }
    public string? Color { get; set; }
    public string? Source { get; set; }
    public string? Message { get; set; }
    public string? UpdatedAt { get; set; }
    public string? Workspace { get; set; }
}

public class LampSettings
{
    public bool IsDocked { get; set; }
    public string DockMode { get; set; } = "Free";
    public double Scale { get; set; } = 1.0;
    public double? ExpandedLeft { get; set; }
    public double? ExpandedTop { get; set; }
    public double? DockedLeft { get; set; }
    public double? DockedTop { get; set; }
}

public enum LampDockMode
{
    Free,
    Top,
    Left,
    Right
}

public readonly record struct LampColorSet(
    Color Highlight,
    Color Main,
    Color Dark
);