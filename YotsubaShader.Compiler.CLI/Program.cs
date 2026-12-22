#region MS-PL License - Copyright (c) 2026 Memphis Yomael Núñez Cruz - Dominican Republic
/*
╔════════════════════════════════════════════════════════════════════════════════════╗
║                                                                                    ║
║  ███╗   ███╗███████╗      ██████╗ ██╗                                              ║
║  ████╗ ████║██╔════╝      ██╔══██╗██║                                              ║
║  ██╔████╔██║███████╗█████╗██████╔╝██║                                              ║
║  ██║╚██╔╝██║╚════██║╚════╝██╔═══╝ ██║                                              ║
║  ██║ ╚═╝ ██║███████║      ██║     ███████╗                                         ║
║  ╚═╝     ╚═╝╚══════╝      ╚═╝     ╚══════╝                                         ║
║                                                                                    ║
╠════════════════════════════════════════════════════════════════════════════════════╣
║  Copyright (c) 2026 Memphis Yomael Núñez Cruz - Dominican Republic                 ║
╠════════════════════════════════════════════════════════════════════════════════════╣
║                                                                                    ║
║  Microsoft Public License (MS-PL)                                                  ║
║                                                                                    ║
║  This license governs use of the accompanying software. If you use the software,   ║
║  you accept this license. If you do not accept the license, do not use the         ║
║  software.                                                                         ║
║                                                                                    ║
║  1. Definitions                                                                    ║
║  The terms "reproduce," "reproduction," "derivative works," and "distribution"     ║
║  have the same meaning here as under U.S. copyright law.                           ║
║  A "contribution" is the original software, to which copyright notices are         ║
║  attached, and any additions or changes to the software.                           ║
║  A "contributor" is any person that distributes its contribution under this        ║
║  license.                                                                          ║
║  "Licensed patents" are a contributor's patent claims that read directly on its    ║
║  contribution.                                                                     ║
║                                                                                    ║
║  2. Grant of Rights                                                                ║
║  (A) Copyright Grant- Subject to the terms of this license, including the license  ║
║  conditions and limitations in section 3, each contributor grants you a non-       ║
║  exclusive, worldwide, royalty-free copyright license to reproduce its             ║
║  contribution, prepare derivative works of its contribution, and distribute its    ║
║  contribution or any derivative works that you create.                             ║
║  (B) Patent Grant- Subject to the terms of this license, including the license     ║
║  conditions and limitations in section 3, each contributor grants you a non-       ║
║  exclusive, worldwide, royalty-free license under its licensed patents to make,    ║
║  have made, use, sell, offer for sale, import, and/or otherwise dispose of its     ║
║  contribution in the software or derivative works of the contribution in the       ║
║  software.                                                                         ║
║                                                                                    ║
║  3. Conditions and Limitations                                                     ║
║  (A) No Trademark License- This license does not grant you rights to use any       ║
║  contributors' name, logo, or trademarks.                                          ║
║  (B) If you bring a patent claim against any contributor over patents that you     ║
║  claim are infringed by the software, your patent license from such contributor    ║
║  to the software ends automatically.                                               ║
║  (C) If you distribute any portion of the software, you must retain all copyright, ║
║  patent, trademark, and attribution notices that are present in the software.      ║
║  (D) If you distribute any portion of the software in source code form, you may do ║
║  so only under this license by including a complete copy of this license with      ║
║  your distribution. If you distribute any portion of the software in compiled or   ║
║  object code form, you may only do so under a license that complies with this      ║
║  license.                                                                          ║
║  (E) The software is licensed "as-is." You bear the risk of using it. The          ║
║  contributors give no express warranties, guarantees or conditions. You may have   ║
║  additional consumer rights under your local laws which this license cannot        ║
║  change. To the extent permitted under your local laws, the contributors exclude   ║
║  the implied warranties of merchantability, fitness for a particular purpose and   ║
║  non-infringement.                                                                 ║
║                                                                                    ║
╚════════════════════════════════════════════════════════════════════════════════════╝
*/
#endregion

using System.Text;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using YotsubaShader.Compiler.CLI;
using YotsubaShader.Compiler.Library;
using YotsubaShader.IR.Intermediate;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using YotsubaShader.Extensions;
using YotsubaShader.Roslyn;

