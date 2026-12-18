using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using YotsubaShader.IR.Intermediate;
using YotsubaShader.IR.Intermediate.FunctionBody;
using YotsubaShader.IR.Intermediate.FunctionBody.Expressions.Literals;
using YotsubaShader.IR.Intermediate.Types;

namespace YotsubaShader.Extensions.Unity;

public static class Unity
{

    #region 
    public static byte[] ToUnity(this CompiledCode compiledCode, UnityShader options)
    {
        if (options == UnityShader.ShaderLab)
        {
            return ToShaderLab(compiledCode);
        }else if (options == UnityShader.Compute)
        {
            return ToCompute(compiledCode);
        }
        else
        {
            return ToShaderLab(compiledCode);
        }
    }
    
    private static byte[] ToCompute(CompiledCode compiledCode)
    {
        var computeFunction = compiledCode.Reflection.IntermediateLanguage.Functions
            .FirstOrDefault(x => x.Stage == Stage.Compute);

        if (computeFunction == default)
        { 
            throw new NotSupportedException("The shader has no compute stage.");
        }
        string computeHlsl = StripRegisters(compiledCode.ToHlsl(Stage.Compute));
        
        var code = new StringBuilder();
        code.AppendLine($"#pragma kernel {computeFunction.HumanName}");
        code.AppendLine("#pragma target 5.0");
        code.Append(computeHlsl);
            
        return Encoding.UTF8.GetBytes(code.ToString());
    }

    private static byte[] ToShaderLab(CompiledCode compiledCode)
    {
        Function vertexFunction = compiledCode.Reflection.IntermediateLanguage.Functions
            .FirstOrDefault(x => x.Stage == Stage.Vertex);

        if (vertexFunction == default)
        {
            throw new NotSupportedException("The shader has no vertex stage.");
        }

        Function fragmentFunction = compiledCode.Reflection.IntermediateLanguage.Functions
            .FirstOrDefault(x => x.Stage == Stage.Fragment);

        if (fragmentFunction == default)
        {
            throw new NotSupportedException("The shader has no fragment stage.");
        }

        string vertexEntry = vertexFunction.HumanName;
        string fragmentEntry = fragmentFunction.HumanName;

        if (vertexEntry == fragmentEntry)
        {
            throw new NotSupportedException(
                "Vertex and fragment entry points must have different names.");
        }
        
        
        string vertexHlsl = StripRegisters(compiledCode.ToHlsl(Stage.Vertex));
        HlslNames hlslReflectionVert = compiledCode.ToHlslNames(Stage.Vertex);
        
        string fragmentHlsl = StripRegisters(compiledCode.ToHlsl(Stage.Fragment));
        HlslNames hlslReflectionFrag = compiledCode.ToHlslNames(Stage.Fragment);

        List<string> textures = new List<string>();
        
        foreach (var texture in hlslReflectionVert.Textures)
        {
            textures.Add(texture);
        }
        
        var uniforms = new List<string>();
        
        foreach (var hlslCbufferNames in hlslReflectionVert.Cbuffers)
        {
            uniforms.AddRange(hlslCbufferNames.Members);
        }
        
        
        var globalResources = compiledCode.Reflection.IntermediateLanguage.GlobalResources;
      
        
        var uniformStorages = globalResources
            .Where(s => s.Kind == StorageKind.Uniform)
            .ToArray();
        
        var textureStorages = globalResources
            .Where(s => s is Texture { Multisampled: false, Usage: not TextureUsage.Storage })
            .ToArray();
        
        if (uniformStorages.Length != hlslReflectionVert.Cbuffers.Count)
        {
            throw new NotSupportedException("IR/HLSL uniform mismatch.");
        }

        if (textureStorages.Length != hlslReflectionVert.Textures.Count)
        {
            throw new NotSupportedException("IR/HLSL texture mismatch.");
        }

        
        (string vertex, string fragment) = HlslMerge.Separate(
            vertexHlsl, vertexEntry,
            fragmentHlsl, fragmentEntry);
        string hlsl = vertex + "\n\n" + fragment;

        StringBuilder unityCode = new StringBuilder();
        unityCode.AppendLine($"Shader \"{TransformNamespaceToPath(compiledCode.CSharpFullClassName)}\"");
        unityCode.AppendLine("{");
        unityCode.AppendLine("");
        unityCode.AppendLine("  Properties");
        unityCode.AppendLine("  {");

        for (int c = 0; c < hlslReflectionVert.Cbuffers.Count; c++)
        {
            if (uniformStorages[c] is not CustomStruct structure)
            {
                throw new NotSupportedException(
                    $"Uniform '{uniformStorages[c].HumanName}' is not a CustomStruct.");
            }

            HlslCbufferNames cbuffer = hlslReflectionVert.Cbuffers[c];

            if (structure.Properties.Count != cbuffer.Members.Count)
            {
                throw new NotSupportedException(
                    $"IR/HLSL member mismatch in '{structure.HumanName}'.");
            }
            
            for (int i = 0; i < cbuffer.Members.Count; i++)
            {
                string name = cbuffer.Members[i];          
                Storage member = structure.Properties[i];  

                var unityType = DefineUnityType(member);

                unityCode.AppendLine(
                    $"      {name} (\"{member.HumanName}\", {unityType.Type}) = {unityType.DefaultValue}");            }
            
            
        }
        
        for (int t = 0; t < hlslReflectionVert.Textures.Count; t++)
        {
            string name = hlslReflectionVert.Textures[t];
            Storage texture = textureStorages[t];

            (string type, string defaultValue) = DefineUnityType(texture);

            unityCode.AppendLine(
                $"      {name} (\"{texture.HumanName}\", {type}) = {defaultValue}");
        }

        unityCode.AppendLine("  }");

        unityCode.AppendLine("");
        unityCode.AppendLine("  SubShader");
        unityCode.AppendLine("  {");
        unityCode.AppendLine("      Tags { \"RenderType\"=\"Opaque\" \"Queue\"=\"Geometry\" }");
        unityCode.AppendLine("      Pass");
        unityCode.AppendLine("      {");
        unityCode.AppendLine("          Tags { \"LightMode\"=\"Always\" }");
        unityCode.AppendLine("          CGPROGRAM");
        unityCode.AppendLine($"          #pragma vertex {vertexEntry}");
        unityCode.AppendLine($"          #pragma fragment {fragmentEntry}");
        unityCode.AppendLine("          #pragma target 5.0");
        unityCode.Append(hlsl);
        unityCode.AppendLine("          ENDCG");
        unityCode.AppendLine("      }");
        unityCode.AppendLine("  }");
        unityCode.AppendLine("}");

        return Encoding.UTF8.GetBytes(unityCode.ToString());
    }
    
