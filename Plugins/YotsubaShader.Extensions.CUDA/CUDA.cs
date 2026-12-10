using System.Text;
using SlangShaderSharp;
using YotsubaShader.IR.Intermediate;

namespace YotsubaShader.Extensions.CUDA;

public static class CUDA
{
    private static readonly Lazy<IGlobalSession> GlobalSession = new(() =>
    {
        if (!Slang.CreateGlobalSession(Slang.ApiVersion, out var gs).Succeeded)
            throw new Exception(Slang.GetLastInternalErrorMessage());
        return gs;
    });

    private static unsafe string BlobToString(ISlangBlob? blob) =>
        blob is null || blob.GetBufferSize() == 0
            ? ""
            : Encoding.UTF8.GetString((byte*)blob.GetBufferPointer(), (int)blob.GetBufferSize());

    public static byte[] ToCUDA_CPP(this CompiledCode shader)
    {
        var sessionDesc = new SessionDesc
        {
            Targets = [new TargetDesc { Format = SlangCompileTarget.CudaSource }],
        };

        if (!GlobalSession.Value.CreateSession(sessionDesc, out var session).Succeeded)
            throw new Exception(Slang.GetLastInternalErrorMessage());

        static string Sanitize(string s) =>
            string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_'));

        var fullName = shader.CSharpFullClassName;
        var moduleName = Sanitize(fullName[(fullName.LastIndexOf('.') + 1)..]);
        var path = string.Join('/', fullName.Split('.').Select(Sanitize)) + ".hlsl";
        
        var module = session.LoadModuleFromSource(
            moduleName,
            path,
            Slang.CreateBlob(shader.ToHlsl(Stage.Compute)),
            out var moduleDiag);

        if (module is null)
            throw new Exception($"Slang module error: {BlobToString(moduleDiag)}");
        
        var entryName = shader.GetComputeEntryPoint();
        if (!module.FindAndCheckEntryPoint(entryName, SlangStage.Compute, out var entryPoint, out var entryDiag).Succeeded)
            throw new Exception($"Entry point '{entryName}' error: {BlobToString(entryDiag)}");

        if (!session.CreateCompositeComponentType([module, entryPoint], out var program, out var compositeDiag).Succeeded)
            throw new Exception($"Slang composite error: {BlobToString(compositeDiag)}");

        if (!program.Link(out var linked, out var linkDiag).Succeeded)
            throw new Exception($"Slang link error: {BlobToString(linkDiag)}");

        if (!linked.GetEntryPointCode(0, 0, out var cudaSource, out var codeDiag).Succeeded)
            throw new Exception($"Slang codegen error: {BlobToString(codeDiag)}");

        unsafe
        {
            var span = new ReadOnlySpan<byte>(cudaSource.GetBufferPointer(), (int)cudaSource.GetBufferSize());

            // Normaliza a PTX "puro" (sin terminador nulo)
            if (span.Length > 0 && span[^1] == 0)
                span = span[..^1];

            return span.ToArray();
        }
    }
}