const string usage = """
                     Usage:
                       yotsuba compile <project.csproj> --target <target> [--target <target> ...] [--output <directory>]
                       yotsuba add <project.csproj> --target <target> [--target <target> ...]
                       yotsuba plugin list | install <name> | update [name] | remove <name>
                       yotsuba lsp <project.csproj>      (language server over stdio: live diagnostics for editors)
                       yotsuba mcp                       (MCP server over stdio: the reference and 100 examples for AI assistants)

                     Built-in targets: spirv, hlsl, glsl, gles, msl, cpp, wgsl.
                     Output language version: --target <target>:<version>
                       spirv:1.3 | 1.4 | 1.5 | 1.6 (default 1.6)   glsl:430 | 4.6 ...   gles:300 | 310 | 320
                       msl:2.4 | 3.1 ... (default 1.2)             hlsl:5.1 | 6.0 ... (default 5.0)
                       E.g.: yotsuba compile S.csproj --target spirv:1.3 --target glsl:430 --target msl:2.4
                       When several versions of the same target are given, the version is appended to the file name.
                     Plugin targets (installed automatically from NuGet, in the version compatible with this CLI): cuda, monogame, kni, fna, godot, unity.
                     See more with: yotsuba plugin list
                     Use --help to show this help and --version to show the version.
                     Release executable: ./YotsubaShader.Compiler.CLI (Linux/macOS) or YotsubaShader.Compiler.CLI.exe (Windows).
                     """;

// Un error inesperado no debe terminar en un volcado de pila: se informa en una línea y se sale con código 1.
// Con YOTSUBA_DEBUG=1 se muestra la pila completa.
AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
{
    Exception exception = eventArgs.ExceptionObject as Exception ?? new Exception(eventArgs.ExceptionObject?.ToString());
    Console.Error.WriteLine(Environment.GetEnvironmentVariable("YOTSUBA_DEBUG") is { Length: > 0 }
        ? $"Internal error: {exception}"
        : $"Internal error: {exception.GetType().Name}: {exception.Message}\n" +
          "Set YOTSUBA_DEBUG=1 to see the full stack trace and report it at https://github.com/KMemphis/YotsubaShader/issues.");
    Console.Error.Flush();
    Environment.Exit(1);
};

if (args.Length == 1 && args[0] is "--version" or "version")
{
    Console.WriteLine(CliVersion.Informational);
    return;
}

