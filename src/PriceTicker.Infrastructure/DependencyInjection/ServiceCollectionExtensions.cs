using System.Net.Http.Headers;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PriceTicker.Core.Bullion;
using PriceTicker.Core.History;
using PriceTicker.Core.Holdings;
using PriceTicker.Core.Quotas;
using PriceTicker.Core.Quotes;
using PriceTicker.Infrastructure.Bullion;
using PriceTicker.Infrastructure.Holdings;
using PriceTicker.Infrastructure.Tradegate;
using PriceTicker.Infrastructure.TwelveData;
using PriceTicker.Infrastructure.Yahoo;

namespace PriceTicker.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    private static readonly ProductInfoHeaderValue UserAgent = new("PriceTicker", "1.0");

    // Real quote payloads are a few KB; anything far larger is a broken or hostile endpoint.
    private const long MaxResponseBytes = 1024 * 1024;

    // Dealer product pages are full HTML pages (about 120–230 KB).
    private const long MaxPageBytes = 2 * 1024 * 1024;

    private const string HttpsRequired = "BaseAddress must be an absolute https URI.";

    /// <summary>
    /// Registers the quote and history services and every built-in provider.
    /// Providers are singletons that create clients through <see cref="IHttpClientFactory"/>,
    /// so long-lived consumers never hold a stale <see cref="HttpClient"/>.
    /// </summary>
    public static IServiceCollection AddPriceTickerQuotes(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<YahooOptions>()
            .Bind(configuration.GetSection(YahooOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => IsAbsoluteHttps(options.BaseAddress), HttpsRequired)
            .ValidateOnStart();

        services.AddOptions<TwelveDataOptions>()
            .Bind(configuration.GetSection(TwelveDataOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => IsAbsoluteHttps(options.BaseAddress), HttpsRequired)
            .ValidateOnStart();

        services.AddOptions<TradegateOptions>()
            .Bind(configuration.GetSection(TradegateOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => IsAbsoluteHttps(options.BaseAddress), HttpsRequired)
            .ValidateOnStart();

        services.AddHttpClient(YahooChartProvider.HttpClientName, (provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<YahooOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            client.Timeout = options.Timeout;
            client.DefaultRequestHeaders.UserAgent.Add(UserAgent);
            client.MaxResponseContentBufferSize = MaxResponseBytes;
        })
        .AddTransientRetry();

        services.AddHttpClient(TwelveDataProvider.HttpClientName, (provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<TwelveDataOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            client.Timeout = options.Timeout;
            client.DefaultRequestHeaders.UserAgent.Add(UserAgent);
            client.MaxResponseContentBufferSize = MaxResponseBytes;
        })
        .RedactLoggedHeaders(["Authorization"]);

        services.AddHttpClient(TradegateQuoteService.HttpClientName, (provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<TradegateOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            client.Timeout = options.Timeout;
            client.DefaultRequestHeaders.UserAgent.Add(UserAgent);
            client.MaxResponseContentBufferSize = MaxResponseBytes;
        })
        .AddTransientRetry();

        // Twelve Data has no retry on purpose: every request costs a credit, and the credit meter
        // reserves exactly one per request sent.

        // One instance per provider, exposed under each interface it implements.
        services.AddSingleton<YahooChartProvider>();
        services.AddSingleton<TwelveDataCreditMeter>();
        services.AddSingleton<TwelveDataProvider>();
        services.AddSingleton<IQuoteProvider>(sp => sp.GetRequiredService<YahooChartProvider>());
        services.AddSingleton<IQuoteProvider>(sp => sp.GetRequiredService<TwelveDataProvider>());
        services.AddSingleton<IPriceHistoryProvider>(sp => sp.GetRequiredService<YahooChartProvider>());
        services.AddSingleton<IPriceHistoryProvider>(sp => sp.GetRequiredService<TwelveDataProvider>());
        services.AddSingleton<IDailyQuotaSource>(sp => sp.GetRequiredService<TwelveDataProvider>());
        services.AddSingleton<IExtendedHoursQuoteService, TradegateQuoteService>();

        services.AddSingleton<IQuoteService, QuoteService>();
        services.AddSingleton<IPriceHistoryService, PriceHistoryService>();

        return services;
    }

    /// <summary>
    /// Registers <see cref="IBullionService"/> with the Tavex and igold dealers, each read from its
    /// public product page.
    /// </summary>
    public static IServiceCollection AddPriceTickerBullion(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddOptions<BullionOptions>()
            .Bind(configuration.GetSection(BullionOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => IsAbsoluteHttps(options.TavexProductUrl) && IsAbsoluteHttps(options.IgoldProductUrl),
                "Dealer product URLs must be absolute https URIs.")
            .ValidateOnStart();

        services.AddHttpClient(DealerPageDealer.HttpClientName, (provider, client) =>
        {
            client.Timeout = provider.GetRequiredService<IOptions<BullionOptions>>().Value.Timeout;
            client.DefaultRequestHeaders.UserAgent.Add(UserAgent);
            client.MaxResponseContentBufferSize = MaxPageBytes;
        })
        .AddTransientRetry();

        services.AddSingleton<IBullionDealer>(provider =>
            CreateDealer(provider, "Tavex", options => options.TavexProductUrl, TavexPageParser.Parse));
        services.AddSingleton<IBullionDealer>(provider =>
            CreateDealer(provider, "igold", options => options.IgoldProductUrl, IgoldPageParser.Parse));
        services.AddSingleton<IBullionService, BullionService>();
        services.AddSingleton<IProductPageQuotes, ProductPageQuotes>();

        return services;
    }

    /// <summary>Registers the <see cref="IPurchaseLedger"/> kept in the JSON file at <paramref name="path"/>.</summary>
    public static IServiceCollection AddPriceTickerPurchases(this IServiceCollection services, string path)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPurchaseLedger>(provider => new JsonPurchaseLedger(
            path,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<JsonPurchaseLedger>>()));

        return services;
    }

    private static DealerPageDealer CreateDealer(
        IServiceProvider provider,
        string name,
        Func<BullionOptions, Uri> productUrl,
        Func<string, DealerPrices?> parse) =>
        new(
            name,
            productUrl(provider.GetRequiredService<IOptions<BullionOptions>>().Value),
            parse,
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<DealerPageDealer>>());

    /// <summary>
    /// Retries a request that failed for a passing reason (a dropped connection, HTTP 5xx, 408 or
    /// 429) twice, after about 1 and 2 seconds. The client's own Timeout still bounds the whole call,
    /// retries included. A refresh comes every few minutes anyway, so more attempts would not help.
    /// </summary>
    private static IHttpClientBuilder AddTransientRetry(this IHttpClientBuilder builder)
    {
        builder.AddResilienceHandler("transient-retry", pipeline => pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
        }));

        return builder;
    }

    private static bool IsAbsoluteHttps(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps;
}
