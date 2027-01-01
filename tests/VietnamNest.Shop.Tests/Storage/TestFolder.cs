using System.Globalization;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Tests.Storage;

/// <summary>A shop folder in a temporary place, with a clock the test sets.</summary>
internal sealed class TestFolder : IDisposable
{
    public TestFolder(string now = "2027-01-15T08:00:00")
    {
        Clock = new TestClock { Now = DateTimeOffset.Parse(now + "Z", CultureInfo.InvariantCulture) };
        Root = Path.Combine(Path.GetTempPath(), $"vietnamnest-{Guid.NewGuid():N}");
        Shop = Open();
    }

    public TestClock Clock { get; }
    public string Root { get; }
    public ShopFolder Shop { get; }

    /// <summary>A second window on the same data.</summary>
    public ShopFolder Open() => new(Root, Clock);

    public string PathOf(params string[] names) => Path.Combine([Root, .. names]);

    public void Dispose() => Directory.Delete(Root, recursive: true);
}

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; }
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => Now;
}
