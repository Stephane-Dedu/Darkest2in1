// dec <dll> <Type.Full.Name> [member...] : reads one type of a game library, for my eyes only
using ICSharpCode.Decompiler; using ICSharpCode.Decompiler.CSharp; using ICSharpCode.Decompiler.TypeSystem; using ICSharpCode.Decompiler.Metadata;
var r=new UniversalAssemblyResolver(args[0],false,"net472"); r.AddSearchDirectory("/home/user/refs/managed"); var d=new CSharpDecompiler(args[0],r,new DecompilerSettings(LanguageVersion.CSharp9_0){ThrowOnAssemblyResolveErrors=false});
var t=d.TypeSystem.MainModule.TypeDefinitions.FirstOrDefault(x=>x.ReflectionName==args[1]||x.Name==args[1]); if(t==null){Console.WriteLine("no such type"); return;}
if(args.Length==2){ Console.WriteLine(d.DecompileTypeAsString(t.FullTypeName)); return; }
foreach(var m in t.Members.Concat(t.NestedTypes.SelectMany(n=>n.Members)).Where(m=>args.Skip(2).Any(a=>m.Name==a||a.EndsWith("*")&&m.Name.StartsWith(a.TrimEnd('*'))))) Console.WriteLine(d.DecompileAsString(m.MetadataToken).Split('\n').Where(l=>!l.StartsWith("using ")).Aggregate("",(a,b)=>a+b+"\n").Trim());
