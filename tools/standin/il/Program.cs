// il <dll> <Type.Full.Name> <method regex> : one method's instructions, for my eyes only
using Mono.Cecil; using System.Text.RegularExpressions;
var a=AssemblyDefinition.ReadAssembly(args[0]); var re=new Regex(args[2]);
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts)=>ts.SelectMany(t=>new[]{t}.Concat(All(t.NestedTypes)));
foreach(var t in All(a.MainModule.Types).Where(t=>t.FullName==args[1]||t.FullName.StartsWith(args[1]+"/")))
 foreach(var m in t.Methods.Where(m=>m.HasBody&&(re.IsMatch(m.Name)||re.IsMatch(t.Name)&&m.Name=="MoveNext"))){
  Console.WriteLine($"== {t.Name}::{m.Name}({string.Join(",",m.Parameters.Select(p=>p.ParameterType.Name+" "+p.Name))})");
  foreach(var i in m.Body.Instructions){ var o=i.Operand switch{ Mono.Cecil.Cil.Instruction j=>$"->{j.Offset:x}", MethodReference r=>$"{r.DeclaringType.Name}::{r.Name}", FieldReference f=>$"{f.DeclaringType.Name}::{f.Name}", _=>i.Operand?.ToString()}; Console.WriteLine($"{i.Offset:x4} {i.OpCode.Name} {o}"); } }
