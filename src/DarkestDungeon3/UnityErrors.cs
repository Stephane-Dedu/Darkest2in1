using System.Collections.Generic; // woven
using System.Linq; // woven
using UnityEngine; // woven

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
        if (count != 0 || Seen.Count < 60)
        {
            count = (Seen[kind] = count + 1);
            bool flag;
            switch (count)
            {
                case 1: Plugin.Log.LogError("[unity] " + kind); return;
                case 10:
                case 100:
                case 1000:
                    flag = true;
                    break;
                default: flag = false; break;
            }
            if (flag) Plugin.Log.LogError($"[unity] seen {count} times: {message}");
        }
    }
}
