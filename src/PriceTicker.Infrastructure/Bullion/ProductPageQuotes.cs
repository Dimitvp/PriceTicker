using Microsoft.Extensions.Logging;
using PriceTicker.Core.Bullion;

namespace PriceTicker.Infrastructure.Bullion;

/// <summary>
/// Picks the page parser by the page's site: every product page of a dealer shares one layout, so the
/// parser that reads its 10 g bar reads its coins and silver too.
/// </summary>
public sealed class ProductPageQuotes : IProductPageQuotes
{
    private static readonly IReadOnlyList<(string Host, string Dealer, Func<string, DealerPrices?> Parse)> Sites =
    [
        ("tavex.bg", "Tavex", TavexPageParser.Parse),
        ("igold.bg", "igold", IgoldPageParser.Parse),
    ];

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DealerPageDealer> _logger;

    public ProductPageQuotes(IHttpClientFactory httpClientFactory, TimeProvider timeProvider, ILogger<DealerPageDealer> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public string? DealerOf(Uri productPage) => SiteOf(productPage)?.Dealer;

    public Task<BullionQuoteResult> GetQuoteAsync(Uri productPage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(productPage);
        if (SiteOf(productPage) is not { } site)
        {
            return Task.FromResult<BullionQuoteResult>(new BullionQuoteUnavailable(productPage.Host is { Length: > 0 } host ? host : "?", "Unsupported dealer."));
        }

        return new DealerPageDealer(site.Dealer, productPage, site.Parse, _httpClientFactory, _timeProvider, _logger).GetQuoteAsync(cancellationToken);
    }

    private static (string Host, string Dealer, Func<string, DealerPrices?> Parse)? SiteOf(Uri productPage)
    {
        if (productPage is not { IsAbsoluteUri: true } || productPage.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var host = productPage.Host;
        return Sites.Where(s => host.Equals(s.Host, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + s.Host, StringComparison.OrdinalIgnoreCase))
            .Select(s => ((string, string, Func<string, DealerPrices?>)?)s)
            .FirstOrDefault();
    }
}
