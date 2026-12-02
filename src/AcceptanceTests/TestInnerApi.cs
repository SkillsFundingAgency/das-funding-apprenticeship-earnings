using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using NServiceBus;
using NServiceBus.Testing;
using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Helpers;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.MessageHandlers;
using SFA.DAS.Funding.ApprenticeshipEarnings.Queries;
using SFA.DAS.Testing.AzureStorageEmulator;
using System.Text;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests;

public class TestInnerApi : IDisposable
{
    private readonly TestContext _testContext;
    private readonly TestServer _testServer;
    private readonly HttpClient _httpClient;
    private readonly IEnumerable<MessageHandler> _queueTriggeredFunctions;
    private bool _isDisposed;

    public ApprenticeshipOptInConfiguration OptInConfiguration { get; } = new()
    {
        StartDate = new DateTime(2018, 1, 1),
        EarningsOptedInProviders = [12345678, 116],
        PaymentsOptedInProviders = [12345678, 116]
    };


    public TestInnerApi(TestContext testContext)
    {
        _testContext = testContext;

        var builder = new WebHostBuilder()
            .UseEnvironment("LOCAL_ACCEPTANCE_TESTS")
            .ConfigureServices(services =>
            {
                services.AddControllers()
                    .AddApplicationPart(typeof(SFA.DAS.Funding.ApprenticeshipEarnings.InnerApi.Controllers.LearningController).Assembly);
                
                services.AddQueryServices().AddCommandDependencies().AddEventServices().AddCommandServices();
                services.AddSingleton<IMessageSession>(_testContext.MessageSession);
                services.AddSingleton<IFundingBandMaximumService>(_testContext.FundingBandMaximumService);
                services.AddSingleton(new PaymentsConfiguration { PaymentsEndpoint = "payments-queue-name" });
                services.AddSingleton(new EmployerHiringGrantConfiguration { StartDate = new DateTime(2026, 10, 1) });
                services.AddSingleton(OptInConfiguration);

                AddEntityFrameworkForApprenticeships(services, testContext.SqlDatabase?.DatabaseInfo.ConnectionString!);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseAuthorization();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapControllers();
                });
            });

        _testServer = new TestServer(builder);
        _httpClient = _testServer.CreateClient();

    }

    public static IServiceCollection AddEntityFrameworkForApprenticeships(IServiceCollection services, string connectionString)
    {
        services.AddScoped(p =>
        {
            var options = new DbContextOptionsBuilder<ApprenticeshipEarningsDataContext>()
                .UseSqlServer(new SqlConnection(connectionString), optionsBuilder => optionsBuilder.CommandTimeout(7200)) //7200=2hours
                .Options;
            return new ApprenticeshipEarningsDataContext(options);
        });

        return services.AddScoped(provider =>
        {
            var dataContext = provider.GetService<ApprenticeshipEarningsDataContext>() ?? throw new ArgumentNullException("ApprenticeshipEarningsDataContext");
            return new Lazy<ApprenticeshipEarningsDataContext>(dataContext);
        });
    }

    public async Task Patch<T>(string route, T body)
    {
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var response = await _httpClient.PatchAsync(route, content);
    }

    public async Task Put<T>(string route, T body)
    {
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var response = await _httpClient.PutAsync(route, content);
    }

    public async Task<TResponse> Put<TRequest, TResponse>(string route, TRequest body)
    {
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var response = await _httpClient.PutAsync(route, content);
        if (!response.IsSuccessStatusCode)
            return default;
        var json = await response.Content.ReadAsStringAsync();
        return JsonConvert.DeserializeObject<TResponse>(json);
    }

    public async Task Post<T>(string route, T body)
    {
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(route, content);
    }

    public async Task<T?> Get<T>(string route)
    {
        var response = await _httpClient.GetAsync(route);
        if (!response.IsSuccessStatusCode)
            return default;
        var json = await response.Content.ReadAsStringAsync();
        return JsonConvert.DeserializeObject<T>(json);
    }

    public async Task PublishEvent<T>(T eventObject)
    {
        var response = await _httpClient.GetAsync("/home");
        var responseString = await response.Content.ReadAsStringAsync();
    }

    public async Task Delete(string route)
    {
        var response = await _httpClient.DeleteAsync(route);
    }

    public async Task Delete<T>(string route, T body)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, route)
        {
            Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json")
        };

        var response = await _httpClient.SendAsync(request);
    }

    public async Task DisposeAsync()
    {
        Dispose();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_isDisposed) return;

        if (disposing)
        {
            _testServer.Dispose();
            _httpClient.Dispose();
        }

        _isDisposed = true;
    }
}