using Mono.Cecil;

static void AddDependencySearchDirectories(DefaultAssemblyResolver resolver, string assemblyPath)
{
    resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(assemblyPath))!);
    // Patched WinUI/Uno assemblies reference Uno.UI* by name; those live in the NuGet cache, not
    // next to the toolkit assembly, so Cecil needs the package folders on its search path.
    var packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
    foreach (var folder in Directory.EnumerateDirectories(packages, "uno.*", SearchOption.TopDirectoryOnly))
    {
        foreach (var lib in Directory.EnumerateDirectories(folder, "net*", SearchOption.AllDirectories))
        {
            if (Directory.EnumerateFiles(lib, "Uno.UI.dll").Any())
            {
                resolver.AddSearchDirectory(lib);
            }
        }
    }
}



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

if (args[0] == "--rebase-type")
{
    // Windows' WinUI builds derive these from DependencyObject; Uno's rebuild of the same library
    // derives them from System.Object, so the XAML generator cannot place them in a
    // DependencyObjectCollection. Rebase the named types and repoint their constructors.
    var rebaseTypePath = args[1];
    var rebaseTypeResolver = new DefaultAssemblyResolver();
    AddDependencySearchDirectories(rebaseTypeResolver, rebaseTypePath);
    if (args.Length > 3)
    {
        foreach (var extra in args[3].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            rebaseTypeResolver.AddSearchDirectory(extra);
        }
    }
    using var rebaseTypeAsm = AssemblyDefinition.ReadAssembly(rebaseTypePath, new ReaderParameters { ReadWrite = true, AssemblyResolver = rebaseTypeResolver });
    var wanted = args[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var rebaseTypeCount = 0;
    foreach (var module in rebaseTypeAsm.Modules)
    {
        var unoUI = module.AssemblyReferences.FirstOrDefault(r => r.Name == "Uno.UI")
            ?? new AssemblyNameReference("Uno.UI", new Version(255, 255, 255, 255));
        var dependencyObject = new TypeReference("Microsoft.UI.Xaml", "DependencyObject", module, unoUI);
        foreach (var type in module.Types)
        {
            if (type.IsInterface || !type.IsClass || !wanted.Contains(type.FullName))
            {
                continue;
            }
            if (type.BaseType.FullName != "System.Object")
            {
                continue;
            }
            type.BaseType = dependencyObject;
            // Uno's net9.0 build lists DependencyObject in the interface table (its projection models the WinUI base
            // that way). Once it becomes the real base it must leave that table, or the runtime refuses the type
            // with "attempts to implement a class as an interface".
            for (int i = type.Interfaces.Count - 1; i >= 0; i--)
            {
                if (type.Interfaces[i].InterfaceType.FullName == "Microsoft.UI.Xaml.DependencyObject")
                {
                    type.Interfaces.RemoveAt(i);
                }
            }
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
            rebaseTypeCount++;
            Console.WriteLine($"rebased {type.FullName} onto DependencyObject");
        }
    }
    rebaseTypeAsm.Write();
    Console.WriteLine($"rebased {rebaseTypeCount} type(s) in {rebaseTypePath}");
    return 0;
}

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: ilpatch <assembly> <typeFullName>");
    return 2;
}

if (args[0] == "--find-type")
{
    // Locate which assemblies reference a given type, so a rename in Uno's API can be traced to the
    // third-party builds that were compiled against the old name.
    var searchPath = args[1];
    var wanted = args[2];
    var files = Directory.Exists(searchPath)
        ? Directory.EnumerateFiles(searchPath, "*.dll").ToArray()
        : new[] { searchPath };
    foreach (var file in files)
    {
        try
        {
            using var scanned = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = new DefaultAssemblyResolver() });
            var hits = 0;
            foreach (var module in scanned.Modules)
            {
                foreach (var reference in module.GetTypeReferences())
                {
                    if (reference.FullName == wanted)
                    {
                        hits++;
                    }
                }
            }
            if (hits > 0)
            {
                Console.WriteLine($"{Path.GetFileName(file)}\t{hits}");
            }
        }
        catch (Exception)
        {
            // Native or obfuscated assemblies are simply skipped.
        }
    }
    return 0;
}

if (args[0] == "--retarget-type")
{
    // Rename a type reference, for when Uno moved a type between namespaces and a third-party build
    // still points at the old name (e.g. Microsoft.UI.Xaml.FrameworkTemplateBuilder -> Uno.UI's).
    var typePath = args[1];
    var fromName = args[2];
    var toName = args[3];
    var typeResolver = new DefaultAssemblyResolver();
    AddDependencySearchDirectories(typeResolver, typePath);
    using var typeAsm = AssemblyDefinition.ReadAssembly(typePath, new ReaderParameters { ReadWrite = true, AssemblyResolver = typeResolver });
    var renamed = 0;
    foreach (var module in typeAsm.Modules)
    {
        foreach (var reference in module.GetTypeReferences())
        {
            if (reference.FullName == fromName)
            {
                reference.Namespace = toName[..toName.LastIndexOf('.')];
                reference.Name = toName[(toName.LastIndexOf('.') + 1)..];
                renamed++;
            }
        }
    }
    typeAsm.Write();
    Console.WriteLine($"renamed {renamed} type reference(s) {fromName} -> {toName} in {typePath}");
    return 0;
}

if (args[0] == "--retarget-call")
{
    // Uno's rebuild of a WinUI library sometimes emits a call to a property that only exists on a
    // narrower type (e.g. a Setter for Background on a Control being compiled as
    // FrameworkElement.get_BackgroundProperty). Point the call at the type that really declares it.
    var retargetPath = args[1];
    var fromParts = args[2].Split("::");
    var toParts = args[3].Split("::");
    var retargetResolver = new DefaultAssemblyResolver();
    AddDependencySearchDirectories(retargetResolver, retargetPath);
    retargetResolver.AddSearchDirectory(AppContext.BaseDirectory);
    using var retargetAsm = AssemblyDefinition.ReadAssembly(retargetPath, new ReaderParameters { ReadWrite = true, AssemblyResolver = retargetResolver });
    var retargeted = 0;
    foreach (var module in retargetAsm.Modules)
    {
        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }
                foreach (var instruction in method.Body.Instructions)
                {
                    if ((instruction.OpCode.Code == Mono.Cecil.Cil.Code.Call || instruction.OpCode.Code == Mono.Cecil.Cil.Code.Callvirt)
                        && instruction.Operand is MethodReference called
                        && called.DeclaringType.FullName == fromParts[0]
                        && called.Name == fromParts[1])
                    {
                        // Build the reference by hand: the replacement lives in the same dependency as the
                        // original (e.g. Uno.UI), so the original's scope is already the right assembly.
                        var declaringType = new TypeReference(toParts[0][..toParts[0].LastIndexOf('.')], toParts[0][(toParts[0].LastIndexOf('.') + 1)..], module, called.DeclaringType.Scope);
                        var replacement = new MethodReference(toParts[1], called.ReturnType, declaringType)
                        {
                            HasThis = called.HasThis,
                        };
                        foreach (var parameter in called.Parameters)
                        {
                            replacement.Parameters.Add(new ParameterDefinition(parameter.ParameterType));
                        }
                        instruction.Operand = replacement;
                        retargeted++;
                    }
                }
            }
        }
    }
    retargetAsm.Write();
    Console.WriteLine($"retargeted {retargeted} call(s) {args[2]} -> {args[3]} in {retargetPath}");
    return 0;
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
