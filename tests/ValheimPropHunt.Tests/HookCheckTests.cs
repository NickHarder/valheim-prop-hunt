#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Xunit;

namespace ValheimPropHunt.Tests
{
    public class HookCheckTests
    {
        private sealed class HarmonyPatchSpec
        {
            public TypeReference? DeclaringType { get; set; }
            public string? DeclaringTypeName { get; set; }
            public string? MethodName { get; set; }
            public int? MethodType { get; set; } // 0=Normal, 1=Getter, 2=Setter, 3=Constructor, 4=StaticConstructor, 5=Enumerator, 6=Async
            public TypeReference[]? ArgumentTypes { get; set; }
            public int[]? ArgumentVariations { get; set; } // 0=Normal, 1=Ref, 2=Out, 3=Pointer

            public HarmonyPatchSpec Clone() => new HarmonyPatchSpec
            {
                DeclaringType = DeclaringType,
                DeclaringTypeName = DeclaringTypeName,
                MethodName = MethodName,
                MethodType = MethodType,
                ArgumentTypes = ArgumentTypes,
                ArgumentVariations = ArgumentVariations
            };

            public void MergeFrom(HarmonyPatchSpec other)
            {
                if (other.DeclaringType != null) DeclaringType = other.DeclaringType;
                if (!string.IsNullOrEmpty(other.DeclaringTypeName)) DeclaringTypeName = other.DeclaringTypeName;
                if (!string.IsNullOrEmpty(other.MethodName)) MethodName = other.MethodName;
                if (other.MethodType.HasValue) MethodType = other.MethodType;
                if (other.ArgumentTypes != null) ArgumentTypes = other.ArgumentTypes;
                if (other.ArgumentVariations != null) ArgumentVariations = other.ArgumentVariations;
            }
        }

        private sealed class ValheimAssemblyResolver : BaseAssemblyResolver
        {
            private readonly DefaultAssemblyResolver _inner = new DefaultAssemblyResolver();
            private readonly Dictionary<string, AssemblyDefinition> _cache = new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);
            private readonly string[] _searchDirs;

            public ValheimAssemblyResolver(params string[] searchDirs)
            {
                _searchDirs = searchDirs.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                foreach (var dir in _searchDirs)
                {
                    _inner.AddSearchDirectory(dir);
                }
            }

            public override AssemblyDefinition Resolve(AssemblyNameReference name)
            {
                return Resolve(name, new ReaderParameters { AssemblyResolver = this, ReadSymbols = false });
            }

            public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
            {
                if (_cache.TryGetValue(name.Name, out var cached))
                {
                    return cached;
                }

                foreach (var dir in _searchDirs)
                {
                    var candidate = Path.Combine(dir, name.Name + ".dll");
                    if (File.Exists(candidate))
                    {
                        var rp = new ReaderParameters
                        {
                            AssemblyResolver = this,
                            ReadSymbols = false
                        };
                        var asm = AssemblyDefinition.ReadAssembly(candidate, rp);
                        _cache[name.Name] = asm;
                        return asm;
                    }
                }

                var resolved = _inner.Resolve(name, parameters);
                if (resolved != null)
                {
                    _cache[name.Name] = resolved;
                }
                return resolved!;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    foreach (var asm in _cache.Values)
                    {
                        asm.Dispose();
                    }
                    _cache.Clear();
                    _inner.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        [Fact]
        public void AllHarmonyPatches_ResolveToExactValheim10Signatures()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var resolver = new ValheimAssemblyResolver(BuildResolverSearchDirs(modPath, managedDir));
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, readerParams);

            var errors = new List<string>();
            var allTypes = CollectAllTypes(modAssembly.MainModule).ToList();

