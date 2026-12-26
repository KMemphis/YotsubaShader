<p align="center">
  <img src="assets/Yotsuba%20Hybrid%20Logo.webp" alt="Yotsuba Shader" width="200">
</p>

# YotsubaShader

**Write shaders in C# and compile them to the backend you need.**

[Website](https://yotsubashader.com) · [Documentation](https://learn.yotsubashader.com) · [Playground](https://yotsubashader.com/playground/) · [Releases](https://github.com/KMemphis/YotsubaShader/releases)

## Compiles to

| Graphics APIs | Engines (plugins) |
| --- | --- |
| SPIR-V (Vulkan), HLSL (DirectX), GLSL, GLSL ES, Metal (MSL), WGSL (WebGPU), CUDA, C++ | MonoGame, KNI, FNA, Godot, Unity |

Vertex, fragment and compute stages. Write in the vocabulary you already know (HLSL, GLSL, Metal, Vulkan or WGSL style); the output target is chosen separately when you compile.

## Support the project

YotsubaShader is free and open source under the MIT license. If it saves you time or you want to see it grow, you can support its development with a donation:

- **[GitHub Sponsors](https://github.com/sponsors/KMemphis):** one-time or monthly.
- **[Ko-fi](https://ko-fi.com/YOUR_USERNAME):** one-time, no GitHub account needed.

Donations help pay for the time spent on the compiler, new targets, engine plugins and documentation. They are entirely optional: every feature stays available to everyone.

Can't donate? Starring the repository, reporting bugs and sharing the project help too.

<details>
<summary>Versión en español</summary>

YotsubaShader es gratuito y de código abierto bajo la licencia MIT. Si te ahorra tiempo o quieres verlo crecer, puedes apoyar su desarrollo con una donación:

- **[GitHub Sponsors](https://github.com/sponsors/KMemphis):** única o mensual.
- **[Ko-fi](https://ko-fi.com/YOUR_USERNAME):** única, sin necesidad de una cuenta de GitHub.

Las donaciones ayudan a costear el tiempo dedicado al compilador, los nuevos targets, los plugins para engines y la documentación. Son totalmente opcionales: todas las funciones seguirán disponibles para todos.

¿No puedes donar? Darle una estrella al repositorio, reportar errores y compartir el proyecto también ayuda.

</details>

## Example

The same shader written in two styles. Both compile to any target.

**HLSL style**

```csharp
using YotsubaShader.Language;
using YotsubaShader.HlslSyntax;
using YotsubaShader.HlslSyntax.Types;
using YotsubaShader.HlslSyntax.Resources;
using static YotsubaShader.HlslSyntax.Methods.Constructors;

namespace MyShaders;

public struct Globals
{
    public float2 Resolution;
}

public struct VertexOutput
{
    [SV_Position]
    public float4 Position;
}

public class Gradient
{
    [cbuffer, register(RegisterPrefix.b, 0)]
    public Globals Params;

    [ShaderStage(Stage.Vertex)]
    public VertexOutput Vertex([SV_VertexID] uint id)
    {
        float4 position;
        position.X = ((id << 1) & 2) * 2.0f - 1.0f;
        position.Y = (id & 2) * 2.0f - 1.0f;
        position.Z = 0.0f;
        position.W = 1.0f;

        VertexOutput output;
        output.Position = position;
        return output;
    }

    [ShaderStage(Stage.Fragment)]
    [return: SV_Target]
    public float4 Fragment([SV_Position] float4 fragCoord)
    {
        return float4(fragCoord.X / Params.Resolution.X, fragCoord.Y / Params.Resolution.Y, 0.5f, 1.0f);
    }
}
```

**GLSL style**

```csharp
using YotsubaShader.Language;
using YotsubaShader.GlslSyntax;
using YotsubaShader.GlslSyntax.Types;
using YotsubaShader.GlslSyntax.Resources;
using static YotsubaShader.GlslSyntax.Methods.Constructors;

namespace MyShaders;

public struct Globals
{
    public vec2 Resolution;
}

public struct VertexOutput
{
    [gl_Position]
    public vec4 Position;
}

public class Gradient
{
    [uniform, layout(0, 0)]
    public Globals Params;

    [ShaderStage(Stage.Vertex)]
    public VertexOutput Vertex([gl_VertexIndex] uint id)
    {
        vec4 position;
        position.X = ((id << 1) & 2) * 2.0f - 1.0f;
        position.Y = (id & 2) * 2.0f - 1.0f;
        position.Z = 0.0f;
        position.W = 1.0f;

        VertexOutput output;
        output.Position = position;
        return output;
    }

    [ShaderStage(Stage.Fragment)]
    public vec4 Fragment([gl_FragCoord] vec4 fragCoord)
    {
        return vec4(fragCoord.X / Params.Resolution.X, fragCoord.Y / Params.Resolution.Y, 0.5f, 1.0f);
    }
}
```

**Compile it**

```bash
dotnet tool install -g YotsubaShader.Compiler.CLI

yotsuba compile MyShaders/MyShaders.csproj --target spirv --target glsl --target hlsl --output out
```

```text
MyShaders/out/MyShaders/
├── Gradient.spv              # SPIR-V, every stage in one file
├── Gradient.Vertex.glsl
├── Gradient.Fragment.glsl
├── Gradient.Vertex.hlsl
└── Gradient.Fragment.hlsl
```

Engine targets are plugins: `yotsuba plugin install godot`, then `--target godot`.

## Use it from your C# project

Instead of writing files, `yotsuba add` embeds the compiled shaders in your project, so your program asks for them by name and the C# compiler checks the name.

```bash
yotsuba add MyShaders/MyShaders.csproj --target spirv
```

This writes `YotsubaShader.g.cs` next to the `.csproj`. Every shader class gets extension methods that return the compiled shader:

```csharp
using YotsubaShader;
using YotsubaShader.Language;

var gradient = new MyShaders.Gradient();

byte[] spirv = gradient.ToSpirV();                    // Vulkan
string vertex = gradient.ToGlsl(Stage.Vertex);        // OpenGL
string fragment = gradient.ToGlsl(Stage.Fragment);
string hlsl = gradient.ToHlsl(Stage.Fragment);        // DirectX
```

Nothing is read from disk at run time: the shaders are embedded in the generated file. If you rename or delete `Gradient`, your program stops compiling until you fix the calls.

Engine plugins add their own method. For example, with `--target monogame`:

```csharp
byte[] effect = gradient.ToMGFX(MonoGamePlatform.DesktopGL);
```

To run `add` automatically on every build, see the [`add` reference](https://learn.yotsubashader.com/en/reference/add/).

## Get started

- **[Yotsuba Shader Hub](https://github.com/KMemphis/YotsubaShader/releases/latest):** desktop app with guided setup, 100 example shaders and a live preview.
- **[Documentation](https://learn.yotsubashader.com):** tutorial, attribute reference, CLI and plugins.
- **AI assistants:** `yotsuba mcp` starts a built-in MCP server.

## Build from source

Requires the .NET 8 SDK.

```bash
git clone --recurse-submodules https://github.com/KMemphis/YotsubaShader.git
dotnet build YotsubaShader.sln
```

## About this project and AI

**This project was not created by AI.** Its author, the copyright holder, is an expert in the SPIR-V format. It began as an experiment: could an API for building SPIR-V by calling C# functions work? The goal was a set of helper methods to create variables, methods, stages and types in SPIR-V. Along the way a bigger question came up: *what if I try to compile C# to SPIR-V?*

The author is Dominican and their native language is Spanish, not English. To reduce spelling mistakes, **commit messages are generated by AI**. The code itself is developed the classic way. AI plays a secondary role, limited to chores that add no value, such as reorganizing folders, adding copyright headers to every file and cleaning up the repository.

The creator's position on AI is to try not to use it to write code, but only as a source of consultation and research for building plugins that let Yotsuba Shader compile to non-standard targets, such as commercial game engines.

**The one exception is the Godot plugin, which is vibe-coded.** It came out of an experiment that required fast iteration to see whether it was worth it, since Godot uses an altered GLSL format. Its code was carefully reviewed before being included.

<details>
<summary>Versión en español</summary>

**Este proyecto no fue creado por IA.** Su autor, el titular del copyright, es un experto en el formato SPIR-V. Todo empezó como un experimento: ¿era posible crear una API para construir SPIR-V llamando funciones en C#? La meta era crear métodos *helpers* para crear variables, métodos, stages y tipos en SPIR-V, pero al final surgió la pregunta: *¿y si trato de compilar C# a SPIR-V?*

El autor es dominicano y su lenguaje nativo es el español, no el inglés. Para reducir las faltas de ortografía, **los mensajes de commit son generados por IA**. En cuanto al código, se mantiene el desarrollo clásico, y la IA pasa a un segundo plano, limitándose a tareas secundarias que no aportan valor, como reorganizar carpetas, agregar el copyright a cada uno de los archivos, limpiar el repositorio, etc.

La posición del creador sobre el uso de la IA es tratar de no usarla para escribir código, sino solo como fuente de consulta e investigación para añadir plugins para que Yotsuba Shader pueda compilar a destinos no estándar, como los game engines comerciales.

**El plugin de Godot es el único *vibe-coded*.** Fue parte de un experimento donde se requería iterar para ver si valía la pena, ya que usa un formato GLSL alterado. Su código fue revisado minuciosamente antes de incluirlo.

</details>

## Contributing

Contributions are welcome. For design changes, open an issue first with the problem, your proposal and a motivating shader example. See [CONTRIBUTING.md](CONTRIBUTING.md).

**This project will not accept vibe-coded contributions.** You may use AI to learn and expand your knowledge before proposing a solution in a commit. The shader world is a niche, and it is understandable that there are no free experts available to teach you. But AI is there to help you learn, not to do the work for you. It is your responsibility.

<details>
<summary>Versión en español</summary>

**Este proyecto no aceptará código *vibe-coded* por IA.** Puedes usarla para aprender y ampliar tu conocimiento antes de proponer una solución en un commit, ya que es entendible que el mundo de los shaders es un nicho y no hay expertos gratuitos disponibles para enseñarte, pero no para que ella haga el trabajo por ti. Es tu responsabilidad.

</details>

## License

[MIT](LICENSE). Third-party notices in [NOTICE](NOTICE). The name and logo are not covered by the license; see [assets/README.md](assets/README.md).
