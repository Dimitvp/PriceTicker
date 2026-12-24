# PriceTicker

A small always-on-top desktop widget that shows the prices and charts of a personal list of ETFs,
gold and Bitcoin. Built with **.NET 10 (LTS)** and **Avalonia 11**, so it runs on Windows, macOS and Linux.

- Borderless, semi-transparent window; drag it anywhere, starts in the top-right corner.
- Adapts to the screen, also when the resolution changes while it runs (for example over a remote desktop
  from a laptop): it shrinks to 80% at most to fit the height and then scrolls the rows, and on a narrow
  screen it shortens the charts and hides "Held since". On a large screen it goes back to full size.
- A sparkline chart per row over a selectable range: **1D · 1W · 3M · 6M · 1Y**. The percentage
  is the change over that range (for 1D: since the previous close). For exchange-traded instruments
  1D is the last trading session; for Bitcoin it is the last 24 hours.
- Green / red by direction; hover a name or price to see when the price is from, or a chart to see
  why it is missing.
- If a refresh fails, the last price stays on screen, dimmed, with the reason in the tooltip.
- Before the open, at weekends and after the close, the 1D change is that of the **last session**
  and says so: `Wed -2.15 %`. Underneath, `TG +9.31 %` is where the ETF trades **now on Tradegate**
  (08:00–22:00 CET) against that last price — roughly where it will open. The line disappears while
  the home exchange trades.
- **⟳** in the top-left corner refreshes at once. Showing the widget again (tray click, or launching
  the exe while it runs) also refreshes, when the prices are more than a minute old.
- The footer shows when prices were last checked and the time of the **oldest** price on screen
  (`Checked 09:48 · oldest price Wed 17:35`), and how many **Twelve Data credits** are left today.
- Optional **holdings**: under each name, the purchase price and the gain since; the row turns
  **yellow** once the review alert (e.g. −20%) is reached and **red** at a sell alert (exit at −40%
  or take-profit at +50%). Hover the name to see the alert levels.
- Optional **gold bar panel**: a physical bar's buy and buyback prices at Tavex and igold (read from
  their public product pages), what was paid, and the buyback prices that give the profit targets.
  A buyback price that reaches a target turns blue and gets a ✓.
- Lives in the notification area (system tray), not the taskbar. Left-click the tray icon to
  show or hide the widget; right-click it for **Show / hide**, **Refresh now**, **Always on top**,
  **Start with Windows**, **Open log folder** and **Exit**. The widget's own right-click menu offers the same plus **Hide to tray**.
- **Start with Windows** adds the running `PriceTicker.exe` to the current user's `Run` registry key
  (no admin rights; also visible in Task Manager → Startup apps). Tick it from the published exe,
  not from `dotnet run`, or Windows will start the copy in `bin\Debug`.

## Data sources

