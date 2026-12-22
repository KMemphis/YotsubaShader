#nullable enable
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using YotsubaShader.Extensions;
using YotsubaShader.IR.Intermediate;
using YotsubaShader.IR.Intermediate.FunctionBody;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions.AssignmentTargets;
using YotsubaShader.IR.Intermediate.FunctionBody.Statements;
using YotsubaShader.IR.Intermediate.Slot;
using YotsubaShader.IR.Intermediate.Slot.Types;
using YotsubaShader.IR.Intermediate.Types;
using YotsubaShader.Roslyn;
using YotsubaShader.Roslyn.Model;

using IrTexture = YotsubaShader.IR.Intermediate.Types.Texture;
using IrSampler = YotsubaShader.IR.Intermediate.Types.Sampler;
using IrAssign = YotsubaShader.IR.Intermediate.FunctionBody.Types.Assign;

namespace YotsubaShader.Compiler.CLI;

/// <summary>
/// Generador del destino <c>compute</c> de <c>yotsuba add</c>: respuestas tipadas, extensiones,
/// descriptores sin reflexión en caliente, metadatos MSL y registro por <c>[ModuleInitializer]</c>.
/// </summary>
internal static class ComputeGenerator
{
    private const string DispatchResponse = "global::YotsubaShader.Compute.DispatchResponse";
    private const string BufferResponse = "global::YotsubaShader.Compute.BufferResponse";
    private const string ComputeStageKind = "global::YotsubaShader.Compute.ComputeStageKind";
    private const string BufferAccess = "global::YotsubaShader.Compute.ComputeBufferAccess";
    private const string Runtime = "global::YotsubaShader.Compute.ComputeShaderRuntime";

    internal static void Append(
        StringBuilder builder,
        Compilation compilation,
        IReadOnlyList<CompiledCode> shaders,
        CancellationToken token)
    {
        if (shaders.Count == 0)
        {
            return;
        }

        var shaderInfos = ShaderDiscovery.Find(compilation, token)
            .ToDictionary(info => info.FullName, StringComparer.Ordinal);

        // Dos clases con el mismo nombre simple en espacios de nombres distintos no pueden compartir
        // ExampleShaderResponse/ExampleShaderExtensions: se desambigua con el nombre completo.
        var simpleNameCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (CompiledCode shader in shaders)
        {
            string simple = SimpleName(shader.CSharpFullClassName);
            simpleNameCounts[simple] = simpleNameCounts.GetValueOrDefault(simple) + 1;
        }

        var models = new List<ShaderModel>(shaders.Count);
        var usedBases = new HashSet<string>(StringComparer.Ordinal);

        foreach (CompiledCode compiled in shaders)
        {
            shaderInfos.TryGetValue(compiled.CSharpFullClassName, out ShaderInfo? info);

            string simple = SimpleName(compiled.CSharpFullClassName);
            string candidate = simpleNameCounts[simple] > 1
                ? SanitizeIdentifier(compiled.CSharpFullClassName)
                : simple;

            string baseName = candidate;
            int suffix = 2;
            while (!usedBases.Add(baseName))
            {
                baseName = candidate + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }

            models.Add(BuildModel(compiled, info, baseName));
        }

        foreach (ShaderModel model in models)
        {
            AppendResponse(builder, model);
            AppendExtensions(builder, model);
        }

        AppendRegistration(builder, models);
    }

    // ------------------------------------------------------------------ modelos

    private sealed class ShaderModel
    {
        public string FullType = string.Empty;
        public string BaseName = string.Empty;
        public string DescriptorName = string.Empty;
        public List<BufferModel> Buffers = new();
        public List<TextureModel> Textures = new();
        public List<SamplerModel> Samplers = new();
        public List<StageModel> Stages = new();
        public bool HasCompute;
        public bool HasVertexAndFragment;
        public uint LocalX = 1, LocalY = 1, LocalZ = 1;
        public string? MslSource;
        public string? MslError;
        public string? MslEntryPoint;
        public int MslSizeBufferIndex = -1;
        public string[] MslSizeNames = System.Array.Empty<string>();
        public string? CpuUnsupportedReason;
        public string? CpuInvocationStatement;
    }

    private sealed class BufferModel
    {
        public string Name = string.Empty;
        public string ElementType = string.Empty;
        public int Set;
        public int Binding;
        public int MslIndex = -1;
        public string Access = "ReadOnly";
        public List<string> Stages = new();
        public bool Accessible = true;
    }

    private sealed class TextureModel
    {
        public string Name = string.Empty;
        public string Dimension = "Texture2D";
        public int Set;
        public int Binding;
        public int MslTextureIndex = -1;
        public int MslSamplerIndex = -1;
        public bool Combined;
        public bool DirectField;
        public bool FieldAccessible = true;
        public List<string> Stages = new();
    }

    private sealed class SamplerModel
    {
        public string Name = string.Empty;
        public int Set;
        public int Binding;
        public int MslIndex = -1;
        public bool DirectField;
        public bool FieldAccessible = true;
        public List<string> Stages = new();
    }

    private sealed class StageModel
    {
        public string Kind = string.Empty;
        public string EntryPoint = string.Empty;
        public List<string> Resources = new();
    }

    private sealed class ResourceUsage
    {
        public HashSet<string> Used = new(StringComparer.Ordinal);
        public HashSet<string> Read = new(StringComparer.Ordinal);
        public HashSet<string> Written = new(StringComparer.Ordinal);
    }

    private sealed class MslInfo
    {
        public readonly Dictionary<string, int> Buffers = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Textures = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Samplers = new(StringComparer.Ordinal);
        public readonly Dictionary<int, string> SizeConstants = new();
        public string? EntryPoint;
        public int SizeBufferIndex = -1;
    }

    // ------------------------------------------------------------------ construcción

