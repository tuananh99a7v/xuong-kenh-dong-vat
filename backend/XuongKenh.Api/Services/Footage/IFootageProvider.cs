namespace XuongKenh.Api.Services.Footage;

/// <summary>Một kho cảnh ngoài: Pexels, Pixabay, Wikimedia Commons. Chỉ lo gọi API thật, không đụng
/// database — việc nhớ kết quả 24 giờ nằm ở FootageSearchCache dùng chung cho cả ba kho.</summary>
public interface IFootageProvider
{
    string Name { get; }
    /// <summary>Kho cần khóa mà chưa có thì chưa dùng được, hai kho kia vẫn chạy bình thường.</summary>
    bool IsEnabled { get; }
    Task<List<FootageItem>> FetchAsync(FootageQuery query, CancellationToken ct);
    /// <summary>Null khi không còn thấy externalId này ở kho.</summary>
    Task<FootageResolved?> ResolveAsync(string externalId, CancellationToken ct);
}

public class FootageProviderRegistry(IEnumerable<IFootageProvider> providers)
{
    private readonly Dictionary<string, IFootageProvider> byName = providers.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<IFootageProvider> All => byName.Values;
    public IFootageProvider? Find(string name) => byName.GetValueOrDefault(name);
}
