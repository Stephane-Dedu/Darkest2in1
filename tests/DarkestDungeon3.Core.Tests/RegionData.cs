using System;
using System.IO;
using System.Runtime.CompilerServices;
using DarkestDungeon3.Core.Expedition;

namespace DarkestDungeon3.Core.Tests;

/// <summary>The regions and their bosses are read once when the game starts; every test sees them, whichever runs first.</summary>
internal static class RegionData
{
    [ModuleInitializer]
    internal static void Read() => ZoneEncounters.Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "zones.json")));
}
