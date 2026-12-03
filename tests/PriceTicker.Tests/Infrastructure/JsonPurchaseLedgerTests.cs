using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PriceTicker.Core.Holdings;
using PriceTicker.Infrastructure.Holdings;

namespace PriceTicker.Tests.Infrastructure;

public sealed class JsonPurchaseLedgerTests : IDisposable
{
    private static readonly Purchase March = new(new DateOnly(2030, 3, 10), 0.41257813m, 50m);
    private static readonly Purchase January = new(new DateOnly(2030, 1, 5), 0.83640277m, 125m, 1.25m);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"priceticker-ledger-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "purchases.json");

    [Fact]
    public void Purchases_SurviveARestart_OldestFirst()
    {
        var ledger = Create();
        ledger.Add("vuaa", March);
        ledger.Add("vuaa", January);

        var reopened = Create();

        Assert.Equal([January, March], reopened.PurchasesOf("VUAA"));
        Assert.Empty(reopened.PurchasesOf("lyp6"));
    }

    [Fact]
    public void Add_And_Remove_RaiseChangedWithTheInstrumentId()
    {
        var ledger = Create();
        var changed = new List<string>();
        ledger.Changed += (_, id) => changed.Add(id);

        ledger.Add("vuaa", March);
        Assert.True(ledger.Remove("vuaa", March));
        Assert.False(ledger.Remove("vuaa", March));

        Assert.Equal(["vuaa", "vuaa"], changed);
        Assert.Empty(Create().PurchasesOf("vuaa"));
    }

    [Fact]
    public void AnUnreadableFile_IsSetAsideNotOverwritten()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ not json");

        var ledger = Create();
        Assert.Empty(ledger.PurchasesOf("vuaa"));
        ledger.Add("vuaa", March);

        var setAside = Assert.Single(Directory.GetFiles(_folder, "purchases.json.unreadable-*"));
        Assert.Equal("{ not json", File.ReadAllText(setAside));
        Assert.Equal([March], Create().PurchasesOf("vuaa"));
    }

    [Fact]
    public void Add_WhenTheFileCannotBeWritten_ThrowsAndChangesNothing()
    {
        Directory.CreateDirectory(_folder);
        var blocker = Path.Combine(_folder, "not-a-folder");
        File.WriteAllText(blocker, string.Empty);
        var ledger = new JsonPurchaseLedger(Path.Combine(blocker, "purchases.json"), new FakeTimeProvider(), NullLogger<JsonPurchaseLedger>.Instance);

        Assert.ThrowsAny<IOException>(() => ledger.Add("vuaa", March));

        Assert.Empty(ledger.PurchasesOf("vuaa"));
    }

    [Fact]
    public void UnitsKeepAllTheirDecimals()
    {
        var precise = new Purchase(new DateOnly(2030, 3, 10), 0.27184469m, 49.99999999m, 0.0001m);
        Create().Add("lyp6", precise);

        Assert.Equal([precise], Create().PurchasesOf("lyp6"));
    }

    [Fact]
    public void AnInstrumentWithoutAList_ReadsAsNoPurchases()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "vuaa": null, "lyp6": [ { "date": "2030-03-10", "quantity": 1, "amount": 50, "fees": 0 } ] }""");

        var ledger = Create();

        Assert.Empty(ledger.PurchasesOf("vuaa"));
        Assert.Single(ledger.PurchasesOf("lyp6"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private JsonPurchaseLedger Create() =>
        new(FilePath, new FakeTimeProvider(), NullLogger<JsonPurchaseLedger>.Instance);
}
