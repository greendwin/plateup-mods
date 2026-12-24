// Checks that every type and member a mod DLL references exists in the game's own assemblies.
// Mods compile against netstandard2.1, but the game's class library lacks some of it, for example
// string.Split(char). Such calls build and pass the unit tests, then throw in the game.
using System;
using System.IO;
using Mono.Cecil;
var bad = 0;
foreach (var dll in args[1..])
{
    var r = new DefaultAssemblyResolver();
    foreach (var d in r.GetSearchDirectories()) r.RemoveSearchDirectory(d);
    r.AddSearchDirectory(args[0]);
    using var m = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = r });
    int n = 0, miss = 0;
    void Check(string what, Func<object> f)
    {
        n++;
        string why = null;
        try { if (f() == null) why = "not found"; } catch (Exception e) { why = e.Message; }
        if (why != null) { miss++; Console.WriteLine($"  MISSING {what} ({why})"); }
    }
    foreach (var t in m.GetTypeReferences()) Check(t.FullName, () => t.Resolve());
    foreach (var x in m.GetMemberReferences())
    {
        if (x.DeclaringType is ArrayType) continue;
        Check(x.FullName, () => x is MethodReference mr ? mr.Resolve() : ((FieldReference)x).Resolve());
    }
    Console.WriteLine($"{Path.GetFileName(dll)}: {n} refs, {miss} missing");
    bad += miss;
}
return bad == 0 ? 0 : 1;
