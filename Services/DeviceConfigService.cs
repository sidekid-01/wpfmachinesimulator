using System.Text.Json;
using UpcFight.Models;

namespace UpcFight.Services;

/// <summary>
/// 设备配置服务 — 提供 CRUD 操作
/// 
/// 设计要点：
///   1. 模拟异步加载（真实项目会读数据库/文件）
///   2. 内置示例数据（便于演示）
///   3. 所有操作记录到 OperationLogService
/// </summary>
public class DeviceConfigService
{
    private readonly List<DeviceConfig> _configs = [];
    private readonly OperationLogService _logService = OperationLogService.Instance;
    ///DeviceConfigService 主动挂钩全局单例 _logService，后面 CRUD 用它来记审计日志。
    private bool _initialized = false;

    /// <summary>配置变更事件</summary>
    public event Action? ConfigsChanged;

    // ═══════════════════════════════════════════
    // 初始化 / 加载
    // ═══════════════════════════════════════════

    /// <summary>
    /// 异步加载配置列表（模拟从数据库/文件读取）
    /// 演示：异步加载 + 加载状态
    /// </summary>
    public async Task<List<DeviceConfig>> LoadAsync(CancellationToken cancellationToken = default)
    {
        // 模拟网络/数据库延迟
        await Task.Delay(800, cancellationToken);

        if (!_initialized)
        {
            // 首次加载：创建示例数据
            _configs.AddRange(CreateSampleData());
            _initialized = true;

            _logService.LogSuccess(
                OperationType.Query,
                "设备管理",
                $"加载设备配置列表，共 {_configs.Count} 条"
            );
        }

        return [.. _configs];
    }

    /// <summary>生成示例设备配置</summary>
    private static List<DeviceConfig> CreateSampleData() =>
    [
        new DeviceConfig
        {
            DeviceName = "1号温控单元",
            IpAddress = "192.168.1.100",
            Port = 502,
            Protocol = "Modbus/TCP",
            SampleInterval = 500,
            IsEnabled = true,
            Remark = "主控温度采集模块"
        },
        new DeviceConfig
        {
            DeviceName = "2号压力传感器",
            IpAddress = "192.168.1.101",
            Port = 502,
            Protocol = "Modbus/TCP",
            SampleInterval = 1000,
            IsEnabled = true,
            Remark = "管道压力监测"
        },
        new DeviceConfig
        {
            DeviceName = "流量计-A区",
            IpAddress = "192.168.1.102",
            Port = 4840,
            Protocol = "OPC UA",
            SampleInterval = 500,
            IsEnabled = false,
            Remark = "暂停维护中"
        },
        new DeviceConfig
        {
            DeviceName = "西门子S7-1200",
            IpAddress = "192.168.1.10",
            Port = 102,
            Protocol = "S7 (西门子)",
            SampleInterval = 200,
            IsEnabled = true,
            Remark = "主PLC控制器"
        }
    ];

    // ═══════════════════════════════════════════
    // CRUD 操作
    // ═══════════════════════════════════════════

    /// <summary>根据ID获取配置</summary>
    public DeviceConfig? GetById(string id) => _configs.FirstOrDefault(c => c.Id == id);

    /// <summary>
    /// 新增设备配置（异步模拟写入延迟）
    /// </summary>
    public async Task<bool> CreateAsync(DeviceConfig config, CancellationToken cancellationToken = default)
    {
        // 校验
        if (!config.Validate())
            return false;

        // 检查重复
        if (_configs.Any(c => c.DeviceName == config.DeviceName))
        {
            _logService.LogFailed(
                OperationType.Create,
                "设备管理",
                $"新增设备配置失败：设备名称重复",
                "设备名称已存在",
                config.Id
            );
            return false;
        }

        // 模拟写入延迟
        await Task.Delay(300, cancellationToken);

        config.CreatedAt = DateTime.Now;
        config.UpdatedAt = DateTime.Now;
        _configs.Add(config);

        _logService.LogSuccess(
            OperationType.Create,
            "设备管理",
            $"新增设备配置：{config.DeviceName}",
            config.Id,
            config.DeviceName,
            null,
            $"{config.IpAddress}:{config.Port} [{config.Protocol}]"
        );

        ConfigsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 更新设备配置
    /// </summary>
    public async Task<bool> UpdateAsync(DeviceConfig config, CancellationToken cancellationToken = default)
    {
        if (!config.Validate())
            return false;

        var existing = GetById(config.Id);
        if (existing == null)
        {
            _logService.LogFailed(
                OperationType.Update,
                "设备管理",
                "更新设备配置失败：设备不存在",
                "找不到指定ID的设备",
                config.Id
            );
            return false;
        }

        // 记录旧值
        string oldValue = $"{existing.DeviceName} | {existing.IpAddress}:{existing.Port}";

        await Task.Delay(300, cancellationToken);

        existing.CopyFrom(config);

        string newValue = $"{existing.DeviceName} | {existing.IpAddress}:{existing.Port}";

        _logService.LogSuccess(
            OperationType.Update,
            "设备管理",
            $"更新设备配置：{existing.DeviceName}",
            existing.Id,
            existing.DeviceName,
            oldValue,
            newValue
        );

        ConfigsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 删除设备配置
    /// </summary>
    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var config = GetById(id);
        if (config == null)
        {
            _logService.LogFailed(
                OperationType.Delete,
                "设备管理",
                "删除设备配置失败：设备不存在",
                "找不到指定ID的设备",
                id
            );
            return false;
        }

        await Task.Delay(300, cancellationToken);

        _configs.Remove(config);

        _logService.LogSuccess(
            OperationType.Delete,
            "设备管理",
            $"删除设备配置：{config.DeviceName}",
            config.Id,
            config.DeviceName
        );

        ConfigsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 批量删除
    /// </summary>
    public async Task<int> DeleteBatchAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        int count = 0;
        foreach (var id in ids)
        {
            if (await DeleteAsync(id, cancellationToken))
                count++;
        }
        return count;
    }

    /// <summary>
    /// 切换启用状态
    /// </summary>
    public async Task<bool> ToggleEnabledAsync(string id, CancellationToken cancellationToken = default)
    {
        var config = GetById(id);
        if (config == null) return false;

        await Task.Delay(200, cancellationToken);

        config.IsEnabled = !config.IsEnabled;
        config.UpdatedAt = DateTime.Now;

        _logService.LogSuccess(
            OperationType.Update,
            "设备管理",
            $"{(config.IsEnabled ? "启用" : "禁用")}设备：{config.DeviceName}",
            config.Id,
            config.DeviceName
        );

        ConfigsChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 导出配置为 JSON
    /// </summary>
    public string ExportToJson()
    {
        var json = JsonSerializer.Serialize(_configs, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

        _logService.LogSuccess(
            OperationType.Export,
            "设备管理",
            $"导出设备配置，共 {_configs.Count} 条"
        );

        return json;
    }
}