    private static ShaderModel BuildModel(CompiledCode compiled, ShaderInfo? info, string baseName)
    {
        Shader shader = compiled.Reflection.IntermediateLanguage;
        INamedTypeSymbol? type = info?.Type;
        var model = new ShaderModel
        {
            FullType = "global::" + compiled.CSharpFullClassName,
            BaseName = baseName,
            DescriptorName = SimpleName(compiled.CSharpFullClassName)
        };

        // 1) Funciones y recursos usados por etapa (recorriendo el cuerpo IR).
        var usageByFunction = new List<(Function Function, ResourceUsage Usage)>();
        var resourceNames = new HashSet<string>(
            shader.GlobalResources.Select(resource => resource.HumanName),
            StringComparer.Ordinal);

        foreach (Function function in shader.Functions)
        {
            var usage = new ResourceUsage();
            foreach (Statement statement in function.Body)
            {
                WalkStatement(statement, usage, resourceNames);
            }

            usageByFunction.Add((function, usage));

            if (function.Stage == Stage.Compute)
            {
                model.HasCompute = true;
                if (function.ExtraParams is ComputeParams parms)
                {
                    model.LocalX = Math.Max(parms.X, 1);
                    model.LocalY = Math.Max(parms.Y, 1);
                    model.LocalZ = Math.Max(parms.Z, 1);
                }
            }
        }

        model.HasVertexAndFragment =
            shader.Functions.Any(f => f.Stage == Stage.Vertex) &&
            shader.Functions.Any(f => f.Stage == Stage.Fragment);

        string[] StageNamesFor(string resourceName)
        {
            var names = new List<string>();
            foreach ((Function function, ResourceUsage usage) in usageByFunction)
            {
                if (!usage.Used.Contains(resourceName))
                {
                    continue;
                }

                string? kind = function.Stage switch
                {
                    Stage.Vertex => "Vertex",
                    Stage.Fragment => "Fragment",
                    Stage.Compute => "Compute",
                    _ => null
                };

                if (kind is not null && !names.Contains(kind))
                {
                    names.Add(kind);
                }
            }

            return names.ToArray();
        }

        MslInfo? mslInfo = null;

        // 2) MSL de la etapa Compute (sólo si existe).
        string? unsupportedComputeResourceReason = null;
        if (model.HasCompute)
        {
            try
            {
                string msl = compiled.ToMsl(Stage.Compute);
                MslInfo parsed = ParseMsl(msl);
                model.MslSource = msl;
                model.MslEntryPoint = parsed.EntryPoint;
                model.MslSizeBufferIndex = parsed.SizeBufferIndex;
                int maxSizeIndex = parsed.SizeConstants.Count == 0 ? -1 : parsed.SizeConstants.Keys.Max();
                if (maxSizeIndex >= 0)
                {
                    model.MslSizeNames = new string[maxSizeIndex + 1];
                    for (int i = 0; i < model.MslSizeNames.Length; i++)
                    {
                        model.MslSizeNames[i] = parsed.SizeConstants.GetValueOrDefault(i, string.Empty);
                    }
                }

                mslInfo = parsed;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                model.MslError = exception.Message;
            }
        }

        // 3) Buffers (sólo campos array T[] de tipo no administrado; el runtime copia arrays de C#).
        var unsupportedBuffers = new List<string>();
        foreach (Storage resource in shader.GlobalResources)
        {
            if (resource.Kind != StorageKind.StorageBuffer)
            {
                continue;
            }

            IFieldSymbol? field = FindField(type, resource.HumanName);
            string[] stages = StageNamesFor(resource.HumanName);
            ResourceUsage? computeUsage = usageByFunction
                .Where(entry => entry.Function.Stage == Stage.Compute)
                .Select(entry => entry.Usage)
                .FirstOrDefault();
            bool usedInCompute = stages.Contains("Compute");

            bool isArray =
                field is not null &&
                field.Type is IArrayTypeSymbol { Rank: 1 } arrayType &&
                arrayType.ElementType.IsUnmanagedType;

            if (!isArray || field is null)
            {
                if (usedInCompute)
                {
                    string reason =
                        $"El buffer '{resource.HumanName}' de '{compiled.CSharpFullClassName}' no es un campo array T[] de tipo no administrado " +
                        "(StructuredBuffer<T>, ImmutableArray<T> y otros recursos no-array no están soportados por el runtime en esta entrega).";
                    unsupportedComputeResourceReason ??= reason;
                    unsupportedBuffers.Add(resource.HumanName);
                }

                continue;
            }

            var elementType = (IArrayTypeSymbol)field.Type;
            ComputeBufferAccessKind access = ClassifyAccess(resource, computeUsage);
            DescriptorSlot? slot = resource.Slot as DescriptorSlot;

            model.Buffers.Add(new BufferModel
            {
                Name = resource.HumanName,
                ElementType = DisplayType(elementType.ElementType),
                Set = slot?.Set ?? 0,
                Binding = slot?.Binding ?? 0,
                MslIndex = mslInfo is not null && mslInfo.Buffers.TryGetValue(resource.HumanName, out int idx) ? idx : -1,
                Access = access switch
                {
                    ComputeBufferAccessKind.ReadOnly => "ReadOnly",
                    ComputeBufferAccessKind.WriteOnly => "WriteOnly",
                    _ => "ReadWrite"
                },
                Stages = stages.ToList(),
                Accessible = IsAccessible(field)
            });

            if (!IsAccessible(field))
            {
                unsupportedBuffers.Add(resource.HumanName);
                if (usedInCompute)
                {
                    unsupportedComputeResourceReason ??=
                        $"El campo '{field.Name}' de '{compiled.CSharpFullClassName}' no es accesible desde el código generado; decláralo public o internal.";
                }
            }
        }

        // 4) Texturas y samplers (el estado de enlace vive en el motor; el campo puede ser cualquier tipo de shader).
        foreach (Storage resource in shader.GlobalResources)
        {
            bool isTexture = resource is IrTexture || resource.Kind == StorageKind.Texture;
            bool isSampler = !isTexture && (resource is IrSampler || resource.Kind == StorageKind.Sampler);

            if (!isTexture && !isSampler)
            {
                continue;
            }

            DescriptorSlot? slot = resource.Slot as DescriptorSlot;
            string[] stages = StageNamesFor(resource.HumanName);
            IFieldSymbol? field = FindField(type, resource.HumanName);

            if (isTexture)
            {
                var irTexture = resource as IrTexture;
                bool combined = irTexture?.CombinedSampler ?? false;
                int samplerIndex = -1;
                if (combined && mslInfo is not null)
                {
                    if (!mslInfo.Samplers.TryGetValue(resource.HumanName + "Smplr", out samplerIndex))
                    {
                        foreach ((string key, int value) in mslInfo.Samplers)
                        {
                            if (key.StartsWith(resource.HumanName, StringComparison.Ordinal))
                            {
                                samplerIndex = value;
                                break;
                            }
                        }
                    }
                }

                bool direct = field is not null && IsNamedType(field.Type, "YotsubaShader.Graphics.Texture");
                model.Textures.Add(new TextureModel
                {
                    Name = resource.HumanName,
                    Dimension = MapDimension(irTexture),
                    Set = slot?.Set ?? 0,
                    Binding = slot?.Binding ?? 0,
                    MslTextureIndex = mslInfo is not null && mslInfo.Textures.TryGetValue(resource.HumanName, out int idx) ? idx : -1,
                    MslSamplerIndex = samplerIndex,
                    Combined = combined,
                    DirectField = direct,
                    FieldAccessible = field is not null && IsAccessible(field),
                    Stages = stages.ToList()
                });
            }
            else
            {
                bool direct = field is not null && IsNamedType(field.Type, "YotsubaShader.Graphics.SamplerState");
                model.Samplers.Add(new SamplerModel
                {
                    Name = resource.HumanName,
                    Set = slot?.Set ?? 0,
                    Binding = slot?.Binding ?? 0,
                    MslIndex = mslInfo is not null && mslInfo.Samplers.TryGetValue(resource.HumanName, out int idx) ? idx : -1,
                    DirectField = direct,
                    FieldAccessible = field is not null && IsAccessible(field),
                    Stages = stages.ToList()
                });
            }
        }

        // Si un buffer usado en Compute no se puede enlazar, se rechaza el dispatch con un motivo honesto
        // (el backend Metal no debe lanzar un kernel con bindings ausentes).
        if (unsupportedComputeResourceReason is not null)
        {
            model.MslSource = null;
            model.MslError = unsupportedComputeResourceReason;
        }

        // 5) Etapas y recursos que usa cada una (D18).
        foreach ((Function function, ResourceUsage usage) in usageByFunction)
        {
            string? kind = function.Stage switch
            {
                Stage.Vertex => "Vertex",
                Stage.Fragment => "Fragment",
                Stage.Compute => "Compute",
                _ => null
            };

            if (kind is null)
            {
                continue;
            }

            var resources = new List<string>();
            foreach (Storage resource in shader.GlobalResources)
            {
                if (!usage.Used.Contains(resource.HumanName))
                {
                    continue;
                }

                bool tracked =
                    (resource.Kind == StorageKind.StorageBuffer && model.Buffers.Any(b => b.Name == resource.HumanName)) ||
                    (resource is IrTexture && model.Textures.Any(t => t.Name == resource.HumanName)) ||
                    (resource is IrSampler && model.Samplers.Any(s => s.Name == resource.HumanName));

                if (tracked)
                {
                    resources.Add(resource.HumanName);
                }
            }

            model.Stages.Add(new StageModel
            {
                Kind = kind,
                EntryPoint = function.HumanName,
                Resources = resources
            });
        }

        // 6) Invocador CPU generado para el backend de referencia.
        if (model.HasCompute)
        {
            BuildCpuInvocation(model, compiled, info, shader, unsupportedComputeResourceReason, unsupportedBuffers);
        }

        return model;
    }

