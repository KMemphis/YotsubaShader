namespace YotsubaShader.Extensions;

public sealed record HlslNames(
    IReadOnlyList<string> Textures,
    IReadOnlyList<HlslCbufferNames> Cbuffers);

public sealed record HlslCbufferNames(
    string BlockName,
    string VariableName,
    IReadOnlyList<string> Members);