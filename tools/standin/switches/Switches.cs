using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Reflection.Emit;
using HarmonyLib.Public.Patching; using MonoMod.Utils;
namespace Sim
{
    /// <summary>
    /// The mod's own HarmonyX puts its patches on here too, but .NET 8 is too new for the way it overwrites machine code. So every
    /// method that is patched has a switch at its start (patch.dll switch): off, it does what it always did; on, it calls what
    /// HarmonyX has made of it. First run with SWITCHLIST=file: it only writes down which methods those are.
    /// </summary>
    public sealed class Switches : MethodPatcher
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly string List = Environment.GetEnvironmentVariable("SWITCHLIST");
        private static readonly List<object> Kept = new();

        // What it makes goes into a small library of its own each time: the shorter way reaches into a runtime that has changed since.
        public static void Install() { Environment.SetEnvironmentVariable("MONOMOD_DMD_TYPE", "cecil"); PatchManager.ClearAllPatcherResolvers(); PatchManager.ResolvePatcher += (_, e) => e.MethodPatcher = new Switches(e.Original); }

        /// <summary>A method's name within its type, as patch.dll writes it.</summary>
        public static string Key(MethodBase m) => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")";

        /// <summary>The same for a name of what is added to the type: the library looks its own work up by it, and stumbles over brackets and commas.</summary>
        private string Plain => string.Concat(Key(Original).Select(c => char.IsLetterOrDigit(c) ? c : '_'));

        public Switches(MethodBase original) : base(original) { }

        private MethodBase Own => Original.DeclaringType.GetMethods(Any).FirstOrDefault(m => m.Name == "own_" + Plain) ?? throw new InvalidOperationException("no switch in " + Original.DeclaringType + "::" + Key(Original));

        public override DynamicMethodDefinition PrepareOriginal()
        {
            if (List == null) return new DynamicMethodDefinition(Own);
            lock (Kept) File.AppendAllText(List, Original.DeclaringType.Assembly.GetName().Name + "\t" + Original.DeclaringType.FullName + "\t" + Key(Original) + "\n");
            return null;
        }

        public override DynamicMethodDefinition CopyOriginal() => new(Own);

        public override MethodBase DetourTo(MethodBase replacement)
        {
            if (List != null) return replacement ?? Original;
            Kept.Add(replacement);
            var handle = replacement is DynamicMethod made
                ? (RuntimeMethodHandle)typeof(DynamicMethod).GetMethod("GetMethodDescriptor", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(made, null) : replacement.MethodHandle;
            Original.DeclaringType.GetField("switch_" + Plain, Any).SetValue(null, handle.GetFunctionPointer());
            return replacement;
        }
    }
}
