using System.Collections.ObjectModel;
using UpcFight.Models;

namespace UpcFight.Services;

/// <summary>
/// 操作日志服务 — 单例模式，全局记录用户操作
/// 
/// 设计要点：
///   1. 单例：整个应用共享一个日志服务实例
///   2. 线程安全：用 lock 保护写入
///   3. 内存存储：实际项目可替换为数据库/文件
///   4. 容量限制：防止内存溢出
/// </summary>
public class OperationLogService
{
    // ═══════════════════════════════════════════
    // 单例实现（线程安全的懒加载）
    // ═══════════════════════════════════════════
    private static readonly Lazy<OperationLogService> _instance = new(() => new OperationLogService());
    public static OperationLogService Instance => _instance.Value;

    private OperationLogService() { }

    // ═══════════════════════════════════════════
    // 日志存储
    // ═══════════════════════════════════════════
    private readonly object _lock = new();
    private readonly List<OperationLog> _logs = [];

    /// <summary>最大保留条数</summary>
    public int MaxLogCount { get; set; } = 1000;

    /// <summary>日志变更事件（用于 UI 刷新）</summary>
    public event Action<OperationLog>? LogAdded;

    // ═══════════════════════════════════════════
    // 核心方法
    // ═══════════════════════════════════════════

    /// <summary>记录一条操作日志</summary>
    public void Log(OperationLog log)
    {
        lock (_lock)
        {
            _logs.Insert(0, log);
            if (_logs.Count > MaxLogCount)
                _logs.RemoveAt(_logs.Count - 1);
        }
        LogAdded?.Invoke(log);
    }

    /// <summary>快捷方法：记录成功操作</summary>
    public void LogSuccess(OperationType type, string module, string description,
        string? targetId = null, string? targetName = null,
        string? oldValue = null, string? newValue = null)
    {
        Log(new OperationLog
        {
            Type = type,
            Module = module,
            Description = description,
            TargetId = targetId,
            TargetName = targetName,
            OldValue = oldValue,
            NewValue = newValue,
            Result = OperationResult.Success
        });
    }

    /// <summary>快捷方法：记录失败操作</summary>
    public void LogFailed(OperationType type, string module, string description,
        string errorMessage, string? targetId = null)
    {
        Log(new OperationLog
        {
            Type = type,
            Module = module,
            Description = description,
            TargetId = targetId,
            Result = OperationResult.Failed,
            ErrorMessage = errorMessage
        });
    }

    /// <summary>快捷方法：记录取消操作</summary>
    public void LogCancelled(OperationType type, string module, string description)
    {
        Log(new OperationLog
        {
            Type = type,
            Module = module,
            Description = description,
            Result = OperationResult.Cancelled
        });
    }

    /// <summary>获取所有日志（副本）</summary>
    public List<OperationLog> GetAll()
    {
        lock (_lock)
        {
            return [.. _logs];
        }
    }

    /// <summary>获取最近 N 条日志</summary>
    public List<OperationLog> GetRecent(int count)
    {
        lock (_lock)
        {
            return _logs.Take(count).ToList();
        }
    }

    /// <summary>按条件查询日志</summary>
    public List<OperationLog> Query(
        DateTime? startTime = null,
        DateTime? endTime = null,
        OperationType? type = null,
        string? module = null,
        OperationResult? result = null)
    {
        lock (_lock)
        {
            IEnumerable<OperationLog> query = _logs;

            if (startTime.HasValue)
                query = query.Where(l => l.Timestamp >= startTime.Value);
            if (endTime.HasValue)
                query = query.Where(l => l.Timestamp <= endTime.Value);
            if (type.HasValue)
                query = query.Where(l => l.Type == type.Value);
            if (!string.IsNullOrEmpty(module))
                query = query.Where(l => l.Module == module);
            if (result.HasValue)
                query = query.Where(l => l.Result == result.Value);

            return query.ToList();
        }
    }

    /// <summary>清空所有日志</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _logs.Clear();
        }
    }

    /// <summary>导出日志为 CSV 格式字符串</summary>
    public string ExportToCsv()
    {
        lock (_lock)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("时间,类型,模块,描述,对象ID,对象名称,结果,错误信息,操作员");

            foreach (var log in _logs)
            {
                sb.AppendLine($"\"{log.TimeStr}\",\"{log.TypeStr}\",\"{log.Module}\"," +
                    $"\"{log.Description}\",\"{log.TargetId}\",\"{log.TargetName}\"," +
                    $"\"{log.ResultStr}\",\"{log.ErrorMessage}\",\"{log.Operator}\"");
            }

            return sb.ToString();
        }
    }
}
