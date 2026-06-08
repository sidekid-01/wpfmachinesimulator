using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UpcFight.Models;
using UpcFight.Services;
using UpcFight.Views;

namespace UpcFight.ViewModels;

/// <summary>
/// 设备配置管理 ViewModel
/// 
/// 演示要点：
///   1. CommunityToolkit.Mvvm 的 [ObservableProperty] 和 [RelayCommand]
///   2. 异步加载 + 加载状态指示
///   3. 列表选中 + 编辑模式
///   4. 表单校验 + 错误提示
///   5. 确认弹窗流程
///   6. Dispatcher 线程切换
/// </summary>
public partial class DeviceConfigViewModel : ObservableObject
{
    private readonly DeviceConfigService _configService = new();
    private readonly OperationLogService _logService = OperationLogService.Instance;
    private CancellationTokenSource? _loadCts;

    // ═══════════════════════════════════════════
    // 状态属性（使用 [ObservableProperty] 自动生成通知）
    // ═══════════════════════════════════════════

    /// <summary>设备列表</summary>
    [ObservableProperty]
    private ObservableCollection<DeviceConfig> _devices = [];

    /// <summary>当前选中的设备</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleEnabledCommand))]
    private DeviceConfig? _selectedDevice;

    /// <summary>正在编辑的设备（副本）</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelEditCommand))]
    private DeviceConfig? _editingDevice;

    /// <summary>是否正在加载</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    private bool _isLoading;

    /// <summary>是否正在保存</summary>
    [ObservableProperty]
    private bool _isSaving;

    /// <summary>是否处于编辑模式</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _isEditing;

    /// <summary>是否是新增模式（否则是修改模式）</summary>
    [ObservableProperty]
    private bool _isCreating;

    /// <summary>加载状态文本</summary>
    [ObservableProperty]
    private string _loadingText = "加载中...";

    /// <summary>错误消息</summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>可选协议列表</summary>
    public string[] ProtocolList => ProtocolOptions.All;

    // ═══════════════════════════════════════════
    // 构造 & 初始化
    // ═══════════════════════════════════════════

    public DeviceConfigViewModel()
    {
        _configService.ConfigsChanged += OnConfigsChanged;
    }
//     DeviceConfigViewModel 被 new 出来
//         │
//         ▼
// 构造函数：ConfigsChanged += OnConfigsChanged   （登记：有变更叫我）
//         │
//         ▼
// 用户点保存 → SaveCommand → _configService.UpdateAsync(...)
//         │
//         ▼
// Service 改完 _configs → ConfigsChanged?.Invoke()
//         │
//         ▼
// OnConfigsChanged() 被调用（目前里面啥也不做）

    /// <summary>
    /// 初始化加载（异步）
    /// 演示：异步加载 + 加载状态 + 取消令牌
    /// </summary>
    [RelayCommand]
    public async Task InitializeAsync()
    {
        await LoadDevicesAsync();
    }

    // ═══════════════════════════════════════════
    // 加载 / 刷新
    // ═══════════════════════════════════════════

    /// <summary>
    /// 刷新设备列表
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public async Task RefreshAsync()
    {
        await LoadDevicesAsync();
    }

    private bool CanRefresh() => !IsLoading;

    private async Task LoadDevicesAsync()
    {
        // 取消之前的加载
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();

        try
        {
            IsLoading = true;
            LoadingText = "正在加载设备列表...";
            ErrorMessage = null;

            var configs = await _configService.LoadAsync(_loadCts.Token);

            // 线程切换：确保在 UI 线程更新 ObservableCollection
            Application.Current.Dispatcher.Invoke(() =>
            {
                Devices.Clear();
                foreach (var config in configs)
                    Devices.Add(config);
            });

            LoadingText = $"已加载 {Devices.Count} 个设备";
        }
        catch (OperationCanceledException)
        {
            // 加载被取消（正常情况，如快速连续刷新）
        }
        catch (Exception ex)
        {
            ErrorMessage = $"加载失败：{ex.Message}";
            _logService.LogFailed(OperationType.Query, "设备管理", "加载设备列表失败", ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    // ═══════════════════════════════════════════
    // 新增设备
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanAdd))]
    public void Add()
    {
        IsEditing = true;
        IsCreating = true;
        EditingDevice = new DeviceConfig();
        ErrorMessage = null;
    }

    private bool CanAdd() => !IsEditing;

    // ═══════════════════════════════════════════
    // 编辑设备
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void Edit()
    {
        if (SelectedDevice == null) return;

        IsEditing = true;
        IsCreating = false;
        EditingDevice = SelectedDevice.Clone(); // 使用副本编辑，不影响原对象
        ErrorMessage = null;
    }

