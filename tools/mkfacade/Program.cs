// mkfacade: writes a type-forwarding facade assembly (e.g. Uno.dll) over a set of Uno assemblies.
//
// Responsible for: emitting ExportedType forwarders so packages built against the old "Uno" facade
//                  bind to the real types in Uno.UI/Uno.WinRT instead of failing with CS0012.
// Not responsible for: compiling or shipping those assemblies.
// Update when: Uno ships its own facade again, at which point this tool is deleted.

using Mono.Cecil;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: mkfacade <output.dll> <source.dll> [source.dll ...]");
    return 2;
}

var output = args[0];
var sources = args[1..];

using var assembly = AssemblyDefinition.CreateAssembly(
    new AssemblyNameDefinition(Path.GetFileNameWithoutExtension(output), new Version(255, 255, 255, 255)),
    Path.GetFileName(output),
    ModuleKind.Dll);

var module = assembly.MainModule;
var seen = new HashSet<string>(StringComparer.Ordinal);
var count = 0;

foreach (var path in sources)
{
    using var source = AssemblyDefinition.ReadAssembly(path);
    var scope = new AssemblyNameReference(source.Name.Name, source.Name.Version)
    {
        PublicKeyToken = source.Name.PublicKeyToken,
        Culture = source.Name.Culture,
    };
    module.AssemblyReferences.Add(scope);

    foreach (var type in source.MainModule.Types)
    {
        if (type.Name == "<Module>" || !IsPublic(type))
        {
            continue;
        }
        if (!seen.Add(type.FullName))
        {
            continue;
        }
        var forwarder = new ExportedType(type.Namespace, type.Name, module, scope)
        {
            Attributes = TypeAttributes.Forwarder | TypeAttributes.Public | (type.IsNested ? TypeAttributes.NestedPublic : 0),
        };
        module.ExportedTypes.Add(forwarder);
        count++;
    }
}

assembly.Write(output);
Console.WriteLine($"forwarded {count} types from {sources.Length} assemblies to {output}");
return 0;

static bool IsPublic(TypeDefinition type) => (type.Attributes & TypeAttributes.VisibilityMask) is
    TypeAttributes.Public;