            foreach (var type in allTypes)
            {
                bool hasDynamicTargetMethod = type.Methods.Any(m =>
                    HasAttribute(m, "HarmonyLib.HarmonyTargetMethod") ||
                    HasAttribute(m, "HarmonyLib.HarmonyTargetMethods"));

                var classPatchAttrs = GetHarmonyPatchSpecs(type.CustomAttributes);
                bool classHasPatchAttr = classPatchAttrs.Count > 0;
                HarmonyPatchSpec? classMerged = MergeSpecs(classPatchAttrs);
                bool hasNestedPatchType = type.NestedTypes.Any(nt => GetHarmonyPatchSpecs(nt.CustomAttributes).Count > 0);
                int handlerMethodCount = 0;

                foreach (var method in type.Methods)
                {
                    bool hasExplicitPrefixAttr = HasAttribute(method, "HarmonyLib.HarmonyPrefix");
                    bool hasExplicitPostfixAttr = HasAttribute(method, "HarmonyLib.HarmonyPostfix");
                    bool hasExplicitFinalizerAttr = HasAttribute(method, "HarmonyLib.HarmonyFinalizer");
                    bool hasExplicitTranspilerAttr = HasAttribute(method, "HarmonyLib.HarmonyTranspiler");

                    bool isPrefix = hasExplicitPrefixAttr || (classHasPatchAttr && method.Name == "Prefix");
                    bool isPostfix = hasExplicitPostfixAttr || (classHasPatchAttr && method.Name == "Postfix");
                    bool isFinalizer = hasExplicitFinalizerAttr || (classHasPatchAttr && method.Name == "Finalizer");
                    bool isTranspiler = hasExplicitTranspilerAttr || (classHasPatchAttr && method.Name == "Transpiler");
                    bool isReversePatch = HasAttribute(method, "HarmonyLib.HarmonyReversePatch");

                    var methodPatchAttrs = GetHarmonyPatchSpecs(method.CustomAttributes);

                    if ((hasExplicitPrefixAttr || hasExplicitPostfixAttr || hasExplicitFinalizerAttr || hasExplicitTranspilerAttr || methodPatchAttrs.Count > 0) &&
                        !classHasPatchAttr)
                    {
                        errors.Add($"{type.FullName}.{method.Name}: Harmony handler/patch attribute declared on method inside type lacking class-level [HarmonyPatch] (Harmony.PatchAll would silently skip it).");
                    }

                    if (!isPrefix && !isPostfix && !isFinalizer && !isTranspiler && !isReversePatch && methodPatchAttrs.Count == 0)
                    {
                        continue;
                    }

                    if (isPrefix || isPostfix || isFinalizer || isTranspiler || isReversePatch)
                    {
                        handlerMethodCount++;
                    }

                    if (hasDynamicTargetMethod && methodPatchAttrs.Count == 0)
                    {
                        continue;
                    }

                    var effectiveSpec = classMerged?.Clone() ?? new HarmonyPatchSpec();
                    var methodMerged = MergeSpecs(methodPatchAttrs);
                    if (methodMerged != null)
                    {
                        effectiveSpec.MergeFrom(methodMerged);
                    }

                    if (effectiveSpec.DeclaringType == null && string.IsNullOrEmpty(effectiveSpec.DeclaringTypeName))
                    {
                        if (isPrefix || isPostfix || isFinalizer || isTranspiler)
                        {
                            errors.Add($"{type.FullName}.{method.Name}: Harmony handler has no target DeclaringType.");
                        }
                        continue;
                    }

                    TypeDefinition? targetType = ResolveTargetType(effectiveSpec, managedDir, resolver, errors, $"{type.FullName}.{method.Name}");
                    if (targetType == null)
                    {
                        continue;
                    }

                    // Skip resolution if class only specifies DeclaringType and this isn't a patch handler
                    if (string.IsNullOrEmpty(effectiveSpec.MethodName) &&
                        effectiveSpec.MethodType is null or 0 &&
                        !isPrefix && !isPostfix && !isFinalizer && !isTranspiler && !isReversePatch)
                    {
                        continue;
                    }

                    var targetMethod = ResolveTargetMethod(targetType, effectiveSpec, errors, $"{type.FullName}.{method.Name}");
                    if (targetMethod == null)
                    {
                        continue;
                    }

                    if (isPrefix || isPostfix || isFinalizer)
                    {
                        ValidateHandlerSignature(
                            method,
                            targetType,
                            targetMethod,
                            isPrefix,
                            isPostfix,
                            isFinalizer,
                            errors);
                    }
                    else if (isTranspiler)
                    {
                        ValidateTranspilerSignature(method, errors);
                    }
                }

                if (classHasPatchAttr && !hasNestedPatchType && handlerMethodCount == 0)
                {
                    errors.Add($"{type.FullName}: Type has class-level [HarmonyPatch] but defines zero Harmony handler methods.");
                }

                // Also validate class-level [HarmonyPatch] if it specifies a method name directly without method-level patches
                if (classHasPatchAttr && !hasDynamicTargetMethod && classMerged != null &&
                    (!string.IsNullOrEmpty(classMerged.MethodName) || (classMerged.MethodType.HasValue && (classMerged.MethodType == 3 || classMerged.MethodType == 4))))
                {
                    var targetType = ResolveTargetType(classMerged, managedDir, resolver, errors, type.FullName);
                    if (targetType != null)
                    {
                        ResolveTargetMethod(targetType, classMerged, errors, type.FullName);
                    }
                }
            }

            Assert.True(errors.Count == 0, "Harmony patch verification failed:\n" + string.Join("\n", errors));
        }

