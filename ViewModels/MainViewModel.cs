using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UpcFight.Models;
using UpcFight.Services;

namespace UpcFight.ViewModels;

/// <summary>
/// 主界面 ViewModel（使用 CommunityToolkit.Mvvm 重构版）
/// 
/// 改进点：
///   1. 继承 ObservableObject，使用 [ObservableProperty] 简化属性通知
///   2. 使用 [RelayCommand] 替代手动 RelayCommand
///   3. 集成操作日志记录
///   4. 支持页面切换（监控 / 设备管理 / 日志）
/// </summary>
public partial class MainViewModel : ObservableObject
{
    // ═══════════════════════════════════════════
    // 服务 & 队列
    // ═══════════════════════════════════════════
    
    private readonly ConcurrentQueue<DeviceReading> _queue = new();
    private readonly SimulatedDeviceService _service;
    private readonly OperationLogService _logService = OperationLogService.Instance;
    private readonly DispatcherTimer _uiTimer;

    // ═══════════════════════════════════════════
    // 子 ViewModel（设备管理）
    // ═══════════════════════════════════════════

    public DeviceConfigViewModel DeviceConfigVM { get; } = new();

    // ═══════════════════════════════════════════
    // 波形缓冲
    // ═══════════════════════════════════════════

    public const int ChartBufferSize = 120;
    public readonly double[] TempBuffer  = new double[ChartBufferSize];
    public readonly double[] PressBuffer = new double[ChartBufferSize];
    public readonly double[] FlowBuffer  = new double[ChartBufferSize];
    public readonly double[] VoltBuffer  = new double[ChartBufferSize];
    private int _bufferHead = 0;

    [ObservableProperty]
    private int _bufferCount;

    public event Action? ChartDataUpdated;

    // ═══════════════════════════════════════════
    // 集合（自带通知）
    // ═══════════════════════════════════════════

    public ObservableCollection<DeviceReading> Readings { get; } = [];
    public ObservableCollection<string> LogLines { get; } = [];
    public ObservableCollection<OperationLog> OperationLogs { get; } = [];

