using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace UpcFight.Views;

/// <summary>
/// 确认弹窗 — 用于危险操作前的二次确认
/// 
/// 使用方式：
///   var result = await ConfirmDialog.ShowAsync("确定要删除吗？", "删除后无法恢复", ConfirmType.Danger);
///   if (result) { /* 执行删除 */ }
/// </summary>
public partial class ConfirmDialog : Window
{
    public bool IsConfirmed { get; private set; }

    public ConfirmDialog()
    {
        InitializeComponent();
    }

    // ═══════════════════════════════════════════
    // 静态工厂方法（推荐使用）
    // ═══════════════════════════════════════════

    /// <summary>
    /// 显示确认弹窗（异步，不阻塞 UI 线程）
    /// </summary>
    /// <param name="message">主消息</param>
    /// <param name="detail">详细说明（可选）</param>
    /// <param name="type">弹窗类型（决定图标和按钮颜色）</param>
    /// <param name="owner">父窗口（可选）</param>
    /// <returns>用户是否点击了确认</returns>
    public static Task<bool> ShowAsync(
        string message,
        string? detail = null,
        ConfirmType type = ConfirmType.Warning,
        Window? owner = null)
    {
        var tcs = new TaskCompletionSource<bool>();

        Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new ConfirmDialog();
            dialog.Configure(message, detail, type);

            if (owner != null)
                dialog.Owner = owner;
            else if (Application.Current.MainWindow?.IsLoaded == true)
                dialog.Owner = Application.Current.MainWindow;

            dialog.Closed += (_, _) => tcs.SetResult(dialog.IsConfirmed);
            dialog.ShowDialog();
        });

        return tcs.Task;
    }

    /// <summary>
    /// 同步版本（用于简单场景）
    /// </summary>
    public static bool Show(
        string message,
        string? detail = null,
        ConfirmType type = ConfirmType.Warning,
        Window? owner = null)
    {
        var dialog = new ConfirmDialog();
        dialog.Configure(message, detail, type);

        if (owner != null)
            dialog.Owner = owner;
        else if (Application.Current.MainWindow?.IsLoaded == true)
            dialog.Owner = Application.Current.MainWindow;

        dialog.ShowDialog();
        return dialog.IsConfirmed;
    }

    // ═══════════════════════════════════════════
    // 配置方法
    // ═══════════════════════════════════════════

    private void Configure(string message, string? detail, ConfirmType type)
    {
        MessageText.Text = message;

        if (!string.IsNullOrEmpty(detail))
        {
            DetailText.Text = detail;
            DetailText.Visibility = Visibility.Visible;
        }

        switch (type)
        {
            case ConfirmType.Danger:
                TitleText.Text = "危险操作确认";
                IconText.Text = "⚠";
                IconText.Foreground = new SolidColorBrush(Color.FromRgb(0xF7, 0x81, 0x66));
                ConfirmBtn.Background = new SolidColorBrush(Color.FromRgb(0xB6, 0x23, 0x24));
                ConfirmBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xDA, 0x36, 0x33));
                ConfirmBtn.Content = "确认删除";
                break;

            case ConfirmType.Warning:
                TitleText.Text = "操作确认";
                IconText.Text = "⚠";
                IconText.Foreground = new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41));
                ConfirmBtn.Background = new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41));
                ConfirmBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0xC0, 0x50));
                ConfirmBtn.Foreground = new SolidColorBrush(Color.FromRgb(0x0D, 0x11, 0x17));
                break;

            case ConfirmType.Info:
                TitleText.Text = "信息确认";
                IconText.Text = "ℹ";
                IconText.Foreground = new SolidColorBrush(Color.FromRgb(0x58, 0xA6, 0xFF));
                ConfirmBtn.Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xEB));
                ConfirmBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0x38, 0x8B, 0xFD));
                ConfirmBtn.Content = "确定";
                break;

            case ConfirmType.Success:
                TitleText.Text = "确认";
                IconText.Text = "✓";
                IconText.Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50));
                ConfirmBtn.Background = new SolidColorBrush(Color.FromRgb(0x23, 0x86, 0x36));
                ConfirmBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0xA0, 0x43));
                ConfirmBtn.Content = "确定";
                break;
        }
    }

    // ═══════════════════════════════════════════
    // 事件处理
    // ═══════════════════════════════════════════

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        IsConfirmed = false;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        IsConfirmed = false;
        Close();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        IsConfirmed = true;
        Close();
    }
}

/// <summary>确认弹窗类型</summary>
public enum ConfirmType
{
    /// <summary>危险操作（红色，如删除）</summary>
    Danger,
    /// <summary>警告操作（黄色）</summary>
    Warning,
    /// <summary>信息确认（蓝色）</summary>
    Info,
    /// <summary>成功确认（绿色）</summary>
    Success
}