        [Fact]
        public void AllCilGameAssemblyReferences_ResolveInManagedDir()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var resolver = new ValheimAssemblyResolver(BuildResolverSearchDirs(modPath, managedDir));
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, readerParams);

            var errors = new List<string>();
            var checkedSet = new HashSet<string>(StringComparer.Ordinal);

            foreach (var type in CollectAllTypes(modAssembly.MainModule))
            {
                string typeContext = type.FullName;

                if (type.BaseType != null)
                {
                    VerifyTypeReference(type.BaseType, $"{typeContext} (BaseType)", errors, checkedSet);
                }

                foreach (var iface in type.Interfaces)
                {
                    VerifyTypeReference(iface.InterfaceType, $"{typeContext} (Interface)", errors, checkedSet);
                }

                foreach (var field in type.Fields)
                {
                    VerifyTypeReference(field.FieldType, $"{typeContext}.{field.Name} (Field)", errors, checkedSet);
                }

                foreach (var prop in type.Properties)
                {
                    VerifyTypeReference(prop.PropertyType, $"{typeContext}.{prop.Name} (Property)", errors, checkedSet);
                }

                foreach (var method in type.Methods)
                {
                    string methodContext = $"{type.FullName}.{method.Name}";
                    VerifyTypeReference(method.ReturnType, $"{methodContext} (ReturnType)", errors, checkedSet);

                    foreach (var param in method.Parameters)
                    {
                        VerifyTypeReference(param.ParameterType, $"{methodContext} (Param {param.Name})", errors, checkedSet);
                    }

                    foreach (var gp in method.GenericParameters)
                    {
                        foreach (var constraint in gp.Constraints)
                        {
                            VerifyTypeReference(constraint.ConstraintType, $"{methodContext} (GenericConstraint)", errors, checkedSet);
                        }
                    }

                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (var variable in method.Body.Variables)
                    {
                        VerifyTypeReference(variable.VariableType, $"{methodContext} (Local {variable.Index})", errors, checkedSet);
                    }

                    foreach (var eh in method.Body.ExceptionHandlers)
                    {
                        if (eh.CatchType != null)
                        {
                            VerifyTypeReference(eh.CatchType, $"{methodContext} (CatchType)", errors, checkedSet);
                        }
                    }

                    foreach (var instr in method.Body.Instructions)
                    {
                        switch (instr.Operand)
                        {
                            case TypeReference tr:
                                VerifyTypeReference(tr, $"{methodContext} IL_{instr.Offset:X4}", errors, checkedSet);
                                break;

                            case MethodReference mr:
                                VerifyMethodReference(mr, $"{methodContext} IL_{instr.Offset:X4}", errors, checkedSet);
                                break;

                            case FieldReference fr:
                                VerifyFieldReference(fr, $"{methodContext} IL_{instr.Offset:X4}", errors, checkedSet);
                                break;
                        }
                    }
                }
            }

            Assert.True(errors.Count == 0, "CIL game assembly reference audit failed:\n" + string.Join("\n", errors));
        }

        [Fact]
        public void MatchStateMachine_AllClientRpcHandlers_ValidateAuthoritativeServerSender()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var resolver = new ValheimAssemblyResolver(BuildResolverSearchDirs(modPath, managedDir));
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, readerParams);

            TypeDefinition? stateMachineType = modAssembly.MainModule.GetType("ValheimPropHunt.Match.MatchStateMachine");
            Assert.NotNull(stateMachineType);

            var clientHandlers = stateMachineType!.Methods
                .Where(m =>
                    m.Name.StartsWith("On", StringComparison.Ordinal) &&
                    m.Name.EndsWith("Client", StringComparison.Ordinal) &&
                    m.Parameters.Count == 2 &&
                    m.Parameters[0].ParameterType.FullName == "System.Int64" &&
                    string.Equals(m.Parameters[1].ParameterType.Name, "ZPackage", StringComparison.Ordinal))
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ToList();

            Assert.True(
                clientHandlers.Count >= 10,
                $"Expected at least 10 MatchStateMachine On*Client(long, ZPackage) RPC handlers, found {clientHandlers.Count}.");

            var unguarded = new List<string>();
            foreach (MethodDefinition handler in clientHandlers)
            {
                if (!CallsAuthoritativeServerGuard(handler, stateMachineType, depth: 0))
                {
                    unguarded.Add($"{stateMachineType.FullName}.{handler.Name}");
                }
            }

            Assert.True(
                unguarded.Count == 0,
                "Every MatchStateMachine On*Client(long, ZPackage) RPC handler must guard against spoofed non-server senders via IsFromAuthoritativeServer or ZRoutedRpc.GetServerPeerID. Unguarded handlers:\n" +
                string.Join("\n", unguarded));
        }

        [Fact]
        public void AllMethods_NeverCallDeprecatedZNetIsDedicated()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var resolver = new ValheimAssemblyResolver(BuildResolverSearchDirs(modPath, managedDir));
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, readerParams);

            var violations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is MethodReference mr &&
                            string.Equals(mr.DeclaringType?.Name, "ZNet", StringComparison.Ordinal) &&
                            string.Equals(mr.Name, "IsDedicated", StringComparison.Ordinal))
                        {
                            violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} -> {mr.FullName}");
                        }
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                "Valheim 1.0.12 guardrail violated: ZNet.IsDedicated() must never be called (use ZNet.instance.IsServer() or GUIManager.IsHeadless()). Violations:\n" +
                string.Join("\n", violations));
        }

        [Fact]
        public void AllMethods_NeverCallGameObjectCreatePrimitive()
        {
            var (modPath, managedDir) = LocateArtifacts();
            using var resolver = new ValheimAssemblyResolver(BuildResolverSearchDirs(modPath, managedDir));
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };
            using var modAssembly = AssemblyDefinition.ReadAssembly(modPath, readerParams);

            var violations = new List<string>();
            foreach (TypeDefinition type in CollectAllTypes(modAssembly.MainModule))
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction instr in method.Body.Instructions)
                    {
                        if (instr.Operand is MethodReference mr &&
                            string.Equals(mr.DeclaringType?.FullName, "UnityEngine.GameObject", StringComparison.Ordinal) &&
                            string.Equals(mr.Name, "CreatePrimitive", StringComparison.Ordinal))
                        {
                            violations.Add($"{type.FullName}.{method.Name} IL_{instr.Offset:X4} -> {mr.FullName}");
                        }
                    }
                }
            }

            Assert.True(
                violations.Count == 0,
                "UnityEngine.GameObject.CreatePrimitive must never be called in ValheimPropHunt.dll. Violations:\n" +
                string.Join("\n", violations));
        }

        private static bool CallsAuthoritativeServerGuard(MethodDefinition method, TypeDefinition stateMachineType, int depth)
        {
            foreach (MethodDefinition bodyMethod in CollectHandlerBodies(method, stateMachineType))
            {
                if (!bodyMethod.HasBody)
                {
                    continue;
                }

                foreach (Instruction instr in bodyMethod.Body.Instructions)
                {
                    if ((instr.OpCode != OpCodes.Call && instr.OpCode != OpCodes.Callvirt) ||
                        instr.Operand is not MethodReference mr)
                    {
                        continue;
                    }

                    if (string.Equals(mr.Name, "IsFromAuthoritativeServer", StringComparison.Ordinal))
                    {
                        return true;
                    }

                    if (string.Equals(mr.DeclaringType?.Name, "ZRoutedRpc", StringComparison.Ordinal) &&
                        string.Equals(mr.Name, "GetServerPeerID", StringComparison.Ordinal))
                    {
                        return true;
                    }

                    if (depth == 0 &&
                        string.Equals(mr.DeclaringType?.FullName, stateMachineType.FullName, StringComparison.Ordinal) &&
                        mr.Parameters.Any(p => p.ParameterType.FullName == "System.Int64"))
                    {
                        MethodDefinition? helper = stateMachineType.Methods.FirstOrDefault(m =>
                            string.Equals(m.Name, mr.Name, StringComparison.Ordinal) &&
                            m.Parameters.Count == mr.Parameters.Count);
                        if (helper != null && CallsAuthoritativeServerGuard(helper, stateMachineType, depth + 1))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static IEnumerable<MethodDefinition> CollectHandlerBodies(MethodDefinition method, TypeDefinition declaringType)
        {
            yield return method;

            var visitedStateMachines = new HashSet<string>(StringComparer.Ordinal);

            if (method.HasCustomAttributes)
            {
                foreach (CustomAttribute attr in method.CustomAttributes)
                {
                    string attrName = attr.AttributeType.FullName;
                    if (attrName != "System.Runtime.CompilerServices.IteratorStateMachineAttribute" &&
                        attrName != "System.Runtime.CompilerServices.AsyncStateMachineAttribute")
                    {
                        continue;
                    }

                    if (attr.ConstructorArguments.Count > 0 && attr.ConstructorArguments[0].Value is TypeReference tr)
                    {
                        TypeDefinition? smType = declaringType.NestedTypes.FirstOrDefault(nt =>
                            string.Equals(nt.FullName, tr.FullName, StringComparison.Ordinal) ||
                            string.Equals(nt.Name, tr.Name, StringComparison.Ordinal));
                        if (smType != null && visitedStateMachines.Add(smType.FullName))
                        {
                            MethodDefinition? moveNext = smType.Methods.FirstOrDefault(m => m.Name == "MoveNext" && m.HasBody);
                            if (moveNext != null)
                            {
                                yield return moveNext;
                            }
                        }
                    }
                }
            }

            if (method.HasBody)
            {
                foreach (Instruction instr in method.Body.Instructions)
                {
                    if (instr.OpCode == OpCodes.Newobj &&
                        instr.Operand is MethodReference ctorRef &&
                        ctorRef.DeclaringType != null)
                    {
                        TypeDefinition? smType = declaringType.NestedTypes.FirstOrDefault(nt =>
                            string.Equals(nt.FullName, ctorRef.DeclaringType.FullName, StringComparison.Ordinal));
                        if (smType != null && visitedStateMachines.Add(smType.FullName))
                        {
                            MethodDefinition? moveNext = smType.Methods.FirstOrDefault(m => m.Name == "MoveNext" && m.HasBody);
                            if (moveNext != null)
                            {
                                yield return moveNext;
                            }
                        }
                    }
                }
            }
        }

        private static (string ModPath, string ManagedDir) LocateArtifacts()
        {
            string repoRoot = FindRepoRoot();

            string? managedDir = Environment.GetEnvironmentVariable("MANAGED_DIR");
            if (string.IsNullOrWhiteSpace(managedDir) || !File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")))
            {
                string parentManaged = Path.GetFullPath(Path.Combine(repoRoot, "..", ".valheim-server", "valheim_server_Data", "Managed"));
                string localManaged = Path.GetFullPath(Path.Combine(repoRoot, ".valheim-server", "valheim_server_Data", "Managed"));

                if (File.Exists(Path.Combine(parentManaged, "assembly_valheim.dll")))
                {
                    managedDir = parentManaged;
                }
                else if (File.Exists(Path.Combine(localManaged, "assembly_valheim.dll")))
                {
                    managedDir = localManaged;
                }
            }

            Assert.True(
                !string.IsNullOrWhiteSpace(managedDir) && File.Exists(Path.Combine(managedDir, "assembly_valheim.dll")),
                $"Valheim 1.0 ManagedDir not found. Set MANAGED_DIR or populate ../.valheim-server/valheim_server_Data/Managed or ./.valheim-server/valheim_server_Data/Managed. RepoRoot={repoRoot}");

            string releaseDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Release", "net48", "ValheimPropHunt.dll");
            string debugDll = Path.Combine(repoRoot, "src", "ValheimPropHunt", "bin", "Debug", "net48", "ValheimPropHunt.dll");

            bool runningDebug = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
            string? modPath = null;

            if (runningDebug)
            {
                if (File.Exists(debugDll)) modPath = debugDll;
                else if (File.Exists(releaseDll)) modPath = releaseDll;
            }
            else
            {
                if (File.Exists(releaseDll)) modPath = releaseDll;
                else if (File.Exists(debugDll)) modPath = debugDll;
            }

            Assert.True(
                modPath != null && File.Exists(modPath),
                $"Built ValheimPropHunt.dll not found at '{releaseDll}' or '{debugDll}'. Run dotnet build first.");

            return (modPath!, managedDir!);
        }

        private static string[] BuildResolverSearchDirs(string modPath, string managedDir)
        {
            var dirs = new List<string>
            {
                managedDir,
                Path.GetDirectoryName(modPath)!,
                AppContext.BaseDirectory
            };

            var packageRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string repoRoot = FindRepoRoot();
            string assetsJsonPath = Path.Combine(repoRoot, "src", "ValheimPropHunt", "obj", "project.assets.json");
            if (File.Exists(assetsJsonPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(assetsJsonPath));
                    if (doc.RootElement.TryGetProperty("packageFolders", out JsonElement folders))
                    {
                        foreach (JsonProperty prop in folders.EnumerateObject())
                        {
                            if (!string.IsNullOrWhiteSpace(prop.Name) && Directory.Exists(prop.Name))
                            {
                                packageRoots.Add(prop.Name);
                            }
                        }
                    }

                    // Extract exact compile/runtime library directories declared in project.assets.json
                    var libraryPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (doc.RootElement.TryGetProperty("libraries", out JsonElement libraries))
                    {
                        foreach (JsonProperty libProp in libraries.EnumerateObject())
                        {
                            if (libProp.Value.TryGetProperty("path", out JsonElement pathEl) &&
                                pathEl.ValueKind == JsonValueKind.String)
                            {
                                string? relPath = pathEl.GetString();
                                if (!string.IsNullOrWhiteSpace(relPath))
                                {
                                    libraryPaths[libProp.Name] = relPath!;
                                }
                            }
                        }
                    }

                    if (doc.RootElement.TryGetProperty("targets", out JsonElement targets))
                    {
                        foreach (JsonProperty tfmProp in targets.EnumerateObject())
                        {
                            foreach (JsonProperty pkgProp in tfmProp.Value.EnumerateObject())
                            {
                                if (!libraryPaths.TryGetValue(pkgProp.Name, out string? pkgRelPath))
                                {
                                    continue;
                                }

                                foreach (string section in new[] { "compile", "runtime" })
                                {
                                    if (!pkgProp.Value.TryGetProperty(section, out JsonElement sectionEl) ||
                                        sectionEl.ValueKind != JsonValueKind.Object)
                                    {
                                        continue;
                                    }

                                    foreach (JsonProperty assetProp in sectionEl.EnumerateObject())
                                    {
                                        string assetRel = assetProp.Name.Replace('/', Path.DirectorySeparatorChar);
                                        if (!assetRel.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                                        {
                                            continue;
                                        }

                                        foreach (string root in packageRoots)
                                        {
                                            string fullAssetPath = Path.Combine(root, pkgRelPath, assetRel);
                                            string? assetDir = Path.GetDirectoryName(fullAssetPath);
                                            if (!string.IsNullOrEmpty(assetDir) && Directory.Exists(assetDir))
                                            {
                                                dirs.Add(assetDir!);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Fall back to environment/default NuGet paths below
                }
            }

            string? envNuget = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
            if (!string.IsNullOrWhiteSpace(envNuget) && Directory.Exists(envNuget))
            {
                packageRoots.Add(envNuget);
            }

            string userNuget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
            if (Directory.Exists(userNuget))
            {
                packageRoots.Add(userNuget);
            }

            foreach (string root in packageRoots)
            {
                AddPackageLibDirs(dirs, root, "harmonyx", "net45");
                AddPackageLibDirs(dirs, root, "bepinex.baselib", "net35");
                AddPackageLibDirs(dirs, root, "bepinex.core", "net35");
                AddPackageLibDirs(dirs, root, "jotunnlib", "net462");
            }

            return dirs.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static void AddPackageLibDirs(List<string> dirs, string packageRoot, string packageId, string tfm)
        {
            string pkgDir = Path.Combine(packageRoot, packageId);
            if (!Directory.Exists(pkgDir))
            {
                return;
            }

            foreach (string versionDir in Directory.GetDirectories(pkgDir))
            {
                string libDir = Path.Combine(versionDir, "lib", tfm);
                if (Directory.Exists(libDir))
                {
                    dirs.Add(libDir);
                }
            }
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ValheimPropHunt.sln")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate ValheimPropHunt.sln walking up from test directory.");
        }

        private static IEnumerable<TypeDefinition> CollectAllTypes(ModuleDefinition module)
        {
            foreach (var type in module.Types)
            {
                yield return type;
                foreach (var nested in CollectNestedTypes(type))
                {
                    yield return nested;
                }
            }
        }

        private static IEnumerable<TypeDefinition> CollectNestedTypes(TypeDefinition parent)
        {
            foreach (var nested in parent.NestedTypes)
            {
                yield return nested;
                foreach (var deeper in CollectNestedTypes(nested))
                {
                    yield return deeper;
                }
            }
        }

        private static bool HasAttribute(ICustomAttributeProvider provider, string fullName)
        {
            return provider.HasCustomAttributes &&
                   provider.CustomAttributes.Any(a => a.AttributeType.FullName == fullName);
        }

        private static List<HarmonyPatchSpec> GetHarmonyPatchSpecs(Mono.Collections.Generic.Collection<CustomAttribute> attrs)
        {
            var specs = new List<HarmonyPatchSpec>();
            foreach (var attr in attrs)
            {
                if (attr.AttributeType.FullName != "HarmonyLib.HarmonyPatch")
                {
                    continue;
                }

                var spec = new HarmonyPatchSpec();
                var ctorParams = attr.Constructor.Parameters;
                int stringCount = ctorParams.Count(p => p.ParameterType.FullName == "System.String");

                for (int i = 0; i < attr.ConstructorArguments.Count && i < ctorParams.Count; i++)
                {
                    string paramType = ctorParams[i].ParameterType.FullName;
                    string paramName = ctorParams[i].Name;
                    object val = attr.ConstructorArguments[i].Value;

                    switch (paramType)
                    {
                        case "System.Type":
                            spec.DeclaringType = val as TypeReference;
                            break;

                        case "System.String":
                            if (stringCount >= 2 && (paramName == "typeName" || i == 0))
                            {
                                spec.DeclaringTypeName = val as string;
                            }
                            else
                            {
                                spec.MethodName = val as string;
                            }
                            break;

                        case "HarmonyLib.MethodType":
                            if (val is int mt)
                            {
                                spec.MethodType = mt;
                            }
                            break;

                        case "System.Type[]":
                            if (val is CustomAttributeArgument[] typeArgs)
                            {
                                spec.ArgumentTypes = typeArgs.Select(a => (TypeReference)a.Value).ToArray();
                            }
                            break;

                        case "HarmonyLib.ArgumentType[]":
                            if (val is CustomAttributeArgument[] varArgs)
                            {
                                spec.ArgumentVariations = varArgs.Select(a => (int)a.Value).ToArray();
                            }
                            break;
                    }
                }

                foreach (var prop in attr.Properties)
                {
                    if (prop.Name.Equals("declaringType", StringComparison.OrdinalIgnoreCase) && prop.Argument.Value is TypeReference tr)
                    {
                        spec.DeclaringType = tr;
                    }
                    else if (prop.Name.Equals("methodName", StringComparison.OrdinalIgnoreCase) && prop.Argument.Value is string mn)
                    {
                        spec.MethodName = mn;
                    }
                    else if (prop.Name.Equals("methodType", StringComparison.OrdinalIgnoreCase) && prop.Argument.Value is int mt)
                    {
                        spec.MethodType = mt;
                    }
                    else if (prop.Name.Equals("argumentTypes", StringComparison.OrdinalIgnoreCase) && prop.Argument.Value is CustomAttributeArgument[] ats)
                    {
                        spec.ArgumentTypes = ats.Select(a => (TypeReference)a.Value).ToArray();
                    }
                }

                specs.Add(spec);
            }

            return specs;
        }

        private static HarmonyPatchSpec? MergeSpecs(List<HarmonyPatchSpec> specs)
        {
            if (specs.Count == 0)
            {
                return null;
            }

            var merged = new HarmonyPatchSpec();
            foreach (var s in specs)
            {
                merged.MergeFrom(s);
            }
            return merged;
        }

        private static TypeDefinition? ResolveTargetType(
            HarmonyPatchSpec spec,
            string managedDir,
            ValheimAssemblyResolver resolver,
            List<string> errors,
            string context)
        {
            if (spec.DeclaringType != null)
            {
                var unwrapped = UnwrapTypeSpec(spec.DeclaringType);
                var resolved = unwrapped.Resolve();
                if (resolved == null)
                {
                    errors.Add($"{context}: Could not resolve target type '{spec.DeclaringType.FullName}'.");
                }
                return resolved;
            }

            if (!string.IsNullOrEmpty(spec.DeclaringTypeName))
            {
                foreach (var asmName in new[] { "assembly_valheim", "assembly_utils", "assembly_guiutils" })
                {
                    var asmPath = Path.Combine(managedDir, asmName + ".dll");
                    if (!File.Exists(asmPath)) continue;
                    var asm = resolver.Resolve(new AssemblyNameReference(asmName, new Version(0, 0, 0, 0)));
                    var found = asm?.MainModule.GetType(spec.DeclaringTypeName.Replace('+', '/'));
                    if (found != null)
                    {
                        return found;
                    }
                }
                errors.Add($"{context}: Could not resolve target type by name '{spec.DeclaringTypeName}'.");
            }

            return null;
        }

        private static MethodDefinition? ResolveTargetMethod(
            TypeDefinition targetType,
            HarmonyPatchSpec spec,
            List<string> errors,
            string context)
        {
            int methodType = spec.MethodType ?? 0; // Normal
            string? searchName = methodType switch
            {
                1 => "get_" + spec.MethodName,
                2 => "set_" + spec.MethodName,
                3 => ".ctor",
                4 => ".cctor",
                _ => spec.MethodName
            };

            if (string.IsNullOrEmpty(searchName))
            {
                errors.Add($"{context}: HarmonyPatch on '{targetType.FullName}' is missing MethodName (MethodType={methodType}).");
                return null;
            }

            var candidates = FindMethodsInHierarchy(targetType, searchName);
            if (candidates.Count == 0 && methodType == 1)
            {
                var prop = targetType.Properties.FirstOrDefault(p => p.Name == spec.MethodName);
                if (prop?.GetMethod != null) candidates.Add(prop.GetMethod);
            }
            else if (candidates.Count == 0 && methodType == 2)
            {
                var prop = targetType.Properties.FirstOrDefault(p => p.Name == spec.MethodName);
                if (prop?.SetMethod != null) candidates.Add(prop.SetMethod);
            }

            if (candidates.Count == 0)
            {
                errors.Add($"{context}: Method '{targetType.FullName}.{searchName}' not found in Valheim 1.0 assemblies.");
                return null;
            }

            if (spec.ArgumentTypes != null)
            {
                var matched = candidates.Where(m => ParametersMatch(m, spec.ArgumentTypes, spec.ArgumentVariations)).ToList();
                if (matched.Count == 0)
                {
                    string sigList = string.Join(", ", spec.ArgumentTypes.Select(t => t.FullName));
                    string available = string.Join("; ", candidates.Select(c =>
                        $"({string.Join(", ", c.Parameters.Select(p => p.ParameterType.FullName))})"));
                    errors.Add($"{context}: Overload '{targetType.FullName}.{searchName}({sigList})' not found. Available: [{available}]");
                    return null;
                }
                return matched[0];
            }

            if (candidates.Count > 1)
            {
                string available = string.Join("; ", candidates.Select(c =>
                    $"({string.Join(", ", c.Parameters.Select(p => p.ParameterType.FullName))})"));
                errors.Add($"{context}: Ambiguous [HarmonyPatch] on overloaded '{targetType.FullName}.{searchName}' — must specify explicit Type[]. Available: [{available}]");
                return null;
            }

            return candidates[0];
        }

        private static List<MethodDefinition> FindMethodsInHierarchy(TypeDefinition type, string methodName)
        {
            var current = type;
            while (current != null)
            {
                var declared = current.Methods.Where(m => m.Name == methodName).ToList();
                if (declared.Count > 0)
                {
                    return declared;
                }
                current = current.BaseType?.Resolve();
            }
            return new List<MethodDefinition>();
        }

        private static bool ParametersMatch(MethodDefinition candidate, TypeReference[] argTypes, int[]? argVariations)
        {
            if (candidate.Parameters.Count != argTypes.Length)
            {
                return false;
            }

            for (int i = 0; i < argTypes.Length; i++)
            {
                var paramType = candidate.Parameters[i].ParameterType;
                string expectedName = NormalizeTypeName(argTypes[i].FullName);
                int variation = argVariations != null && i < argVariations.Length ? argVariations[i] : 0;

                if (variation == 1 || variation == 2) // Ref or Out
                {
                    if (paramType is not ByReferenceType byRef)
                    {
                        return false;
                    }
                    if (NormalizeTypeName(byRef.ElementType.FullName) != expectedName)
                    {
                        return false;
                    }
                }
                else if (variation == 3) // Pointer
                {
                    if (paramType is not PointerType ptr)
                    {
                        return false;
                    }
                    if (NormalizeTypeName(ptr.ElementType.FullName) != expectedName)
                    {
                        return false;
                    }
                }
                else
                {
                    if (NormalizeTypeName(paramType.FullName) != expectedName)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void ValidateHandlerSignature(
            MethodDefinition handler,
            TypeDefinition targetType,
            MethodDefinition targetMethod,
            bool isPrefix,
            bool isPostfix,
            bool isFinalizer,
            List<string> errors)
        {
            string context = $"{handler.DeclaringType.FullName}.{handler.Name} -> {targetType.FullName}.{targetMethod.Name}";

            if (isPrefix)
            {
                if (handler.ReturnType.FullName != "System.Void" && handler.ReturnType.FullName != "System.Boolean")
                {
                    errors.Add($"{context}: Prefix return type must be void or bool, found '{handler.ReturnType.FullName}'.");
                }
            }
            else if (isFinalizer)
            {
                if (handler.ReturnType.FullName != "System.Void" && handler.ReturnType.FullName != "System.Exception")
                {
                    errors.Add($"{context}: Finalizer return type must be void or Exception, found '{handler.ReturnType.FullName}'.");
                }
            }
            else if (isPostfix)
            {
                if (handler.ReturnType.FullName != "System.Void")
                {
                    if (targetMethod.ReturnType.FullName == "System.Void")
                    {
                        errors.Add($"{context}: Postfix returns '{handler.ReturnType.FullName}' but target returns void.");
                    }
                    else if (!IsTypeCompatible(targetMethod.ReturnType, handler.ReturnType))
                    {
                        errors.Add($"{context}: Postfix passthrough return type '{handler.ReturnType.FullName}' does not match target '{targetMethod.ReturnType.FullName}'.");
                    }
                }
            }

            foreach (var p in handler.Parameters)
            {
                TypeReference pType = UnwrapByRef(p.ParameterType);

                switch (p.Name)
                {
                    case "__instance":
                        if (targetMethod.IsStatic)
                        {
                            errors.Add($"{context}: '__instance' cannot be used on static target method.");
                        }
                        else if (!IsInstanceTypeCompatible(targetType, pType))
                        {
                            errors.Add($"{context}: '__instance' type '{pType.FullName}' is incompatible with '{targetType.FullName}'.");
                        }
                        break;

                    case "__result":
                        if (targetMethod.ReturnType.FullName == "System.Void")
                        {
                            errors.Add($"{context}: '__result' cannot be used on void target method.");
                        }
                        else if (!IsTypeCompatible(targetMethod.ReturnType, pType))
                        {
                            errors.Add($"{context}: '__result' type '{pType.FullName}' is incompatible with target return type '{targetMethod.ReturnType.FullName}'.");
                        }
                        break;

                    case "__state":
                        // Any user-defined state type is valid
                        break;

                    case "__exception":
                        if (!isFinalizer)
                        {
                            errors.Add($"{context}: '__exception' is only valid on [HarmonyFinalizer].");
                        }
                        else if (pType.FullName != "System.Exception" && pType.FullName != "System.Object")
                        {
                            errors.Add($"{context}: '__exception' must be System.Exception, found '{pType.FullName}'.");
                        }
                        break;

                    case "__originalMethod":
                        if (pType.FullName != "System.Reflection.MethodBase" && pType.FullName != "System.Object")
                        {
                            errors.Add($"{context}: '__originalMethod' must be MethodBase, found '{pType.FullName}'.");
                        }
                        break;

                    case "__args":
                        if (pType.FullName != "System.Object[]")
                        {
                            errors.Add($"{context}: '__args' must be object[], found '{pType.FullName}'.");
                        }
                        break;

                    case "__runOriginal":
                        if (pType.FullName != "System.Boolean")
                        {
                            errors.Add($"{context}: '__runOriginal' must be bool, found '{pType.FullName}'.");
                        }
                        break;

                    default:
                        if (p.Name.StartsWith("___", StringComparison.Ordinal))
                        {
                            string fieldName = p.Name.Substring(3);
                            var field = FindFieldInHierarchy(targetType, fieldName);
                            if (field == null)
                            {
                                errors.Add($"{context}: Harmony field injection '{p.Name}' could not find field '{fieldName}' on '{targetType.FullName}'.");
                            }
                            else if (!IsTypeCompatible(field.FieldType, pType))
                            {
                                errors.Add($"{context}: Harmony field injection '{p.Name}' type '{pType.FullName}' does not match '{field.FieldType.FullName}'.");
                            }
                        }
                        else
                        {
                            var targetParam = ResolveHarmonyMappedParameter(p, targetMethod);
                            if (targetParam == null)
                            {
                                string validNames = string.Join(", ", targetMethod.Parameters.Select(tp => $"{tp.ParameterType.Name} {tp.Name}"));
                                errors.Add($"{context}: Parameter '{p.Name}' does not exist on target method. Target params: [{validNames}]");
                            }
                            else
                            {
                                var targetParamType = UnwrapByRef(targetParam.ParameterType);
                                if (!IsTypeCompatible(targetParamType, pType))
                                {
                                    errors.Add($"{context}: Parameter '{p.Name}' type '{pType.FullName}' is incompatible with target parameter type '{targetParamType.FullName}'.");
                                }
                            }
                        }
                        break;
                }
            }
        }

        private static ParameterDefinition? ResolveHarmonyMappedParameter(ParameterDefinition handlerParam, MethodDefinition targetMethod)
        {
            if (handlerParam.HasCustomAttributes)
            {
                var argAttr = handlerParam.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == "HarmonyLib.HarmonyArgument");
                if (argAttr != null && argAttr.ConstructorArguments.Count > 0)
                {
                    var first = argAttr.ConstructorArguments[0].Value;
                    if (first is string mappedName)
                    {
                        return targetMethod.Parameters.FirstOrDefault(tp => tp.Name == mappedName);
                    }
                    if (first is int idx && idx >= 0 && idx < targetMethod.Parameters.Count)
                    {
                        return targetMethod.Parameters[idx];
                    }
                }
            }

            return targetMethod.Parameters.FirstOrDefault(tp => tp.Name == handlerParam.Name);
        }

        private static void ValidateTranspilerSignature(MethodDefinition handler, List<string> errors)
        {
            string context = $"{handler.DeclaringType.FullName}.{handler.Name}";
            if (!handler.ReturnType.FullName.StartsWith("System.Collections.Generic.IEnumerable`1", StringComparison.Ordinal))
            {
                errors.Add($"{context}: Transpiler must return IEnumerable<CodeInstruction>, found '{handler.ReturnType.FullName}'.");
            }
        }

        private static FieldDefinition? FindFieldInHierarchy(TypeDefinition type, string fieldName)
        {
            var current = type;
            while (current != null)
            {
                var found = current.Fields.FirstOrDefault(f => f.Name == fieldName);
                if (found != null)
                {
                    return found;
                }
                current = current.BaseType?.Resolve();
            }
            return null;
        }

        private static bool IsInstanceTypeCompatible(TypeDefinition targetType, TypeReference handlerInstanceType)
        {
            string hName = NormalizeTypeName(handlerInstanceType.FullName);
            if (hName == "System.Object")
            {
                return true;
            }

            var current = targetType;
            while (current != null)
            {
                if (NormalizeTypeName(current.FullName) == hName)
                {
                    return true;
                }
                current = current.BaseType?.Resolve();
            }
            return false;
        }

        private static bool IsTypeCompatible(TypeReference expected, TypeReference actual)
        {
            string expName = NormalizeTypeName(expected.FullName);
            string actName = NormalizeTypeName(actual.FullName);

            if (expName == actName || actName == "System.Object" || expName == "System.Object")
            {
                return true;
            }

            if (expected.IsGenericParameter || actual.IsGenericParameter)
            {
                return true;
            }

            var expDef = UnwrapTypeSpec(expected).Resolve();
            if (expDef != null)
            {
                var current = expDef;
                while (current != null)
                {
                    if (NormalizeTypeName(current.FullName) == actName)
                    {
                        return true;
                    }
                    if (current.Interfaces.Any(i => NormalizeTypeName(i.InterfaceType.FullName) == actName))
                    {
                        return true;
                    }
                    current = current.BaseType?.Resolve();
                }
            }

            return false;
        }

        private static TypeReference UnwrapByRef(TypeReference tr)
        {
            return tr is ByReferenceType byRef ? byRef.ElementType : tr;
        }

        private static TypeReference UnwrapTypeSpec(TypeReference tr)
        {
            while (tr is TypeSpecification spec)
            {
                tr = spec.ElementType;
            }
            return tr;
        }

        private static string NormalizeTypeName(string fullName)
        {
            return fullName.Replace('+', '/');
        }

        private static bool IsGameAssemblyScope(IMetadataScope? scope)
        {
            if (scope == null || string.IsNullOrEmpty(scope.Name))
            {
                return false;
            }

            string name = scope.Name;
            return name.StartsWith("assembly_", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("SoftReferenceableAssets", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Splatform", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Unity.TextMeshPro", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("UnityEngine.", StringComparison.OrdinalIgnoreCase);
        }

        private static void VerifyTypeReference(
            TypeReference tr,
            string context,
            List<string> errors,
            HashSet<string> checkedSet)
        {
            if (tr == null || tr.IsGenericParameter)
            {
                return;
            }

            if (tr is GenericInstanceType git)
            {
                foreach (var ga in git.GenericArguments)
                {
                    VerifyTypeReference(ga, context, errors, checkedSet);
                }
            }

            var elem = UnwrapTypeSpec(tr);
            if (elem.IsGenericParameter || !IsGameAssemblyScope(elem.Scope))
            {
                return;
            }

            string key = $"T:{elem.Scope.Name}:{elem.FullName}";
            if (!checkedSet.Add(key))
            {
                return;
            }

            if (elem.Resolve() == null)
            {
                errors.Add($"Unresolved TypeReference '{elem.FullName}' (scope {elem.Scope.Name}) at {context}");
            }
        }

        private static void VerifyMethodReference(
            MethodReference mr,
            string context,
            List<string> errors,
            HashSet<string> checkedSet)
        {
            VerifyTypeReference(mr.DeclaringType, context, errors, checkedSet);
            VerifyTypeReference(mr.ReturnType, context, errors, checkedSet);
            foreach (var p in mr.Parameters)
            {
                VerifyTypeReference(p.ParameterType, context, errors, checkedSet);
            }

            if (mr is GenericInstanceMethod gim)
            {
                foreach (var ga in gim.GenericArguments)
                {
                    VerifyTypeReference(ga, context, errors, checkedSet);
                }
                mr = gim.ElementMethod;
            }

            if (mr.DeclaringType is ArrayType)
            {
                // Multi-dimensional array constructors/getters are CLR runtime intrinsics, not metadata methods.
                return;
            }

            var declElem = UnwrapTypeSpec(mr.DeclaringType);
            if (!IsGameAssemblyScope(declElem.Scope))
            {
                return;
            }

            string key = $"M:{declElem.Scope.Name}:{mr.FullName}";
            if (!checkedSet.Add(key))
            {
                return;
            }

            if (mr.Resolve() == null)
            {
                errors.Add($"Unresolved MethodReference '{mr.FullName}' at {context}");
            }
        }

        private static void VerifyFieldReference(
            FieldReference fr,
            string context,
            List<string> errors,
            HashSet<string> checkedSet)
        {
            VerifyTypeReference(fr.DeclaringType, context, errors, checkedSet);
            VerifyTypeReference(fr.FieldType, context, errors, checkedSet);

            var declElem = UnwrapTypeSpec(fr.DeclaringType);
            if (!IsGameAssemblyScope(declElem.Scope))
            {
                return;
            }

            string key = $"F:{declElem.Scope.Name}:{fr.FullName}";
            if (!checkedSet.Add(key))
            {
                return;
            }

            if (fr.Resolve() == null)
            {
                errors.Add($"Unresolved FieldReference '{fr.FullName}' at {context}");
            }
        }
    }
}
