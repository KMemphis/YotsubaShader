namespace YotsubaShader.Extensions.Unity;

public class UnityTargetBackend : IShaderTargetBackend
{
    public string Name { get; } = "unity";

    public byte[] Compile(CompiledCode shader, uint options)
    {
        return shader.ToUnity((UnityShader)options);
    }
}

public enum UnityShader
{
    ShaderLab = 0,
    Compute = 1
}