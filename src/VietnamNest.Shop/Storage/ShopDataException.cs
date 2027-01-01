namespace VietnamNest.Shop.Storage;

public enum DataFault
{
    /// <summary>The file is broken. It is left where it is.</summary>
    Damaged,

    /// <summary>A newer version of the app wrote it. Saving over it would lose what this one cannot read.</summary>
    Newer,

    /// <summary>It is not there.</summary>
    Missing,

    /// <summary>Another window changed it first.</summary>
    Conflict,

    /// <summary>The disk or Windows refused.</summary>
    Blocked,
}

/// <summary>Shop data could not be read or saved. The message is Vietnamese and says what to do next.</summary>
public sealed class ShopDataException(DataFault fault, string message, string? path = null, Exception? cause = null)
    : Exception(message, cause)
{
    public DataFault Fault { get; } = fault;
    public string? FilePath { get; } = path;
}

/// <summary>A file that could not be used, told without stopping the rest of the work.</summary>
public sealed record DataProblem(DataFault Fault, string FilePath, string Text);
