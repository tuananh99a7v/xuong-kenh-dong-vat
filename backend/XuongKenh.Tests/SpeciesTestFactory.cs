using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có máy chủ GBIF giả, không gọi mạng thật (docs/09 mục 1).</summary>
public sealed class SpeciesTestFactory : ApiFactory
{
    public readonly FakeHttpHandler Gbif = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
            services.AddHttpClient("Gbif").ConfigurePrimaryHttpMessageHandler(() => Gbif));
    }
}
