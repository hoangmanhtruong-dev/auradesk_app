using OmniWidget.Core.Models;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.Finance;

public class LiveMarketTickerDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.finance.ticker";
    public string PackId => StoreAddOnIds.FinancePack;
    public string DisplayName => "Live Market Ticker";
    public string Description => "Biểu đồ mini theo dõi giá Crypto, Chứng khoán và Giá vàng SJC/DOJI theo thời gian thực.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => true;
}

public class WorldTimeSliderDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.finance.worldtime";
    public string PackId => StoreAddOnIds.FinancePack;
    public string DisplayName => "World Time Slider";
    public string Description => "Đồng hồ đa múi giờ kèm thanh trượt đối chiếu khung giờ làm việc quốc tế.";
    public WidgetSize DefaultSize => WidgetSize.WideBanner;
    public WidgetSize SupportedSizes => WidgetSize.WideBanner | WidgetSize.Large;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => false;
}

public class CurrencyConverterDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.finance.currency";
    public string PackId => StoreAddOnIds.FinancePack;
    public string DisplayName => "Quick Currency Converter";
    public string Description => "Quy đổi tỷ giá ngoại tệ tức thời giữa VND, USD, EUR, JPY, GBP.";
    public WidgetSize DefaultSize => WidgetSize.Medium;
    public WidgetSize SupportedSizes => WidgetSize.Small | WidgetSize.Medium | WidgetSize.MediumSquare;
    public Type ViewType => typeof(object);
    public Type ViewModelType => typeof(object);
    public bool RequiresNetwork => true;
}

public class FinancePackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.FinancePack;
    public string DisplayName => "Finance & Remote Pack (Tài Chính & Quốc Tế)";
    public string Description => "Bộ widget dành cho nhà đầu tư và người làm việc từ xa đa quốc gia.";
    public bool IsFree => false;
    public string StoreAddOnId => StoreAddOnIds.FinancePack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new LiveMarketTickerDefinition(),
        new WorldTimeSliderDefinition(),
        new CurrencyConverterDefinition()
    };
}
