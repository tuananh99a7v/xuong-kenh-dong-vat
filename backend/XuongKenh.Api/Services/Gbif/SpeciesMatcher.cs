using Refit;

namespace XuongKenh.Api.Services.Gbif;

/// <param name="Succeeded">GBIF lỗi hay quá lượt (429) thì false — loài vẫn được lưu, chỉ là chưa đối chiếu
/// được, không phải lỗi của người dùng.</param>
public record SpeciesMatchOutcome(bool Succeeded, string? GbifKey, string AcceptedName, string MatchType);

public class SpeciesMatcher(IGbifApi api, ILogger<SpeciesMatcher> logger)
{
    public async Task<SpeciesMatchOutcome> MatchAsync(string scientificName, CancellationToken ct)
    {
        GbifMatchResponse response;
        try
        {
            response = await api.MatchAsync(scientificName, ct);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Gọi GBIF đối chiếu tên khoa học lỗi, để loài ở trạng thái chưa đối chiếu");
            return new SpeciesMatchOutcome(false, null, "", "");
        }

        var usage = response.Usage;
        return new SpeciesMatchOutcome(true, usage?.Key, usage?.CanonicalName ?? "", response.Diagnostics.MatchType);
    }
}
