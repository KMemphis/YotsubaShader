using YotsubaShader.GlslSyntax;
using YotsubaShader.GlslSyntax.Resources;
using YotsubaShader.GlslSyntax.Types;
using YotsubaShader.Language;

public struct VertexIn
{
    [location(0)]
    public vec4 Position;

    [location(1)]
    public vec4 Color;
}

public struct VertexOutput
{

    [location(0)] public vec4 Color;
}

public class Button
{

    [buffer] [layout(0, 0)] 
    public VertexIn[] VertexArr;

    [ShaderStage(Stage.Vertex)]
    public VertexOutput Vertex(VertexIn input, [gl_Position] out vec4 Position)
    {
        Position = input.Position;
        return new(){
            Color = input.Color
        };
    }

    [ShaderStage(Stage.Fragment)]
    public vec4 Frament(VertexOutput input)
    {
        return input.Color;
    }

    public vec4 Pos(int i)
    {
        if (i == 0) return new vec4( 0.5f,  0.5f, 0f, 1f);
        if (i == 1) return new vec4( 0.5f, -0.5f, 0f, 1f);
        if (i == 2) return new vec4(-0.5f, 0.5f, 0f, 1f);
        return new vec4(-0.5f, -0.5f, 0f, 1f);
    }
  
    public vec4 Col(int i)
    {
        if (i == 0) return new vec4(1f, 0f, 0f, 1f);
        if (i == 1) return new vec4(1f, 1f, 0f, 1f);
        if (i == 2) return new vec4(1f, 1f, 1f, 1f);
        return new vec4(0f, 0f, 1f, 1f);
    }
  
    [ShaderStage(Stage.Compute)]
    [layout_local_size(4, 1, 1)]
    public void Compute([gl_GlobalInvocationID] uvec3 hilos)
    {
        int i = (int)hilos.X;
        VertexArr[i] = new()
        {
            Position = Pos(i),
            Color = Col(i)
        };
    }


}