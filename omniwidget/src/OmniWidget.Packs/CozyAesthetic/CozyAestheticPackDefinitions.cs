using OmniWidget.Core.Models;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.CozyAesthetic;

public class RetroFlipClockDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.aesthetic.flipclock";
    public string PackId => StoreAddOnIds.AestheticPack;
    public string DisplayName => "Retro Flip Clock";
    public string Description => "Đồng hồ lật số cổ điển với chuyển động cơ học 60fps và hiệu ứng âm thanh lật số.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class PolaroidPhotoDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.aesthetic.polaroid";
    public string PackId => StoreAddOnIds.AestheticPack;
    public string DisplayName => "Polaroid Photo Frame";
    public string Description => "Khung ảnh kỷ niệm chạy slideshow ảnh cá nhân kèm hiệu ứng màu phim vintage.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class DesktopBonsaiDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.aesthetic.bonsai";
    public string PackId => StoreAddOnIds.AestheticPack;
    public string DisplayName => "Desktop Bonsai";
    public string Description => "Cây bonsai ảo sinh trưởng theo số giờ người dùng tập trung làm việc trên máy tính.";
    public WidgetSize DefaultSize => WidgetSize.Small;
    public WidgetSize SupportedSizes => WidgetSize.Small | WidgetSize.MediumSquare;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class CozyAestheticPackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.AestheticPack;
    public string DisplayName => "Cozy Aesthetic Pack (Thẩm Mỹ & Decor)";
    public string Description => "Bộ widget trang trí bàn làm việc cực chill, lan truyền mạnh trên TikTok và Reddit.";
    public bool IsFree => false;
    public string StoreAddOnId => StoreAddOnIds.AestheticPack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new RetroFlipClockDefinition(),
        new PolaroidPhotoDefinition(),
        new DesktopBonsaiDefinition()
    };
}
