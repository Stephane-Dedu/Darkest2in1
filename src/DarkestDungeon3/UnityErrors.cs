using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DarkestDungeon3;

internal static class UnityErrors
{
    private const int MostKinds = 60;
    private static readonly Dictionary<string, int> Seen = new();

    public static void Watch()
    {
        Application.logMessageReceived -= OnMessage;
        Application.logMessageReceived += OnMessage;
    }

    private static void OnMessage(string message, string stack, LogType type)
    {
        if (type != LogType.Exception) return;
        string where = string.Join(" < ", (stack ?? "").Split('\n').Select(line => line.Trim())
            .Where(line => line.Length > 0).Take(8));
        string kind = message + " | " + where;
        Seen.TryGetValue(kind, out var count);
        if (count == 0 && Seen.Count >= MostKinds) return;
        Seen[kind] = ++count;
        if (count == 1) Plugin.Log.LogError("[unity] " + kind);
        else if (count is 10 or 100 or 1000) Plugin.Log.LogError($"[unity] seen {count} times: {message}");
    }
}
