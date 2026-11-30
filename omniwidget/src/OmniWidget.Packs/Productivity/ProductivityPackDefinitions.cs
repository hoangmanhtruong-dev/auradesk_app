using OmniWidget.Core.Models;
using OmniWidget.Packs.Productivity.ViewModels;
using OmniWidget.Packs.Productivity.Views;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.Productivity;

public class AppDockDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.productivity.appdock";
    public string PackId => StoreAddOnIds.ProductivityPack;
    public string DisplayName => "App Launcher / Dock";
    public string Description => "Thanh dock kính mờ Bento khởi chạy nhanh ứng dụng với thanh tìm kiếm và biểu tượng squircle.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(AppDockWidgetView);
    public Type ViewModelType => typeof(AppDockWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class PomodoroDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.productivity.pomodoro";
    public string PackId => StoreAddOnIds.ProductivityPack;
    public string DisplayName => "Đồng Hồ Pomodoro";
    public string Description => "Đồng hồ tập trung tích hợp âm thanh trắng và tự nghỉ khi chơi game.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.Small | WidgetSize.MediumSquare;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class SmartToDoDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.productivity.todo";
    public string PackId => StoreAddOnIds.ProductivityPack;
    public string DisplayName => "Smart To-Do";
    public string Description => "Ghi chú công việc đồng bộ hai chiều với Microsoft To Do và Google Tasks.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => true;
}

public class MiniCalendarDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.productivity.calendar";
    public string PackId => StoreAddOnIds.ProductivityPack;
    public string DisplayName => "Lịch Biểu Mini";
    public string Description => "Lịch tháng đếm ngược sự kiện quan trọng và deadline công việc.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class ProductivityPackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.ProductivityPack;
    public string DisplayName => "Productivity Pack (Gói Năng Suất)";
    public string Description => "Bộ công cụ tối ưu hiệu suất làm việc cho nhân viên văn phòng và lập trình viên.";
    public bool IsFree => false;
    public string StoreAddOnId => StoreAddOnIds.ProductivityPack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new AppDockDefinition(),
        new PomodoroDefinition(),
        new SmartToDoDefinition(),
        new MiniCalendarDefinition()
    };
}