    private bool CanEdit() => SelectedDevice != null && !IsEditing;

    // ═══════════════════════════════════════════
    // 保存（新增或更新）
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanSave))]
    public async Task SaveAsync()
    {
        if (EditingDevice == null) return;

        // 触发校验
        if (!EditingDevice.Validate())
        {
            ErrorMessage = "请检查输入项，修正错误后重试";
            return;
        }

        try
        {
            IsSaving = true;
            ErrorMessage = null;

            bool success;
            if (IsCreating)
            {
                success = await _configService.CreateAsync(EditingDevice);
                if (!success)
                    ErrorMessage = "新增失败：设备名称可能重复";
            }
            else
            {
                success = await _configService.UpdateAsync(EditingDevice);
                if (!success)
                    ErrorMessage = "更新失败";
            }

            if (success)
            {
                await LoadDevicesAsync();
                CancelEdit();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"保存失败：{ex.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private bool CanSave() => EditingDevice != null;

    // ═══════════════════════════════════════════
    // 取消编辑
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanCancelEdit))]
    public void CancelEdit()
    {
        IsEditing = false;
        IsCreating = false;
        EditingDevice = null;
        ErrorMessage = null;
    }

    private bool CanCancelEdit() => EditingDevice != null;

    // ═══════════════════════════════════════════
    // 删除设备（带确认弹窗）
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanDelete))]
    public async Task DeleteAsync()
    {
        if (SelectedDevice == null) return;

        // 显示确认弹窗
        var confirmed = await ConfirmDialog.ShowAsync(
            $"确定要删除设备「{SelectedDevice.DeviceName}」吗？",
            "删除后将无法恢复，相关的采集配置也将一并清除。",
            ConfirmType.Danger
        );

        if (!confirmed)
        {
            _logService.LogCancelled(OperationType.Delete, "设备管理", 
                $"取消删除设备：{SelectedDevice.DeviceName}");
            return;
        }

        try
        {
            IsSaving = true;
            var success = await _configService.DeleteAsync(SelectedDevice.Id);

            if (success)
            {
                SelectedDevice = null;
                await LoadDevicesAsync();
            }
            else
            {
                ErrorMessage = "删除失败";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"删除失败：{ex.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private bool CanDelete() => SelectedDevice != null && !IsEditing;

    // ═══════════════════════════════════════════
    // 切换启用状态
    // ═══════════════════════════════════════════

    [RelayCommand(CanExecute = nameof(CanToggleEnabled))]
    public async Task ToggleEnabledAsync()
    {
        if (SelectedDevice == null) return;

        var action = SelectedDevice.IsEnabled ? "禁用" : "启用";
        var confirmed = await ConfirmDialog.ShowAsync(
            $"确定要{action}设备「{SelectedDevice.DeviceName}」吗？",
            SelectedDevice.IsEnabled 
                ? "禁用后该设备将不会参与数据采集" 
                : "启用后该设备将恢复数据采集",
            ConfirmType.Warning
        );

        if (!confirmed) return;

        try
        {
            await _configService.ToggleEnabledAsync(SelectedDevice.Id);
            await LoadDevicesAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"操作失败：{ex.Message}";
        }
    }

    private bool CanToggleEnabled() => SelectedDevice != null;

    // ═══════════════════════════════════════════
    // 导出配置
    // ═══════════════════════════════════════════

    [RelayCommand]
    public async Task ExportAsync()
    {
        try
        {
            var json = _configService.ExportToJson();
            
            // 复制到剪贴板（简化演示，实际可保存文件）
            Clipboard.SetText(json);

            await ConfirmDialog.ShowAsync(
                "导出成功！",
                $"已将 {Devices.Count} 个设备配置复制到剪贴板",
                ConfirmType.Success
            );
        }
        catch (Exception ex)
        {
            ErrorMessage = $"导出失败：{ex.Message}";
        }
    }

    // ═══════════════════════════════════════════
    // 事件处理
    // ═══════════════════════════════════════════

    private void OnConfigsChanged()
    {
        // 配置变更时可以选择自动刷新
        // 这里不自动刷新，由调用方决定
    }

    /// <summary>处理 EditingDevice 的校验错误变化</summary>
    partial void OnEditingDeviceChanged(DeviceConfig? value)
    {
        if (value != null)
        {
            value.ErrorsChanged += EditingDevice_ErrorsChanged;
        }
    }

    private void EditingDevice_ErrorsChanged(object? sender, DataErrorsChangedEventArgs e)
    {
        // 校验错误变化时清除全局错误消息
        if (EditingDevice?.HasErrors == false)
            ErrorMessage = null;
    }
}
