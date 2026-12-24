using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Tests;

/// <summary>ApiFactory có thêm TrackingHandler, để test vòng đời việc nền (OnEndedAsync, hủy, chạy lại).</summary>
public sealed class JobTestFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.AddScoped<TrackingHandler>();
            services.RemoveAll<JobHandlerRegistry>();
            services.AddSingleton(new JobHandlerRegistry([
                JobHandlers.Describe<CleanupHandler>(JobLane.Light),
                JobHandlers.Describe<EchoHandler>(JobLane.Light),
                JobHandlers.Describe<TrackingHandler>(JobLane.Light),
            ]));
        });
    }
}