    private enum ComputeBufferAccessKind
    {
        ReadOnly,
        WriteOnly,
        ReadWrite
    }

    private static ComputeBufferAccessKind ClassifyAccess(Storage resource, ResourceUsage? computeUsage)
    {
        // Los atributos de solo lectura del IR (p. ej. StructuredBuffer de HLSL) mandan.
        if (resource.ReadOnly)
        {
            return ComputeBufferAccessKind.ReadOnly;
        }

        if (computeUsage is null)
        {
            return ComputeBufferAccessKind.ReadOnly;
        }

        bool read = computeUsage.Read.Contains(resource.HumanName);
        bool written = computeUsage.Written.Contains(resource.HumanName);

        return (read, written) switch
        {
            (true, true) => ComputeBufferAccessKind.ReadWrite,
            (false, true) => ComputeBufferAccessKind.WriteOnly,
            (true, false) => ComputeBufferAccessKind.ReadOnly,
            _ => ComputeBufferAccessKind.ReadOnly
        };
    }

    private static string MapDimension(IrTexture? texture)
    {
        if (texture is null)
        {
            return "Texture2D";
        }

        return texture.Dimensions switch
        {
            TextureDimensions.Cube => "Cube",
            TextureDimensions.Texture_3D => "Texture3D",
            TextureDimensions.Texture_2D => texture.Arrayed ? "Texture2DArray" : "Texture2D",
            _ => texture.Arrayed ? "Texture2DArray" : "Texture2D"
        };
    }

    // ------------------------------------------------------------------ invocador CPU

