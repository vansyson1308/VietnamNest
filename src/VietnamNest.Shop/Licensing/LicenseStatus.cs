namespace VietnamNest.Shop.Licensing;

public enum LicenseKind
{
    /// <summary>Built without the seller's public key: a test copy with no limits.</summary>
    TestCopy,
    Trial,
    TrialOver,
    Licensed,
}

/// <summary>What stops when the trial is over. Opening, printing and backing up old work never does.</summary>
public enum LicensedAction
{
    CreateOrder,
    ExportMachineFiles,
}

/// <summary>Where this copy stands.</summary>
/// <param name="Text">One or two Vietnamese sentences to show as they are.</param>
/// <param name="DaysLeft">Trial days left, today included; zero outside the trial.</param>
/// <param name="Key">The key in use.</param>
public sealed record LicenseStatus(LicenseKind Kind, string Text, int DaysLeft = 0, LicenseKey? Key = null);
