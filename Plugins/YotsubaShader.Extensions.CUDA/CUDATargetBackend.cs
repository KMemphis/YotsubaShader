
namespace YotsubaShader.Extensions.CUDA;

public class CUDATargetBackend : IShaderTargetBackend
{
    public string Name { get; } = "Cuda";

    public byte[] Compile(CompiledCode shader, uint options)
    {
        switch ((CudaFormats)options)
        {
            case CudaFormats.Cpp:
                return shader.ToCUDA_CPP();
            default:
                throw new Exception(
                    "This binary format for Cuda is not yet available. You can compile for Cuda with the PTX format.");
        }
    }

}

public enum CudaFormats : uint
{
    Cpp = 0
}