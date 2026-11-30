using OmniWidget.Core.Models;
using OmniWidget.Packs.Base.ViewModels;
using OmniWidget.Packs.Base.Views;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.Base;

public class DigitalClockDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.clock";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Đồng Hồ Số Fluent";
    public string Description => "Đồng hồ số phong cách Windows 11 Fluent, hiển thị ngày giờ chuẩn xác.";
    public WidgetSize DefaultSize => WidgetSize.Medium; // 172 x 80 DIPs
    public WidgetSize SupportedSizes => WidgetSize.Small | WidgetSize.Medium;
    public Type ViewType => typeof(DigitalClockWidgetView);
    public Type ViewModelType => typeof(DigitalClockWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class StandByClockXLDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.standbyclockxl";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Đồng Hồ StandBy XL";
    public string Description => "Đồng hồ StandBy cỡ lớn với số điện tử tabular khổng lồ, kim giây kỹ thuật và lịch ngày chuẩn tiếng Việt.";
    public WidgetSize DefaultSize => WidgetSize.Large; // 356 x 172 DIPs
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(StandByClockXLWidgetView);
    public Type ViewModelType => typeof(StandByClockXLWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class StandByCalendarDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.standbycalendar";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Lịch Tháng StandBy";
    public string Description => "Lịch tháng StandBy phong cách iOS với ngày nổi bật, ma trận 42 ô ngày và điều hướng tháng mượt mà.";
    public WidgetSize DefaultSize => WidgetSize.Large; // 356 x 172 DIPs
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(StandByCalendarWidgetView);
    public Type ViewModelType => typeof(StandByCalendarWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class WorldClockTrioDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.worldclocktrio";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Đồng Hồ Thế Giới Trio";
    public string Description => "Bộ ba đồng hồ thế giới Hà Nội, Tokyo và New York với mặt số analog tối giản và giờ điện tử đồng bộ.";
    public WidgetSize DefaultSize => WidgetSize.Large; // 356 x 172 DIPs
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(WorldClockTrioWidgetView);
    public Type ViewModelType => typeof(WorldClockTrioWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class SystemMonitorStandByDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.systemmonitor";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "System Monitor StandBy";
    public string Description => "Giám sát hiệu năng CPU, RAM và ứng dụng theo thời gian thực phong cách phần cứng StandBy, tự động đưa về 0% CPU khi chơi game.";
    public WidgetSize DefaultSize => WidgetSize.Large; // 356 x 172 DIPs
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(SystemMonitorStandByWidgetView);
    public Type ViewModelType => typeof(SystemMonitorStandByWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class WeatherMiniDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.weather";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Thời Tiết Mini";
    public string Description => "Hiển thị nhiệt độ, độ ẩm và trạng thái thời tiết tại địa phương.";
    public WidgetSize DefaultSize => WidgetSize.Medium;
    public WidgetSize SupportedSizes => WidgetSize.Medium | WidgetSize.MediumSquare;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => true;
}

public class QuickNotesDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.base.notes";
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Ghi Chú Nhanh";
    public string Description => "Ghi chú nhanh dán trực tiếp trên Desktop phong cách kính mờ Lumen, tự động lưu trữ.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(StickyNotesWidgetView);
    public Type ViewModelType => typeof(StickyNotesWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class BasePackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.BasePack;
    public string DisplayName => "Gói Cơ Bản (Miễn Phí)";
    public string Description => "Bộ widget tiện ích thiết yếu tặng kèm miễn phí.";
    public bool IsFree => true;
    public string StoreAddOnId => StoreAddOnIds.BasePack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new DigitalClockDefinition(),
        new StandByClockXLDefinition(),
        new StandByCalendarDefinition(),
        new WorldClockTrioDefinition(),
        new SystemMonitorStandByDefinition(),
        new WeatherMiniDefinition(),
        new QuickNotesDefinition()
    };
}
