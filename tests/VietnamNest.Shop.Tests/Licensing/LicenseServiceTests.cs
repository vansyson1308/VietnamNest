using System.Security.Cryptography;
using VietnamNest.Shop.Licensing;
using VietnamNest.Shop.Tests.Storage;

namespace VietnamNest.Shop.Tests.Licensing;

public sealed class LicenseServiceTests : IDisposable
{
    private const string Here = "7K2M-9QXA";

    private readonly TestFolder folder = new();
    private readonly ECDsa seller = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private string PublicKey => Convert.ToBase64String(seller.ExportSubjectPublicKeyInfo());

    public void Dispose()
    {
        seller.Dispose();
        folder.Dispose();
    }

    [Fact]
    public void TestCopy_HasNoLimitsAndKeepsNoFile()
    {
        var service = new LicenseService(folder.Root, "", folder.Clock, Here);
        folder.Clock.Now = folder.Clock.Now.AddYears(3);
        Assert.Equal(LicenseKind.TestCopy, service.Status.Kind);
        Assert.Null(service.WhyBlocked(LicensedAction.CreateOrder));
        Assert.Null(service.WhyBlocked(LicensedAction.ExportMachineFiles));
        Assert.False(File.Exists(LicenseFile));
    }

    [Fact]
    public void Trial_LastsThirtyDaysThenStopsOnlyNewWork()
    {
        Assert.Equal(30, Open().Status.DaysLeft);
        PassDays(29);
        Assert.Equal((LicenseKind.Trial, 1), (Open().Status.Kind, Open().Status.DaysLeft));
        Assert.Null(Open().WhyBlocked(LicensedAction.ExportMachineFiles));
        PassDays(1);
        Assert.Equal(LicenseKind.TrialOver, Open().Status.Kind);
        Assert.Contains("tạo đơn mới", Open().WhyBlocked(LicensedAction.CreateOrder));
        Assert.Contains("xuất file cắt", Open().WhyBlocked(LicensedAction.ExportMachineFiles));
    }

    [Fact]
    public void Trial_IsNotLongerWhenTheClockIsSetBack()
    {
        Open();
        PassDays(20);
        Assert.Equal(10, Open().Status.DaysLeft);
        PassDays(-400);
        Assert.Equal(10, Open().Status.DaysLeft);
    }

    [Fact]
    public void Enter_UnlocksAfterTheTrialAndStaysUnlocked()
    {
        Open();
        PassDays(45);
        var key = Sign("Biển Ánh Dương", Here, "0000-0001");
        Assert.Equal(LicenseKind.Licensed, Open().Enter($"  {key}\n").Kind);
        PassDays(5000);
        var status = Open().Status;
        Assert.Equal(LicenseKind.Licensed, status.Kind);
        Assert.Contains("Biển Ánh Dương", status.Text);
        Assert.Null(Open().WhyBlocked(LicensedAction.CreateOrder));
    }

    [Fact]
    public void Enter_TakesAKeyForAnyComputer() =>
        Assert.Equal(LicenseKind.Licensed, Open().Enter(Sign("Biển Ánh Dương")).Kind);

    [Fact]
    public void Enter_RefusesAnotherComputersKeyAndGivesThisCode()
    {
        var error = Assert.Throws<LicenseException>(() => Open().Enter(Sign("Biển Ánh Dương", "0000-0001")));
        Assert.Contains(Here, error.Message);
        Assert.Equal(LicenseKind.Trial, Open().Status.Kind);
    }

    /// <summary>Settings copied to a new computer: the key is kept but says it belongs elsewhere.</summary>
    [Fact]
    public void Status_SaysWhenTheKeptKeyIsForAnotherComputer()
    {
        Open().Enter(Sign("Biển Ánh Dương", Here));
        var moved = new LicenseService(folder.Root, PublicKey, folder.Clock, "1111-1111").Status;
        Assert.Equal(LicenseKind.Trial, moved.Kind);
        Assert.Contains("1111-1111", moved.Text);
    }

    [Fact]
    public void Status_IgnoresAKeyWrittenIntoTheFileByHand()
    {
        using var forger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Open().Enter(Sign("Biển Ánh Dương", Here));
        var forged = new LicenseKey { ShopName = "X", IssuedOn = new DateOnly(2027, 1, 1) }.Sign(forger);
        File.WriteAllText(LicenseFile, File.ReadAllText(LicenseFile).Replace("\"Key\":\"", $"\"Key\":\"{forged}"));
        Assert.Equal(LicenseKind.Trial, Open().Status.Kind);
    }

    [Fact]
    public void Status_FallsBackToTheFileBeforeABrokenOne()
    {
        Open();
        PassDays(12);
        Open().Enter(Sign("Biển Ánh Dương", Here));
        PassDays(1);
        Assert.Equal(LicenseKind.Licensed, Open().Status.Kind);
        File.WriteAllText(LicenseFile, "{");
        Assert.Equal(17, Open().Status.DaysLeft);
    }

    private string LicenseFile => folder.PathOf(LicenseService.FileName);

    private LicenseService Open() => new(folder.Root, PublicKey, folder.Clock, Here);

    private string Sign(string shop, params string[] computers) => new LicenseKey
    {
        ShopName = shop,
        IssuedOn = new DateOnly(2027, 1, 15),
        Seats = 2,
        Computers = computers,
    }.Sign(seller);

    private void PassDays(int days) => folder.Clock.Now = folder.Clock.Now.AddDays(days);
}
