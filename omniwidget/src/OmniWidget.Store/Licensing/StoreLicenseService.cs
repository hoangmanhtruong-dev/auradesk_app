// Public build stub. The production build checks Microsoft Store add-on
// licenses; that implementation is not part of the public source. In this
// build only the free base pack is unlocked and purchases are unavailable.

using OmniWidget.Store.Catalog;

namespace OmniWidget.Store.Licensing;

public interface IStoreLicenseService
{
    Task<bool> IsPackPurchasedAsync(string addOnId);
    Task<bool> PurchasePackAsync(string addOnId);
    Task RefreshLicensesAsync();
}

public class StoreLicenseService : IStoreLicenseService
{
    private readonly IOfflineLicenseCache _licenseCache;

    public StoreLicenseService(IOfflineLicenseCache licenseCache)
    {
        _licenseCache = licenseCache;
    }

    public Task<bool> IsPackPurchasedAsync(string addOnId)
    {
        if (addOnId == StoreAddOnIds.BasePack) return Task.FromResult(true);

        return Task.FromResult(
            _licenseCache.IsLicensed(StoreAddOnIds.LifetimePass) || _licenseCache.IsLicensed(addOnId));
    }

    public Task<bool> PurchasePackAsync(string addOnId) => Task.FromResult(false);

    public Task RefreshLicensesAsync() => Task.CompletedTask;
}
