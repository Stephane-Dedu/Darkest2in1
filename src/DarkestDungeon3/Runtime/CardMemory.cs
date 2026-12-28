using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DarkestDungeon3.Runtime;

/// <summary>
/// How much of the graphics card's memory the game has taken, and how much Windows leaves it. Past that Windows moves pictures out of the
/// card and back, which holds frames up. Unity does not tell a finished game, so Windows is asked (DXGI, IDXGIAdapter3).
/// </summary>
internal static class CardMemory
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Answer { public ulong Room, Used, Reservable, Reserved; }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid kind, out IntPtr factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Card(IntPtr self, uint number, out IntPtr card);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Question(IntPtr self, uint node, int group, out Answer answer);

    // Where these stand among the functions of their objects (dxgi.h, dxgi1_4.h).
    private const int EnumAdapters1 = 12, QueryVideoMemoryInfo = 14;

    private static bool _looked;
    private static IntPtr _card;
    private static Question _ask;

    /// <summary>In megabytes; null when nobody can say.</summary>
    internal static (long Used, long Room)? Now
    {
        get
        {
            if (!_looked)
            {
                _looked = true;
                try { if (Application.platform == RuntimePlatform.WindowsPlayer && IntPtr.Size == 8) Find(); }
                catch (Exception e) { Plugin.Log.LogInfo("[speed] the graphics card's memory stays unknown: " + e.Message); }
            }
            return _ask != null && _ask(_card, 0, 0, out var answer) == 0 && answer.Room > 0 ? ((long)(answer.Used >> 20), (long)(answer.Room >> 20)) : null;
        }
    }

    // The card the game draws on is the one where it has taken the most.
    private static void Find()
    {
        Guid factories = new("770aae78-f26f-4dba-a829-253c83d1b387"), cards = new("645967a4-1392-4310-a798-8053ce3e93fd");
        if (CreateDXGIFactory1(ref factories, out var factory) != 0 || factory == IntPtr.Zero) return;
        var next = Method<Card>(factory, EnumAdapters1);
        ulong most = 0;
        for (uint number = 0; number < 8 && next(factory, number, out var plain) == 0; number++)
        {
            bool asks = Marshal.QueryInterface(plain, ref cards, out var card) == 0;
            Marshal.Release(plain);
            if (!asks) continue;
            var ask = Method<Question>(card, QueryVideoMemoryInfo);
            if (ask(card, 0, 0, out var answer) != 0 || _ask != null && answer.Used <= most) { Marshal.Release(card); continue; }
            if (_ask != null) Marshal.Release(_card);
            (_card, _ask, most) = (card, ask, answer.Used);
        }
        Marshal.Release(factory);
    }

    private static T Method<T>(IntPtr of, int number) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(of), number * IntPtr.Size));
}
