using System; using System.Linq; using System.Reflection; using System.Collections.Generic; using HarmonyLib; using MonoMod.Utils;
static class Probe {
  // each method the original calls, alone in a small method: which one can't be compiled?
  public static void Run(MethodBase original) {
    try { original.MethodHandle.GetFunctionPointer(); Console.WriteLine("  the original compiles: " + original.Name); } catch (Exception e) { Console.WriteLine("  the original itself fails: " + original.Name + " " + e.GetType().Name + " " + e.Message.Split((char)10)[0]); }
    var seen = new HashSet<string>(); int n = 0;
    using (var d = new DynamicMethodDefinition(original))
      foreach (var i in d.Definition.Body.Instructions.ToArray()) {
        if (!(i.Operand is Mono.Cecil.MethodReference r) || !seen.Add(r.FullName)) continue; n++;
        try { var real = r.ResolveReflection(); var dm = new System.Reflection.Emit.DynamicMethod("p", typeof(void), Type.EmptyTypes, typeof(Probe).Module, true); var il = dm.GetILGenerator();
          if (real is ConstructorInfo c) il.Emit(System.Reflection.Emit.OpCodes.Ldftn, c); else il.Emit(System.Reflection.Emit.OpCodes.Ldftn, (MethodInfo)real); il.Emit(System.Reflection.Emit.OpCodes.Pop); il.Emit(System.Reflection.Emit.OpCodes.Ret);
          ((Action)dm.CreateDelegate(typeof(Action)))(); }
        catch (Exception e) { while (e.InnerException != null) e = e.InnerException; Console.WriteLine("  can't: " + r.FullName + "  " + e.GetType().Name + " " + e.Message.Split((char)10)[0]); }
      }
    Console.WriteLine("  probed " + n + " calls of " + original.Name);
  }
}
