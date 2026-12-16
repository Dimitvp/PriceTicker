using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PriceTicker.Infrastructure.DependencyInjection;
using PriceTicker.Infrastructure.TwelveData;
using PriceTicker.Infrastructure.Yahoo;
using PriceTicker.Tests.TestDoubles;

namespace PriceTicker.Tests.Infrastructure;

public sealed class TransientRetryTests
{
    [Fact]
    public async Task Yahoo_RetriesAPassingServerError()
    {
        var handler = FailingOnce(HttpStatusCode.ServiceUnavailable);
        using var provider = Services(YahooChartProvider.HttpClientName, handler);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(YahooChartProvider.HttpClientName);

        using var response = await client.GetAsync(new Uri("v8/finance/chart/X", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task TwelveData_NeverRetries_BecauseEveryRequestCostsACredit()
    {
        var handler = FailingOnce(HttpStatusCode.ServiceUnavailable);
        using var provider = Services(TwelveDataProvider.HttpClientName, handler);
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(TwelveDataProvider.HttpClientName);

        using var response = await client.GetAsync(new Uri("price", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Single(handler.Requests);
    }

    private static StubHttpMessageHandler FailingOnce(HttpStatusCode status)
    {
        var calls = 0;
        return new StubHttpMessageHandler(_ => Interlocked.Increment(ref calls) == 1
            ? new HttpResponseMessage(status)
            : new HttpResponseMessage(HttpStatusCode.OK));
    }

    private static ServiceProvider Services(string clientName, HttpMessageHandler handler)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Providers:Yahoo:BaseAddress"] = "https://yahoo.test/",
            ["Providers:TwelveData:BaseAddress"] = "https://twelvedata.test/",
            ["Providers:Tradegate:BaseAddress"] = "https://tradegate.test/",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddPriceTickerQuotes(configuration);
        services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }
}