| Instruments | Provider | Key | Notes |
|---|---|---|---|
| European ETFs (Xetra `.DE`, Milan `.MI`, Paris `.PA`) and gold via Xetra-Gold `4GLD.DE` (≈ 1 g of gold in EUR) | Yahoo Finance chart endpoint | none | Unofficial and undocumented; personal use only; quotes are typically delayed. |
| Bitcoin `BTC/EUR` | [Twelve Data](https://twelvedata.com) `/quote` and `/time_series` | free | Free plan: 8 credits/minute, 800/day (reset at 00:00 UTC). Each refresh costs one credit for the quote and one for the chart (≈ 576/day at 5 minutes), plus one per range change and one an hour to read the server's own count (`/api_usage`) for the footer. The app counts credits itself and holds back a request that would exceed either limit instead of getting HTTP 429. Commodities such as `XAU/EUR` need a paid plan. |
| Extended-hours price of each ETF (by ISIN) | Tradegate `refresh.php` | none | Unofficial endpoint behind the exchange's own quote pages; real time, 08:00–22:00 CET. Only asked while the home exchange is shut. Turn off with `Providers:Tradegate:Enabled = false`. |

Every provider sits behind `IQuoteProvider`, so a source can be replaced without touching the UI.

## Getting started

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
# 1. Get a free API key at https://twelvedata.com and store it outside the repository
dotnet user-secrets set "Providers:TwelveData:ApiKey" "<your-key>" --project src/PriceTicker.App

# 2. Build, test, run
dotnet build
dotnet test
dotnet run --project src/PriceTicker.App
```

Instead of user secrets you can set the environment variable
`PRICETICKER_Providers__TwelveData__ApiKey`. **Never put the key in `appsettings.json`.**

Without a key the ETFs and gold still work; Bitcoin shows "API key not set."

### Building the exe

```bash
dotnet publish src/PriceTicker.App -c Release -p:PublishProfile=win-x64
```

This writes one self-contained `publish/PriceTicker.exe` (about 100 MB) plus the `appsettings*.json` files.
Always use the profile: it bundles Skia's native libraries, and an exe built without them closes
on start before it can show anything.

## Logs

Everything worth investigating — start and stop, failed requests to Yahoo, Twelve Data, Tavex or igold,
pages whose layout changed, crashes — goes to one file per day in
`%LOCALAPPDATA%\PriceTicker\logs\priceticker-YYYYMMDD.log`, kept for 14 days.
Open the folder from the tray menu (**Open log folder**) or with `Win+R` → `%LOCALAPPDATA%\PriceTicker\logs`.

Each line reads `time [level] source: message`, with the exception below it for errors:

| Level | Meaning |
|---|---|
| `INF` | Normal events: start, stop. |
| `WRN` | One source failed (HTTP error, timeout, changed page); the rest keep working. |
| `ERR` | A whole refresh or chart load failed, or the app could not start. |
| `FTL` | The app crashed. It also shows a message box pointing here. |

If the widget does not appear at all, look at the newest file's last lines first.

## Configuration

`src/PriceTicker.App/appsettings.json`:

```jsonc
"Ticker": {
  "RefreshInterval": "00:05:00",          // minimum 00:01:00
  "Instruments": [
    { "Id": "sxr8", "DisplayName": "S&P 500 · SXR8", "Symbol": "SXR8.DE", "Provider": "Yahoo" },
    { "Id": "btc",  "DisplayName": "Bitcoin",        "Symbol": "BTC/EUR", "Provider": "TwelveData" }
  ]
}
```

`Symbol` is in the provider's notation. For Yahoo, find it by searching the ISIN on
finance.yahoo.com and pick the listing on your exchange (`.DE` Xetra, `.MI` Borsa Italiana,
`.PA` Euronext Paris). An invalid configuration stops the app at startup with a clear message.

## Personal data: holdings, groups and the gold bar

Purchase prices, alert levels, how you group your instruments and the gold bar are personal, so they live in
`src/PriceTicker.App/appsettings.Local.json`, which is git-ignored and copied next to the exe on
build. Start from `appsettings.Local.example.json`:

```jsonc
{
  "Ticker": {
    "Holdings": {
      // Keyed by instrument Id. Prices exclude commissions; copy the alert levels from IBKR.
      "smh": { "PurchasePrice": 100.00, "ReviewAtOrBelow": 80.00, "SellAtOrBelow": 60.00, "SellAtOrAbove": 150.00 },
      // A position built by monthly buys: no single purchase price. The opening balance: units,
      // the money for them and the commissions on top (Invested + Fees = IBKR Cost Basis).
      // Later buys are best recorded in the app (see "Recording purchases" below).
      "sxr8": { "Quantity": 2.0, "Invested": 1000.00, "Fees": 2.50, "FirstPurchase": "2026-01-15" }
    },
    // Optional headed sections, in order; instruments in no group come last without a heading.
    "Groups": [
      { "Title": "Core", "Note": "monthly DCA, long term", "Instruments": [ "sxr8", "xsx6" ] },
      { "Title": "Themes", "Note": "one-off buys with alerts", "Instruments": [ "smh" ] }
    ]
  },
  "GoldBar": { "Name": "Gold bar · Valcambi 10 g", "PurchasePrice": 1000.00, "ProfitTargetsPercent": [5, 7] }
}
```

### Recording purchases

Right-click a row → **Purchases…** to record a buy as the broker shows it: date, units, amount and
fees (0 for Revolut's free trades). The row's Invested, Value now, Gain and Held since update at
once. Purchases are kept in `%LOCALAPPDATA%\PriceTicker\purchases.json`, apart from the exe, so
installing a new version never touches them; each instrument's position is its opening balance from
this file plus the purchases recorded there. A purchase entered by mistake can be removed in the same
window. "Invested" shows the money for the units; hover it to see the fees and the total the gain
is measured against.

Alert levels are copied, not synced: when you change an alert in IBKR, update this file. Without a
`GoldBar` section the panel is hidden. The dealer pages are not an API; if a site is redesigned the
row says "Prices not found on page." instead of showing a wrong number.

## Architecture

```
src/
  PriceTicker.Core            Domain: Instrument, Quote, PriceHistory; provider interfaces; quote and
                              history services sharing one ProviderRouter
  PriceTicker.Infrastructure  Yahoo and Twelve Data providers (quotes + history), DI registration
  PriceTicker.App             Avalonia UI: MVVM view models, Sparkline control, composition root
tests/
  PriceTicker.Tests           xUnit: providers with stubbed HTTP, routing, view models, validation
```

- Dependencies point inward: App → Infrastructure → Core. Core has no UI or HTTP dependencies.
- A missing price is a normal outcome, modelled as `QuoteUnavailable` rather than an exception.
- Time comes from `TimeProvider`, so the refresh loop is tested with `FakeTimeProvider`.

## Adding a provider

1. Implement `IQuoteProvider` (and `IPriceHistoryProvider` for charts) in Infrastructure: return one
   result per instrument and don't throw for data errors.
2. Register it in `ServiceCollectionExtensions.AddPriceTickerQuotes` under each interface it implements.
3. Use its `Key` as `Provider` in `appsettings.json`.

## Disclaimer

For personal information only. Prices may be delayed or wrong; not investment advice.