    #endregion

    #region Helpers
    
    private static (string Type, string DefaultValue) DefineUnityType(Storage storage)
    {
        ArgumentNullException.ThrowIfNull(storage);

        return storage switch
        {
            Vector vector => DefineVector(vector),
            Texture texture => DefineTexture(texture),
            Float _ => ("Float", "0"),
            Int _ => ("Integer", "0"),
            _ => throw new NotSupportedException(
                $"Unity does not support '{storage.GetType().Name}' ('{storage.HumanName}') as a property.")
        };
    }

    private static (string Type, string DefaultValue) DefineVector(Vector vector)
    {
        if (vector.ComponentsType != VectorComponentsType.Float)
        {
            throw new NotSupportedException(
                $"Unity Vector properties require float components ('{vector.HumanName}').");
        }

        bool isColor = vector.HumanName.Contains("Color", StringComparison.OrdinalIgnoreCase);

        var values = new List<string>(4);

        if (vector.ComponentsDefaultValues is not null)
        {
            foreach (Expression expression in vector.ComponentsDefaultValues)
            {
                values.Add(FormatLiteral(expression) ?? "0");
            }
        }

        while (values.Count < 4)
        {
            // En Color el cuarto componente es el alfa; si no se indicó, 1.
            values.Add(isColor && values.Count == 3 ? "1" : "0");
        }

        if (values.Count > 4)
        {
            values.RemoveRange(4, values.Count - 4);
        }

        string type = isColor ? "Color" : "Vector";
        return (type, $"({string.Join(", ", values)})");
    }

    private static (string Type, string DefaultValue) DefineTexture(Texture texture)
    {
        if (texture.Multisampled)
        {
            throw new NotSupportedException(
                $"Unity cannot expose multisampled texture '{texture.HumanName}' as a property.");
        }

        if (texture.Usage == TextureUsage.Storage)
        {
            throw new NotSupportedException(
                $"Unity cannot expose storage texture '{texture.HumanName}' as a property.");
        }

        UnityTypes type = (texture.Dimensions, texture.Arrayed) switch
        {
            (TextureDimensions.Texture_2D, false) => UnityTypes._2D,
            (TextureDimensions.Texture_2D, true) => UnityTypes._2DArray,
            (TextureDimensions.Texture_3D, false) => UnityTypes._3D,
            (TextureDimensions.Cube, false) => UnityTypes.Cube,
            (TextureDimensions.Cube, true) => UnityTypes.CubeArray,
            _ => throw new NotSupportedException(
                $"Unity does not support texture '{texture.HumanName}' " +
                $"({texture.Dimensions}, Arrayed={texture.Arrayed}) as a property.")
        };

        string defaultValue = type switch
        {
            UnityTypes._2D or UnityTypes._2DArray => "\"white\" {}",
            _ => "\"black\" {}"
        };

        return (ToShaderLabType(type), defaultValue);
    }

    private static string ToShaderLabType(UnityTypes type) => type switch
    {
        UnityTypes._2D => "2D",
        UnityTypes._3D => "3D",
        UnityTypes._2DArray => "2DArray",
        _ => type.ToString()
    };

    private static string? FormatLiteral(Expression expression) => expression switch
    {
        FloatLiteral f => f.Value.ToString("0.0###", CultureInfo.InvariantCulture),
        HalfLiteral h => h.Value.ToString("0.0###", CultureInfo.InvariantCulture),
        DoubleLiteral d => d.Value.ToString("0.0###", CultureInfo.InvariantCulture),
        IntLiteral i => i.Value,
        BoolLiteral b => b.Value ? "1" : "0",
        _ => null
    };

    private enum UnityTypes
    {
        Float,
        Integer,
        Color,
        Vector,
        _2D,
        _3D,
        Cube,
        _2DArray,
        CubeArray
    }
    
    private static string TransformNamespaceToPath(string nam)
    {
        return nam.Replace(".", "/");
    }
    
    private static string StripRegisters(string hlsl)
    {
        return RegisterRegex.Replace(hlsl, string.Empty);
    }
    
    private static readonly Regex RegisterRegex =
        new(@"\s*:\s*register\s*\([^)]*\)", RegexOptions.Compiled);
    #endregion
}