if (args.Length > 0 && args[0].Equals("plugin", StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = await PluginCommand.RunAsync(args[1..]);
    return;
}

if (args.Length > 0 && args[0].Equals("mcp", StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = await YotsubaShader.Mcp.McpHost.RunAsync(args[1..], CliVersion.Informational);
    return;
}

if (args.Length > 0 && args[0].Equals("lsp", StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = await LanguageServer.RunAsync(args[1..]);
    return;
}

bool topLevelHelp = args.Length == 1 &&
    (args[0] is "--help" or "-h" or "help");
bool commandHelp = args.Length == 2 &&
    (args[0] is "compile" or "add") &&
    (args[1] is "--help" or "-h");

if (topLevelHelp || commandHelp)
{
    Console.WriteLine(usage);
    return;
}

Args parameters;
try
{
    parameters = new Args(args);
}
catch (CliUsageException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine("Use --help to see the available commands and targets.");
    Environment.ExitCode = 2;
    return;
}

if (!File.Exists(parameters.ProjectPath))
{
    Console.Error.WriteLine($"The project does not exist: {parameters.ProjectPath}");
    Environment.ExitCode = 2;
    return;
}

string? msbuildPath = MSBuildLocator.IsRegistered
    ? null
    : MSBuildLocator.RegisterDefaults().MSBuildPath;

CancellationToken token = CancellationToken.None;

// Las advertencias de carga (archivos duplicados, referencias de analizadores...) no impiden compilar los shaders;
// sólo se muestran los fallos, o todo con YOTSUBA_DEBUG.
bool verboseWorkspace = Environment.GetEnvironmentVariable("YOTSUBA_DEBUG") is { Length: > 0 };

async Task<(MSBuildWorkspace Workspace, Project Project)> OpenAsync()
{
    var openedWorkspace = MSBuildWorkspace.Create();
    openedWorkspace.RegisterWorkspaceFailedHandler(eventArgs =>
    {
        if (verboseWorkspace || eventArgs.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
        {
            Console.Error.WriteLine($"MSBuild: {eventArgs.Diagnostic.Message}");
        }
    });

    return (openedWorkspace, await openedWorkspace.OpenProjectAsync(parameters.ProjectPath, cancellationToken: token));
}

(MSBuildWorkspace workspace, Project project) = await OpenAsync();

// El YotsubaShader.g.cs anterior no forma parte de los shaders. Si una clase shader cambió de nombre o se borró,
// ese archivo ya no compila y, sin quitarlo, nunca se podría regenerar.
(project, IReadOnlySet<string> generatedNames) = await GeneratedAccessors.RemoveAsync(project, token);

Compilation compilation = await project.GetCompilationAsync(token)
                          ?? throw new InvalidOperationException(
                              $"Could not create the compilation for '{parameters.ProjectPath}'.");

// Sin restaurar, Roslyn abre el proyecto sin ninguna referencia y cada tipo da error (proyecto recién clonado o
// creado sin compilar): se restaura una vez y se vuelve a abrir.
if (ProjectRestore.NeedsRestore(compilation))
{
    workspace.Dispose();

    if (!await ProjectRestore.RestoreAsync(parameters.ProjectPath, msbuildPath, token))
    {
        Environment.ExitCode = 1;
        return;
    }

    (workspace, project) = await OpenAsync();
    (project, generatedNames) = await GeneratedAccessors.RemoveAsync(project, token);
    compilation = await project.GetCompilationAsync(token)
        ?? throw new InvalidOperationException(
            $"Could not create the compilation for '{parameters.ProjectPath}'.");
}

using MSBuildWorkspace openWorkspace = workspace;

Diagnostic[] allErrors = compilation
    .GetDiagnostics(token)
    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
    .ToArray();

// El código del proyecto que llama a ToSpirV(), ToMGFX()... no compila sin el archivo generado; esos errores
// desaparecen al regenerarlo y no afectan a los shaders.
Diagnostic[] errors = allErrors
    .Where(diagnostic => !GeneratedAccessors.IsMissingGeneratedMember(diagnostic, generatedNames, compilation))
    .ToArray();

if (errors.Length != 0)
{
    foreach (Diagnostic error in errors)
    {
        Console.Error.WriteLine(error);
    }

    Environment.ExitCode = 1;
    return;
}

var failures = new List<ShaderFailure>();
List<CompiledCode> shaders;

try
{
    shaders = CSharpToSpirvCompiler.Compile(compilation, failures, token);
}
catch (ShaderValidationException exception)
{
    // Errores que no pertenecen a ninguna clase de shader: no hay nada que compilar por separado.
    Console.Error.WriteLine(exception.Message);
    Environment.ExitCode = 1;
    return;
}

// Un shader con errores no impide compilar los demás: se informa de cada uno y se sale con código 1 al final.
foreach (ShaderFailure failure in failures)
{
    Console.Error.WriteLine($"{failure.Shader}: failed to compile.");
    Console.Error.WriteLine(failure.Message);
}

if (failures.Count != 0)
{
    Environment.ExitCode = 1;
    Console.Error.WriteLine(
        $"{failures.Count} shader(s) had errors; {shaders.Count} compiled.");
}
else if (shaders.Count == 0)
{
    Console.Error.WriteLine(
        $"Warning: '{Path.GetFileName(parameters.ProjectPath)}' has no methods with [ShaderStage]; there are no shaders to compile.");
}

switch (parameters.Command)
{
    case Command.Compile:
        Directory.CreateDirectory(parameters.OutputDirectory);

        foreach (CompiledCode compiledCode in shaders)
        {
            foreach (TargetRequest request in parameters.Targets)
            {
                ShaderTarget target = request.Target;

                // Con varias versiones del mismo destino el nombre lleva la versión para no pisarse.
                string versionTag = request.Version is { } requested &&
                                    parameters.Targets.Count(other => other.Target == target) > 1
                    ? $".{requested.Text}"
                    : string.Empty;

                if (IsBinaryTarget(target))
                {
                    foreach ((string extension, Func<byte[]> build) in GetBinaries(target, compiledCode, request.Version))
                    {
                        string binaryPath = GetShaderPath(
                            compiledCode,
                            parameters,
                            versionTag + extension,
                            stage: null);

                        CreateParentDirectory(binaryPath);

                        try
                        {
                            await File.WriteAllBytesAsync(binaryPath, build(), token);
                        }
                        catch (Exception exception) when (exception is not OperationCanceledException)
                        {
                            // p. ej. spirv:1.3 con una instrucción de 1.4, o naga sin soporte para algo del módulo.
                            Console.Error.WriteLine(
                                $"{compiledCode.CSharpFullClassName}{versionTag}{extension}: {exception.Message}");
                            DeleteStale(binaryPath);
                            Environment.ExitCode = 1;
                        }
                    }

                    continue;
                }

                foreach (Stage stage in GetStages(compiledCode))
                {
                    string shaderPath = GetShaderPath(
                        compiledCode,
                        parameters,
                        versionTag + GetExtension(target),
                        stage);

                    CreateParentDirectory(shaderPath);

                    string transpilation;

                    try
                    {
                        transpilation = GetTranspilation(
                            target,
                            compiledCode,
                            stage,
                            request.Version);
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    {
                        // Un stage que no se puede expresar en ese lenguaje (double en GLSL ES, PrimitiveId en MSL 1.2...)
                        // se informa y no impide escribir los demás archivos.
                        string requestText = request.Version is { } version ? $"{TargetName(target)}:{version}" : TargetName(target);
                        Console.Error.WriteLine(
                            $"{compiledCode.CSharpFullClassName}.{stage} ({requestText}): {exception.Message}");
                        DeleteStale(shaderPath);
                        Environment.ExitCode = 1;
                        continue;
                    }

                    await File.WriteAllTextAsync(
                        shaderPath,
                        transpilation,
                        token);
                }
            }
        }

        if (parameters.PluginTargets.Count != 0)
        {
            using var pluginManager = new PluginManager();

            foreach (string pluginName in parameters.PluginTargets)
            {
                Plugin plugin;

                try
                {
                    plugin = await pluginManager.LoadAsync(pluginName, token);
                }
                catch (PluginException exception)
                {
                    Console.Error.WriteLine(exception.Message);
                    Environment.ExitCode = 1;
                    continue;
                }

                foreach (CompiledCode compiledCode in shaders)
                {
                    foreach (PluginOption? option in GetOptions(plugin.Metadata))
                    {
                        // Una opción con Stages (p. ej. ShaderLab = Vertex/Fragment, Compute = Compute) no se intenta
                        // traducir en shaders que no tienen esas etapas: no es un error, simplemente no le corresponde.
                        if (option is not null && !AppliesTo(option, compiledCode))
                        {
                            continue;
                        }

                        string suffix = option is null
                            ? plugin.Metadata.Extension
                            : string.IsNullOrWhiteSpace(option.Extension)
                                ? $".{option.Name.ToLowerInvariant()}{plugin.Metadata.Extension}"
                                : option.Extension;

                        string pluginPath = GetShaderPath(
                            compiledCode,
                            parameters,
                            suffix,
                            stage: null);

                        try
                        {
                            byte[] bytes = plugin.Backend.Compile(compiledCode, option?.Value ?? 0);
                            CreateParentDirectory(pluginPath);
                            await File.WriteAllBytesAsync(pluginPath, bytes, token);
                        }
                        catch (Exception exception) when (exception is not OperationCanceledException)
                        {
                            Console.Error.WriteLine(
                                $"{compiledCode.CSharpFullClassName}{suffix}: {PluginErrors.Describe(exception)}");
                            DeleteStale(pluginPath);
                            Environment.ExitCode = 1;
                        }
                    }
                }
            }
        }

        break;

    case Command.Add:
        var loadedPlugins = new List<Plugin>();

        if (parameters.PluginTargets.Count != 0)
        {
            using var addPluginManager = new PluginManager();

            foreach (string pluginName in parameters.PluginTargets)
            {
                try
                {
                    loadedPlugins.Add(await addPluginManager.LoadAsync(pluginName, token));
                }
                catch (PluginException exception)
                {
                    Console.Error.WriteLine(exception.Message);
                    Environment.ExitCode = 1;
                }
            }

            // Sin el plugin faltarían sus métodos (ToMGFX...) y el código que los usa dejaría de compilar:
            // mejor conservar el YotsubaShader.g.cs anterior.
            if (loadedPlugins.Count != parameters.PluginTargets.Count)
            {
                Console.Error.WriteLine("YotsubaShader.g.cs was not regenerated because some plugins are missing; keeping the previous file.");
                return;
            }
        }

        var stringBuilder = new StringBuilder();

        stringBuilder
            .AppendLine("// <auto-generated />")
            .AppendLine("// Generated by Yotsuba Shader.")
            .AppendLine("#nullable enable")
            .AppendLine()
            .AppendLine("namespace YotsubaShader;")
            .AppendLine();

        foreach (PluginMetadata optionsMetadata in loadedPlugins
                     .Select(plugin => plugin.Metadata)
                     .Where(metadata => !string.IsNullOrEmpty(metadata.OptionsEnum) && metadata.Options.Length != 0)
                     .DistinctBy(metadata => metadata.OptionsEnum))
        {
            stringBuilder
                .AppendLine($"public enum {optionsMetadata.OptionsEnum}")
                .AppendLine("{")
                .AppendLine(string.Join(
                    ",\n",
                    optionsMetadata.Options.Select(option => $"    {option.Name} = {option.Value}")))
                .AppendLine("}")
                .AppendLine();
        }

        stringBuilder
            .AppendLine("[global::System.Runtime.CompilerServices.CompilerGenerated]")
            .AppendLine("[global::System.ComponentModel.EditorBrowsable(")
            .AppendLine("    global::System.ComponentModel.EditorBrowsableState.Never)]")
            .AppendLine("public static class YotsubaShader_ShadersCompilations")
            .AppendLine("{")
            .AppendLine();

        foreach (CompiledCode compiledCode in shaders)
        {
            string shaderType =
                $"global::{compiledCode.CSharpFullClassName}";

            // Con `--target spirv:1.3` (u otra versión) el método devuelve ese módulo.
            if (VersionOf(parameters, ShaderTarget.SpirV) is { } spirvVersion)
            {
                try
                {
                    AppendToSpirVMethod(stringBuilder, shaderType, compiledCode.ToSpirV(spirvVersion.Major, spirvVersion.Minor));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    string description = $"{compiledCode.CSharpFullClassName}.ToSpirV (spirv:{spirvVersion}): {exception.Message}";
                    Console.Error.WriteLine(description);
                    AppendThrowingMethod(stringBuilder, "byte[]", "ToSpirV", shaderType, description);
                    Environment.ExitCode = 1;
                }
            }
            else
            {
                AppendToSpirVMethod(stringBuilder, shaderType, compiledCode.SpirV);
            }

            AppendTranspilationMethod(
                stringBuilder,
                shaderType,
                compiledCode,
                "ToHlsl",
                stage => GetTranspilation(ShaderTarget.Hlsl, compiledCode, stage, VersionOf(parameters, ShaderTarget.Hlsl)),
                parameters.Targets.Any(request => request.Target == ShaderTarget.Hlsl));

            AppendTranspilationMethod(
                stringBuilder,
                shaderType,
                compiledCode,
                "ToGlsl",
                stage => GetTranspilation(ShaderTarget.Glsl, compiledCode, stage, VersionOf(parameters, ShaderTarget.Glsl)),
                parameters.Targets.Any(request => request.Target == ShaderTarget.Glsl));

            AppendTranspilationMethod(
                stringBuilder,
                shaderType,
                compiledCode,
                "ToGlslEs",
                stage => GetTranspilation(ShaderTarget.GlslEs, compiledCode, stage, VersionOf(parameters, ShaderTarget.GlslEs)),
                parameters.Targets.Any(request => request.Target == ShaderTarget.GlslEs));

            AppendTranspilationMethod(
                stringBuilder,
                shaderType,
                compiledCode,
                "ToMSL",
                stage => GetTranspilation(ShaderTarget.Msl, compiledCode, stage, VersionOf(parameters, ShaderTarget.Msl)),
                parameters.Targets.Any(request => request.Target == ShaderTarget.Msl));

            // WGSL lo convierte naga (nativo): sólo se pide y se genera con --target wgsl.
            if (parameters.Targets.Any(request => request.Target == ShaderTarget.Wgsl))
            {
                try
                {
                    AppendToWgslMethod(stringBuilder, shaderType, NagaWgsl.FromSpirV(compiledCode.SpirV));
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // El método existe igual (lanza con el motivo) para que el código que lo llama siga compilando.
                    Console.Error.WriteLine($"{compiledCode.CSharpFullClassName}.wgsl: {exception.Message}");
                    AppendThrowingMethod(stringBuilder, "string", "ToWgsl", shaderType, $"{compiledCode.CSharpFullClassName}.ToWgsl: {exception.Message}");
                    Environment.ExitCode = 1;
                }
            }

            foreach (Plugin plugin in loadedPlugins)
            {
                AppendPluginMethod(stringBuilder, shaderType, compiledCode, plugin);
            }
        }

        stringBuilder.AppendLine("}");

        // El destino `compute` añade, después de YotsubaShader_ShadersCompilations, las respuestas tipadas,
        // las extensiones y el registro de descriptores de cada shader.
        if (parameters.Targets.Any(request => request.Target == ShaderTarget.Compute))
        {
            ComputeGenerator.Append(stringBuilder, compilation, shaders, token);
        }

        string projectDirectory =
            Path.GetDirectoryName(parameters.ProjectPath)
            ?? throw new InvalidOperationException(
                "Could not find the project directory.");

        string generatedFilePath = Path.Combine(
            projectDirectory,
            "YotsubaShader.g.cs");

        string generated = stringBuilder.ToString();

        // Reescribirlo con el mismo contenido cambiaría la fecha y obligaría a recompilar el proyecto en cada build.
        if (File.Exists(generatedFilePath) &&
            string.Equals(await File.ReadAllTextAsync(generatedFilePath, token), generated, StringComparison.Ordinal))
        {
            Console.WriteLine($"Unchanged: {generatedFilePath}");
            break;
        }

        // Se escribe en un temporal y se reemplaza, para no dejar un archivo a medias si el proceso se corta.
        string temporaryPath = generatedFilePath + ".tmp";
        await File.WriteAllTextAsync(temporaryPath, generated, token);
        File.Move(temporaryPath, generatedFilePath, overwrite: true);

        Console.WriteLine(
            $"Generated file: {generatedFilePath}");

        break;
    default:
        throw new ArgumentOutOfRangeException(
            nameof(parameters.Command),
            parameters.Command,
            "Unsupported command.");
}

static IEnumerable<Stage> GetStages(CompiledCode compiledCode)
{
    return compiledCode.Reflection.IntermediateLanguage.Functions
        .Select(function => function.Stage)
        .Where(stage => stage != Stage.None)
        .Distinct();
}

// Sin Stages la opción aplica a cualquier shader; con Stages sólo si el shader tiene alguna de esas etapas.
static bool AppliesTo(PluginOption option, CompiledCode compiledCode)
{
    if (option.Stages.Length == 0)
    {
        return true;
    }

    return GetStages(compiledCode).Any(stage =>
        option.Stages.Any(name => name.Equals(stage.ToString(), StringComparison.OrdinalIgnoreCase)));
}

static string GetShaderPath(
    CompiledCode compiledCode,
    Args parameters,
    string extension,
    Stage? stage)
{
    string relativePath = compiledCode.CSharpFullClassName.Replace(
        '.',
        Path.DirectorySeparatorChar);

    string stageSuffix = stage is null
        ? string.Empty
        : $".{stage.Value}";

    return Path.Combine(
        parameters.OutputDirectory,
        relativePath + stageSuffix + extension);
}

static void CreateParentDirectory(string filePath)
{
    string? directory = Path.GetDirectoryName(filePath);

    if (directory is not null)
    {
        Directory.CreateDirectory(directory);
    }
}

static bool IsBinaryTarget(ShaderTarget target)
{
    return target is ShaderTarget.SpirV or ShaderTarget.Wgsl;
}

// Cada binario se construye de forma diferida para poder reportar el error de un
// solo archivo sin abortar el resto.
static IEnumerable<(string Extension, Func<byte[]> Build)> GetBinaries(
    ShaderTarget target,
    CompiledCode compiledCode,
    ShaderVersion? version)
{
    if (target == ShaderTarget.Wgsl)
    {
        // naga convierte el módulo SPIR-V completo: un .wgsl por clase, con todos sus entry points.
        yield return (".wgsl", () => System.Text.Encoding.UTF8.GetBytes(NagaWgsl.FromSpirV(compiledCode.SpirV)));
        yield break;
    }

    if (target != ShaderTarget.SpirV)
    {
        throw new ArgumentOutOfRangeException(
            nameof(target),
            target,
            "Unsupported binary target.");
    }

    yield return (".spv", () => version is { } spirvVersion
        ? compiledCode.ToSpirV(spirvVersion.Major, spirvVersion.Minor)
        : compiledCode.SpirV);
}

// Un plugin sin opciones produce un solo archivo; con opciones, uno por cada una.
static IEnumerable<PluginOption?> GetOptions(PluginMetadata metadata)
{
    if (metadata.Options.Length == 0)
    {
        yield return null;
        yield break;
    }

    foreach (PluginOption option in metadata.Options)
    {
        yield return option;
    }
}

static string GetTranspilation(
    ShaderTarget target,
    CompiledCode compiledCode,
    Stage stage,
    ShaderVersion? version)
{
    return target switch
    {
        ShaderTarget.Cpp => compiledCode.ToCpp(stage),
        ShaderTarget.Glsl => version is { } glsl ? compiledCode.ToGlsl(stage, glsl.Number) : compiledCode.ToGlsl(stage),
        ShaderTarget.GlslEs => version is { } gles ? compiledCode.ToGlslEs(stage, gles.Number) : compiledCode.ToGlslEs(stage),
        ShaderTarget.Hlsl => version is { } hlsl ? compiledCode.ToHlsl(stage, hlsl.Number) : compiledCode.ToHlsl(stage),
        ShaderTarget.Msl => version is { } msl
            ? compiledCode.ToMsl(stage, (uint)msl.Major, (uint)msl.Minor, (uint)msl.Patch)
            : compiledCode.ToMsl(stage),

        ShaderTarget.SpirV => throw new InvalidOperationException(
            "Binary SPIR-V is written directly as bytes."),

        _ => throw new ArgumentOutOfRangeException(
            nameof(target),
            target,
            "Unsupported target.")
    };
}

static string GetExtension(ShaderTarget target)
{
    return target switch
    {
        ShaderTarget.SpirV => ".spv",
        ShaderTarget.Wgsl => ".wgsl",
        ShaderTarget.Cpp => ".cpp",
        ShaderTarget.Glsl => ".glsl",
        ShaderTarget.GlslEs => ".gles",
        ShaderTarget.Hlsl => ".hlsl",
        ShaderTarget.Msl => ".msl",

        _ => throw new ArgumentOutOfRangeException(
            nameof(target),
            target,
            "Unsupported target.")
    };
}

// Si ShadowDusk no puede compilar un target, el método generado lanza con el motivo
// en lugar de abortar todo el comando "add".
static string BuildEngineBody(string description, Func<byte[]> build, string indentation, string returnPrefix, bool text = false)
{
    try
    {
        byte[] bytes = build();

        if (text && bytes.Length <= 4096)
        {
            string value = System.Text.Encoding.UTF8.GetString(bytes);
            var literalBuilder = new StringBuilder();
            literalBuilder.AppendLine($"{indentation}{returnPrefix.TrimEnd()}");
            AppendRawStringLiteral(literalBuilder, value, $"{indentation}    ");
            return literalBuilder.ToString().TrimEnd('\r', '\n') + ";";
        }

        string base64 = Convert.ToBase64String(bytes);
        string expression = $"global::System.Convert.FromBase64String(\"{base64}\")";

        if (text)
        {
            expression = $"global::System.Text.Encoding.UTF8.GetString({expression})";
        }

        return $"{indentation}{returnPrefix}{expression};";

    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"{description}: {exception.Message}");

        string message = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
            $"{description}: {exception.Message}",
            quote: true);

        return $"{indentation}throw new global::System.NotSupportedException({message});";
    }
}

static void AppendPluginMethod(
    StringBuilder builder,
    string shaderType,
    CompiledCode compiledCode,
    Plugin plugin)
{
    PluginMetadata metadata = plugin.Metadata;
    bool hasOptions = metadata.Options.Length != 0 && !string.IsNullOrEmpty(metadata.OptionsEnum);
    string returnType = metadata.Text ? "string" : "byte[]";

    if (!hasOptions)
    {
        builder
            .AppendLine($"    public static {returnType} {metadata.MethodName}(this {shaderType} _shader)")
            .AppendLine("    {")
            .AppendLine(BuildEngineBody(
                $"{compiledCode.CSharpFullClassName}.{metadata.MethodName}",
                () => plugin.Backend.Compile(compiledCode, 0),
                "        ",
                "return ",
                metadata.Text))
            .AppendLine("    }")
            .AppendLine();
        return;
    }

    builder
        .AppendLine($"    public static {returnType} {metadata.MethodName}(")
        .AppendLine($"        this {shaderType} _shader,")
        .AppendLine($"        global::YotsubaShader.{metadata.OptionsEnum} {metadata.OptionsParameterName})")
        .AppendLine("    {")
        .AppendLine($"        switch ({metadata.OptionsParameterName})")
        .AppendLine("        {");

    // Las opciones que producen exactamente los mismos bytes comparten un solo literal.
    var bodies = new List<(string Body, List<PluginOption> Options)>();

    foreach (PluginOption option in metadata.Options)
    {
        if (!AppliesTo(option, compiledCode))
        {
            // La opción no corresponde a las etapas de este shader: se genera un case que lanza, sin pedirle al
            // backend que falle (no es un error de compilación del proyecto).
            string description = $"{compiledCode.CSharpFullClassName}.{metadata.MethodName}({option.Name})";
            string message = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
                $"{description}: The shader has none of the stages required by {option.Name} ({string.Join(", ", option.Stages)}).",
                quote: true);

            builder
                .AppendLine($"            case global::YotsubaShader.{metadata.OptionsEnum}.{option.Name}:")
                .AppendLine($"                throw new global::System.NotSupportedException({message});");
            continue;
        }

        string body = BuildEngineBody(
            $"{compiledCode.CSharpFullClassName}.{metadata.MethodName}({option.Name})",
            () => plugin.Backend.Compile(compiledCode, option.Value),
            "                ",
            "return ",
            metadata.Text);

        int existing = bodies.FindIndex(entry => entry.Body == body);

        if (existing >= 0)
        {
            bodies[existing].Options.Add(option);
        }
        else
        {
            bodies.Add((body, [option]));
        }
    }

    foreach ((string body, List<PluginOption> options) in bodies)
    {
        foreach (PluginOption option in options)
        {
            builder.AppendLine(
                $"            case global::YotsubaShader.{metadata.OptionsEnum}.{option.Name}:");
        }

        builder.AppendLine(body);
    }

    builder
        .AppendLine("            default:")
        .AppendLine("                throw new global::System.ArgumentOutOfRangeException(")
        .AppendLine($"                    nameof({metadata.OptionsParameterName}),")
        .AppendLine($"                    {metadata.OptionsParameterName},")
        .AppendLine($"                    \"Unsupported option for {metadata.MethodName}.\");")
        .AppendLine("        }")
        .AppendLine("    }")
        .AppendLine();
}

static void AppendToWgslMethod(StringBuilder builder, string shaderType, string wgsl)
{
    builder
        .AppendLine($"    public static string ToWgsl(this {shaderType} _shader)")
        .AppendLine("    {")
        .AppendLine("        return \"\"\"")
        .AppendLine(wgsl.TrimEnd())
        .AppendLine("\"\"\";")
        .AppendLine("    }")
        .AppendLine();
}

// La versión pedida con `--target nombre:versión` (Args ya garantiza que `add` lleva como mucho una por destino).
static ShaderVersion? VersionOf(Args parameters, ShaderTarget target) =>
    parameters.Targets.FirstOrDefault(request => request.Target == target).Version;

static void AppendToSpirVMethod(
    StringBuilder builder,
    string shaderType,
    byte[] spirv)
{
    string base64 = Convert.ToBase64String(spirv);

    builder
        .AppendLine(
            $"    public static byte[] ToSpirV(this {shaderType} _shader)")
        .AppendLine("    {")
        .AppendLine(
            $"        return global::System.Convert.FromBase64String(\"{base64}\");")
        .AppendLine("    }")
        .AppendLine();
}
static void AppendTranspilationMethod(
    StringBuilder builder,
    string shaderType,
    CompiledCode compiledCode,
    string methodName,
    Func<Stage, string> getTranspilation,
    bool requested)
{
    builder
        .AppendLine($"    public static string {methodName}(")
        .AppendLine($"        this {shaderType} _shader,")
        .AppendLine(
            "        global::YotsubaShader.Language.Stage stage)")
        .AppendLine("    {")
        .AppendLine("        return stage switch")
        .AppendLine("        {");

    foreach (Stage irStage in GetStages(compiledCode)
                 .OrderBy(stage => stage))
    {
        builder.AppendLine(
            $"            global::YotsubaShader.Language.Stage.{irStage} =>");

        string transpilation;

        try
        {
            transpilation = getTranspilation(irStage);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Ese stage no se puede expresar en ese lenguaje (double en GLSL ES, PrimitiveId en MSL 1.2...): el método
            // lanza con el motivo y el resto del archivo se genera igual. Sólo es un error si se pidió ese destino.
            string description = $"{compiledCode.CSharpFullClassName}.{methodName}({irStage}): {exception.Message}";
            Console.Error.WriteLine(requested ? description : $"Warning: {description}");

            if (requested)
            {
                Environment.ExitCode = 1;
            }

            string message = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(description, quote: true);
            builder.AppendLine($"                throw new global::System.NotSupportedException({message}),");
            continue;
        }

        AppendRawStringLiteral(
            builder,
            transpilation,
            "                ");

        builder.AppendLine(",");
    }

    builder
        .AppendLine(
            "            _ => throw new global::System.ArgumentOutOfRangeException(")
        .AppendLine("                nameof(stage),")
        .AppendLine("                stage,")
        .AppendLine(
            $"                \"Unsupported stage for {methodName}.\"),")
        .AppendLine("        };")
        .AppendLine("    }")
        .AppendLine();
}

static void AppendRawStringLiteral(
    StringBuilder builder,
    string value,
    string indentation)
{
    if (value.Length == 0)
    {
        builder.AppendLine($"{indentation}\"\"");
        return;
    }

    value = value
        .Replace("\r\n", "\n")
        .Replace('\r', '\n');

    int quoteCount = 3;
    string delimiter = new('"', quoteCount);

    while (value.Contains(delimiter, StringComparison.Ordinal))
    {
        quoteCount++;
        delimiter = new string('"', quoteCount);
    }

    builder
        .Append(indentation)
        .Append(delimiter)
        .AppendLine();

    bool endsWithNewLine =
        value.EndsWith("\n", StringComparison.Ordinal);

    string[] lines = value.Split('\n');

    int lineCount = endsWithNewLine
        ? lines.Length - 1
        : lines.Length;

    for (int index = 0; index < lineCount; index++)
    {
        builder
            .Append(indentation)
            .AppendLine(lines[index]);
    }

    builder
        .Append(indentation)
        .Append(delimiter)
        .AppendLine();
}

static void AppendThrowingMethod(StringBuilder builder, string returnType, string methodName, string shaderType, string description)
{
    string message = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(description, quote: true);

    builder
        .AppendLine($"    public static {returnType} {methodName}(this {shaderType} _shader)")
        .AppendLine("    {")
        .AppendLine($"        throw new global::System.NotSupportedException({message});")
        .AppendLine("    }")
        .AppendLine();
}

// Un archivo de una ejecución anterior que ahora no se pudo generar no debe quedarse como si estuviera al día.
static void DeleteStale(string path)
{
    try
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
}

static string TargetName(ShaderTarget target) => target switch
{
    ShaderTarget.SpirV => "spirv",
    ShaderTarget.Hlsl => "hlsl",
    ShaderTarget.Glsl => "glsl",
    ShaderTarget.GlslEs => "gles",
    ShaderTarget.Msl => "msl",
    ShaderTarget.Cpp => "cpp",
    ShaderTarget.Wgsl => "wgsl",
    _ => target.ToString().ToLowerInvariant()
};
