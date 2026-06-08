using System.Windows;
using System.Windows.Media;
using UpcFight.ViewModels;

namespace UpcFight;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    private readonly ChannelRange[] _ranges =
    [
        new(20,  85),
        new(0.3, 5.0),
        new(0,   120),
        new(200, 240),
    ];

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.ChartDataUpdated += RedrawChart;
        ChartCanvas.SizeChanged += (_, _) => RedrawChart();

        // 初始化设备管理页面
        Loaded += async (_, _) =>
        {
            await _vm.DeviceConfigVM.InitializeAsync();
        };
    }

    private void RedrawChart()
    {
        double w = ChartCanvas.ActualWidth;
        double h = ChartCanvas.ActualHeight;
        if (w < 2 || h < 2) return;

        int count = _vm.BufferCount;
        if (count == 0)
        {
            TempLine.Points = [];
            PressLine.Points = [];
            FlowLine.Points = [];
            VoltLine.Points = [];
            return;
        }

        int bufSize = MainViewModel.ChartBufferSize;
        int startIdx = (_vm.TotalFrames < bufSize)
            ? 0
            : (int)(_vm.TotalFrames % bufSize);

        double xStep = w / Math.Max(count - 1, 1);
        double padding = h * 0.05;
        double drawH = h - 2 * padding;

        var tempPts = new PointCollection(count);
        var pressPts = new PointCollection(count);
        var flowPts = new PointCollection(count);
        var voltPts = new PointCollection(count);

        for (int i = 0; i < count; i++)
        {
            int idx = (startIdx + i) % bufSize;
            double x = i * xStep;

            tempPts.Add(new Point(x, ToY(_vm.TempBuffer[idx], _ranges[0], padding, drawH)));
            pressPts.Add(new Point(x, ToY(_vm.PressBuffer[idx], _ranges[1], padding, drawH)));
            flowPts.Add(new Point(x, ToY(_vm.FlowBuffer[idx], _ranges[2], padding, drawH)));
            voltPts.Add(new Point(x, ToY(_vm.VoltBuffer[idx], _ranges[3], padding, drawH)));
        }

        TempLine.Points = tempPts;
        PressLine.Points = pressPts;
        FlowLine.Points = flowPts;
        VoltLine.Points = voltPts;

        DrawGridLines(w, h);
    }

    private static double ToY(double value, ChannelRange range, double padding, double drawH)
    {
        double normalized = (value - range.Min) / (range.Max - range.Min);
        normalized = Math.Clamp(normalized, 0, 1);
        return padding + (1 - normalized) * drawH;
    }

    private void DrawGridLines(double w, double h)
    {
        var toRemove = ChartCanvas.Children
            .OfType<System.Windows.Shapes.Line>()
            .Where(l => l.Tag as string == "grid")
            .ToList();
        foreach (var l in toRemove) ChartCanvas.Children.Remove(l);

        for (int i = 1; i <= 3; i++)
        {
            double y = h * i / 4.0;
            var line = new System.Windows.Shapes.Line
            {
                X1 = 0, X2 = w,
                Y1 = y, Y2 = y,
                Stroke = new SolidColorBrush(Color.FromRgb(0x21, 0x26, 0x2D)),
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection([4, 4]),
                Tag = "grid"
            };
            ChartCanvas.Children.Insert(0, line);
        }
    }

    private record ChannelRange(double Min, double Max);
}
