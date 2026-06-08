using System.Collections.Concurrent;
using System.Text;
using UpcFight.Models;

namespace UpcFight.Services;

/// <summary>
/// 模拟上位机与设备通信服务。
/// 
/// 真实上位机中此处替换为：
///   - TCP: new TcpClient(host, port)  + NetworkStream 异步读
///   - 串口: SerialPort.DataReceived 事件 或 async ReadAsync
///   - Modbus: ModbusClient.ReadHoldingRegistersAsync(...)
/// 
/// 采集结果统一 Enqueue 到 ConcurrentQueue，由 UI 线程消费，
/// 避免任何 Dispatcher.Invoke 混入 IO 热路径。

/// 第一：怎么连上设备
// 连接需要什么参数？（IP、端口、波特率）
// 连接成功/失败怎么通知外部？
// → 写 ConnectAsync() / DisconnectAsync()

// 第二：怎么持续拿到数据
// 数据怎么来？（串口读、TCP收、Modbus轮询）
// 多久读一次？（采样率）
// 读到的字节怎么解析成 DeviceReading？
// 出错了怎么处理？
// → 写 CollectLoopAsync()

// 第三：怎么把数据交出去
// 不能直接操作UI
// → 放进 ConcurrentQueue
// → 让 ViewModel 来取
/// 
/// 
/// 
/// </summary>
public class SimulatedDeviceService
{
    // ── 共享数据队列（生产者：后台IO线程；消费者：UI DispatcherTimer）──
    private readonly ConcurrentQueue<DeviceReading> _queue;

    private CancellationTokenSource? _cts;
    private readonly Random _rng = new();

    // 模拟物理量漂移基准值
    private double _tempBase  = 45.0;
    private double _pressBase = 2.5;
    private double _flowBase  = 60.0;
    private double _voltBase  = 220.0;

    // ── 事件：通知 ViewModel 状态变化（只传数据，不碰 UI）──Action      →  没有返回值
// Func<T>     →  有返回值，T 是返回值类型
    public event Action<bool>?   ConnectionChanged;///Func<T>
    public event Action<string>? LogReceived;

    public bool IsConnected  { get; private set; }
    public bool IsCollecting { get; private set; }

    public SimulatedDeviceService(ConcurrentQueue<DeviceReading> queue)//构造器
    {
        _queue = queue;
    }//service里尽量就只负责采集数据

    // ── 模拟 TCP 三次握手 / 串口 Open ──
    public async Task ConnectAsync()
    {
        LogReceived?.Invoke("[SYS] 正在连接 192.168.1.100:502 (Modbus/TCP)...");
        await Task.Delay(600);   // 模拟网络延迟

        LogReceived?.Invoke("[SYS] TCP CONNECT  SYN → SYN-ACK → ACK  完成");
        await Task.Delay(100);

        // 模拟 Modbus 握手读设备 ID（功能码 0x2B）
        LogReceived?.Invoke("[TX] 00 01 00 00 00 05 01 2B 0E 01 00");
        await Task.Delay(50);
        LogReceived?.Invoke("[RX] 00 01 00 00 00 1C 01 2B 0E 01 00 00 ... DeviceID=SIM-001");

        IsConnected = true;
        ConnectionChanged?.Invoke(true);
        LogReceived?.Invoke("[SYS] ✔ 设备 SIM-001 握手成功，等待开始采集");
    }

    public async Task DisconnectAsync()
    {
        StopCollection();
        await Task.Delay(100);
        IsConnected = false;
        ConnectionChanged?.Invoke(false);
        LogReceived?.Invoke("[SYS] 连接已断开");
    }

    // ── 启动后台采集（Task.Run → 线程池，不阻塞UI）──
    /// <summary>启动后台采集。调用方：ViewModel 的 StartCommand。</summary>
    public void StartCollection()
    {
        // 未连接或已在采集 → 不重复启动
        if (!IsConnected || IsCollecting) return;

        IsCollecting = true;

        // 新建取消源；StopCollection 里 Cancel 同一份 token
        _cts = new CancellationTokenSource();

        // 扔到线程池跑 CollectLoopAsync，不阻塞 UI；_= 表示不关心返回的 Task
        _ = Task.Run(() => CollectLoopAsync(_cts.Token));

        LogReceived?.Invoke("[SYS] 采集线程已启动，采样间隔 500ms");
    }

