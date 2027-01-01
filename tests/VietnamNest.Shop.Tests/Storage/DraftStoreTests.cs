using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

public sealed class DraftStoreTests : IDisposable
{
    private readonly TestFolder folder = new();
    private readonly DraftStore drafts;

    public DraftStoreTests() => drafts = new DraftStore(folder.Shop);

    public void Dispose() => folder.Dispose();

    [Fact]
    public void List_GivesBackUnsavedWorkNewestFirst()
    {
        Assert.Empty(drafts.List());
        drafts.Save("bien-1", SampleOrders.Full() with { Notes = "Lần một" });
        folder.Clock.Now = folder.Clock.Now.AddMinutes(1);
        drafts.Save("laser-1", SampleOrders.Simple());
        folder.Clock.Now = folder.Clock.Now.AddMinutes(1);
        drafts.Save("bien-1", SampleOrders.Full() with { Notes = "Lần hai" });

        var kept = new DraftStore(folder.Open()).List();
        Assert.Equal(["bien-1", "laser-1"], kept.Select(draft => draft.Key));
        Assert.Equal("Lần hai", kept[0].Order.Notes);
        Assert.Equal(new DateTime(2027, 1, 15, 8, 2, 0), kept[0].SavedAt);
    }

    [Fact]
    public void Save_MakesNoOrderAndGoesInNoBackup()
    {
        drafts.Save("bien-1", SampleOrders.Simple());
        Assert.Empty(new OrderStore(folder.Shop).List().Orders);
        Assert.Equal(0, new BackupService(folder.Shop).Create(folder.PathOf("luu.zip")).FileCount);
    }

    [Fact]
    public void Remove_ForgetsADraftAndTakesOneAlreadyGone()
    {
        drafts.Save("bien-1", SampleOrders.Simple());
        drafts.Remove("bien-1");
        drafts.Remove("bien-1");
        Assert.Empty(drafts.List());
    }

    [Fact]
    public void List_PassesOverBrokenDraftsAndLetsOldOnesGo()
    {
        drafts.Save("cu", SampleOrders.Simple());
        folder.Clock.Now = folder.Clock.Now.AddDays(31);
        drafts.Save("moi", SampleOrders.Simple());
        File.WriteAllText(folder.PathOf("nhap", "hong.json"), "{\"Key\":");
        Assert.Equal("moi", Assert.Single(drafts.List()).Key);
        Assert.False(File.Exists(folder.PathOf("nhap", "cu.json")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../bang-gia")]
    public void Save_RefusesAKeyThatIsAPath(string key) =>
        Assert.Throws<ArgumentException>(() => drafts.Save(key, SampleOrders.Simple()));
}
