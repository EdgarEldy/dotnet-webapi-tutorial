using DotnetWebApiTutorial.Data;
using DotnetWebApiTutorial.Services.Interfaces;
using DotnetWebApiTutorial.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DotnetWebApiTutorial.Tests.Controllers;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    // AddDbContext re-invokes the options-configuration lambda once per
    // DbContext instantiation (i.e. once per DI scope / once per HTTP
    // request), not once at host startup. The database name is captured
    // here, on the factory instance, so every request within the same
    // factory shares one InMemory database instead of each request getting
    // its own empty one.
    private readonly string _databaseName = $"dotnet-webapi-tutorial-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            // Real SMTP (SmtpEmailSender) is swapped for an in-memory fake so
            // auth tests can inspect confirmation/reset links without a real
            // mailbox. Registered as a singleton (rather than the app's own
            // scoped registration) so messages captured during one HTTP
            // request are still visible to assertions made after a later,
            // separate request returns.
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<FakeEmailSender>();
            services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailSender>());
        });
    }

    /// <summary>
    /// Retrieves the singleton <see cref="FakeEmailSender"/> registered for
    /// this factory instance, so E2E tests can inspect captured
    /// confirmation/reset emails after driving the real HTTP endpoints.
    /// </summary>
    public FakeEmailSender GetFakeEmailSender() => Services.GetRequiredService<FakeEmailSender>();
}
