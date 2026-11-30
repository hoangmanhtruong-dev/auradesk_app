// Public build stub. The production build keeps an encrypted offline license
// cache; that implementation is not part of the public source. This version
// only remembers licenses for the lifetime of the process.

namespace OmniWidget.Store.Licensing;

public interface IOfflineLicenseCache
{
    void SaveLicenses(IEnumerable<string> addOnIds);
    bool IsLicensed(string addOnId);
}

public class OfflineLicenseCache : IOfflineLicenseCache
{
    private readonly HashSet<string> _licensed = new();
    private readonly object _gate = new();

    public OfflineLicenseCache(string? customPath = null)
    {
    }

    public void SaveLicenses(IEnumerable<string> addOnIds)
    {
        lock (_gate)
        {
            _licensed.Clear();
            _licensed.UnionWith(addOnIds);
        }
    }

    public bool IsLicensed(string addOnId)
    {
        lock (_gate)
        {
            return _licensed.Contains(addOnId);
        }
    }
}
