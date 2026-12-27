// Copies of the engine's libraries whose native calls are empty, so that Mono can compile what calls them.
using Mono.Cecil; using Mono.Cecil.Cil;
// Only the engine and the game: Mono has its own System, and Harmony's helpers need their native calls.
var Engine=new[]{"UnityEngine","Unity.","FMODUnity","IronCrown"};
var outDir=args[0]; var res=new DefaultAssemblyResolver(); foreach(var d in args.Skip(1)) res.AddSearchDirectory(d);
foreach(var d in args.Skip(1)) foreach(var f in Directory.GetFiles(d,"*.dll").Where(f=>Engine.Any(n=>Path.GetFileName(f).StartsWith(n)))){ var o=Path.Combine(outDir,Path.GetFileName(f)); if(File.Exists(o)) continue;
 try{ var m=ModuleDefinition.ReadModule(f,new ReaderParameters{AssemblyResolver=res}); int n=0;
  IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts)=>ts.SelectMany(t=>new[]{t}.Concat(All(t.NestedTypes)));
  foreach(var x in All(m.Types).SelectMany(t=>t.Methods).Where(x=>x.IsInternalCall||x.IsPInvokeImpl)){ x.ImplAttributes=MethodImplAttributes.IL|MethodImplAttributes.Managed; x.Attributes&=~MethodAttributes.PInvokeImpl; x.PInvokeInfo=null; x.Body=new MethodBody(x); var il=x.Body.GetILProcessor(); if(x.ReturnType.MetadataType!=MetadataType.Void){ var v=new VariableDefinition(x.ReturnType); x.Body.Variables.Add(v); x.Body.InitLocals=true; il.Emit(OpCodes.Ldloc,v); } il.Emit(OpCodes.Ret); n++; }
  if(n>0) m.Write(o); }catch(Exception e){ Console.WriteLine(Path.GetFileName(f)+": "+e.Message.Split('\n')[0]); } }
Console.WriteLine(Directory.GetFiles(outDir).Length+" libraries made");
