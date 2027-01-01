using System.Security.Cryptography;
using System.Text.Json;
using VietnamNest.Shop.Storage;

namespace VietnamNest.Shop.Workflows;

/// <summary>Keeps the last few results by what they were made from. Safe to use from several threads.</summary>
internal sealed class RecentResults<T>(int most) where T : class
{
    private readonly object gate = new();
    private readonly LinkedList<(string Key, T Value)> recent = new();

    public T Get(string key, Func<T> make)
    {
        if (Find(key) is { } known)
            return known;
        var made = make();
        Keep(key, made);
        return made;
    }

    private T? Find(string key)
    {
        lock (gate)
        {
            for (var node = recent.First; node is not null; node = node.Next)
            {
                if (node.Value.Key != key)
                    continue;
                recent.Remove(node);
                recent.AddFirst(node);
                return node.Value.Value;
            }
            return null;
        }
    }

    private void Keep(string key, T value)
    {
        lock (gate)
        {
            recent.AddFirst((key, value));
            while (recent.Count > most)
                recent.RemoveLast();
        }
    }
}

/// <summary>Short names for content: equal content has equal names, whichever objects hold it.</summary>
internal static class ContentKey
{
    public static string Of(params object[] contents) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(contents, ShopJson.Options)));
}
