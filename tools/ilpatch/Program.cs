using Mono.Cecil;


if (args[0] == "--rebase-behaviors")
{
    // Windows' Microsoft.Xaml.Interactivity makes behaviours and actions DependencyObjects; Uno's build
    // derives them from System.Object, which cannot go into a DependencyObjectCollection. Rebase the
    // family and point their constructors at the DependencyObject constructor.
    var rebasePath = args[1];
    var rebaseResolver = new DefaultAssemblyResolver();
    rebaseResolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(rebasePath))!);
    using var rebaseAsm = AssemblyDefinition.ReadAssembly(rebasePath, new ReaderParameters { ReadWrite = true, AssemblyResolver = rebaseResolver });
    var rebased = 0;
    foreach (var module in rebaseAsm.Modules)
    {
        var unoUI = module.AssemblyReferences.FirstOrDefault(r => r.Name == "Uno.UI")
            ?? new AssemblyNameReference("Uno.UI", new Version(255, 255, 255, 255));
        var dependencyObject = new TypeReference("Microsoft.UI.Xaml", "DependencyObject", module, unoUI);
        var objectCtor = module.TypeSystem.Object.Resolve()?.Methods.FirstOrDefault(m => m.IsConstructor && m.Parameters.Count == 0);
        foreach (var type in module.Types)
        {
            if (type.IsInterface || !type.IsClass)
            {
                continue;
            }
            var isBehaviorFamily = type.Name is "Behavior" or "Behavior`1" or "Trigger" or "Trigger`1"
                || type.Interfaces.Any(i => i.InterfaceType.Name is "IAction" or "IBehavior" or "ITrigger");
            if (!isBehaviorFamily || type.BaseType.FullName != "System.Object")
            {
                continue;
            }
            type.BaseType = dependencyObject;
            foreach (var method in type.Methods.Where(m => m.IsConstructor && !m.IsStatic))
            {
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.OpCode.Code == Mono.Cecil.Cil.Code.Call
                        && instruction.Operand is MethodReference called
                        && called.Name == ".ctor"
                        && called.DeclaringType.FullName == "System.Object")
                    {
                        instruction.Operand = new MethodReference(".ctor", module.TypeSystem.Void, dependencyObject) { HasThis = true };
                    }
                }
            }
            rebased++;
        }
    }
    rebaseAsm.Write();
    Console.WriteLine($"rebased {rebased} behaviour types onto DependencyObject in {rebasePath}");
    return 0;
}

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
