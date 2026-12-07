using Mono.Cecil;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: ilpatch <assembly> <typeFullName>");
    return 2;
}

var path = args[0];
var target = args[1];
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { ReadWrite = true, AssemblyResolver = resolver });
var count = 0;
foreach (var module in asm.Modules)
{
    foreach (var type in module.Types)
    {
        if (type.FullName != target)
        {
            continue;
        }

        type.Attributes = (type.Attributes & ~TypeAttributes.VisibilityMask) | TypeAttributes.Public;
        foreach (var method in type.Methods)
        {
            if (method.IsAssembly || method.IsFamily || method.IsFamilyAndAssembly)
            {
                method.Attributes = (method.Attributes & ~MethodAttributes.MemberAccessMask) | MethodAttributes.Public;
            }
        }

        foreach (var field in type.Fields)
        {
            if (field.IsAssembly || field.IsFamily || field.IsFamilyAndAssembly)
            {
                field.Attributes = (field.Attributes & ~FieldAttributes.FieldAccessMask) | FieldAttributes.Public;
            }
        }

        count++;
        Console.WriteLine($"{type.FullName}: public");
    }
}

asm.Write();
asm.Dispose();
Console.WriteLine($"patched {count} type(s) in {path}");
return 0;
