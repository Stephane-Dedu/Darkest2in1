using DarkestDungeon3.Core.Dd1;
var index = Fsb5Index.Load(Directory.GetFiles(args[0], "*.bank"));
foreach (var c in index.Chunks) foreach (var n in c.Names) Console.WriteLine(Path.GetFileNameWithoutExtension(c.File) + " " + n);
