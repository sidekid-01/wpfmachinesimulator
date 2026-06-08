namespace UpcFight.Models;

/// <summary>一次设备采集帧（对应一帧 Modbus/TCP/串口 报文解析结果）</summary>
public class DeviceReading
{
    public DateTime  Timestamp   { get; init; }
    public string    DeviceId    { get; init; } = "SIM-001";
    public string    Protocol    { get; init; } = "Modbus/TCP";

    /// <summary>通道1：温度 (°C)</summary>
    public double Temperature { get; init; }

    /// <summary>通道2：压力 (MPa)</summary>
    public double Pressure    { get; init; }

    /// <summary>通道3：流量 (L/min)</summary>
    public double FlowRate    { get; init; }

    /// <summary>通道4：电压 (V)</summary>
    public double Voltage     { get; init; }

    public DeviceStatus Status { get; init; }

    /// <summary>模拟原始报文（十六进制字符串），体现协议层细节</summary>
    public string RawFrame { get; init; } = string.Empty;

    // 格式化显示属性（供 DataGrid 绑定）
    public string TimeStr    => Timestamp.ToString("HH:mm:ss.fff");
    public string TempStr    => $"{Temperature:F2} °C";
    public string PressStr   => $"{Pressure:F3} MPa";
    public string FlowStr    => $"{FlowRate:F1} L/min";
    public string VoltStr    => $"{Voltage:F1} V";
    public string StatusStr  => Status switch
    {
        DeviceStatus.Warning => "⚠ 警告",
        DeviceStatus.Alarm   => "✖ 报警",
        _                    => "✔ 正常"
    };
}

public enum DeviceStatus { Normal, Warning, Alarm }
