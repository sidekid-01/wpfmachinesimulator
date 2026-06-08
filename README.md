# UpcFight 工业监控上位机 — 架构文档 v2.0

## 项目概述

一个基于 WPF + CommunityToolkit.Mvvm 的工业设备监控上位机系统，演示：

- **MVVM 架构**：View / ViewModel / Model / Service 分层
- **CommunityToolkit.Mvvm**：[ObservableProperty]、[RelayCommand]、ObservableValidator
- **CRUD 操作**：设备配置的增删改查
- **异步加载**：加载状态指示、CancellationToken 取消
- **数据校验**：DataAnnotations + INotifyDataErrorInfo
- **确认弹窗**：危险操作二次确认
- **操作日志**：审计追溯（军工项目常见需求）
- **多线程**：后台采集 + UI 线程消费 + Dispatcher 切换

---

## 项目结构

```
UpcFight/
├── App.xaml(.cs)              # 应用入口 + 全局样式 + 转换器
├── Converters.cs              # Bool/Null → Visibility 转换器
├── MainWindow.xaml(.cs)       # 主窗口（导航 + 多页面）
│
├── Models/                    # 数据模型
│   ├── DeviceReading.cs       # 采集数据帧
│   ├── DeviceConfig.cs        # 设备配置（支持校验）
│   └── OperationLog.cs        # 操作日志
│
├── ViewModels/                # 视图模型
│   ├── MainViewModel.cs       # 主 VM（采集、导航、波形）
│   └── DeviceConfigViewModel.cs # 设备管理 VM（CRUD、校验）
│
├── Views/                     # 子视图
│   ├── ConfirmDialog.xaml(.cs)    # 确认弹窗
│   ├── DeviceConfigView.xaml(.cs) # 设备管理页面
│   └── OperationLogView.xaml(.cs) # 操作日志页面
│
└── Services/                  # 服务层
    ├── SimulatedDeviceService.cs  # 模拟设备采集
    ├── DeviceConfigService.cs     # 设备配置 CRUD
    └── OperationLogService.cs     # 操作日志单例
```

---

## MVVM 分层

```
┌─────────────────────────────────────────────────────────────┐
│                         View 层                              │
│  MainWindow.xaml    DeviceConfigView.xaml    ConfirmDialog   │
│  - XAML 布局/绑定   - 列表+表单+校验提示    - 弹窗确认       │
│  - 波形 Canvas      - 异步加载动画                            │
└───────────────────────────┬─────────────────────────────────┘
                            │ Binding / Command / Event
┌───────────────────────────▼─────────────────────────────────┐
│                      ViewModel 层                            │
│  MainViewModel              DeviceConfigViewModel            │
│  - [ObservableProperty]     - [RelayCommand]                 │
│  - 队列消费 DrainQueue      - 异步加载 LoadDevicesAsync      │
│  - 导航切换                 - 校验 + 保存 + 删除             │
└───────────────────────────┬─────────────────────────────────┘
                            │ 调用方法 / 订阅事件
┌───────────────────────────▼─────────────────────────────────┐
│                       Service 层                             │
│  SimulatedDeviceService     DeviceConfigService              │
│  - 后台采集循环             - CRUD + 异步模拟                │
│  - ConcurrentQueue 入队     - 记录操作日志                   │
│                                                              │
│  OperationLogService (单例)                                  │
│  - 全局日志记录                                              │
│  - LogAdded 事件通知                                         │
└───────────────────────────┬─────────────────────────────────┘
                            │ 构造 / 持有
┌───────────────────────────▼─────────────────────────────────┐
│                        Model 层                              │
│  DeviceReading    DeviceConfig (ObservableValidator)         │
│  - 采集数据       - 设备配置 + DataAnnotations 校验          │
│  - 不可变         - Clone / CopyFrom 深拷贝                  │
│                                                              │
│  OperationLog                                                │
│  - 操作记录                                                  │
└─────────────────────────────────────────────────────────────┘
```

---

## 核心流程

### 1. 启动流程

```mermaid
sequenceDiagram
    participant App
    participant MainWindow
    participant MainViewModel
    participant DeviceConfigViewModel
    participant SimulatedDeviceService

    App->>MainWindow: new MainWindow()
    MainWindow->>MainViewModel: new MainViewModel()
    MainViewModel->>SimulatedDeviceService: new Service(_queue)
    MainViewModel->>DeviceConfigViewModel: new DeviceConfigViewModel()
    MainViewModel->>MainViewModel: 启动 DispatcherTimer
    MainWindow->>MainWindow: Loaded 事件
    MainWindow->>DeviceConfigViewModel: InitializeAsync()
    DeviceConfigViewModel->>DeviceConfigViewModel: LoadDevicesAsync()
```



### 2. 设备管理 CRUD 流程

```mermaid
sequenceDiagram
    participant User
    participant View
    participant ViewModel
    participant Service
    participant Dialog

    User->>View: 点击「新增」按钮
    View->>ViewModel: AddCommand.Execute()
    ViewModel->>ViewModel: IsEditing = true, EditingDevice = new()
    View-->>User: 显示编辑表单

    User->>View: 填写表单，点击「保存」
    View->>ViewModel: SaveCommand.Execute()
    ViewModel->>ViewModel: EditingDevice.Validate()
    
    alt 校验失败
        ViewModel-->>View: 显示错误边框 + ToolTip
    else 校验通过
        ViewModel->>Service: CreateAsync(config)
        Service->>Service: 记录操作日志
        Service-->>ViewModel: true
        ViewModel->>ViewModel: LoadDevicesAsync()
        ViewModel->>ViewModel: CancelEdit()
    end
```