    /// <summary>
    /// 停止后台采集循环。
    /// 调用方：ViewModel 的 StopCommand，或 DisconnectAsync 内部。
    /// </summary>
    public void StopCollection()
    {
        // ① 守卫：没在采集就直接返回，避免重复 Cancel / 重复打日志
        if (!IsCollecting) return;

        // ② 发取消信号：CollectLoopAsync 里的 token 变为“已请求取消”
        //    - while (!token.IsCancellationRequested) 下一轮不再进入
        //    - await Task.Delay(500, token) 会抛 OperationCanceledException → catch 后 break 退出循环
        //    注意：若此刻正在算一帧数据，可能还会 Enqueue 最后一帧，然后才退出（不是瞬间硬杀线程）
        _cts?.Cancel();

        // ③ 立刻改状态，让 StartCommand 的 CanExecute 恢复为可点（不等到后台 loop 完全结束）
        IsCollecting = false;

        // ④ 通过事件通知 ViewModel 写日志（事件可能在 UI 线程触发；ViewModel 里用 Dispatcher 刷界面）
        LogReceived?.Invoke("[SYS] 采集已停止");
    }

    // ── 核心 IO 循环（运行在线程池，绝不直接操作 UI）──
    private async Task CollectLoopAsync(CancellationToken token)
    {
        ushort txId = 0;

        while (!token.IsCancellationRequested)
        {
            try
            {
                // 模拟物理量随机漂移（布朗运动）
                _tempBase  = Clamp(_tempBase  + Drift(1.5),  20,  85);
                _pressBase = Clamp(_pressBase + Drift(0.08),  0.3, 5.0);
                _flowBase  = Clamp(_flowBase  + Drift(3.0),   0, 120);
                _voltBase  = Clamp(_voltBase  + Drift(1.0),  200, 240);

                double temp  = _tempBase  + Jitter(0.3);
                double press = _pressBase + Jitter(0.01);
                double flow  = _flowBase  + Jitter(1.0);
                double volt  = _voltBase  + Jitter(0.5);

                // 判断状态
                var status = DeviceStatus.Normal;
                if (temp > 75 || press > 4.5 || flow > 110)
                    status = DeviceStatus.Alarm;
                else if (temp > 68 || press > 4.0 || flow > 95)
                    status = DeviceStatus.Warning;

                // 构造模拟 Modbus 响应帧（功能码 0x04 读输入寄存器）
                string rawFrame = BuildModbusFrame(txId++, temp, press, flow, volt);

                var reading = new DeviceReading
                {
                    Timestamp   = DateTime.Now,
                    Temperature = temp,
                    Pressure    = press,
                    FlowRate    = flow,
                    Voltage     = volt,
                    Status      = status,
                    RawFrame    = rawFrame
                };

                // 生产者：入队（线程安全）
                _queue.Enqueue(reading);

                // 模拟 Modbus 请求日志（每5帧打一条，避免日志刷太快）
                if (txId % 5 == 0)
                    LogReceived?.Invoke($"[RX] {rawFrame}");

                await Task.Delay(500, token);   // 2 Hz 采样率
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogReceived?.Invoke($"[ERR] 采集异常: {ex.Message}");
                await Task.Delay(1000, token);
            }
        }
    }

    // ── 工具方法 ──
    private double Drift(double scale) => (_rng.NextDouble() - 0.5) * 2 * scale;
    private double Jitter(double amplitude) => (_rng.NextDouble() - 0.5) * 2 * amplitude;
    private static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));

    /// <summary>构造一条伪 Modbus/TCP 响应帧（仅用于日志展示）</summary>
    private static string BuildModbusFrame(ushort txId, double temp, double press, double flow, double volt)
    {
        // Modbus TCP Header: TransactionID(2) + ProtocolID(2) + Length(2) + UnitID(1)
        // FC04 Response: FunctionCode(1) + ByteCount(1) + Registers(n*2)
        var sb = new StringBuilder();
        sb.Append($"{txId:X4} 0000 000B 01 04 08 ");
        sb.Append($"{(ushort)(temp  * 10):X4} ");
        sb.Append($"{(ushort)(press * 1000):X4} ");
        sb.Append($"{(ushort)(flow  * 10):X4} ");
        sb.Append($"{(ushort)(volt  * 10):X4}");
        return sb.ToString();
    }
}
