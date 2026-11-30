namespace OmniWidget.Store.Catalog;

public static class StoreAddOnIds
{
    public const string BasePack = "omniwidget.base";
    public const string ProductivityPack = "omniwidget.pack.productivity";
    public const string PCMasterPack = "omniwidget.pack.pcmaster";
    public const string AestheticPack = "omniwidget.pack.aesthetic";
    public const string FinancePack = "omniwidget.pack.finance";
    public const string StudyAndLocalPack = "omniwidget.pack.studylocal";
    public const string LifetimePass = "omniwidget.pass.lifetime";
}

public record StorePackItem(
    string AddOnId,
    string Title,
    string PriceText,
    string Description,
    bool IsFree,
    IReadOnlyList<string> IncludedWidgetNames
);