    private static void BuildCpuInvocation(
        ShaderModel model,
        CompiledCode compiled,
        ShaderInfo? info,
        Shader shader,
        string? unsupportedResourceReason,
        List<string> unsupportedBuffers)
    {
        var reasons = new List<string>();

        if (unsupportedResourceReason is not null)
        {
            reasons.Add(unsupportedResourceReason);
        }
        else if (unsupportedBuffers.Count > 0)
        {
            foreach (string name in unsupportedBuffers)
            {
                if (model.Buffers.Any(b => b.Name == name && !b.Accessible))
                {
                    reasons.Add($"El buffer '{name}' es un campo no accesible desde el código generado.");
                }
            }
        }

        if (info is null)
        {
            reasons.Add("No se encontró el símbolo Roslyn de la clase de shader.");
        }

        bool hasComputeFunction = false;
        Function computeFunction = default;
        foreach (Function candidate in shader.Functions)
        {
            if (candidate.Stage == Stage.Compute)
            {
                computeFunction = candidate;
                hasComputeFunction = true;
                break;
            }
        }

        IMethodSymbol? method = null;
        if (info is not null && hasComputeFunction)
        {
            method = info.Functions
                .Where(f => f.Stage == YotsubaShader.Language.Stage.Compute && f.Method.Name == computeFunction.HumanName)
                .Select(f => f.Method)
                .FirstOrDefault();

            if (method is null)
            {
                reasons.Add($"No se encontró el método C# '{computeFunction.HumanName}' con [ShaderStage(Stage.Compute)].");
            }
        }

        if (!hasComputeFunction)
        {
            reasons.Add("La clase no declara una etapa Compute.");
        }

        if (method is not null && hasComputeFunction)
        {
            if (!IsAccessible(method))
            {
                reasons.Add($"El método '{method.Name}' no es accesible desde el código generado (decláralo public o internal).");
            }

            if (method.IsGenericMethod || method.ReturnsByRef || method.ReturnsByRefReadonly)
            {
                reasons.Add($"El método '{method.Name}' tiene una firma no soportada por el invocador CPU.");
            }

            // Parámetros de la firma IR -> parámetros Roslyn -> built-ins de CpuInvocation.
            var arguments = new IParameterSymbol?[method.Parameters.Length];
            var argumentExpressions = new string?[method.Parameters.Length];

            if (computeFunction.Inputs.Count != method.Parameters.Length)
            {
                reasons.Add(
                    $"El método '{method.Name}' declara {method.Parameters.Length} parámetros y la etapa Compute espera {computeFunction.Inputs.Count} entradas.");
            }

            for (int i = 0; i < computeFunction.Inputs.Count; i++)
            {
                Storage input = computeFunction.Inputs[i];
                IParameterSymbol? parameter = method.Parameters.FirstOrDefault(p => p.Name == input.HumanName);
                if (parameter is null && i < method.Parameters.Length)
                {
                    parameter = method.Parameters[i];
                }

                if (parameter is null)
                {
                    reasons.Add($"El parámetro IR '{input.HumanName}' no corresponde a ningún parámetro C#.");
                    continue;
                }

                int ordinal = method.Parameters.IndexOf(parameter);
                if (ordinal < 0 || ordinal >= arguments.Length)
                {
                    reasons.Add($"El parámetro '{parameter.Name}' está fuera de la firma del método.");
                    continue;
                }

                arguments[ordinal] = parameter;
                if (input.Slot is not BuiltInSlot builtInSlot)
                {
                    reasons.Add($"El parámetro '{parameter.Name}' no tiene un built-in de compute soportado por el invocador CPU.");
                    continue;
                }

                string? expression = BuildBuiltInArgument(parameter, builtInSlot.BuiltIn, reasons);
                if (expression is not null)
                {
                    argumentExpressions[ordinal] = expression;
                }
            }

            if (reasons.Count == 0)
            {
                for (int i = 0; i < argumentExpressions.Length; i++)
                {
                    if (argumentExpressions[i] is null)
                    {
                        reasons.Add($"Al parámetro #{i} de '{method.Name}' le falta un valor built-in.");
                    }
                }
            }

            if (reasons.Count == 0)
            {
                string invocation =
                    $"{method.Name}({string.Join(", ", argumentExpressions.Select(expression => expression!))})";
                string call = method.IsStatic
                    ? $"{model.FullType}.{invocation}"
                    : $"shader.{invocation}";

                model.CpuInvocationStatement = method.ReturnsVoid
                    ? call + ";"
                    : "_ = " + call + ";";
            }
        }

        if (reasons.Count > 0)
        {
            model.CpuInvocationStatement = null;
            model.CpuUnsupportedReason = string.Join(" ", reasons.Distinct());
        }
    }

    private static string? BuildBuiltInArgument(IParameterSymbol parameter, BuiltIn builtIn, List<string> reasons)
    {
        ITypeSymbol parameterType = parameter.Type;

        if (builtIn == BuiltIn.LocalInvocationIndex)
        {
            return ConvertScalar("invocation.LocalInvocationIndex", parameterType, parameter.Name, reasons);
        }

        (string X, string Y, string Z)? source = builtIn switch
        {
            BuiltIn.GlobalInvocationId => ("invocation.GlobalInvocationIdX", "invocation.GlobalInvocationIdY", "invocation.GlobalInvocationIdZ"),
            BuiltIn.LocalInvocationId => ("invocation.LocalInvocationIdX", "invocation.LocalInvocationIdY", "invocation.LocalInvocationIdZ"),
            BuiltIn.WorkgroupId => ("invocation.WorkgroupIdX", "invocation.WorkgroupIdY", "invocation.WorkgroupIdZ"),
            BuiltIn.NumWorkgroups => ("invocation.NumWorkgroupsX", "invocation.NumWorkgroupsY", "invocation.NumWorkgroupsZ"),
            _ => null
        };

        if (source is null)
        {
            reasons.Add($"El built-in {builtIn} del parámetro '{parameter.Name}' no está soportado por el invocador CPU.");
            return null;
        }

        if (parameterType is not INamedTypeSymbol { TypeKind: TypeKind.Struct } structType)
        {
            reasons.Add($"El built-in {builtIn} del parámetro '{parameter.Name}' requiere un tipo vectorial struct, no {parameterType.ToDisplayString()}.");
            return null;
        }

        var fields = structType.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => !field.IsStatic && !field.IsConst && field.DeclaredAccessibility == Accessibility.Public)
            .Select(field => (Field: field, Order: ComponentOrder(field)))
            .OrderBy(entry => entry.Order)
            .Select(entry => entry.Field)
            .ToList();

        if (fields.Count < 3)
        {
            reasons.Add($"El tipo '{parameterType.ToDisplayString()}' del parámetro '{parameter.Name}' no tiene tres componentes públicos (X, Y, Z).");
            return null;
        }

        var initializers = new List<string>();
        string[] values = [source.Value.X, source.Value.Y, source.Value.Z];
        for (int component = 0; component < 3; component++)
        {
            IFieldSymbol field = fields[component];
            if (field.IsReadOnly)
            {
                reasons.Add($"El componente '{field.Name}' de '{parameterType.ToDisplayString()}' es readonly; no se puede construir con un inicializador de objeto.");
                return null;
            }

            string? value = ConvertScalar(values[component], field.Type, parameter.Name + "." + field.Name, reasons);
            if (value is null)
            {
                return null;
            }

            initializers.Add($"{field.Name} = {value}");
        }

