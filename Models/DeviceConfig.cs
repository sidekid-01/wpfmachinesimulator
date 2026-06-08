using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UpcFight.Models;

/// <summary>
/// 设备配置实体 — 支持 CRUD 操作的可编辑 Model
/// 继承 ObservableValidator 获得：
///   1. INotifyPropertyChanged（属性变更通知）
///   2. INotifyDataErrorInfo（数据校验通知）
/// </summary>
public partial class DeviceConfig : ObservableValidator
{
    /// <summary>唯一标识（模拟数据库主键）</summary>
    [ObservableProperty]
    private string _id = Guid.NewGuid().ToString("N")[..8].ToUpper();

    /// <summary>设备名称</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "设备名称不能为空")]
    [MinLength(2, ErrorMessage = "设备名称至少2个字符")]
    [MaxLength(32, ErrorMessage = "设备名称不能超过32个字符")]
    private string _deviceName = string.Empty;

    /// <summary>IP 地址</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "IP地址不能为空")]
    [RegularExpression(@"^(\d{1,3}\.){3}\d{1,3}$", ErrorMessage = "IP地址格式不正确")]
    private string _ipAddress = "192.168.1.1";

    /// <summary>端口号</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(1, 65535, ErrorMessage = "端口范围 1-65535")]
    private int _port = 502;

    /// <summary>通信协议</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "请选择通信协议")]
    private string _protocol = "Modbus/TCP";

    /// <summary>采样间隔（毫秒）</summary>
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(100, 10000, ErrorMessage = "采样间隔 100-10000 ms")]
    private int _sampleInterval = 500;

    /// <summary>是否启用</summary>
    [ObservableProperty]
    private bool _isEnabled = true;

    /// <summary>备注说明</summary>
    [ObservableProperty]
    [MaxLength(200, ErrorMessage = "备注不能超过200字符")]
    private string _remark = string.Empty;

    /// <summary>创建时间</summary>
    [ObservableProperty]
    private DateTime _createdAt = DateTime.Now;

    /// <summary>最后修改时间</summary>
    [ObservableProperty]
    private DateTime _updatedAt = DateTime.Now;

    /// <summary>显示用：完整地址</summary>
    public string FullAddress => $"{IpAddress}:{Port}";

    /// <summary>显示用：状态文本</summary>
    public string StatusText => IsEnabled ? "✔ 启用" : "✖ 禁用";

    /// <summary>显示用：状态颜色</summary>
    public string StatusColor => IsEnabled ? "#3FB950" : "#8B949E";

    /// <summary>触发完整校验并返回是否有效</summary>
    public bool Validate()
    {
        ValidateAllProperties();
        return !HasErrors;
    }

    /// <summary>深拷贝（用于编辑时不影响原对象）</summary>
    public DeviceConfig Clone() => new()
    {
        Id = Id,
        DeviceName = DeviceName,
        IpAddress = IpAddress,
        Port = Port,
        Protocol = Protocol,
        SampleInterval = SampleInterval,
        IsEnabled = IsEnabled,
        Remark = Remark,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };

    /// <summary>从另一个配置复制值（用于保存编辑）</summary>
    public void CopyFrom(DeviceConfig source)
    {
        DeviceName = source.DeviceName;
        IpAddress = source.IpAddress;
        Port = source.Port;
        Protocol = source.Protocol;
        SampleInterval = source.SampleInterval;
        IsEnabled = source.IsEnabled;
        Remark = source.Remark;
        UpdatedAt = DateTime.Now;
    }
}

/// <summary>可选协议列表</summary>
public static class ProtocolOptions
{
    public static readonly string[] All =
    [
        "Modbus/TCP",
        "Modbus/RTU",
        "OPC UA",
        "S7 (西门子)",
        "EtherNet/IP",
        "MQTT"
    ];
}
