using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace VietnamNest.Shop.Licensing;

/// <summary>
/// The short code of one computer, "7K2M-9QXA", which a shop reads to the seller. It is a one-way
/// digest of the number Windows gives itself when installed, so it says nothing about the computer and
/// changes only when Windows is installed again.
/// </summary>
public static class ComputerCode
{
    internal const int Length = 5;
    private const int GroupLength = 4;

    public static string Current() => Of(WindowsNumber() ?? Environment.MachineName);

    internal static string Of(string number) =>
        Write(SHA256.HashData(Encoding.UTF8.GetBytes("VietnamNest|" + number.Trim().ToLowerInvariant())).AsSpan(0, Length));

    /// <summary>A code as typed, written the one right way; null when it is not a whole code.</summary>
    public static string? Normalize(string typed) => Read(typed) is { } bytes ? Write(bytes) : null;

    internal static string Write(ReadOnlySpan<byte> bytes) => CodeText.Write(bytes, GroupLength);

    /// <summary>Null unless the text is a whole code, in any case and with or without its dash.</summary>
    internal static byte[]? Read(string code) => CodeText.Read(code) is { Length: Length } bytes ? bytes : null;

    private static string? WindowsNumber()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            return key?.GetValue("MachineGuid") as string;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or System.Security.SecurityException)
        {
            return null;
        }
    }
}