### 3. 删除确认流程

```mermaid
sequenceDiagram
    participant User
    participant ViewModel
    participant ConfirmDialog
    participant Service
    participant LogService

    User->>ViewModel: DeleteCommand.Execute()
    ViewModel->>ConfirmDialog: ShowAsync("确定删除？", Danger)
    ConfirmDialog-->>User: 显示确认弹窗
    
    alt 用户点击确认
        ConfirmDialog-->>ViewModel: true
        ViewModel->>Service: DeleteAsync(id)
        Service->>LogService: LogSuccess(Delete, ...)
        Service-->>ViewModel: true
        ViewModel->>ViewModel: 刷新列表
    else 用户点击取消
        ConfirmDialog-->>ViewModel: false
        ViewModel->>LogService: LogCancelled(Delete, ...)
    end
```



### 4. 异步加载状态

```mermaid
sequenceDiagram
    participant ViewModel
    participant View
    participant Service

    ViewModel->>ViewModel: IsLoading = true
    View-->>View: 显示加载动画
    ViewModel->>Service: LoadAsync(token)
    
    Note over Service: await Task.Delay(800ms)
    
    Service-->>ViewModel: List<DeviceConfig>
    ViewModel->>ViewModel: Dispatcher.Invoke → 更新 Devices
    ViewModel->>ViewModel: IsLoading = false
    View-->>View: 隐藏加载动画，显示列表
```



---

## 数据校验机制

`DeviceConfig` 继承 `ObservableValidator`，使用 DataAnnotations：

```csharp
[ObservableProperty]
[NotifyDataErrorInfo]
[Required(ErrorMessage = "设备名称不能为空")]
[MinLength(2, ErrorMessage = "设备名称至少2个字符")]
private string _deviceName = string.Empty;

[RegularExpression(@"^(\d{1,3}\.){3}\d{1,3}$", ErrorMessage = "IP地址格式不正确")]
private string _ipAddress = "192.168.1.1";

[Range(1, 65535, ErrorMessage = "端口范围 1-65535")]
private int _port = 502;
```

校验触发：

1. `UpdateSourceTrigger=PropertyChanged` 实时校验
2. `ValidatesOnNotifyDataErrors=True` 自动绑定错误
3. `Validate()` 方法触发完整校验

UI 反馈：

- TextBox 边框变红
- ToolTip 显示错误消息
- 全局 ErrorMessage 提示

---

## 操作日志系统

单例服务 `OperationLogService`：

```csharp
// 记录成功操作
_logService.LogSuccess(OperationType.Create, "设备管理", 
    $"新增设备：{config.DeviceName}", config.Id, config.DeviceName);

// 记录失败操作
_logService.LogFailed(OperationType.Delete, "设备管理", 
    "删除失败", "设备不存在", id);

// 记录取消操作
_logService.LogCancelled(OperationType.Delete, "设备管理", 
    $"取消删除设备：{name}");
```

日志字段：

- 时间、类型、模块、描述
- 对象ID、对象名称
- 旧值、新值（变更记录）
- 结果（成功/失败/取消）
- 操作员、客户端IP（预留）

---

## 线程模型

```
┌─────────────────────────────────────────────────────────────┐
│                      进程内存                                │
│                                                             │
│  ┌───────────────────┐       ┌────────────────────────┐    │
│  │   后台线程池       │       │      UI 主线程          │    │
│  │                   │       │                        │    │
│  │ CollectLoopAsync  │       │ DispatcherTimer        │    │
│  │ - 每500ms采集     │       │ - 每100ms DrainQueue   │    │
│  │ - Enqueue         │       │ - TryDequeue           │    │
│  │                   │       │ - 更新绑定属性          │    │
│  └─────────┬─────────┘       └───────────▲────────────┘    │
│            │                             │                  │
│            │    ┌─────────────────┐      │                  │
│            └───▶│ ConcurrentQueue │──────┘                  │
│                 │ (线程安全)      │                          │
│                 └─────────────────┘                          │
│                                                             │
│  Service 事件 ──► Dispatcher.Invoke ──► ViewModel 更新      │
└─────────────────────────────────────────────────────────────┘
```

---

## CommunityToolkit.Mvvm 特性使用

### [ObservableProperty]

```csharp
// 自动生成：
// - 公开属性 IsLoading
// - PropertyChanged 通知
// - 可选的 partial void On[Name]Changed(T value) 回调
[ObservableProperty]
private bool _isLoading;

// 联动通知其他属性 / 命令
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(TempDisplay))]
[NotifyCanExecuteChangedFor(nameof(StartCommand))]
private double _currentTemperature;
```

### [RelayCommand]

```csharp
// 自动生成 SaveCommand : IAsyncRelayCommand
// 支持 CanExecute 绑定
[RelayCommand(CanExecute = nameof(CanSave))]
public async Task SaveAsync() { ... }

private bool CanSave() => EditingDevice != null;
```

### ObservableValidator

```csharp
public partial class DeviceConfig : ObservableValidator
{
    // 自动支持 INotifyDataErrorInfo
    // HasErrors 属性
    // GetErrors(propertyName) 方法
    // ErrorsChanged 事件
}
```

---


## 运行项目

```bash
dotnet restore
dotnet run
```

功能入口：

- 📊 实时监控：连接设备 → 开始采集 → 查看波形
- 🔧 设备管理：新增 / 编辑 / 删除 / 启用禁用
- 📋 操作日志：查看所有操作记录

