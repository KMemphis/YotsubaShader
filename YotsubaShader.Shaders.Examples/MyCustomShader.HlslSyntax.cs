using YotsubaShader.Compiler.Metadata;
using YotsubaShader.GlslSyntax;
using YotsubaShader.GlslSyntax.Types;
using YotsubaShader.HlslSyntax;
using YotsubaShader.HlslSyntax.Types;
using YotsubaShader.Language;

namespace Shaders.Examples;


public class MyCustomShader
{
    
    public struct VertexInput
    {
        [POSITION(0)]
        public float4 Position;

        [COLOR(0)]
        public float4 Color;
    }

    public struct VertexOutput
    {
        [SV_POSITION]
        public float4 Position;

        [TEXCOORD(0)]
        public float4 Color;
    }
    
    [ShaderStage(Stage.Vertex)]
    public VertexOutput VertexShaderExample(VertexInput input)
    {
        VertexOutput output;
        output.Position = input.Position;
        output.Color = input.Color;
        return output;
    }
}