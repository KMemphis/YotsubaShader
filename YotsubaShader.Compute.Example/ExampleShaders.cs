using System.Collections.Immutable;
using YotsubaShader.GlslSyntax;
using YotsubaShader.GlslSyntax.Methods;
using YotsubaShader.GlslSyntax.Resources;
using YotsubaShader.GlslSyntax.Resources.Types;
using YotsubaShader.GlslSyntax.Types;
using YotsubaShader.Language;

namespace YotsubaShader.Compute.Example.Shaders;

/// <summary>
/// Shader de ejemplo con dos buffers de enteros: ArrBuff (lectura/escritura) y Weights (solo lectura).
/// En CPU se ejecuta el propio método C#; en Metal se compila el MSL generado por Yotsuba Shader.
/// </summary>
public class ArrayComputeShader
{
    [buffer, layout(0, 0)]
    public int[] ArrBuff = Array.Empty<int>();

    [buffer, layout(0, 1)]
    public int[] Weights = Array.Empty<int>();

    // Declarado pero no usado en Compute: su resultado queda en estado None.
    [buffer, layout(0, 2)]
    public float[] Extra = Array.Empty<float>();

    [ShaderStage(Stage.Compute)]
    [layout_local_size(4, 2, 1)]
    public void Compute([gl_GlobalInvocationID] uvec3 id, [gl_NumWorkGroups] uvec3 groups)
    {
        // Fila de 4 hilos por grupo en X: el índice global se aplana con el ancho real de la rejilla.
        int rowWidth = (int)(groups.X * 4u);
        int i = (int)id.X + (int)id.Y * rowWidth + (int)id.Z * rowWidth * (int)groups.Y;
        if (i >= ArrBuff.Length)
        {
            return;
        }

        ArrBuff[i] = ArrBuff[i] * 2 + Weights[i];
    }
}

/// <summary>
/// Shader combinado (textura + sampler implícito) que escribe en un buffer de solo escritura.
/// El backend CPU no muestrea texturas (las intrínsecas de sintaxis son stubs): usa Metal para el valor real.
/// </summary>
public class TextureComputeShader
{
    [layout(0, 0)]
    public sampler2D Tex;

    [buffer, layout(0, 1)]
    public vec4[] Out = Array.Empty<vec4>();

    [ShaderStage(Stage.Compute)]
    [layout_local_size(2, 2, 1)]
    public void Main([gl_GlobalInvocationID] uvec3 id)
    {
        int i = (int)id.X + (int)id.Y * 2 + (int)id.Z * 4;
        if (i >= Out.Length)
        {
            return;
        }

        vec4 c = Intrinsic.textureLod(Tex, new vec2(0.5f, 0.5f), 0f);
        Out[i] = c;
    }
}
