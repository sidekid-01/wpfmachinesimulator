namespace UpcFight.Models;

/// <summary>
/// 操作日志实体 — 记录用户在系统中的所有关键操作
/// 用于审计追溯（军工项目常见需求）
/// </summary>
public class OperationLog
{
    /// <summary>日志ID</summary>
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12].ToUpper();

    /// <summary>操作时间</summary>
    public DateTime Timestamp { get; init; } = DateTime.Now;

    /// <summary>操作类型</summary>
    public OperationType Type { get; init; }

    /// <summary>操作模块</summary>
    public string Module { get; init; } = string.Empty;

    /// <summary>操作描述</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>操作对象ID（如设备ID）</summary>
    public string? TargetId { get; init; }

    /// <summary>操作对象名称</summary>
    public string? TargetName { get; init; }

    /// <summary>操作前的值（用于记录变更）</summary>
    public string? OldValue { get; init; }

    /// <summary>操作后的值</summary>
    public string? NewValue { get; init; }

    /// <summary>操作结果</summary>
    public OperationResult Result { get; init; } = OperationResult.Success;

    /// <summary>错误信息（失败时）</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>操作员（预留，可扩展为登录用户）</summary>
    public string Operator { get; init; } = "系统管理员";

    /// <summary>客户端IP（预留）</summary>
    public string ClientIp { get; init; } = "127.0.0.1";

    // ═══════════════════════════════════════════
    // 显示属性（供 DataGrid 绑定）
    // ═══════════════════════════════════════════

    public string TimeStr => Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff");

    public string TypeStr => Type switch
    {
        OperationType.Create => "新增",
        OperationType.Update => "修改",
        OperationType.Delete => "删除",
        OperationType.Query => "查询",
        OperationType.Connect => "连接",
        OperationType.Disconnect => "断开",
        OperationType.StartCollection => "开始采集",
        OperationType.StopCollection => "停止采集",
        OperationType.Export => "导出",
        OperationType.Import => "导入",
        OperationType.Login => "登录",
        OperationType.Logout => "注销",
        _ => "其他"
    };

    public string TypeIcon => Type switch
    {
        OperationType.Create => "➕",
        OperationType.Update => "✏",
        OperationType.Delete => "🗑",
        OperationType.Query => "🔍",
        OperationType.Connect => "🔌",
        OperationType.Disconnect => "⏏",
        OperationType.StartCollection => "▶",
        OperationType.StopCollection => "⏹",
        OperationType.Export => "📤",
        OperationType.Import => "📥",
        _ => "📋"
    };

    public string ResultStr => Result switch
    {
        OperationResult.Success => "✔ 成功",
        OperationResult.Failed => "✖ 失败",
        OperationResult.Cancelled => "⊘ 取消",
        _ => "—"
    };

    public string ResultColor => Result switch
    {
        OperationResult.Success => "#3FB950",
        OperationResult.Failed => "#F78166",
        OperationResult.Cancelled => "#E3B341",
        _ => "#8B949E"
    };
}

/// <summary>操作类型枚举</summary>
public enum OperationType
{
    Create,           // 新增
    Update,           // 修改
    Delete,           // 删除
    Query,            // 查询
    Connect,          // 连接设备
    Disconnect,       // 断开设备
    StartCollection,  // 开始采集
    StopCollection,   // 停止采集
    Export,           // 导出数据
    Import,           // 导入配置
    Login,            // 登录
    Logout,           // 注销
    Other             // 其他
}

/// <summary>操作结果枚举</summary>
public enum OperationResult
{
    Success,   // 成功
    Failed,    // 失败
    Cancelled  // 已取消
}
