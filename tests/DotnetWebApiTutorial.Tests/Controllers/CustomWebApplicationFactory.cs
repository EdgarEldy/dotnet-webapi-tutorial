using DotnetWebApiTutorial.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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
        });
    }
}