    // ═══════════════════════════════════════════
    // 页面切换
    // ═══════════════════════════════════════════

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMonitorPage))]
    [NotifyPropertyChangedFor(nameof(IsDevicePage))]
    [NotifyPropertyChangedFor(nameof(IsLogPage))]
    private int _currentPageIndex = 0;

    public bool IsMonitorPage => CurrentPageIndex == 0;
    public bool IsDevicePage  => CurrentPageIndex == 1;
    public bool IsLogPage     => CurrentPageIndex == 2;

    // ═══════════════════════════════════════════
    // 连接 & 采集状态（使用 [ObservableProperty]）
    // ═══════════════════════════════════════════

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private bool _isConnected;

    [ObservableProperty]
    private string _connectionStatus = "○ 未连接";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private bool _isCollecting;

    // ═══════════════════════════════════════════
    // 实时数值
    // ═══════════════════════════════════════════

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TempDisplay))]
    private double _currentTemperature;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PressDisplay))]
    private double _currentPressure;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlowDisplay))]
    private double _currentFlowRate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VoltDisplay))]
    private double _currentVoltage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusColor))]
    private DeviceStatus _currentStatus;

    [ObservableProperty]
    private string _lastUpdateTime = "--:--:--";

    [ObservableProperty]
    private long _totalFrames;

    // 派生显示属性
    public string TempDisplay  => $"{CurrentTemperature:F1}";
    public string PressDisplay => $"{CurrentPressure:F3}";
    public string FlowDisplay  => $"{CurrentFlowRate:F1}";
    public string VoltDisplay  => $"{CurrentVoltage:F1}";

    public string StatusColor => CurrentStatus switch
    {
        DeviceStatus.Alarm   => "#F78166",
        DeviceStatus.Warning => "#E3B341",
        _                    => "#3FB950"
    };

    // ═══════════════════════════════════════════
    // 构造函数
    // ═══════════════════════════════════════════

    public MainViewModel()
    {
        _service = new SimulatedDeviceService(_queue);
        _service.ConnectionChanged += OnConnectionChanged;
        _service.LogReceived += OnLogReceived;

        // UI 定时器：每 100ms 消费队列
        _uiTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _uiTimer.Tick += DrainQueue;
        _uiTimer.Start();

        // 订阅操作日志变更
        _logService.LogAdded += OnOperationLogAdded;
    }

    // ═══════════════════════════════════════════
    // 页面切换命令
    // ═══════════════════════════════════════════

    [RelayCommand]
    private void SwitchToMonitor() => CurrentPageIndex = 0;

    [RelayCommand]
    private void SwitchToDevice() => CurrentPageIndex = 1;

    [RelayCommand]
    private void SwitchToLog() => CurrentPageIndex = 2;

    // ═══════════════════════════════════════════
    // 连接命令（异步）
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        try
        {
            await _service.ConnectAsync();
            _logService.LogSuccess(OperationType.Connect, "设备连接", 
                "连接设备 SIM-001 (192.168.1.100:502)");
        }
        catch (Exception ex)
        {
            _logService.LogFailed(OperationType.Connect, "设备连接", 
                "连接设备失败", ex.Message);
        }
    }

    private bool CanConnect() => !IsConnected;

    // ═══════════════════════════════════════════
    // 断开连接命令
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private async Task DisconnectAsync()
    {
        try
        {
            await _service.DisconnectAsync();
            _logService.LogSuccess(OperationType.Disconnect, "设备连接", 
                "断开设备 SIM-001");
        }
        catch (Exception ex)
        {
            _logService.LogFailed(OperationType.Disconnect, "设备连接", 
                "断开连接失败", ex.Message);
        }
    }

    private bool CanDisconnect() => IsConnected;

    // ═══════════════════════════════════════════
    // 开始采集命令
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        _service.StartCollection();
        IsCollecting = _service.IsCollecting;
        _logService.LogSuccess(OperationType.StartCollection, "数据采集", 
            "开始采集数据，采样间隔 500ms");
    }

    private bool CanStart() => IsConnected && !_service.IsCollecting;

    // ═══════════════════════════════════════════
    // 停止采集命令
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        _service.StopCollection();
        IsCollecting = _service.IsCollecting;
        _logService.LogSuccess(OperationType.StopCollection, "数据采集", 
            $"停止采集，共采集 {TotalFrames} 帧");
    }

    private bool CanStop() => _service.IsCollecting;

    // ═══════════════════════════════════════════
    // 清除数据命令
    // ═══════════════════════════════════════════

    [RelayCommand]
    private void Clear()
    {
        Readings.Clear();
        LogLines.Clear();
        BufferCount = 0;
        _bufferHead = 0;
        Array.Clear(TempBuffer,  0, ChartBufferSize);
        Array.Clear(PressBuffer, 0, ChartBufferSize);
        Array.Clear(FlowBuffer,  0, ChartBufferSize);
        Array.Clear(VoltBuffer,  0, ChartBufferSize);
        TotalFrames = 0;
        ChartDataUpdated?.Invoke();

        _logService.LogSuccess(OperationType.Delete, "数据管理", 
            "清除所有采集数据和日志");
    }

    // ═══════════════════════════════════════════
    // 清除操作日志命令
    // ═══════════════════════════════════════════

    [RelayCommand]
    private void ClearOperationLogs()
    {
        OperationLogs.Clear();
        _logService.Clear();
    }

    // ═══════════════════════════════════════════
    // 队列消费（UI 线程定时器触发）
    // ═══════════════════════════════════════════

    private void DrainQueue(object? sender, EventArgs e)
    {
        bool hasNew = false;

        while (_queue.TryDequeue(out var reading))
        {
            // 更新波形缓冲
            int idx = _bufferHead % ChartBufferSize;
            TempBuffer[idx]  = reading.Temperature;
            PressBuffer[idx] = reading.Pressure;
            FlowBuffer[idx]  = reading.FlowRate;
            VoltBuffer[idx]  = reading.Voltage;
            _bufferHead++;
            BufferCount = Math.Min(BufferCount + 1, ChartBufferSize);

            // 更新绑定属性
            CurrentTemperature = reading.Temperature;
            CurrentPressure    = reading.Pressure;
            CurrentFlowRate    = reading.FlowRate;
            CurrentVoltage     = reading.Voltage;
            CurrentStatus      = reading.Status;
            LastUpdateTime     = reading.TimeStr;
            TotalFrames++;

            // 更新历史记录
            Readings.Insert(0, reading);
            if (Readings.Count > 300)
                Readings.RemoveAt(Readings.Count - 1);

            hasNew = true;
        }

        if (hasNew)
        {
            RaiseCommandStates();
            ChartDataUpdated?.Invoke();
        }
    }

    // ═══════════════════════════════════════════
    // 事件处理
    // ═══════════════════════════════════════════

    private void OnConnectionChanged(bool connected)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            IsConnected = connected;
            ConnectionStatus = connected 
                ? "● 已连接  SIM-001 [Modbus/TCP]" 
                : "○ 未连接";
            RaiseCommandStates();
        });
    }

    private void OnLogReceived(string msg)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            LogLines.Insert(0, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}");
            if (LogLines.Count > 200)
                LogLines.RemoveAt(LogLines.Count - 1);
        });
    }

    private void OnOperationLogAdded(OperationLog log)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            OperationLogs.Insert(0, log);
            if (OperationLogs.Count > 500)
                OperationLogs.RemoveAt(OperationLogs.Count - 1);
        });
    }

    private void RaiseCommandStates()
    {
        ConnectCommand.NotifyCanExecuteChanged();
        DisconnectCommand.NotifyCanExecuteChanged();
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }
}
