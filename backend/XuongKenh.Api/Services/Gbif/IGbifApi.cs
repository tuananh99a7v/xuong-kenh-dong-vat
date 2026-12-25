using Refit;

namespace XuongKenh.Api.Services.Gbif;

/// <summary>https://techdocs.gbif.org/en/openapi/ — v2, phần lớn lệnh đọc không cần khóa.</summary>
public interface IGbifApi
{
    [Get("/v2/species/match")]
    Task<GbifMatchResponse> MatchAsync([Query] string scientificName, CancellationToken ct);
}

/// <param name="Usage">Rỗng khi không khớp được gì (matchType NONE).</param>
public record GbifMatchResponse(GbifUsage? Usage, GbifDiagnostics Diagnostics);

public record GbifUsage(string Key, string Name, string CanonicalName);

/// <param name="MatchType">EXACT, VARIANT, FUZZY, HIGHERRANK, NONE... giữ nguyên chữ GBIF trả về.</param>
public record GbifDiagnostics(string MatchType);
