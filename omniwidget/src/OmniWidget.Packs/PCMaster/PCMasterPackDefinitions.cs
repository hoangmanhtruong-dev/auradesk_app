using OmniWidget.Core.Models;
using OmniWidget.Packs.PCMaster.ViewModels;
using OmniWidget.Packs.PCMaster.Views;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.PCMaster;

public class SystemMonitorDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.pcmaster.monitor";
    public string PackId => StoreAddOnIds.PCMasterPack;
    public string DisplayName => "System Monitor";
    public string Description => "Đo xung nhịp, nhiệt độ CPU/GPU, dung lượng RAM và tốc độ mạng dạng biểu đồ sóng.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.Medium | WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class AudioMediaHubDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.pcmaster.audiohub";
    public string PackId => StoreAddOnIds.PCMasterPack;
    public string DisplayName => "Audio & Media Hub";
    public string Description => "Chuyển nhanh đầu ra âm thanh (Loa ↔ Tai nghe) kèm điều khiển âm lượng và HDR chuẩn Lumen.";
    public WidgetSize DefaultSize => WidgetSize.WideBanner;
    public WidgetSize SupportedSizes => WidgetSize.WideBanner | WidgetSize.Large;
    public Type ViewType => typeof(ControlCenterWidgetView);
    public Type ViewModelType => typeof(ControlCenterWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class ControlCenterDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.pcmaster.controlcenter";
    public string PackId => StoreAddOnIds.PCMasterPack;
    public string DisplayName => "Control Center";
    public string Description => "Trung tâm điều khiển âm thanh, thanh trượt volume san hô, độ sáng và công tắc HDR.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.WideBanner | WidgetSize.Large;
    public Type ViewType => typeof(ControlCenterWidgetView);
    public Type ViewModelType => typeof(ControlCenterWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class MusicCoverflowDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.pcmaster.music";
    public string PackId => StoreAddOnIds.PCMasterPack;
    public string DisplayName => "Music Player 3D Coverflow";
    public string Description => "Trình nghe nhạc phong cách băng chuyền 3D Coverflow với đĩa than xoay và thanh tiến trình.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(MusicCoverflowWidgetView);
    public Type ViewModelType => typeof(MusicCoverflowWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class PCMasterPackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.PCMasterPack;
    public string DisplayName => "PC Master Pack (Phần Cứng & Game)";
    public string Description => "Bộ widget chuyên dụng theo dõi nhiệt độ máy và quản lý thiết bị âm thanh cho game thủ.";
    public bool IsFree => false;
    public string StoreAddOnId => StoreAddOnIds.PCMasterPack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new SystemMonitorDefinition(),
        new AudioMediaHubDefinition(),
        new ControlCenterDefinition(),
        new MusicCoverflowDefinition()
    };
}