        return $"new {DisplayType(parameterType)} {{ {string.Join(", ", initializers)} }}";
    }

    private static int ComponentOrder(IFieldSymbol field)
    {
        foreach (AttributeData attribute in field.GetAttributes())
        {
            if (attribute.AttributeClass?.Name == "VectorComponentAttribute" &&
                attribute.ConstructorArguments.Length == 1 &&
                attribute.ConstructorArguments[0].Value is int order)
            {
                return order;
            }
        }

        int start = field.Locations.Length > 0 ? field.Locations[0].SourceSpan.Start : 0;
        return 1000 + start;
    }

    private static string? ConvertScalar(string expression, ITypeSymbol targetType, string what, List<string> reasons)
    {
        if (targetType.SpecialType == SpecialType.System_UInt32)
        {
            return expression;
        }

        if (targetType.SpecialType == SpecialType.System_Int32)
        {
            return $"unchecked((int){expression})";
        }

        if (targetType.SpecialType == SpecialType.System_UInt64)
        {
            return $"(ulong){expression}";
        }

        if (targetType.SpecialType == SpecialType.System_Int64)
        {
            return $"unchecked((long){expression})";
        }

        reasons.Add($"El componente '{what}' tiene un tipo no soportado por el invocador CPU ({targetType.ToDisplayString()}).");
        return null;
    }

    // ------------------------------------------------------------------ MSL

    private static readonly Regex KernelRegex =
        new(@"\bkernel\s+void\s+([A-Za-z_]\w*)\s*\(", RegexOptions.CultureInvariant);

    private static readonly Regex BufferParamRegex =
        new(@"([A-Za-z_]\w*)\s*\[\[\s*buffer\s*\(\s*(\d+)\s*\)\s*\]\]", RegexOptions.CultureInvariant);

    private static readonly Regex TextureParamRegex =
        new(@"([A-Za-z_]\w*)\s*\[\[\s*texture\s*\(\s*(\d+)\s*\)\s*\]\]", RegexOptions.CultureInvariant);

    private static readonly Regex SamplerParamRegex =
        new(@"([A-Za-z_]\w*)\s*\[\[\s*sampler\s*\(\s*(\d+)\s*\)\s*\]\]", RegexOptions.CultureInvariant);

    private static readonly Regex SizeConstantRegex =
        new(@"constant\s+uint\s*&\s*([A-Za-z_]\w*?)BufferSize\s*=\s*spvBufferSizeConstants\s*\[\s*(\d+)\s*\]", RegexOptions.CultureInvariant);

    private static MslInfo ParseMsl(string msl)
    {
        var info = new MslInfo();

        Match kernel = KernelRegex.Match(msl);
        if (kernel.Success)
        {
            info.EntryPoint = kernel.Groups[1].Value;

            int open = kernel.Index + kernel.Length - 1;
            int close = FindMatchingParen(msl, open);
            if (close > open)
            {
                string parameters = msl.Substring(open + 1, close - open - 1);
                foreach (string parameter in SplitTopLevel(parameters))
                {
                    Match match = BufferParamRegex.Match(parameter);
                    if (match.Success)
                    {
                        string name = match.Groups[1].Value;
                        int index = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                        if (name == "spvBufferSizeConstants")
                        {
                            info.SizeBufferIndex = index;
                        }
                        else
                        {
                            info.Buffers[name] = index;
                        }

                        continue;
                    }

                    match = TextureParamRegex.Match(parameter);
                    if (match.Success)
                    {
                        info.Textures[match.Groups[1].Value] = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                        continue;
                    }

                    match = SamplerParamRegex.Match(parameter);
                    if (match.Success)
                    {
                        info.Samplers[match.Groups[1].Value] = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                    }
                }
            }
        }

        foreach (Match match in SizeConstantRegex.Matches(msl))
        {
            string name = match.Groups[1].Value;
            int index = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            info.SizeConstants[index] = name;
        }

        return info;
    }

    private static int FindMatchingParen(string text, int openIndex)
    {
        int depth = 0;
        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '[' && i + 1 < text.Length && text[i + 1] == '[')
            {
                int end = text.IndexOf("]]", i + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    return -1;
                }

                i = end + 1;
                continue;
            }

            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static IEnumerable<string> SplitTopLevel(string text)
    {
        var current = new StringBuilder();
        int paren = 0, angle = 0, bracket = 0;

        foreach (char c in text)
        {
            switch (c)
            {
                case '(':
                    paren++;
                    break;
                case ')':
                    paren--;
                    break;
                case '<':
                    angle++;
                    break;
                case '>':
                    angle--;
                    break;
                case '[':
                    bracket++;
                    break;
                case ']':
                    bracket--;
                    break;
            }

            if (c == ',' && paren == 0 && angle == 0 && bracket == 0)
            {
                string part = current.ToString().Trim();
                if (part.Length > 0)
                {
                    yield return part;
                }

                current.Clear();
                continue;
            }

            current.Append(c);
        }

        string last = current.ToString().Trim();
        if (last.Length > 0)
        {
            yield return last;
        }
    }

    // ------------------------------------------------------------------ recorrido IR

    private static void WalkStatement(Statement statement, ResourceUsage usage, HashSet<string> resourceNames)
    {
        switch (statement)
        {
            case Assignment assignment:
                WalkAssignment(assignment.Target, assignment.Value, usage, resourceNames);
                return;
            case IrAssign assign:
                WalkAssignment(assign.Target, assign.Value, usage, resourceNames);
                return;
            case Block block:
                foreach (Statement child in block.Statements)
                {
                    WalkStatement(child, usage, resourceNames);
                }

                return;
            default:
                WalkProperties(statement, usage, resourceNames);
                return;
        }
    }

    private static void WalkAssignment(Expression target, Expression value, ResourceUsage usage, HashSet<string> resourceNames)
    {
        WalkTarget(target, usage, resourceNames);
        WalkRead(value, usage, resourceNames);
    }

    private static void WalkTarget(Expression target, ResourceUsage usage, HashSet<string> resourceNames)
    {
        switch (target)
        {
            case StorageReference reference:
                MarkUsed(reference.Storage, usage, resourceNames, written: true);
                return;
            case StorageArrayElementReference element:
                WalkTarget(element.ArrayReference, usage, resourceNames);
                WalkRead(element.Index, usage, resourceNames);
                return;
            case StorageStructPropertyReference property:
                WalkTarget(property.Reference, usage, resourceNames);
                return;
            case SequenceExpression sequence:
                foreach (Statement statement in sequence.Prelude)
                {
                    WalkStatement(statement, usage, resourceNames);
                }

                WalkTarget(sequence.Value, usage, resourceNames);
                return;
            default:
                WalkRead(target, usage, resourceNames);
                return;
        }
    }

    private static void WalkRead(object? node, ResourceUsage usage, HashSet<string> resourceNames)
    {
        switch (node)
        {
            case null:
            case string:
            case Storage:
            case Enum:
            case Type:
                return;
            case StorageReference reference:
                MarkUsed(reference.Storage, usage, resourceNames, written: false);
                return;
            case RuntimeArrayLength length:
                // .Length no lee el contenido del buffer: cuenta como uso, no como lectura.
                var baseStorage = FindBaseStorage(length.Array);
                if (baseStorage is not null && resourceNames.Contains(baseStorage.HumanName))
                {
                    usage.Used.Add(baseStorage.HumanName);
                }

                return;
            case Assignment assignment:
                WalkAssignment(assignment.Target, assignment.Value, usage, resourceNames);
                return;
            case IrAssign assign:
                WalkAssignment(assign.Target, assign.Value, usage, resourceNames);
                return;
            case Statement statement:
                WalkProperties(statement, usage, resourceNames);
                return;
            case Expression expression:
                WalkProperties(expression, usage, resourceNames);
                return;
            case IEnumerable enumerable:
                foreach (object? item in enumerable)
                {
                    WalkRead(item, usage, resourceNames);
                }

                return;
            case IFormattable:
            case IConvertible:
                return;
            default:
                WalkProperties(node, usage, resourceNames);
                return;
        }
    }

    private static Storage? FindBaseStorage(Expression expression)
    {
        while (true)
        {
            switch (expression)
            {
                case StorageReference reference:
                    return reference.Storage;
                case StorageStructPropertyReference property:
                    expression = property.Reference;
                    continue;
                case StorageArrayElementReference element:
                    expression = element.ArrayReference;
                    continue;
                default:
                    return null;
            }
        }
    }

    private static void WalkProperties(object node, ResourceUsage usage, HashSet<string> resourceNames)
    {
        Type type = node.GetType();
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(FunctionId) || type == typeof(decimal))
        {
            return;
        }

        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length != 0 || !property.CanRead)
            {
                continue;
            }

            object? value;
            try
            {
                value = property.GetValue(node);
            }
            catch
            {
                continue;
            }

            WalkRead(value, usage, resourceNames);
        }
    }

    private static void MarkUsed(Storage storage, ResourceUsage usage, HashSet<string> resourceNames, bool written)
    {
        // Las variables locales también son StorageReference, pero no están en los recursos globales.
        if (!resourceNames.Contains(storage.HumanName))
        {
            return;
        }

        usage.Used.Add(storage.HumanName);
        if (written)
        {
            usage.Written.Add(storage.HumanName);
        }
        else
        {
            usage.Read.Add(storage.HumanName);
        }
    }

    // ------------------------------------------------------------------ generación

    private static void AppendResponse(StringBuilder builder, ShaderModel model)
    {
        string responseName = model.BaseName + "Response";
        builder.AppendLine($"public sealed class {responseName} : {DispatchResponse}");
        builder.AppendLine("{");

        var parameters = new List<string> { "global::System.Exception? error" };
        foreach (BufferModel buffer in model.Buffers)
        {
            parameters.Add($"{BufferResponse}<{buffer.ElementType}> {LowerFirst(buffer.Name)}");
        }

        builder.AppendLine($"    public {responseName}({string.Join(", ", parameters)})");
        builder.AppendLine("        : base(error)");
        builder.AppendLine("    {");
        foreach (BufferModel buffer in model.Buffers)
        {
            builder.AppendLine($"        {buffer.Name} = {LowerFirst(buffer.Name)};");
        }

        builder.AppendLine("    }");
        builder.AppendLine();

        foreach (BufferModel buffer in model.Buffers)
        {
            builder.AppendLine($"    public {BufferResponse}<{buffer.ElementType}> {buffer.Name} {{ get; }}");
        }

        if (model.Buffers.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("    protected override global::YotsubaShader.Compute.BufferResponse<T>? ResolveBuffer<T>(string name)");
            builder.AppendLine("    {");
            foreach (BufferModel buffer in model.Buffers)
            {
                string name = SymbolDisplay.FormatLiteral(buffer.Name, quote: true);
                builder.AppendLine(
                    $"        if (name == {name} && typeof(T) == typeof({buffer.ElementType}))");
                builder.AppendLine(
                    $"        {{");
                builder.AppendLine(
                    $"            return ({BufferResponse}<T>)(object){buffer.Name};");
                builder.AppendLine(
                    $"        }}");
            }

            builder.AppendLine("        return null;");
            builder.AppendLine("    }");
        }

        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static void AppendExtensions(StringBuilder builder, ShaderModel model)
    {
        string extensionsName = model.BaseName + "Extensions";
        string shader = model.FullType;

        builder.AppendLine($"public static class {extensionsName}");
        builder.AppendLine("{");

        builder.AppendLine($"    public static void LoadResourcesFromCpuToGpu(this {shader} shader)");
        builder.AppendLine("    {");
        builder.AppendLine($"        {Runtime}.LoadResourcesFromCpuToGpu(shader);");
        builder.AppendLine("    }");
        builder.AppendLine();

        foreach (BufferModel buffer in model.Buffers)
        {
            builder.AppendLine($"    public static void Upload{buffer.Name}(this {shader} shader)");
            builder.AppendLine("    {");
            builder.AppendLine($"        {Runtime}.UploadBuffer(shader, {SymbolDisplay.FormatLiteral(buffer.Name, quote: true)});");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        foreach (TextureModel texture in model.Textures)
        {
            string name = SymbolDisplay.FormatLiteral(texture.Name, quote: true);
            if (texture.Combined)
            {
                builder.AppendLine(
                    $"    public static void Set{texture.Name}(this {shader} shader, global::YotsubaShader.Graphics.Texture? texture, global::YotsubaShader.Graphics.SamplerState? sampler = null)");
                builder.AppendLine("    {");
                builder.AppendLine($"        {Runtime}.SetTexture(shader, {name}, texture, sampler);");
                builder.AppendLine("    }");
            }
            else
            {
                builder.AppendLine(
                    $"    public static void Set{texture.Name}(this {shader} shader, global::YotsubaShader.Graphics.Texture? texture)");
                builder.AppendLine("    {");
                builder.AppendLine($"        {Runtime}.SetTexture(shader, {name}, texture, null);");
                builder.AppendLine("    }");
            }

            builder.AppendLine();
        }

        foreach (SamplerModel sampler in model.Samplers)
        {
            string name = SymbolDisplay.FormatLiteral(sampler.Name, quote: true);
            builder.AppendLine(
                $"    public static void Set{sampler.Name}(this {shader} shader, global::YotsubaShader.Graphics.SamplerState? sampler)");
            builder.AppendLine("    {");
            builder.AppendLine($"        {Runtime}.SetSampler(shader, {name}, sampler);");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        if (model.HasCompute)
        {
            string response = model.BaseName + "Response";

            builder.AppendLine(
                $"    public static {response} DispatchComputeShader(this {shader} shader, uint groupsX, uint groupsY, uint groupsZ, bool materialize = true)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        return ({response}){Runtime}.Dispatch(shader, groupsX, groupsY, groupsZ, materialize);");
            builder.AppendLine("    }");
            builder.AppendLine();

            builder.AppendLine(
                $"    public static void DispatchComputeShaderAsync(this {shader} shader, uint groupsX, uint groupsY, uint groupsZ, global::System.Action<{response}> onCompleted)");
            builder.AppendLine("    {");
            builder.AppendLine("        global::System.ArgumentNullException.ThrowIfNull(onCompleted);");
            builder.AppendLine(
                $"        {Runtime}.DispatchAsync(shader, groupsX, groupsY, groupsZ, response => onCompleted(({response})response));");
            builder.AppendLine("    }");
            builder.AppendLine();

            builder.AppendLine(
                $"    public static global::System.Threading.Tasks.Task<{response}> DispatchComputeShaderAsync(this {shader} shader, uint groupsX, uint groupsY, uint groupsZ, global::System.Threading.CancellationToken ct = default)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        return AwaitResponse({Runtime}.DispatchAsync(shader, groupsX, groupsY, groupsZ, ct));");
            builder.AppendLine("    }");
            builder.AppendLine();

            builder.AppendLine(
                $"    private static async global::System.Threading.Tasks.Task<{response}> AwaitResponse(global::System.Threading.Tasks.Task<{DispatchResponse}> task)");
            builder.AppendLine("    {");
            builder.AppendLine($"        return ({response})await task.ConfigureAwait(false);");
            builder.AppendLine("    }");
            builder.AppendLine();

            builder.AppendLine(
                $"    public static {response} DispatchComputeShaderFor(this {shader} shader, uint totalThreadsX, uint totalThreadsY = 1, uint totalThreadsZ = 1)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        return ({response}){Runtime}.DispatchFor(shader, totalThreadsX, totalThreadsY, totalThreadsZ);");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        foreach (BufferModel buffer in model.Buffers)
        {
            builder.AppendLine($"    public static {buffer.ElementType}[] Get{buffer.Name}FromGPU(this {shader} shader)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        return {Runtime}.GetBufferFromGPU<{buffer.ElementType}>(shader, {SymbolDisplay.FormatLiteral(buffer.Name, quote: true)});");
            builder.AppendLine("    }");
            builder.AppendLine();

            builder.AppendLine(
                $"    public static global::YotsubaShader.Graphics.BufferHandle GetReference{buffer.Name}FromGPU(this {shader} shader)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        return {Runtime}.GetBufferReferenceFromGPU(shader, {SymbolDisplay.FormatLiteral(buffer.Name, quote: true)});");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        if (model.HasVertexAndFragment)
        {
            builder.AppendLine($"    public static void Draw(this {shader} shader, global::YotsubaShader.DrawParameters parameters)");
            builder.AppendLine("    {");
            builder.AppendLine($"        {Runtime}.Draw(shader, parameters);");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        builder.AppendLine($"    public static void ReleaseResources(this {shader} shader)");
        builder.AppendLine("    {");
        builder.AppendLine($"        {Runtime}.ReleaseResources(shader);");
        builder.AppendLine("    }");
        builder.AppendLine();

        foreach (BufferModel buffer in model.Buffers)
        {
            builder.AppendLine($"    public static void Release{buffer.Name}(this {shader} shader)");
            builder.AppendLine("    {");
            builder.AppendLine(
                $"        {Runtime}.ReleaseBuffer(shader, {SymbolDisplay.FormatLiteral(buffer.Name, quote: true)});");
            builder.AppendLine("    }");
            builder.AppendLine();
        }

        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static void AppendRegistration(StringBuilder builder, List<ShaderModel> models)
    {
        builder.AppendLine("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        builder.AppendLine("internal static class YotsubaShader_ComputeDescriptors");
        builder.AppendLine("{");
        builder.AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]");
        builder.AppendLine("    internal static void Register()");
        builder.AppendLine("    {");

        foreach (ShaderModel model in models)
        {
            builder.AppendLine($"        {Runtime}.Register(new global::YotsubaShader.Compute.ComputeShaderDescriptor(");
            builder.AppendLine($"            name: {Literal(model.DescriptorName)},");
            builder.AppendLine($"            shaderType: typeof({model.FullType}),");

            // buffers
            builder.AppendLine("            buffers: new global::YotsubaShader.Compute.ComputeBufferDescriptor[]");
            builder.AppendLine("            {");
            foreach (BufferModel buffer in model.Buffers)
            {
                string stageArray = StageArray(buffer.Stages);
                string getter = buffer.Accessible
                    ? $"static s => (({model.FullType})s).{buffer.Name}"
                    : "static _ => null";
                string setter = buffer.Accessible
                    ? $"static (s, v) => (({model.FullType})s).{buffer.Name} = ({buffer.ElementType}[]?)v"
                    : "static (_, _) => { }";
                string createResponse =
                    $"static r => new global::YotsubaShader.Compute.BufferResponse<{buffer.ElementType}>(r)";

                builder.AppendLine("                new global::YotsubaShader.Compute.ComputeBufferDescriptor(");
                builder.AppendLine($"                    {Literal(buffer.Name)},");
                builder.AppendLine($"                    typeof({buffer.ElementType}),");
                builder.AppendLine($"                    global::System.Runtime.InteropServices.Marshal.SizeOf<{buffer.ElementType}>(),");
                builder.AppendLine($"                    {BufferAccess}.{buffer.Access},");
                builder.AppendLine($"                    {buffer.Set},");
                builder.AppendLine($"                    {buffer.Binding},");
                builder.AppendLine($"                    {buffer.MslIndex},");
                builder.AppendLine($"                    {stageArray},");
                builder.AppendLine($"                    {getter},");
                builder.AppendLine($"                    {setter},");
                builder.AppendLine($"                    {createResponse}),");
            }

            builder.AppendLine("            },");

            // textures
            if (model.Textures.Count == 0)
            {
                builder.AppendLine("            textures: global::System.Array.Empty<global::YotsubaShader.Compute.ComputeTextureDescriptor>(),");
            }
            else
            {
                builder.AppendLine("            textures: new global::YotsubaShader.Compute.ComputeTextureDescriptor[]");
                builder.AppendLine("            {");
                foreach (TextureModel texture in model.Textures)
                {
                    string getter = texture.DirectField
                        ? (texture.FieldAccessible
                            ? $"static s => (({model.FullType})s).{texture.Name}"
                            : "null")
                        : "null";
                    string setter = texture.DirectField
                        ? (texture.FieldAccessible
                            ? $"static (s, v) => (({model.FullType})s).{texture.Name} = v"
                            : "null")
                        : "null";

                    builder.AppendLine("                new global::YotsubaShader.Compute.ComputeTextureDescriptor(");
                    builder.AppendLine($"                    {Literal(texture.Name)},");
                    builder.AppendLine($"                    global::YotsubaShader.Graphics.TextureDimension.{texture.Dimension},");
                    builder.AppendLine($"                    {texture.Set},");
                    builder.AppendLine($"                    {texture.Binding},");
                    builder.AppendLine($"                    {texture.MslTextureIndex},");
                    builder.AppendLine($"                    {texture.MslSamplerIndex},");
                    builder.AppendLine($"                    {(texture.Combined ? "true" : "false")},");
                    builder.AppendLine($"                    {StageArray(texture.Stages)},");
                    builder.AppendLine($"                    {getter},");
                    builder.AppendLine($"                    {setter}),");
                }

                builder.AppendLine("            },");
            }

            // samplers
            if (model.Samplers.Count == 0)
            {
                builder.AppendLine("            samplers: global::System.Array.Empty<global::YotsubaShader.Compute.ComputeSamplerDescriptor>(),");
            }
            else
            {
                builder.AppendLine("            samplers: new global::YotsubaShader.Compute.ComputeSamplerDescriptor[]");
                builder.AppendLine("            {");
                foreach (SamplerModel sampler in model.Samplers)
                {
                    string getter = sampler.DirectField
                        ? (sampler.FieldAccessible
                            ? $"static s => (({model.FullType})s).{sampler.Name}"
                            : "null")
                        : "null";
                    string setter = sampler.DirectField
                        ? (sampler.FieldAccessible
                            ? $"static (s, v) => (({model.FullType})s).{sampler.Name} = v"
                            : "null")
                        : "null";

                    builder.AppendLine("                new global::YotsubaShader.Compute.ComputeSamplerDescriptor(");
                    builder.AppendLine($"                    {Literal(sampler.Name)},");
                    builder.AppendLine($"                    {sampler.Set},");
                    builder.AppendLine($"                    {sampler.Binding},");
                    builder.AppendLine($"                    {sampler.MslIndex},");
                    builder.AppendLine($"                    {StageArray(sampler.Stages)},");
                    builder.AppendLine($"                    {getter},");
                    builder.AppendLine($"                    {setter}),");
                }

                builder.AppendLine("            },");
            }

            // stages
            if (model.Stages.Count == 0)
            {
                builder.AppendLine("            stages: global::System.Array.Empty<global::YotsubaShader.Compute.ComputeStageDescriptor>(),");
            }
            else
            {
                builder.AppendLine("            stages: new global::YotsubaShader.Compute.ComputeStageDescriptor[]");
                builder.AppendLine("            {");
                foreach (StageModel stage in model.Stages)
                {
                    string resources = stage.Resources.Count == 0
                        ? "global::System.Array.Empty<string>()"
                        : "new string[] { " + string.Join(", ", stage.Resources.Select(Literal)) + " }";
                    builder.AppendLine(
                        $"                new global::YotsubaShader.Compute.ComputeStageDescriptor({ComputeStageKind}.{stage.Kind}, {Literal(stage.EntryPoint)}, {resources}),");
                }

                builder.AppendLine("            },");
            }

            builder.AppendLine($"            localSizeX: {model.LocalX}u,");
            builder.AppendLine($"            localSizeY: {model.LocalY}u,");
            builder.AppendLine($"            localSizeZ: {model.LocalZ}u,");
            builder.AppendLine($"            mslSource: {MslLiteral(model.MslSource)},");
            builder.AppendLine($"            mslError: {(model.MslError is null ? "null" : Literal(model.MslError))},");
            builder.AppendLine($"            mslEntryPoint: {(model.MslEntryPoint is null ? "null" : Literal(model.MslEntryPoint))},");
            builder.AppendLine($"            mslSizeConstantsBufferIndex: {model.MslSizeBufferIndex},");
            builder.AppendLine(
                $"            mslSizeConstantNames: {(model.MslSizeNames.Length == 0 ? "global::System.Array.Empty<string>()" : "new string[] { " + string.Join(", ", model.MslSizeNames.Select(Literal)) + " }")},");

            // createResponse
            string responseName = model.BaseName + "Response";
            var responseArgs = new List<string> { "error" };
            for (int i = 0; i < model.Buffers.Count; i++)
            {
                responseArgs.Add(
                    $"({BufferResponse}<{model.Buffers[i].ElementType}>)buffers[{i.ToString(CultureInfo.InvariantCulture)}]");
            }

            builder.AppendLine(
                $"            createResponse: static (error, buffers) => new {responseName}({string.Join(", ", responseArgs)}),");

            // cpuInvoker
            if (model.CpuInvocationStatement is not null)
            {
                builder.AppendLine("            cpuInvoker: static (shaderObject, invocation) =>");
                builder.AppendLine("            {");
                builder.AppendLine($"                var shader = ({model.FullType})shaderObject;");
                builder.AppendLine($"                {model.CpuInvocationStatement}");
                builder.AppendLine("            },");
            }
            else
            {
                builder.AppendLine("            cpuInvoker: null,");
            }

            builder.AppendLine(
                $"            cpuUnsupportedReason: {(model.CpuUnsupportedReason is null ? "null" : Literal(model.CpuUnsupportedReason))}));");
            builder.AppendLine();
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        builder.AppendLine();
    }

    private static string StageArray(List<string> stages)
    {
        return stages.Count == 0
            ? "global::System.Array.Empty<global::YotsubaShader.Compute.ComputeStageKind>()"
            : "new[] { " + string.Join(", ", stages.Select(stage => $"{ComputeStageKind}.{stage}")) + " }";
    }

    private static string MslLiteral(string? msl)
    {
        if (msl is null)
        {
            return "null";
        }

        string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(msl));
        return $"global::System.Text.Encoding.UTF8.GetString(global::System.Convert.FromBase64String({Literal(base64)}))";
    }

    // ------------------------------------------------------------------ utilidades

    private static IFieldSymbol? FindField(INamedTypeSymbol? type, string name)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers(name))
            {
                if (member is IFieldSymbol field)
                {
                    return field;
                }
            }
        }

        return null;
    }

    private static bool IsNamedType(ITypeSymbol type, string metadataName) =>
        type.ToDisplayString() == metadataName;

    private static bool IsAccessible(ISymbol symbol) =>
        symbol.DeclaredAccessibility is
            Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    private static string DisplayType(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    private static string SimpleName(string fullName)
    {
        int dot = fullName.LastIndexOf('.');
        return dot >= 0 ? fullName[(dot + 1)..] : fullName;
    }

    private static string SanitizeIdentifier(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        }

        return builder.ToString();
    }

    private static string LowerFirst(string name)
    {
        if (name.Length == 0)
        {
            return name;
        }

        string lower = char.ToLowerInvariant(name[0]) + name[1..];
        return SyntaxFacts.GetKeywordKind(lower) != SyntaxKind.None || lower == "error" || lower == "buffers"
            ? "_" + lower
            : lower;
    }
}
