// Tarea de MSBuild que genera Math.g.cs, Intrinsic.g.cs y Placeholders.g.cs a partir del JSON de una sintaxis.
// MSBuild la compila sola (RoslynCodeTaskFactory) desde Intrinsics.targets: no hace falta Python ni otro proyecto.
// Este archivo NO forma parte de ninguna librería; solo lo usa el build.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;

public class GenerateIntrinsics : Microsoft.Build.Utilities.Task
{
    [Required] public string JsonFile { get; set; }
    [Required] public string OutputDirectory { get; set; }

    /// <summary>Ruta a Intrinsic.cs. Si existe, sus valores sustituyen a "knownIntrinsics" del JSON.</summary>
    public string EnumFile { get; set; }

    static readonly HashSet<string> Keywords = new HashSet<string>((
        "abstract as base bool break byte case catch char checked class const continue decimal default delegate do " +
        "double else enum event explicit extern false finally fixed float for foreach goto if implicit in int " +
        "interface internal is lock long namespace new null object operator out override params private protected " +
        "public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true " +
        "try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '));

    public override bool Execute()
    {
        try
        {
            var data = (Dictionary<string, object>)new Json(File.ReadAllText(JsonFile)).Parse();
            var known = new HashSet<string>(
                !string.IsNullOrEmpty(EnumFile) && File.Exists(EnumFile)
                    ? ReadEnum(EnumFile)
                    : List(data, "knownIntrinsics").Select(v => (string)v));

            Directory.CreateDirectory(OutputDirectory);
            string jsonName = Path.GetFileName(JsonFile);

            // Constructores y operadores de los vectores de Types/ (structs [Vector] declarados partial).
            // Lo mismo para las matrices [Matrix] de float, double o half.
            string language = Str(data, "language") ?? "";
            string typesDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(JsonFile)), "Types");
            List<Vec> vectors = ReadVectors(typesDir, language == "WGSL");
            List<Mat> matrices = ReadMatrices(typesDir, vectors);

            // Los cuerpos de CPU de Math e Intrinsic dependen de esos vectores y matrices.
            var cpu = new CpuBodies(data, vectors, ReadMatrices(typesDir, vectors, true));
            Write("Math.g.cs", ClassFile(data, "Math", jsonName, known, cpu));
            Write("Intrinsic.g.cs", ClassFile(data, "Intrinsic", jsonName, known, cpu));
            Write("CpuHelpers.g.cs", HelpersFile(Str(data, "namespace"), jsonName));
            Write("CpuCoverage.txt", CoverageReport(language, cpu));
            Write("Placeholders.g.cs", PlaceholdersFile(data, jsonName));
            Write("Vectors.g.cs", VectorsFile(vectors, language, jsonName));
            Write("Matrices.g.cs", MatricesFile(matrices, vectors, language, jsonName));
            Write("Constructors.g.cs", ConstructorsFile(vectors, matrices, language, Str(data, "namespace"), jsonName));
            return true;
        }
        catch (Exception e)
        {
            Log.LogError("GenerateIntrinsics: no se pudo generar desde '{0}': {1}", JsonFile, e.Message);
            return false;
        }
    }

    void Write(string name, string content)
    {
        string path = Path.Combine(OutputDirectory, name);
        if (!File.Exists(path) || File.ReadAllText(path) != content)
            File.WriteAllText(path, content, new UTF8Encoding(false));
        else
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow); // mantiene al día la comprobación incremental
    }

    static IEnumerable<string> ReadEnum(string path)
    {
        string text = File.ReadAllText(path);
        int start = text.IndexOf("enum Intrinsic", StringComparison.Ordinal);
        if (start < 0) return Enumerable.Empty<string>();
        string body = Regex.Replace(text.Substring(start), @"//.*", "");
        return Regex.Matches(body, @"\b([A-Z]\w*)\s*,").Cast<Match>().Select(m => m.Groups[1].Value);
    }

    // ---------------------------------------------------------------- helpers de acceso al JSON
    static string Str(Dictionary<string, object> d, string key)
    {
        object v;
        return d.TryGetValue(key, out v) ? v as string : null;
    }

    static List<object> List(Dictionary<string, object> d, string key)
    {
        object v;
        return d.TryGetValue(key, out v) && v is List<object> ? (List<object>)v : new List<object>();
    }

    static string Esc(string name) { return Keywords.Contains(name) ? "@" + name : name; }

    static string TypeName(string key) { int i = key.IndexOf('<'); return i < 0 ? key : key.Substring(0, i); }

    static string[] TypeParams(string key)
    {
        int i = key.IndexOf('<');
        if (i < 0) return new string[0];
        return key.Substring(i + 1, key.Length - i - 2).Split(',').Select(p => p.Trim()).ToArray();
    }

    const string Header =
        "// <auto-generated>\n" +
        "//   Generado al compilar por GenerateIntrinsics a partir de {0}.\n" +
        "//   No lo edites a mano: cambia el JSON y vuelve a compilar.\n" +
        "// </auto-generated>\n";

    // ---------------------------------------------------------------- usings y alias de tipos
    static List<string> Usings(Dictionary<string, object> data)
    {
        var types = (Dictionary<string, object>)data["types"];
        string placeholderNs = Str(data, "placeholderNamespace");
        var aliases = new List<string>();
        var namespaces = new SortedSet<string>(StringComparer.Ordinal);
        bool needsPlaceholderNs = false;

        foreach (var pair in types)
        {
            string name = TypeName(pair.Key);
            string target = pair.Value as string;
            if (TypeParams(pair.Key).Length > 0)
            {
                // C# no permite alias de genéricos abiertos: se importa el namespace del tipo.
                if (target != null)
                {
                    string open = target.Substring(0, target.IndexOf('<'));
                    namespaces.Add(open.Substring(0, open.LastIndexOf('.')));
                }
                else needsPlaceholderNs = true;
                continue;
            }
            string full = target ?? placeholderNs + "." + name;
            aliases.Add("using " + Esc(name) + " = " + string.Join(".", full.Split('.').Select(Esc)) + ";");
        }

        var lines = new List<string> { "using System;", "using YotsubaShader.Concepts.Methods;" };
        lines.AddRange(namespaces.Select(ns => "using " + ns + ";"));
        if (needsPlaceholderNs) lines.Add("using " + placeholderNs + ";");
        lines.Add("using Intrinsics = YotsubaShader.Concepts.Methods.Intrinsic;");
        if (aliases.Count > 0)
        {
            lines.Add("");
            lines.Add("// Tipos usados en las firmas. El destino sale del campo \"types\" del JSON.");
            lines.AddRange(aliases);
        }
        return lines;
    }

    // ---------------------------------------------------------------- un método
    static void Method(List<string> lines, Dictionary<string, object> overload, HashSet<string> known, string klass, CpuBodies cpu)
    {
        const string I = "        ";
        string intrinsic = Str(overload, "intrinsic");
        if (intrinsic != null && known.Contains(intrinsic))
            lines.Add(I + "[IntrinsicMethod(Intrinsics." + intrinsic + ")]");
        else if (intrinsic != null)
            lines.Add(I + "// TODO: falta Intrinsic." + intrinsic + " en el enum; al añadirlo, el atributo aparece solo.");
        else
            lines.Add(I + "// TODO: sin valor de Intrinsic asignado.");

        var parameters = new List<string>();
        foreach (Dictionary<string, object> p in List(overload, "params"))
        {
            string modifier = Str(p, "modifier");
            parameters.Add((modifier != null ? modifier + " " : "") + Str(p, "type") + " " + Esc(Str(p, "name")));
        }
        var typeParams = List(overload, "typeParams").Select(t => (string)t).ToList();
        string generic = typeParams.Count > 0 ? "<" + string.Join(", ", typeParams) + ">" : "";

        lines.Add(I + "public static " + Str(overload, "returns") + " " + Esc(Str(overload, "name")) + generic +
                  "(" + string.Join(", ", parameters) + ")");
        foreach (string tp in typeParams) lines.Add(I + "    where " + tp + " : unmanaged");
        lines.Add(I + "{");
        List<string> body = cpu.Body(klass, overload);
        if (body == null)
            lines.Add(I + "    throw new NotSupportedException(\"" + Str(overload, "name") + " is only available in shader code.\");");
        else
            foreach (string statement in body) lines.Add(I + "    " + statement);
        lines.Add(I + "}");
    }

    // ---------------------------------------------------------------- Math.g.cs / Intrinsic.g.cs
    static string CoverageReport(string language, CpuBodies cpu)
    {
        var lines = new List<string>
        {
            language + ": " + cpu.Implemented + " of " + cpu.Total + " methods have a CPU body; the rest throw NotSupportedException.",
            "",
        };
        lines.AddRange(cpu.Missing);
        lines.Add("");
        return string.Join("\n", lines);
    }

    static string ClassFile(Dictionary<string, object> data, string klass, string jsonName, HashSet<string> known, CpuBodies cpu)
    {
        var lines = new List<string> { string.Format(Header, jsonName).TrimEnd() };
        lines.AddRange(Usings(data));
        lines.Add("");
        lines.Add("namespace " + Str(data, "namespace"));
        lines.Add("{");
        lines.Add("    public static class " + klass);
        lines.Add("    {");

        string section = null;
        foreach (Dictionary<string, object> fn in List(data, "functions"))
        {
            if (Str(fn, "class") != klass) continue;
            if (Str(fn, "section") != section)
            {
                section = Str(fn, "section");
                string bar = "        // " + new string('=', 84);
                lines.Add(bar);
                lines.Add("        // " + section);
                lines.Add(bar);
                lines.Add("");
            }

            var overloads = List(fn, "overloads");
            if (overloads.Count == 0)
            {
                string reason = Str(fn, "note") ?? "sin sobrecargas generables (mira \"skipped\" en el JSON)";
                lines.Add("        // " + Str(fn, "concept") + ": " + reason + ".");
                lines.Add("");
                continue;
            }

            var names = new List<string>();
            foreach (Dictionary<string, object> ov in overloads)
                if (!names.Contains(Str(ov, "name"))) names.Add(Str(ov, "name"));

            lines.Add("        #region " + string.Join(" / ", names) + " — " + Str(fn, "concept"));
            foreach (Dictionary<string, object> ov in overloads)
            {
                lines.Add("");
                Method(lines, ov, known, klass, cpu);
            }
            lines.Add("");
            lines.Add("        #endregion");
            lines.Add("");
        }

        lines.Add("    }");
        lines.Add("}");
        lines.Add("");
        return string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- Placeholders.g.cs
    static string PlaceholdersFile(Dictionary<string, object> data, string jsonName)
    {
        var entries = new List<string>();
        foreach (var pair in (Dictionary<string, object>)data["types"])
        {
            if (pair.Value is string) continue; // ya tiene tipo real
            string name = TypeName(pair.Key);
            string[] typeParams = TypeParams(pair.Key);
            if (typeParams.Length > 0)
                entries.Add("    public struct " + Esc(name) + "<" + string.Join(", ", typeParams) + ">" +
                            string.Concat(typeParams.Select(p => " where " + p + " : unmanaged")) + " { }");
            else
                entries.Add("    public struct " + Esc(name) + " { }");
        }

        var lines = new List<string> { string.Format(Header, jsonName).TrimEnd(), "" };
        if (entries.Count == 0)
        {
            lines.Add("// Todos los tipos del JSON tienen ya un tipo real: no hace falta ningún relleno.");
        }
        else
        {
            lines.Add("// Tipos de relleno: existen solo para que las firmas compilen.");
            lines.Add("// Pon el nombre completo del tipo real en \"types\" del JSON y el relleno desaparece.");
            lines.Add("namespace " + Str(data, "placeholderNamespace"));
            lines.Add("{");
            lines.AddRange(entries);
            lines.Add("}");
        }
        lines.Add("");
        return string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- vectores: constructores y operadores
    //
    // Los tipos [Vector] de Types/ son structs con un campo [VectorComponent(n)] por componente. Aquí se generan:
    //   - Vectors.g.cs: en cada struct (partial), los constructores y los operadores que tienen los lenguajes de
    //     shaders (+ - * / con otro vector o con un escalar, %, & | ^ ~ << >> en enteros, ! & | ^ en bool, y < > <= >=
    //     en HLSL, MSL y WGSL). += -= *= /=... vienen solos con C#.
    //   - Constructors.g.cs: la clase estática Constructors con un método por constructor (float3(x, y, z)...).
    // El compilador reconoce [ConstructorMethod] y [ComponentwiseOperator]; los cuerpos en C# solo sirven en la CPU.

    sealed class Vec
    {
        public string Name;       // float3, vec3
        public string Namespace;
        public string TypeParam;  // "T" en vec3<T>; null si no es genérico
        public string Component;  // float, int, uint, double, bool, System.Half o el parámetro de tipo
        public readonly List<string> Fields = new List<string>();
        public int Size { get { return Fields.Count; } }
        public string Open { get { return "global::" + Namespace + "." + Name; } }
        public string Full { get { return Open + (TypeParam != null ? "<" + TypeParam + ">" : ""); } }
        public string Closed(string component) { return Open + "<" + component + ">"; }
    }

    // Tipo de componente de C# -> nombre del tipo de componente en el IR.
    static readonly Dictionary<string, string> ScalarKinds = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "float", "Float" }, { "int", "Int" }, { "uint", "Uint" }, { "double", "Double" }, { "bool", "Bool" },
        { "System.Half", "Half" },
    };

    // Las conversiones entre vectores solo se generan entre estos (el IR no convierte half ni bool).
    static readonly string[] Convertible = { "float", "int", "uint", "double" };

    const string GpuOnly = "throw new NotSupportedException(\"This operation is only available in shader code.\")";

    static List<Vec> ReadVectors(string typesDir, bool generics)
    {
        var result = new List<Vec>();
        if (!Directory.Exists(typesDir)) return result;

        foreach (string file in Directory.GetFiles(typesDir, "*.cs").OrderBy(f => f, StringComparer.Ordinal))
        {
            string text = File.ReadAllText(file);
            Match ns = Regex.Match(text, @"\bnamespace\s+([\w.]+)");
            Match type = Regex.Match(text, @"\[Vector\]\s*public\s+partial\s+struct\s+(\w+)\s*(?:<\s*(\w+)\s*>)?");
            if (!ns.Success || !type.Success) continue;

            List<Match> fields = Regex.Matches(text, @"\[VectorComponent\((\d+)\)\]\s*public\s+([\w.]+)\s+(\w+)\s*;")
                .Cast<Match>()
                .OrderBy(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                .ToList();
            if (fields.Count < 2 || fields.Select(f => f.Groups[2].Value).Distinct().Count() != 1) continue;

            var vector = new Vec
            {
                Name = type.Groups[1].Value,
                Namespace = ns.Groups[1].Value,
                TypeParam = type.Groups[2].Success ? type.Groups[2].Value : null,
                Component = fields[0].Groups[2].Value,
            };
            if (vector.TypeParam != null && (!generics || vector.Component != vector.TypeParam)) continue;
            if (vector.TypeParam == null && !ScalarKinds.ContainsKey(vector.Component)) continue;

            vector.Fields.AddRange(fields.Select(f => f.Groups[3].Value));
            result.Add(vector);
        }

        return result;
    }

    /// <summary>El vector del mismo tipo de componente y tamaño <paramref name="size"/>, o null.</summary>
    static Vec Sibling(List<Vec> vectors, Vec of, int size)
    {
        return vectors.FirstOrDefault(v => v.Size == size && v.Component == of.Component &&
                                           (v.TypeParam == null) == (of.TypeParam == null));
    }

    /// <summary>Maneras de repartir <paramref name="total"/> componentes en trozos de 1 o más (sin el trozo único).</summary>
    static List<List<int>> Compositions(int total)
    {
        var result = new List<List<int>>();
        Compose(total, new List<int>(), result);
        result.RemoveAll(parts => parts.Count == 1);
        return result;
    }

    static void Compose(int left, List<int> current, List<List<int>> result)
    {
        if (left == 0) { result.Add(new List<int>(current)); return; }
        for (int size = 1; size <= left; size++)
        {
            current.Add(size);
            Compose(left - size, current, result);
            current.RemoveAt(current.Count - 1);
        }
    }

    /// <summary>Un constructor: sus parámetros y, para cada componente del resultado, la expresión que lo llena.</summary>
    sealed class Signature
    {
        public readonly List<string> Parameters = new List<string>();  // "float x", "global::...float2 xy"
        public readonly List<string> Arguments = new List<string>();   // "x", "xy"
        public readonly List<string> Values = new List<string>();      // una por componente: "x", "xy.X"
    }

    /// <summary>
    /// Constructores de un vector de <paramref name="component"/> con los campos <paramref name="fields"/>.
    /// <paramref name="pieceType"/> da el tipo completo de un vector del mismo componente y tamaño k (o null).
    /// </summary>
    static List<Signature> Signatures(List<string> fields, string component, Func<int, string> pieceType,
        Func<int, List<string>> pieceFields, IEnumerable<KeyValuePair<string, List<string>>> conversions)
    {
        var result = new List<Signature>();

        // Un escalar repetido en todos los componentes.
        var splat = new Signature();
        splat.Parameters.Add(component + " value");
        splat.Arguments.Add("value");
        foreach (string unused in fields) splat.Values.Add("value");
        result.Add(splat);

        // Escalares y vectores más pequeños, en orden: (x, y, z), (xy, z), (x, yz)...
        foreach (List<int> parts in Compositions(fields.Count))
        {
            var signature = new Signature();
            int at = 0;
            bool valid = true;
            foreach (int size in parts)
            {
                string name = string.Concat(fields.Skip(at).Take(size).Select(f => f.ToLowerInvariant()));
                name = Esc(name);
                if (size == 1)
                {
                    signature.Parameters.Add(component + " " + name);
                    signature.Values.Add(name);
                }
                else
                {
                    string piece = pieceType(size);
                    if (piece == null) { valid = false; break; }
                    signature.Parameters.Add(piece + " " + name);
                    foreach (string field in pieceFields(size)) signature.Values.Add(name + "." + field);
                }
                signature.Arguments.Add(name);
                at += size;
            }
            if (valid) result.Add(signature);
        }

        // Otro vector del mismo tamaño con otro tipo de componente: cada componente se convierte.
        foreach (KeyValuePair<string, List<string>> source in conversions)
        {
            var signature = new Signature();
            signature.Parameters.Add(source.Key + " v");
            signature.Arguments.Add("v");
            foreach (string field in source.Value) signature.Values.Add("(" + component + ")v." + field);
            result.Add(signature);
        }

        return result;
    }

    static List<Signature> SignaturesOf(List<Vec> vectors, Vec vector)
    {
        var conversions = new List<KeyValuePair<string, List<string>>>();
        if (vector.TypeParam == null && Convertible.Contains(vector.Component))
        {
            foreach (Vec other in vectors)
            {
                if (other.TypeParam == null && other.Size == vector.Size && other.Component != vector.Component &&
                    Convertible.Contains(other.Component))
                {
                    conversions.Add(new KeyValuePair<string, List<string>>(other.Full, other.Fields));
                }
            }
        }

        return Signatures(vector.Fields, vector.Component,
            size => { Vec piece = Sibling(vectors, vector, size); return piece == null ? null : piece.Full; },
            size => Sibling(vectors, vector, size).Fields,
            conversions);
    }

    static string VectorsFile(List<Vec> vectors, string language, string jsonName)
    {
        var lines = new List<string>
        {
            "// <auto-generated>",
            "//   Generado al compilar por GenerateIntrinsics a partir de los vectores de Types/ (" + jsonName + ").",
            "//   No lo edites a mano.",
            "// </auto-generated>",
            "#nullable disable",
            "using System;",
            "using YotsubaShader.Concepts.Methods;",
        };

        bool comparisons = language == "HLSL" || language == "MSL" || language == "WGSL";

        foreach (IGrouping<string, Vec> group in vectors.GroupBy(v => v.Namespace))
        {
            lines.Add("");
            lines.Add("namespace " + group.Key);
            lines.Add("{");
            foreach (Vec vector in group)
            {
                lines.Add("    public partial struct " + vector.Name + (vector.TypeParam != null ? "<" + vector.TypeParam + ">" : ""));
                lines.Add("    {");
                VectorConstructors(lines, vectors, vector);
                VectorOperators(lines, vectors, vector, comparisons);
                lines.Add("    }");
                lines.Add("");
            }
            if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            lines.Add("}");
        }

        lines.Add("");
        return string.Join("\n", lines);
    }

    static void VectorConstructors(List<string> lines, List<Vec> vectors, Vec vector)
    {
        const string I = "        ";
        foreach (Signature signature in SignaturesOf(vectors, vector))
        {
            lines.Add(I + "[ConstructorMethod]");
            lines.Add(I + "public " + vector.Name + "(" + string.Join(", ", signature.Parameters) + ")");
            lines.Add(I + "{");
            for (int i = 0; i < vector.Size; i++) lines.Add(I + "    " + vector.Fields[i] + " = " + signature.Values[i] + ";");
            lines.Add(I + "}");
            lines.Add("");
        }
    }

    static void VectorOperators(List<string> lines, List<Vec> vectors, Vec vector, bool comparisons)
    {
        string c = vector.Component;
        bool generic = vector.TypeParam != null;
        bool isBool = c == "bool";
        bool integer = c == "int" || c == "uint";
        bool negatable = generic || c == "float" || c == "int" || c == "double" || c == "System.Half";

        if (isBool)
        {
            foreach (string op in new[] { "&", "|", "^" }) Binary(lines, vector, op, vector.Full, false);
            Unary(lines, vector, "!");
            return;
        }

        foreach (string op in new[] { "+", "-", "*", "/" }) Binary(lines, vector, op, vector.Full, true);
        if (integer || generic)
        {
            foreach (string op in new[] { "%", "&", "|", "^" }) Binary(lines, vector, op, vector.Full, true);
            Unary(lines, vector, "~");
            Shift(lines, vector, "<<");
            Shift(lines, vector, ">>");
        }
        if (negatable) Unary(lines, vector, "-");

        if (!comparisons) return;
        string boolVector = generic
            ? vector.Closed("bool")
            : vectors.Where(v => v.TypeParam == null && v.Component == "bool" && v.Size == vector.Size).Select(v => v.Full).FirstOrDefault();
        if (boolVector == null) return;
        foreach (string op in new[] { "<", ">", "<=", ">=" }) Binary(lines, vector, op, boolVector, true);
    }

    /// <summary>a op b con dos vectores y, si <paramref name="withScalar"/>, también con un escalar a cada lado.</summary>
    static void Binary(List<string> lines, Vec vector, string op, string result, bool withScalar)
    {
        string v = vector.Full, c = vector.Component;
        Operator(lines, vector, result, op, v + " a, " + v + " b", i => "a." + vector.Fields[i] + " " + op + " b." + vector.Fields[i]);
        if (!withScalar) return;
        Operator(lines, vector, result, op, v + " a, " + c + " b", i => "a." + vector.Fields[i] + " " + op + " b");
        Operator(lines, vector, result, op, c + " a, " + v + " b", i => "a " + op + " b." + vector.Fields[i]);
    }

    static void Shift(List<string> lines, Vec vector, string op)
    {
        string v = vector.Full;
        Operator(lines, vector, v, op, v + " a, " + v + " b", i => "a." + vector.Fields[i] + " " + op + " (int)b." + vector.Fields[i]);
        Operator(lines, vector, v, op, v + " a, int b", i => "a." + vector.Fields[i] + " " + op + " b");
    }

    static void Unary(List<string> lines, Vec vector, string op)
    {
        Operator(lines, vector, vector.Full, op, vector.Full + " a", i => op + "a." + vector.Fields[i]);
    }

    static void Operator(List<string> lines, Vec vector, string result, string op, string parameters, Func<int, string> component)
    {
        const string I = "        ";
        string body = vector.TypeParam != null
            ? GpuOnly
            : "new " + result + "(" + string.Join(", ", Enumerable.Range(0, vector.Size).Select(component)) + ")";
        lines.Add(I + "[ComponentwiseOperator]");
        lines.Add(I + "public static " + result + " operator " + op + "(" + parameters + ") => " + body + ";");
        lines.Add("");
    }

    static string ConstructorsFile(List<Vec> vectors, List<Mat> matrices, string language, string ns, string jsonName)
    {
        var lines = new List<string>
        {
            "// <auto-generated>",
            "//   Generado al compilar por GenerateIntrinsics a partir de los vectores de Types/ (" + jsonName + ").",
            "//   No lo edites a mano.",
            "// </auto-generated>",
            "#nullable disable",
            "using System;",
            "using YotsubaShader.Concepts.Methods;",
            "",
            "namespace " + ns,
            "{",
            "    /// <summary>",
            "    /// Los constructores de los vectores y las matrices con la forma de " + (language.Length > 0 ? language : "la sintaxis") + ": float3(x, y, z), float4(xyz, w), float3(1.0f)...",
            "    /// Cada uno equivale al constructor del tipo (new float3(x, y, z)).",
            "    /// </summary>",
            "    public static class Constructors",
            "    {",
        };

        const string I = "        ";
        foreach (Vec vector in vectors)
        {
            lines.Add(I + "// " + new string('-', 76) + " " + vector.Name);
            lines.Add("");
            foreach (Signature signature in SignaturesOf(vectors, vector))
            {
                string generic = vector.TypeParam != null ? "<" + vector.TypeParam + ">" : "";
                lines.Add(I + "[ConstructorMethod]");
                lines.Add(I + "public static " + vector.Full + " " + Esc(vector.Name) + generic + "(" + string.Join(", ", signature.Parameters) + ")" +
                          (vector.TypeParam != null ? " where " + vector.TypeParam + " : unmanaged" : ""));
                lines.Add(I + "    => new " + vector.Full + "(" + string.Join(", ", signature.Arguments) + ");");
                lines.Add("");
            }

            // WGSL también escribe vec3f, vec3i, vec3u y vec3h para vec3<f32>, vec3<i32>...
            if (vector.TypeParam != null && language == "WGSL")
            {
                foreach (KeyValuePair<string, string> alias in new Dictionary<string, string>
                         { { "f", "float" }, { "i", "int" }, { "u", "uint" }, { "h", "System.Half" } })
                {
                    Vec closed = vector;
                    var conversions = new List<KeyValuePair<string, List<string>>>();
                    if (Convertible.Contains(alias.Value))
                    {
                        foreach (string other in new[] { "float", "int", "uint" })
                        {
                            if (other != alias.Value) conversions.Add(new KeyValuePair<string, List<string>>(closed.Closed(other), closed.Fields));
                        }
                    }

                    List<Signature> signatures = Signatures(closed.Fields, alias.Value,
                        size => { Vec piece = Sibling(vectors, closed, size); return piece == null ? null : piece.Closed(alias.Value); },
                        size => Sibling(vectors, closed, size).Fields,
                        conversions);

                    string target = closed.Closed(alias.Value);
                    foreach (Signature signature in signatures)
                    {
                        bool conversion = signature.Parameters.Count == 1 && signature.Parameters[0].EndsWith(" v");
                        lines.Add(I + "[ConstructorMethod]");
                        lines.Add(I + "public static " + target + " " + closed.Name + alias.Key + "(" + string.Join(", ", signature.Parameters) + ")");
                        lines.Add(I + "    => new " + target + "(" + string.Join(", ", conversion ? signature.Values : signature.Arguments) + ");");
                        lines.Add("");
                    }
                }
            }
        }

        MatrixConstructorMethods(lines, matrices, vectors, language);

        if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
        lines.Add("    }");
        lines.Add("}");
        lines.Add("");
        return string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- matrices: constructores y operadores
    //
    // Los tipos [Matrix] de Types/ son structs con un campo [MatrixColumn(n)] por columna, todas del mismo vector.
    // Solo se generan para las de float, double o half (las demás no son matrices en SPIR-V). En Matrices.g.cs:
    //   - constructores: por columnas (GLSL, MSL, WGSL) o por filas (HLSL), con todos los escalares (por columnas, o
    //     por filas en HLSL), con un escalar en la diagonal (GLSL, MSL) y desde otra matriz (GLSL: mat3(m4)).
    //   - operadores: + - entre matrices, - unario, * con un escalar, / entre un escalar (menos en WGSL), y * como
    //     producto de álgebra lineal con vectores y matrices (menos en HLSL, donde * y / van por componente y el
    //     producto es mul()).
    // El compilador reconoce [ConstructorMethod], [ComponentwiseOperator] y [MatrixProduct].

    sealed class Mat
    {
        public string Name;       // float3x3, mat3, mat3x3
        public string Namespace;
        public string TypeParam;  // "T" en mat3x3<T>; null si no es genérica
        public Vec Column;        // el vector de cada columna (Rows componentes)
        public readonly List<string> Fields = new List<string>();  // C0, C1...
        public int Columns { get { return Fields.Count; } }
        public int Rows { get { return Column.Size; } }
        public string Component { get { return Column.Component; } }
        public string Open { get { return "global::" + Namespace + "." + Name; } }
        public string Full { get { return Open + (TypeParam != null ? "<" + TypeParam + ">" : ""); } }
        public string Closed(string component) { return Open + "<" + component + ">"; }
    }

    /// <summary>Qué constructores y operadores tiene cada lenguaje.</summary>
    sealed class MatrixRules
    {
        public bool RowMajor;      // HLSL: float2x2(m00, m01, m10, m11) y float2x2(fila0, fila1)
        public bool Diagonal;      // mat3(1.0) es la identidad
        public bool Resize;        // mat3(m4), dmat3(m3)
        public bool Product;       // * es el producto de álgebra lineal
        public bool ScalarDivide;  // m / 2.0
        public bool Elementwise;   // HLSL: m * n y m / n por componente

        public static MatrixRules For(string language)
        {
            bool hlsl = language == "HLSL";
            bool glsl = language == "GLSL" || language == "SPIR-V";
            return new MatrixRules
            {
                RowMajor = hlsl,
                Diagonal = glsl || language == "MSL",
                Resize = glsl,
                Product = !hlsl,
                ScalarDivide = language != "WGSL",
                Elementwise = hlsl,
            };
        }
    }

    static readonly string[] MatrixComponents = { "float", "double", "System.Half" };

    static List<Mat> ReadMatrices(string typesDir, List<Vec> vectors, bool anyComponent = false)
    {
        var result = new List<Mat>();
        if (!Directory.Exists(typesDir)) return result;

        foreach (string file in Directory.GetFiles(typesDir, "*.cs").OrderBy(f => f, StringComparer.Ordinal))
        {
            string text = File.ReadAllText(file);
            Match ns = Regex.Match(text, @"\bnamespace\s+([\w.]+)");
            // Las matrices de int, uint y bool no son partial (no llevan operadores): solo se leen para los cuerpos de CPU.
            Match type = Regex.Match(text, (anyComponent ? @"\[Matrix\]\s*public\s+(?:partial\s+)?struct" : @"\[Matrix\]\s*public\s+partial\s+struct") +
                                           @"\s+(\w+)\s*(?:<\s*(\w+)\s*>)?");
            if (!ns.Success || !type.Success) continue;

            List<Match> fields = Regex.Matches(text, @"\[MatrixColumn\((\d+)\)\]\s*public\s+(\w+)\s*(?:<\s*(\w+)\s*>)?\s+(\w+)\s*;")
                .Cast<Match>()
                .OrderBy(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
                .ToList();
            if (fields.Count < 2 || fields.Count > 4) continue;
            if (fields.Select(f => f.Groups[2].Value + "<" + f.Groups[3].Value + ">").Distinct().Count() != 1) continue;

            string typeParam = type.Groups[2].Success ? type.Groups[2].Value : null;
            string columnName = fields[0].Groups[2].Value;
            bool genericColumn = fields[0].Groups[3].Success;
            if ((typeParam != null) != genericColumn) continue;
            if (typeParam != null && fields[0].Groups[3].Value != typeParam) continue;

            Vec column = vectors.FirstOrDefault(v => v.Name == columnName && (v.TypeParam != null) == genericColumn);
            if (column == null || column.Size < 2 || column.Size > 4) continue;
            if (!anyComponent && typeParam == null && !MatrixComponents.Contains(column.Component)) continue;

            var matrix = new Mat
            {
                Name = type.Groups[1].Value,
                Namespace = ns.Groups[1].Value,
                TypeParam = typeParam,
                Column = column,
            };
            matrix.Fields.AddRange(fields.Select(f => f.Groups[4].Value));
            result.Add(matrix);
        }

        return result;
    }

    /// <summary>El tipo de un vector o una matriz, abierto (vec3&lt;T&gt;) o cerrado con un componente (vec3&lt;float&gt;).</summary>
    sealed class Naming
    {
        public string Component;  // float, T...
        public Func<Vec, string> Vector;
        public Func<Mat, string> Matrix;
    }

    static Naming OpenNaming(Mat matrix)
    {
        return new Naming { Component = matrix.Component, Vector = v => v.Full, Matrix = m => m.Full };
    }

    static Naming ClosedNaming(string component)
    {
        return new Naming { Component = component, Vector = v => v.Closed(component), Matrix = m => m.Closed(component) };
    }

    static string NewVector(Naming naming, Vec vector, IEnumerable<string> components)
    {
        return "new " + naming.Vector(vector) + "(" + string.Join(", ", components) + ")";
    }

    /// <summary>Los constructores de una matriz; en cada firma, Values tiene la expresión de cada columna.</summary>
    static List<Signature> MatrixSignatures(Mat matrix, List<Mat> matrices, List<Vec> vectors, MatrixRules rules, Naming naming)
    {
        var result = new List<Signature>();
        string c = naming.Component;
        Vec column = matrix.Column;

        // Un escalar en la diagonal y cero en el resto: mat3(1.0) es la identidad.
        if (rules.Diagonal)
        {
            var diagonal = new Signature();
            diagonal.Parameters.Add(c + " value");
            diagonal.Arguments.Add("value");
            for (int j = 0; j < matrix.Columns; j++)
            {
                int col = j;
                diagonal.Values.Add(NewVector(naming, column,
                    Enumerable.Range(0, matrix.Rows).Select(i => i == col ? "value" : "default(" + c + ")")));
            }
            result.Add(diagonal);
        }

        if (rules.RowMajor)
        {
            // Una fila por argumento: float2x3(float3 r0, float3 r1).
            Vec row = Sibling(vectors, column, matrix.Columns);
            if (row != null)
            {
                var rows = new Signature();
                for (int i = 0; i < matrix.Rows; i++)
                {
                    rows.Parameters.Add(naming.Vector(row) + " r" + i);
                    rows.Arguments.Add("r" + i);
                }
                for (int j = 0; j < matrix.Columns; j++)
                {
                    int col = j;
                    rows.Values.Add(NewVector(naming, column, Enumerable.Range(0, matrix.Rows).Select(i => "r" + i + "." + row.Fields[col])));
                }
                result.Add(rows);
            }
        }
        else
        {
            // Una columna por argumento: mat3(c0, c1, c2).
            var columns = new Signature();
            for (int j = 0; j < matrix.Columns; j++)
            {
                columns.Parameters.Add(naming.Vector(column) + " c" + j);
                columns.Arguments.Add("c" + j);
                columns.Values.Add("c" + j);
            }
            result.Add(columns);
        }

        // Todos los escalares: mNM es el elemento de la columna N y la fila M (en HLSL, de la fila N y la columna M).
        var scalars = new Signature();
        var names = new string[matrix.Columns, matrix.Rows];
        for (int a = 0; a < (rules.RowMajor ? matrix.Rows : matrix.Columns); a++)
        {
            for (int b = 0; b < (rules.RowMajor ? matrix.Columns : matrix.Rows); b++)
            {
                string name = "m" + a + b;
                scalars.Parameters.Add(c + " " + name);
                scalars.Arguments.Add(name);
                if (rules.RowMajor) names[b, a] = name; else names[a, b] = name;
            }
        }
        for (int j = 0; j < matrix.Columns; j++)
        {
            int col = j;
            scalars.Values.Add(NewVector(naming, column, Enumerable.Range(0, matrix.Rows).Select(i => names[col, i])));
        }
        result.Add(scalars);

        // Desde otra matriz: lo que no cabe se corta y lo que falta es la identidad (mat3(m4), mat4(m3), dmat3(m3)).
        if (rules.Resize && matrix.TypeParam == null && Convertible.Contains(matrix.Component))
        {
            foreach (Mat other in matrices)
            {
                if (other == matrix || other.TypeParam != null || !Convertible.Contains(other.Component)) continue;

                var conversion = new Signature();
                conversion.Parameters.Add(other.Full + " m");
                conversion.Arguments.Add("m");
                for (int j = 0; j < matrix.Columns; j++)
                {
                    int col = j;
                    conversion.Values.Add(NewVector(naming, column, Enumerable.Range(0, matrix.Rows).Select(i =>
                        col < other.Columns && i < other.Rows
                            ? "(" + c + ")m." + other.Fields[col] + "." + other.Column.Fields[i]
                            : i == col ? "(" + c + ")1" : "default(" + c + ")")));
                }
                result.Add(conversion);
            }
        }

        return result;
    }

    static string MatricesFile(List<Mat> matrices, List<Vec> vectors, string language, string jsonName)
    {
        var lines = new List<string>
        {
            "// <auto-generated>",
            "//   Generado al compilar por GenerateIntrinsics a partir de las matrices de Types/ (" + jsonName + ").",
            "//   No lo edites a mano.",
            "// </auto-generated>",
            "#nullable disable",
            "using System;",
            "using YotsubaShader.Concepts.Methods;",
        };

        MatrixRules rules = MatrixRules.For(language);
        foreach (IGrouping<string, Mat> group in matrices.GroupBy(m => m.Namespace))
        {
            lines.Add("");
            lines.Add("namespace " + group.Key);
            lines.Add("{");
            foreach (Mat matrix in group)
            {
                lines.Add("    public partial struct " + matrix.Name + (matrix.TypeParam != null ? "<" + matrix.TypeParam + ">" : ""));
                lines.Add("    {");
                MatrixConstructors(lines, matrix, matrices, vectors, rules);
                MatrixOperators(lines, matrix, matrices, vectors, rules);
                if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
                lines.Add("    }");
                lines.Add("");
            }
            if (lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            lines.Add("}");
        }

        lines.Add("");
        return string.Join("\n", lines);
    }

    static string ConstructorAttribute(MatrixRules rules)
    {
        return rules.RowMajor ? "[ConstructorMethod(RowMajor = true)]" : "[ConstructorMethod]";
    }

    static void MatrixConstructors(List<string> lines, Mat matrix, List<Mat> matrices, List<Vec> vectors, MatrixRules rules)
    {
        const string I = "        ";
        foreach (Signature signature in MatrixSignatures(matrix, matrices, vectors, rules, OpenNaming(matrix)))
        {
            lines.Add(I + ConstructorAttribute(rules));
            lines.Add(I + "public " + matrix.Name + "(" + string.Join(", ", signature.Parameters) + ")");
            lines.Add(I + "{");
            for (int j = 0; j < matrix.Columns; j++) lines.Add(I + "    " + matrix.Fields[j] + " = " + signature.Values[j] + ";");
            lines.Add(I + "}");
            lines.Add("");
        }
    }

    /// <summary>La matriz de <paramref name="columns"/> columnas y <paramref name="rows"/> filas para el resultado de un producto.</summary>
    static Mat ProductType(List<Mat> matrices, Mat left, Mat right, int columns, int rows)
    {
        List<Mat> candidates = matrices.Where(m => m.Component == left.Component && (m.TypeParam == null) == (left.TypeParam == null) &&
                                                   m.Columns == columns && m.Rows == rows).ToList();
        if (candidates.Contains(left)) return left;
        if (candidates.Contains(right)) return right;
        return candidates.OrderBy(m => m.Name.Length).ThenBy(m => m.Name, StringComparer.Ordinal).FirstOrDefault();
    }

    static void MatrixOperators(List<string> lines, Mat matrix, List<Mat> matrices, List<Vec> vectors, MatrixRules rules)
    {
        string m = matrix.Full, c = matrix.Component;
        bool generic = matrix.TypeParam != null;
        Func<Func<int, string>, string> build = column =>
            "new " + m + " { " + string.Join(", ", Enumerable.Range(0, matrix.Columns).Select(j => matrix.Fields[j] + " = " + column(j))) + " }";

        // Por componente: cada columna con la operación del vector.
        foreach (string op in new[] { "+", "-" })
        {
            MatrixOperator(lines, generic, "ComponentwiseOperator", m, op, m + " a, " + m + " b", build(j => "a." + matrix.Fields[j] + " " + op + " b." + matrix.Fields[j]));
        }
        MatrixOperator(lines, generic, "ComponentwiseOperator", m, "-", m + " a", build(j => "-a." + matrix.Fields[j]));
        MatrixOperator(lines, generic, "ComponentwiseOperator", m, "*", m + " a, " + c + " b", build(j => "a." + matrix.Fields[j] + " * b"));
        MatrixOperator(lines, generic, "ComponentwiseOperator", m, "*", c + " a, " + m + " b", build(j => "a * b." + matrix.Fields[j]));
        if (rules.ScalarDivide)
        {
            MatrixOperator(lines, generic, "ComponentwiseOperator", m, "/", m + " a, " + c + " b", build(j => "a." + matrix.Fields[j] + " / b"));
        }
        if (rules.Elementwise)
        {
            foreach (string op in new[] { "*", "/" })
            {
                MatrixOperator(lines, generic, "ComponentwiseOperator", m, op, m + " a, " + m + " b", build(j => "a." + matrix.Fields[j] + " " + op + " b." + matrix.Fields[j]));
            }
        }

        if (!rules.Product) return;

        // matriz * vector: la combinación de las columnas con los componentes del vector.
        Vec column = matrix.Column;
        Vec input = Sibling(vectors, column, matrix.Columns);
        if (input == null) return;
        MatrixOperator(lines, generic, "MatrixProduct", column.Full, "*", m + " a, " + input.Full + " b",
            string.Join(" + ", Enumerable.Range(0, matrix.Columns).Select(j => "a." + matrix.Fields[j] + " * b." + input.Fields[j])));

        // vector * matriz: el producto punto del vector con cada columna.
        MatrixOperator(lines, generic, "MatrixProduct", input.Full, "*", column.Full + " a, " + m + " b",
            "new " + input.Full + "(" + string.Join(", ", Enumerable.Range(0, matrix.Columns).Select(j =>
                string.Join(" + ", Enumerable.Range(0, matrix.Rows).Select(i => "a." + column.Fields[i] + " * b." + matrix.Fields[j] + "." + column.Fields[i])))) + ")");

        // matriz * matriz: cada columna del resultado es esta matriz por la columna de la otra.
        foreach (Mat other in matrices)
        {
            if (other.Component != matrix.Component || (other.TypeParam == null) != (matrix.TypeParam == null) || other.Rows != matrix.Columns) continue;
            Mat result = ProductType(matrices, matrix, other, other.Columns, matrix.Rows);
            if (result == null) continue;
            MatrixOperator(lines, generic, "MatrixProduct", result.Full, "*", m + " a, " + other.Full + " b",
                "new " + result.Full + " { " + string.Join(", ", Enumerable.Range(0, other.Columns).Select(j => result.Fields[j] + " = a * b." + other.Fields[j])) + " }");
        }
    }

    static void MatrixOperator(List<string> lines, bool generic, string attribute, string result, string op, string parameters, string body)
    {
        const string I = "        ";
        lines.Add(I + "[" + attribute + "]");
        lines.Add(I + "public static " + result + " operator " + op + "(" + parameters + ") => " + (generic ? GpuOnly : body) + ";");
        lines.Add("");
    }

    /// <summary>Los métodos de Constructors para las matrices (mat3(c0, c1, c2), float2x2(a, b, c, d)...).</summary>
    static void MatrixConstructorMethods(List<string> lines, List<Mat> matrices, List<Vec> vectors, string language)
    {
        const string I = "        ";
        MatrixRules rules = MatrixRules.For(language);
        foreach (Mat matrix in matrices)
        {
            lines.Add(I + "// " + new string('-', 76) + " " + matrix.Name);
            lines.Add("");
            string generic = matrix.TypeParam != null ? "<" + matrix.TypeParam + ">" : "";
            foreach (Signature signature in MatrixSignatures(matrix, matrices, vectors, rules, OpenNaming(matrix)))
            {
                lines.Add(I + ConstructorAttribute(rules));
                lines.Add(I + "public static " + matrix.Full + " " + Esc(matrix.Name) + generic + "(" + string.Join(", ", signature.Parameters) + ")" +
                          (matrix.TypeParam != null ? " where " + matrix.TypeParam + " : unmanaged" : ""));
                lines.Add(I + "    => new " + matrix.Full + "(" + string.Join(", ", signature.Arguments) + ");");
                lines.Add("");
            }

            // WGSL también escribe mat3x3f y mat3x3h para mat3x3<f32> y mat3x3<f16>.
            if (matrix.TypeParam != null && language == "WGSL")
            {
                foreach (KeyValuePair<string, string> alias in new Dictionary<string, string> { { "f", "float" }, { "h", "System.Half" } })
                {
                    string target = matrix.Closed(alias.Value);
                    foreach (Signature signature in MatrixSignatures(matrix, matrices, vectors, rules, ClosedNaming(alias.Value)))
                    {
                        lines.Add(I + ConstructorAttribute(rules));
                        lines.Add(I + "public static " + target + " " + matrix.Name + alias.Key + "(" + string.Join(", ", signature.Parameters) + ")");
                        lines.Add(I + "    => new " + target + "(" + string.Join(", ", signature.Arguments) + ");");
                        lines.Add("");
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- cuerpos para la CPU
    //
    // Los métodos de Math e Intrinsic son intrínsecos: el compilador de shaders mira solo el atributo y los argumentos,
    // nunca el cuerpo. Aquí se les da un cuerpo en C# para que el mismo código también corra en la CPU (pruebas,
    // depuración) sin lanzar una excepción. Lo que no tiene sentido en la CPU sigue lanzando NotSupportedException.
    //
    // El resultado se calcula componente a componente sobre los campos de los vectores (X, Y...) y de las matrices
    // (C0.X...); la tabla Kernels dice, por valor del enum Intrinsic, cómo se calcula un componente.

    /// <summary>La forma de un tipo de una firma: escalar, vector o matriz, y el tipo de sus componentes.</summary>
    sealed class Shape
    {
        public string Type;       // como aparece en la firma: float3, vec3<float>
        public char Kind;         // 'v' void, 's' escalar, 'V' vector, 'M' matriz
        public string Elem;       // float, int, uint, double, bool o global::System.Half
        public Vec Vec;
        public Mat Mat;
        public int Count { get { return Kind == 's' ? 1 : Kind == 'V' ? Vec.Size : Kind == 'M' ? Mat.Columns * Mat.Rows : 0; } }
        public int Rows { get { return Kind == 'M' ? Mat.Rows : Kind == 'V' ? Vec.Size : 1; } }
        public int Cols { get { return Kind == 'M' ? Mat.Columns : 1; } }
        public bool IsFloat { get { return Elem == "float" || Elem == "double" || Elem == "global::System.Half"; } }
        public bool IsInt { get { return Elem == "int" || Elem == "uint"; } }
    }

    /// <summary>Un parámetro ya resuelto.</summary>
    sealed class Arg
    {
        public string Name;
        public string Modifier;   // null, ref, out, in
        public Shape Shape;
    }

    delegate string Kernel(string re, string[] a, string ae);

    sealed class CpuBodies
    {
        readonly Dictionary<string, object> _types;
        readonly List<Vec> _vectors;
        readonly List<Mat> _matrices;
        readonly string _language;
        readonly Dictionary<string, Kernel> _kernels = new Dictionary<string, Kernel>(StringComparer.Ordinal);
        List<string> _typeParams = new List<string>();

        public int Implemented;
        public int Total;
        public readonly List<string> Missing = new List<string>();

        public CpuBodies(Dictionary<string, object> data, List<Vec> vectors, List<Mat> matrices)
        {
            _types = (Dictionary<string, object>)data["types"];
            _vectors = vectors;
            _matrices = matrices;
            _language = Str(data, "language") ?? "";
            RegisterKernels();
        }

        // ------------------------------------------------------------ resolver tipos
        static string ScalarOf(string name)
        {
            switch (name)
            {
                case "float": case "double": case "int": case "uint": case "bool": return name;
                default: return null;
            }
        }

        string ElemOf(string name)
        {
            string scalar = ScalarOf(name);
            if (scalar != null) return scalar;
            if (_typeParams.Contains(name)) return name; // T de un método genérico (select<T>)
            object target;
            if (_types.TryGetValue(name, out target) && (target as string) == "System.Half") return "global::System.Half";
            return null;
        }

        static string ElemOfComponent(string component)
        {
            return component == "System.Half" ? "global::System.Half" : component;
        }

        public Shape Resolve(string type, IEnumerable<string> typeParams)
        {
            if (type == "void") return new Shape { Type = type, Kind = 'v' };
            string elem = ElemOf(type);
            if (elem != null) return new Shape { Type = type, Kind = 's', Elem = elem };

            Match generic = Regex.Match(type, @"^(\w+)<(.+)>$");
            if (generic.Success)
            {
                string argument = ElemOf(generic.Groups[2].Value.Trim());
                if (argument == null) return null;
                string open = generic.Groups[1].Value;
                Vec vec = _vectors.FirstOrDefault(v => v.TypeParam != null && v.Name == open);
                if (vec != null) return new Shape { Type = type, Kind = 'V', Elem = argument, Vec = vec };
                Mat mat = _matrices.FirstOrDefault(m => m.TypeParam != null && m.Name == open);
                if (mat != null) return new Shape { Type = type, Kind = 'M', Elem = argument, Mat = mat, Vec = mat.Column };
                return null;
            }

            object full;
            if (!_types.TryGetValue(type, out full) || !(full is string)) return null;
            string name = (string)full;
            Vec vector = _vectors.FirstOrDefault(v => v.TypeParam == null && v.Namespace + "." + v.Name == name);
            if (vector != null) return new Shape { Type = type, Kind = 'V', Elem = ElemOfComponent(vector.Component), Vec = vector };
            Mat matrix = _matrices.FirstOrDefault(m => m.TypeParam == null && m.Namespace + "." + m.Name == name);
            if (matrix != null) return new Shape { Type = type, Kind = 'M', Elem = ElemOfComponent(matrix.Component), Mat = matrix, Vec = matrix.Column };
            return null;
        }

        string ColumnType(Shape matrix)
        {
            return matrix.Mat.TypeParam != null ? matrix.Mat.Column.Closed(matrix.Elem) : matrix.Mat.Column.Open;
        }

        /// <summary>Los componentes de un valor, en orden de columnas: x, x.X, x.C0.X...</summary>
        static List<string> Comps(Shape s, string e)
        {
            var list = new List<string>();
            if (s.Kind == 's') list.Add(e);
            else if (s.Kind == 'V') foreach (string f in s.Vec.Fields) list.Add(e + "." + f);
            else if (s.Kind == 'M')
                foreach (string c in s.Mat.Fields)
                    foreach (string f in s.Mat.Column.Fields) list.Add(e + "." + c + "." + f);
            return list;
        }

        /// <summary>La expresión que construye un valor de la forma <paramref name="s"/> con esos componentes.</summary>
        string Make(Shape s, IList<string> c)
        {
            if (s.Kind == 's') return c[0];
            if (s.Kind == 'V') return "new " + s.Type + "(" + string.Join(", ", c) + ")";
            int rows = s.Mat.Rows;
            var cols = new List<string>();
            for (int i = 0; i < s.Mat.Columns; i++)
                cols.Add(s.Mat.Fields[i] + " = new " + ColumnType(s) + "(" + string.Join(", ", c.Skip(i * rows).Take(rows)) + ")");
            return "new " + s.Type + " { " + string.Join(", ", cols) + " }";
        }

        static string Cast(string re, string expression)
        {
            return re == "bool" ? expression : "unchecked((" + re + ")(" + expression + "))";
        }

        static string D(string x) { return "(double)" + x; }

        // ------------------------------------------------------------ un método
        /// <summary>El cuerpo (líneas) del método, o null si no se puede calcular en la CPU.</summary>
        public List<string> Body(string klass, Dictionary<string, object> overload)
        {
            Total++;
            string intrinsic = Str(overload, "intrinsic");
            List<string> body = null;
            try { body = intrinsic == null ? null : Build(intrinsic, overload); }
            catch (Exception) { body = null; }
            if (body != null) Implemented++;
            else Missing.Add(klass + ":" + intrinsic + " " + Str(overload, "returns") + " " + Str(overload, "name") + "(" +
                string.Join(", ", List(overload, "params").Select(p => Str((Dictionary<string, object>)p, "type"))) + ")");
            return body;
        }

        List<string> Build(string intrinsic, Dictionary<string, object> overload)
        {
            List<string> texture = TextureBody(intrinsic, overload);
            if (texture != null) return texture;

            var typeParams = List(overload, "typeParams").Select(t => (string)t).ToList();
            _typeParams = typeParams;
            Shape ret = Resolve(Str(overload, "returns"), typeParams);
            if (ret == null) return null;
            var args = new List<Arg>();
            foreach (Dictionary<string, object> p in List(overload, "params"))
            {
                Shape shape = Resolve(Str(p, "type"), typeParams);
                if (shape == null) return null;
                args.Add(new Arg { Name = Esc(Str(p, "name")), Modifier = Str(p, "modifier"), Shape = shape });
            }

            List<string> special = Special(intrinsic, ret, args);
            if (special != null) return special;

            Kernel kernel;
            if (!_kernels.TryGetValue(intrinsic, out kernel)) return null;
            if (ret.Kind == 'v' || args.Any(a => a.Modifier != null)) return null;
            return Componentwise(ret, args, kernel);
        }

        // Texturas e imágenes: los tipos Texture* de las sintaxis no guardan texels (son marcadores que el compilador
        // sustituye por el recurso real), así que en la CPU no hay nada que leer. Muestrear devuelve el valor
        // por defecto (cero, negro transparente), consultar el tamaño devuelve 0 y escribir una imagen no hace nada.
        // Se queda en una llamada que no falla, que es lo que necesita el mismo código para correr sin GPU.
        static List<string> TextureBody(string intrinsic, Dictionary<string, object> overload)
        {
            string[] families = { "Sample", "Gather", "TexelFetch", "ImageLoad", "ImageStore", "TextureSize", "Query" };
            if (!families.Any(f => intrinsic.StartsWith(f, StringComparison.Ordinal))) return null;

            var body = new List<string>();
            foreach (Dictionary<string, object> p in List(overload, "params"))
                if (Str(p, "modifier") == "out") body.Add(Esc(Str(p, "name")) + " = default;");
            if (Str(overload, "returns") != "void") body.Add("return default;");
            return body;
        }

        List<string> Componentwise(Shape ret, List<Arg> args, Kernel kernel)
        {
            int n = ret.Count;
            if (n == 0) return null;
            var lists = new List<List<string>>();
            foreach (Arg a in args)
            {
                List<string> c = Comps(a.Shape, a.Name);
                if (c.Count != n && c.Count != 1) return null;
                lists.Add(c);
            }
            string ae = args.Count > 0 ? args[0].Shape.Elem : ret.Elem;
            var result = new List<string>();
            for (int k = 0; k < n; k++)
            {
                string[] a = lists.Select(l => l.Count == 1 ? l[0] : l[k]).ToArray();
                string e = kernel(ret.Elem, a, ae);
                if (e == null) return null;
                result.Add(e);
            }
            return new List<string> { "return " + Make(ret, result) + ";" };
        }

        // ------------------------------------------------------------ formas que no son componente a componente
        List<string> Special(string intrinsic, Shape ret, List<Arg> args)
        {
            switch (intrinsic)
            {
                case "Dot":
                case "Length":
                case "LengthSquared":
                case "Distance":
                case "DistanceSquared":
                {
                    if (ret.Kind != 's' || args.Count == 0 || args.Any(a => a.Modifier != null)) return null;
                    List<string> x = Comps(args[0].Shape, args[0].Name);
                    List<string> y = args.Count > 1 ? Comps(args[1].Shape, args[1].Name) : null;
                    if (y != null && y.Count != x.Count) return null;
                    IEnumerable<string> terms = intrinsic == "Dot" ? x.Select((v, i) => D(v) + " * " + D(y[i]))
                        : intrinsic == "Length" || intrinsic == "LengthSquared" ? x.Select(v => D(v) + " * " + D(v))
                        : x.Select((v, i) => "(" + D(v) + " - " + D(y[i]) + ") * (" + D(v) + " - " + D(y[i]) + ")");
                    string total = "(" + string.Join(" + ", terms) + ")";
                    bool root = intrinsic == "Length" || intrinsic == "Distance";
                    return new List<string> { "return " + Cast(ret.Elem, root ? "System.Math.Sqrt" + total : total) + ";" };
                }
                case "Normalize":
                {
                    if (args.Count != 1 || args[0].Shape.Kind == 'M') return null;
                    List<string> x = Comps(args[0].Shape, args[0].Name);
                    string len = "System.Math.Sqrt(" + string.Join(" + ", x.Select(v => D(v) + " * " + D(v))) + ")";
                    return new List<string> { "return " + Make(ret, x.Select(v => Cast(ret.Elem, D(v) + " / " + len)).ToList()) + ";" };
                }
                case "Reflect":
                {
                    if (args.Count != 2) return null;
                    List<string> i = Comps(args[0].Shape, args[0].Name), nrm = Comps(args[1].Shape, args[1].Name);
                    if (i.Count != nrm.Count) return null;
                    string dot = "(" + string.Join(" + ", i.Select((v, k) => D(v) + " * " + D(nrm[k]))) + ")";
                    return new List<string> { "return " + Make(ret, i.Select((v, k) => Cast(ret.Elem, D(v) + " - 2.0 * " + dot + " * " + D(nrm[k]))).ToList()) + ";" };
                }
                case "Refract":
                {
                    if (args.Count != 3) return null;
                    List<string> i = Comps(args[0].Shape, args[0].Name), nrm = Comps(args[1].Shape, args[1].Name);
                    string eta = D(args[2].Name);
                    if (i.Count != nrm.Count) return null;
                    string dot = "(" + string.Join(" + ", i.Select((v, k) => D(v) + " * " + D(nrm[k]))) + ")";
                    string kk = "(1.0 - " + eta + " * " + eta + " * (1.0 - " + dot + " * " + dot + "))";
                    return new List<string> { "return " + Make(ret, i.Select((v, k) => Cast(ret.Elem,
                        kk + " < 0.0 ? 0.0 : " + eta + " * " + D(v) + " - (" + eta + " * " + dot + " + System.Math.Sqrt(" + kk + ")) * " + D(nrm[k]))).ToList()) + ";" };
                }
                case "FaceForward":
                {
                    if (args.Count != 3) return null;
                    List<string> n = Comps(args[0].Shape, args[0].Name), i = Comps(args[1].Shape, args[1].Name), r = Comps(args[2].Shape, args[2].Name);
                    if (n.Count != i.Count || i.Count != r.Count) return null;
                    string dot = "(" + string.Join(" + ", i.Select((v, k) => D(v) + " * " + D(r[k]))) + ")";
                    return new List<string> { "return " + Make(ret, n.Select(v => Cast(ret.Elem, dot + " < 0.0 ? " + D(v) + " : -" + D(v))).ToList()) + ";" };
                }
                case "Cross":
                {
                    if (args.Count != 2) return null;
                    List<string> a = Comps(args[0].Shape, args[0].Name), b = Comps(args[1].Shape, args[1].Name);
                    if (a.Count != 3 || b.Count != 3) return null;
                    var c = new List<string>();
                    c.Add(Cast(ret.Elem, D(a[1]) + " * " + D(b[2]) + " - " + D(a[2]) + " * " + D(b[1])));
                    c.Add(Cast(ret.Elem, D(a[2]) + " * " + D(b[0]) + " - " + D(a[0]) + " * " + D(b[2])));
                    c.Add(Cast(ret.Elem, D(a[0]) + " * " + D(b[1]) + " - " + D(a[1]) + " * " + D(b[0])));
                    return new List<string> { "return " + Make(ret, c) + ";" };
                }
                case "Any":
                case "All":
                {
                    if (args.Count != 1 || ret.Kind != 's' || ret.Elem != "bool") return null;
                    string glue = intrinsic == "Any" ? " || " : " && ";
                    bool isBool = args[0].Shape.Elem == "bool";
                    List<string> x = Comps(args[0].Shape, args[0].Name);
                    return new List<string> { "return " + string.Join(glue, x.Select(v => isBool ? v : "(" + D(v) + " != 0.0)")) + ";" };
                }
                case "MultiplyExtended":
                {
                    // umulExtended(x, y, out msb, out lsb) en GLSL; mulhi(x, y) en MSL (solo la parte alta).
                    bool signed32 = args.Count > 0 && args[0].Shape.Elem == "int";
                    if (args.Count < 2 || !(args[0].Shape.Elem == "int" || args[0].Shape.Elem == "uint")) return null;
                    string wide = signed32 ? "long" : "ulong";
                    List<string> x = Comps(args[0].Shape, args[0].Name), y = Comps(args[1].Shape, args[1].Name);
                    Func<int, string> product = k => "((" + wide + ")" + (x.Count == 1 ? x[0] : x[k]) + " * (" + wide + ")" + (y.Count == 1 ? y[0] : y[k]) + ")";
                    int n = Math.Max(x.Count, y.Count);
                    if (args.Count == 2 && ret.Count == n)
                        return new List<string> { "return " + Make(ret, Enumerable.Range(0, n).Select(k => Cast(ret.Elem, product(k) + " >> 32")).ToList()) + ";" };
                    if (args.Count == 4 && ret.Kind == 'v' && args[2].Modifier == "out" && args[3].Modifier == "out" &&
                        args[2].Shape.Count == n && args[3].Shape.Count == n)
                        return new List<string>
                        {
                            args[2].Name + " = " + Make(args[2].Shape, Enumerable.Range(0, n).Select(k => Cast(args[2].Shape.Elem, product(k) + " >> 32")).ToList()) + ";",
                            args[3].Name + " = " + Make(args[3].Shape, Enumerable.Range(0, n).Select(k => Cast(args[3].Shape.Elem, product(k))).ToList()) + ";",
                        };
                    return null;
                }
                case "AddCarry":
                case "SubtractBorrow":
                {
                    // uaddCarry(x, y, out carry) devuelve la suma; usubBorrow(x, y, out borrow) devuelve la resta.
                    if (args.Count != 3 || args[2].Modifier != "out" || ret.Elem != "uint") return null;
                    List<string> x = Comps(args[0].Shape, args[0].Name), y = Comps(args[1].Shape, args[1].Name);
                    if (x.Count != y.Count || ret.Count != x.Count || args[2].Shape.Count != x.Count) return null;
                    bool add = intrinsic == "AddCarry";
                    return new List<string>
                    {
                        args[2].Name + " = " + Make(args[2].Shape, x.Select((v, k) => add
                            ? "(" + v + " + " + y[k] + " < " + v + " ? 1u : 0u)"
                            : "(" + v + " < " + y[k] + " ? 1u : 0u)").Select(v => Cast(args[2].Shape.Elem, v)).ToList()) + ";",
                        "return " + Make(ret, x.Select((v, k) => "unchecked(" + v + (add ? " + " : " - ") + y[k] + ")").ToList()) + ";",
                    };
                }
                case "Select": return SelectBody(ret, args);
                case "MatrixMultiply": return MultiplyBody(ret, args);
                case "Transpose": return TransposeBody(ret, args);
                case "Determinant": return DeterminantBody(ret, args);
                case "MatrixInverse": return InverseBody(ret, args);
                case "OuterProduct": return OuterBody(ret, args);
                case "SinCos": return SinCosBody(ret, args);
                case "Modf": return ModfBody(ret, args);
                case "Frexp": return FrexpBody(ret, args);
                case "PackHalf2x16": return PackHalfBody(ret, args);
                case "UnpackHalf2x16": return UnpackHalfBody(ret, args);
                case "PackUnorm4x8": return PackBody(ret, args, 4, 8, false);
                case "PackSnorm4x8": return PackBody(ret, args, 4, 8, true);
                case "PackUnorm2x16": return PackBody(ret, args, 2, 16, false);
                case "PackSnorm2x16": return PackBody(ret, args, 2, 16, true);
                case "UnpackUnorm4x8": return UnpackBody(ret, args, 4, 8, false);
                case "UnpackSnorm4x8": return UnpackBody(ret, args, 4, 8, true);
                case "UnpackUnorm2x16": return UnpackBody(ret, args, 2, 16, false);
                case "UnpackSnorm2x16": return UnpackBody(ret, args, 2, 16, true);
            }
            return OtherBody(intrinsic, ret, args);
        }

        // Select: el booleano es la condición. HLSL: (cond, t, f); GLSL, MSL y WGSL: (si es falso, si es cierto, cond).
        List<string> SelectBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 3 || ret.Kind == 'v') return null;
            int condIndex = args[0].Shape.Elem == "bool" && args[0].Name != null && args[1].Shape.Elem != "bool" ? 0 : 2;
            Arg cond = args[condIndex];
            Arg whenTrue = condIndex == 0 ? args[1] : args[1];
            Arg whenFalse = condIndex == 0 ? args[2] : args[0];
            List<string> c = Comps(cond.Shape, cond.Name), t = Comps(whenTrue.Shape, whenTrue.Name), f = Comps(whenFalse.Shape, whenFalse.Name);
            int n = ret.Count;
            if (t.Count != n || f.Count != n || (c.Count != n && c.Count != 1)) return null;
            var result = new List<string>();
            for (int k = 0; k < n; k++) result.Add((c.Count == 1 ? c[0] : c[k]) + " ? " + t[k] + " : " + f[k]);
            return new List<string> { "return " + Make(ret, result.Select(r => "(" + r + ")").ToList()) + ";" };
        }

        // Los productos usan la notación matemática: M[fila, columna] = Cj.(fila i). En HLSL la matriz de 3 filas por 2
        // columnas (float3x2) también guarda dos columnas de tres componentes, así que sirve la misma fórmula.
        List<string> MultiplyBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 2) return null;
            Shape A = args[0].Shape, B = args[1].Shape;
            string a = args[0].Name, b = args[1].Name;
            Func<string, string, string> mul = (x, y) => D(x) + " * " + D(y);
            Func<IEnumerable<string>, string> add = terms => Cast(ret.Elem, string.Join(" + ", terms));
            var result = new List<string>();
            if (A.Kind == 's' || B.Kind == 's')
            {
                string s = A.Kind == 's' ? a : b;
                foreach (string c in Comps(A.Kind == 's' ? B : A, A.Kind == 's' ? b : a)) result.Add(Cast(ret.Elem, mul(s, c)));
            }
            else if (A.Kind == 'V' && B.Kind == 'V')
            {
                if (A.Count != B.Count) return null;
                result.Add(add(Comps(A, a).Select((x, i) => mul(x, Comps(B, b)[i]))));
            }
            else if (A.Kind == 'V' && B.Kind == 'M')
            {
                // fila * matriz: r[j] = sum_i v[i] * M[i][j]
                if (A.Count != B.Rows) return null;
                for (int j = 0; j < B.Cols; j++)
                    result.Add(add(Enumerable.Range(0, B.Rows).Select(i => mul(Comps(A, a)[i], b + "." + B.Mat.Fields[j] + "." + B.Mat.Column.Fields[i]))));
            }
            else if (A.Kind == 'M' && B.Kind == 'V')
            {
                // matriz * columna: r[i] = sum_j M[i][j] * v[j]
                if (A.Cols != B.Count) return null;
                for (int i = 0; i < A.Rows; i++)
                    result.Add(add(Enumerable.Range(0, A.Cols).Select(j => mul(a + "." + A.Mat.Fields[j] + "." + A.Mat.Column.Fields[i], Comps(B, b)[j]))));
            }
            else
            {
                // matriz * matriz: R[i][k] = sum_j A[i][j] * B[j][k]; el resultado va por columnas
                if (A.Cols != B.Rows) return null;
                for (int k = 0; k < B.Cols; k++)
                    for (int i = 0; i < A.Rows; i++)
                        result.Add(add(Enumerable.Range(0, A.Cols).Select(j =>
                            mul(a + "." + A.Mat.Fields[j] + "." + A.Mat.Column.Fields[i], b + "." + B.Mat.Fields[k] + "." + B.Mat.Column.Fields[j]))));
            }
            if (result.Count != ret.Count) return null;
            return new List<string> { "return " + Make(ret, result) + ";" };
        }

        List<string> TransposeBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 1 || args[0].Shape.Kind != 'M' || ret.Kind != 'M') return null;
            Shape m = args[0].Shape;
            if (ret.Rows != m.Cols || ret.Cols != m.Rows) return null;
            var result = new List<string>();
            for (int i = 0; i < m.Rows; i++)          // la columna i del resultado es la fila i de la entrada
                for (int j = 0; j < m.Cols; j++)
                    result.Add(args[0].Name + "." + m.Mat.Fields[j] + "." + m.Mat.Column.Fields[i]);
            return new List<string> { "return " + Make(ret, result) + ";" };
        }

        // M[i][j] como expresión en double.
        static string At(Shape m, string name, int i, int j)
        {
            return D(name + "." + m.Mat.Fields[j] + "." + m.Mat.Column.Fields[i]);
        }

        List<string> DeterminantBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 1 || args[0].Shape.Kind != 'M' || ret.Kind != 's') return null;
            Shape m = args[0].Shape;
            string n = args[0].Name;
            if (m.Rows != m.Cols) return null;
            string e;
            if (m.Rows == 2) e = At(m, n, 0, 0) + " * " + At(m, n, 1, 1) + " - " + At(m, n, 0, 1) + " * " + At(m, n, 1, 0);
            else if (m.Rows == 3) e = Det3(m, n, new[] { 0, 1, 2 }, new[] { 0, 1, 2 });
            else if (m.Rows == 4)
            {
                var terms = new List<string>();
                for (int j = 0; j < 4; j++)
                {
                    int[] cols = Enumerable.Range(0, 4).Where(c => c != j).ToArray();
                    terms.Add((j % 2 == 0 ? "+" : "-") + " " + At(m, n, 0, j) + " * (" + Det3(m, n, new[] { 1, 2, 3 }, cols) + ")");
                }
                e = string.Join(" ", terms);
            }
            else return null;
            return new List<string> { "return " + Cast(ret.Elem, e) + ";" };
        }

        static string Det3(Shape m, string n, int[] r, int[] c)
        {
            Func<int, int, string> x = (i, j) => At(m, n, r[i], c[j]);
            return x(0, 0) + " * (" + x(1, 1) + " * " + x(2, 2) + " - " + x(1, 2) + " * " + x(2, 1) + ") - " +
                   x(0, 1) + " * (" + x(1, 0) + " * " + x(2, 2) + " - " + x(1, 2) + " * " + x(2, 0) + ") + " +
                   x(0, 2) + " * (" + x(1, 0) + " * " + x(2, 1) + " - " + x(1, 1) + " * " + x(2, 0) + ")";
        }

        // Inversa por cofactores: inv[i][j] = cofactor(j, i) / det.
        List<string> InverseBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 1 || args[0].Shape.Kind != 'M' || ret.Kind != 'M') return null;
            Shape m = args[0].Shape;
            string n = args[0].Name;
            int size = m.Rows;
            if (m.Rows != m.Cols || size < 2 || size > 4) return null;
            string det = Det(m, n, size, Enumerable.Range(0, size).ToArray(), Enumerable.Range(0, size).ToArray());
            var result = new List<string>();
            for (int j = 0; j < size; j++)            // columna j del resultado
                for (int i = 0; i < size; i++)        // fila i
                {
                    // inv[i][j] = (-1)^(i+j) * minor(j, i) / det
                    int[] rows = Enumerable.Range(0, size).Where(r => r != j).ToArray();
                    int[] cols = Enumerable.Range(0, size).Where(c => c != i).ToArray();
                    string minor = Det(m, n, size - 1, rows, cols);
                    result.Add(Cast(ret.Elem, ((i + j) % 2 == 0 ? "" : "-") + "(" + minor + ") / (" + det + ")"));
                }
            return new List<string> { "return " + Make(ret, result) + ";" };
        }

        // Determinante del menor formado por las filas r y las columnas c (tamaño k).
        static string Det(Shape m, string n, int k, int[] r, int[] c)
        {
            if (k == 1) return At(m, n, r[0], c[0]);
            if (k == 2) return At(m, n, r[0], c[0]) + " * " + At(m, n, r[1], c[1]) + " - " + At(m, n, r[0], c[1]) + " * " + At(m, n, r[1], c[0]);
            if (k == 3) return Det3(m, n, r, c);
            var terms = new List<string>();
            for (int j = 0; j < 4; j++)
                terms.Add((j % 2 == 0 ? "+" : "-") + " " + At(m, n, r[0], c[j]) + " * (" +
                          Det3(m, n, new[] { r[1], r[2], r[3] }, c.Where((v, idx) => idx != j).ToArray()) + ")");
            return string.Join(" ", terms);
        }

        List<string> OuterBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 2 || ret.Kind != 'M') return null;
            List<string> c = Comps(args[0].Shape, args[0].Name), r = Comps(args[1].Shape, args[1].Name);
            if (ret.Rows != c.Count || ret.Cols != r.Count) return null;
            var result = new List<string>();
            foreach (string col in r) foreach (string row in c) result.Add(Cast(ret.Elem, D(row) + " * " + D(col)));
            return new List<string> { "return " + Make(ret, result) + ";" };
        }

        // sincos(x, out s, out c)
        List<string> SinCosBody(Shape ret, List<Arg> args)
        {
            // MSL: float sincos(x, out cosval) devuelve el seno.
            if (ret.Kind != 'v' && args.Count == 2 && args[1].Modifier == "out" && ret.Count == args[0].Shape.Count && args[1].Shape.Count == ret.Count)
            {
                List<string> v = Comps(args[0].Shape, args[0].Name);
                return new List<string>
                {
                    args[1].Name + " = " + Make(args[1].Shape, v.Select(e => Cast(args[1].Shape.Elem, "System.Math.Cos(" + D(e) + ")")).ToList()) + ";",
                    "return " + Make(ret, v.Select(e => Cast(ret.Elem, "System.Math.Sin(" + D(e) + ")")).ToList()) + ";",
                };
            }
            if (ret.Kind != 'v' || args.Count != 3 || args[1].Modifier != "out" || args[2].Modifier != "out") return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (Comps(args[1].Shape, "q").Count != x.Count) return null;
            return new List<string>
            {
                args[1].Name + " = " + Make(args[1].Shape, x.Select(v => Cast(args[1].Shape.Elem, "System.Math.Sin(" + D(v) + ")")).ToList()) + ";",
                args[2].Name + " = " + Make(args[2].Shape, x.Select(v => Cast(args[2].Shape.Elem, "System.Math.Cos(" + D(v) + ")")).ToList()) + ";",
            };
        }

        // modf(x, out ip): devuelve la parte fraccionaria y deja la entera en ip.
        List<string> ModfBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 2 || args[1].Modifier != "out" || ret.Kind == 'v') return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (x.Count != ret.Count || Comps(args[1].Shape, "q").Count != x.Count) return null;
            return new List<string>
            {
                args[1].Name + " = " + Make(args[1].Shape, x.Select(v => Cast(args[1].Shape.Elem, "System.Math.Truncate(" + D(v) + ")")).ToList()) + ";",
                "return " + Make(ret, x.Select(v => Cast(ret.Elem, D(v) + " - System.Math.Truncate(" + D(v) + ")")).ToList()) + ";",
            };
        }

        // frexp(x, out exp): mantisa en [0.5, 1) y exponente entero.
        List<string> FrexpBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 2 || args[1].Modifier != "out" || ret.Kind == 'v') return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (x.Count != ret.Count || Comps(args[1].Shape, "q").Count != x.Count) return null;
            var lines = new List<string>();
            var mantissa = new List<string>();
            var exponent = new List<string>();
            for (int k = 0; k < x.Count; k++)
            {
                lines.Add("double m" + k + " = CpuHelpers.Frexp(" + D(x[k]) + ", out int e" + k + ");");
                mantissa.Add(Cast(ret.Elem, "m" + k));
                exponent.Add(Cast(args[1].Shape.Elem, "e" + k));
            }
            lines.Add(args[1].Name + " = " + Make(args[1].Shape, exponent) + ";");
            lines.Add("return " + Make(ret, mantissa) + ";");
            return lines;
        }

        List<string> PackHalfBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 1) return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (ret.Count == x.Count && ret.Elem == "uint")     // HLSL f32tof16: un valor por componente
                return new List<string> { "return " + Make(ret, x.Select(v => "CpuHelpers.HalfBits((float)" + v + ")").ToList()) + ";" };
            if (ret.Kind == 's' && ret.Elem == "uint" && x.Count == 2)
                return new List<string> { "return CpuHelpers.HalfBits((float)" + x[0] + ") | (CpuHelpers.HalfBits((float)" + x[1] + ") << 16);" };
            return null;
        }

        List<string> UnpackHalfBody(Shape ret, List<Arg> args)
        {
            if (args.Count != 1) return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (ret.Count == x.Count && args[0].Shape.Elem == "uint")   // HLSL f16tof32
                return new List<string> { "return " + Make(ret, x.Select(v => Cast(ret.Elem, "CpuHelpers.HalfToFloat(" + v + ")")).ToList()) + ";" };
            if (args[0].Shape.Kind == 's' && args[0].Shape.Elem == "uint" && ret.Count == 2)
                return new List<string> { "return " + Make(ret, new List<string> {
                    Cast(ret.Elem, "CpuHelpers.HalfToFloat(" + args[0].Name + " & 0xFFFFu)"),
                    Cast(ret.Elem, "CpuHelpers.HalfToFloat(" + args[0].Name + " >> 16)") }) + ";" };
            return null;
        }

        List<string> PackBody(Shape ret, List<Arg> args, int parts, int bits, bool signed)
        {
            if (args.Count != 1 || ret.Kind != 's' || ret.Elem != "uint") return null;
            List<string> x = Comps(args[0].Shape, args[0].Name);
            if (x.Count != parts) return null;
            string fn = signed ? "CpuHelpers.PackSnorm" : "CpuHelpers.PackUnorm";
            return new List<string> { "return " + string.Join(" | ", x.Select((v, i) => "(" + fn + "((float)" + v + ", " + bits + ") << " + (i * bits) + ")")) + ";" };
        }

        List<string> UnpackBody(Shape ret, List<Arg> args, int parts, int bits, bool signed)
        {
            if (args.Count != 1 || args[0].Shape.Kind != 's' || args[0].Shape.Elem != "uint" || ret.Count != parts) return null;
            string fn = signed ? "CpuHelpers.UnpackSnorm" : "CpuHelpers.UnpackUnorm";
            return new List<string> { "return " + Make(ret, Enumerable.Range(0, parts).Select(i => Cast(ret.Elem, fn + "(" + args[0].Name + ", " + (i * bits) + ", " + bits + ")")).ToList()) + ";" };
        }

        // ------------------------------------------------------------ Intrinsic: derivadas, barreras, atómicos...
        List<string> OtherBody(string intrinsic, Shape ret, List<Arg> args)
        {
            // Derivadas: en la CPU no hay píxeles vecinos, así que no cambia nada de un píxel al siguiente.
            if (intrinsic.StartsWith("Derivative", StringComparison.Ordinal) || intrinsic.StartsWith("Fwidth", StringComparison.Ordinal))
                return new List<string> { "return default;" };

            // Interpolación en otro punto del píxel: sin rasterizador, el valor del atributo es el mismo.
            if (intrinsic.StartsWith("InterpolateAt", StringComparison.Ordinal) && args.Count > 0)
                return new List<string> { "return " + args[0].Name + ";" };

            switch (intrinsic)
            {
                case "Discard":
                case "DiscardIfNegative":
                    // Sin rasterizador no hay píxel que descartar: la llamada no hace nada.
                    return new List<string>();
                case "ThreadGroupBarrier":
                    return new List<string>(); // un solo hilo: no hay con quién sincronizar
                case "MemoryBarrierAll":
                case "MemoryBarrierBuffer":
                case "MemoryBarrierImage":
                case "MemoryBarrierShared":
                case "MemoryBarrierGroup":
                    return new List<string> { "System.Threading.Thread.MemoryBarrier();" };
            }

            if (intrinsic.StartsWith("Atomic", StringComparison.Ordinal)) return AtomicBody(intrinsic, ret, args);
            return null;
        }

        // Las operaciones atómicas se hacen bajo un candado común: son atómicas entre sí, que es lo que ven los hilos
        // del shader. El primer parámetro (ref) es la memoria; el último out, si lo hay, recibe el valor anterior.
        List<string> AtomicBody(string intrinsic, Shape ret, List<Arg> args)
        {
            if (args.Count == 0 || args[0].Modifier != "ref" || args[0].Shape.Kind != 's') return null;
            string t = args[0].Shape.Elem;
            if (t != "int" && t != "uint") return null;
            string mem = args[0].Name;
            Arg original = args.LastOrDefault(a => a.Modifier == "out");
            var values = args.Skip(1).Where(a => a.Modifier == null).Select(a => a.Name).ToList();

            string newValue;
            string kind = Regex.Replace(intrinsic.Substring("Atomic".Length), "(Int|Uint)$", "");
            switch (kind)
            {
                case "Add": newValue = "unchecked((" + t + ")(old + " + values[0] + "))"; break;
                case "Sub": newValue = "unchecked((" + t + ")(old - " + values[0] + "))"; break;
                case "Min": newValue = "(" + values[0] + " < old ? " + values[0] + " : old)"; break;
                case "Max": newValue = "(" + values[0] + " > old ? " + values[0] + " : old)"; break;
                case "And": newValue = "(" + t + ")(old & " + values[0] + ")"; break;
                case "Or": newValue = "(" + t + ")(old | " + values[0] + ")"; break;
                case "Xor": newValue = "(" + t + ")(old ^ " + values[0] + ")"; break;
                case "Exchange": newValue = values[0]; break;
                case "Load": newValue = "old"; break;
                case "Store": newValue = values[0]; break;
                case "CompareExchange":
                    if (values.Count < 2) return null;
                    newValue = "(old == " + values[0] + " ? " + values[1] + " : old)";
                    break;
                default: return null;
            }

            var lines = new List<string>
            {
                t + " old;",
                "lock (CpuHelpers.AtomicLock)",
                "{",
                "    old = " + mem + ";",
                "    " + mem + " = " + newValue + ";",
                "}",
            };
            if (original != null) lines.Add(original.Name + " = old;");
            if (ret.Kind == 's') lines.Add("return old;");
            else if (ret.Kind != 'v') return null;
            return lines;
        }

        // ------------------------------------------------------------ cómo se calcula un componente
        // Cada núcleo recibe el tipo del resultado (re), los componentes de los argumentos (a) y su tipo (ae).
        void RegisterKernels()
        {
            // Funciones de punto flotante: se calculan en double y se vuelven a convertir (sirve para float, double y half).
            foreach (string name in new[] { "Sin", "Cos", "Tan", "Asin", "Acos", "Atan", "Sinh", "Cosh", "Tanh", "Exp", "Log", "Sqrt",
                                            "Floor", "Ceiling", "Truncate", "Log10" })
            {
                string method = name;
                _kernels[name] = (re, a, ae) => Cast(re, "System.Math." + method + "(" + D(a[0]) + ")");
            }
            _kernels["Atan2"] = (re, a, ae) => Cast(re, "System.Math.Atan2(" + D(a[0]) + ", " + D(a[1]) + ")");
            _kernels["Pow"] = (re, a, ae) => Cast(re, "System.Math.Pow(" + D(a[0]) + ", " + D(a[1]) + ")");
            _kernels["Exp2"] = (re, a, ae) => Cast(re, "System.Math.Pow(2.0, " + D(a[0]) + ")");
            _kernels["Exp10"] = (re, a, ae) => Cast(re, "System.Math.Pow(10.0, " + D(a[0]) + ")");
            _kernels["Log2"] = (re, a, ae) => Cast(re, "System.Math.Log(" + D(a[0]) + ", 2.0)");
            _kernels["Asinh"] = (re, a, ae) => Cast(re, "System.Math.Log(" + D(a[0]) + " + System.Math.Sqrt(" + D(a[0]) + " * " + D(a[0]) + " + 1.0))");
            _kernels["Acosh"] = (re, a, ae) => Cast(re, "System.Math.Log(" + D(a[0]) + " + System.Math.Sqrt(" + D(a[0]) + " * " + D(a[0]) + " - 1.0))");
            _kernels["Atanh"] = (re, a, ae) => Cast(re, "0.5 * System.Math.Log((1.0 + " + D(a[0]) + ") / (1.0 - " + D(a[0]) + "))");
            _kernels["SinPi"] = (re, a, ae) => Cast(re, "System.Math.Sin(System.Math.PI * " + D(a[0]) + ")");
            _kernels["CosPi"] = (re, a, ae) => Cast(re, "System.Math.Cos(System.Math.PI * " + D(a[0]) + ")");
            _kernels["TanPi"] = (re, a, ae) => Cast(re, "System.Math.Tan(System.Math.PI * " + D(a[0]) + ")");
            _kernels["Radians"] = (re, a, ae) => Cast(re, D(a[0]) + " * (System.Math.PI / 180.0)");
            _kernels["Degrees"] = (re, a, ae) => Cast(re, D(a[0]) + " * (180.0 / System.Math.PI)");
            _kernels["InverseSqrt"] = (re, a, ae) => Cast(re, "1.0 / System.Math.Sqrt(" + D(a[0]) + ")");
            _kernels["Reciprocal"] = (re, a, ae) => Cast(re, "1.0 / " + D(a[0]));
            _kernels["Ldexp"] = (re, a, ae) => Cast(re, D(a[0]) + " * System.Math.Pow(2.0, " + D(a[1]) + ")");
            // round: HLSL, GLSL y WGSL dejan el .5 en el par más cercano; MSL lo aleja de cero.
            _kernels["Round"] = (re, a, ae) => Cast(re, "System.Math.Round(" + D(a[0]) + ", System.MidpointRounding." +
                (_language == "MSL" ? "AwayFromZero" : "ToEven") + ")");
            _kernels["RoundEven"] = (re, a, ae) => Cast(re, "System.Math.Round(" + D(a[0]) + ", System.MidpointRounding.ToEven)");
            _kernels["Fract"] = (re, a, ae) => Cast(re, "CpuHelpers.Fract(" + D(a[0]) + ")");
            _kernels["Remainder"] = (re, a, ae) => Cast(re, D(a[0]) + " % " + D(a[1]));
            _kernels["Mod"] = (re, a, ae) => Cast(re, "CpuHelpers.Mod(" + D(a[0]) + ", " + D(a[1]) + ")");
            _kernels["Saturate"] = (re, a, ae) => Cast(re, "CpuHelpers.Clamp(" + D(a[0]) + ", 0.0, 1.0)");
            _kernels["Lerp"] = (re, a, ae) => Cast(re, D(a[0]) + " * (1.0 - " + D(a[2]) + ") + " + D(a[1]) + " * " + D(a[2]));
            _kernels["Step"] = (re, a, ae) => Cast(re, D(a[1]) + " < " + D(a[0]) + " ? 0.0 : 1.0");
            _kernels["SmoothStep"] = (re, a, ae) => Cast(re, "CpuHelpers.SmoothStep(" + D(a[0]) + ", " + D(a[1]) + ", " + D(a[2]) + ")");
            _kernels["FusedMultiplyAdd"] = (re, a, ae) => Cast(re, D(a[0]) + " * " + D(a[1]) + " + " + D(a[2]));
            _kernels["IsNaN"] = (re, a, ae) => "double.IsNaN(" + D(a[0]) + ")";
            _kernels["IsInfinity"] = (re, a, ae) => "double.IsInfinity(" + D(a[0]) + ")";
            _kernels["IsFinite"] = (re, a, ae) => "(!double.IsNaN(" + D(a[0]) + ") && !double.IsInfinity(" + D(a[0]) + "))";
            _kernels["Sign"] = (re, a, ae) => Cast(re, D(a[0]) + " > 0.0 ? 1 : (" + D(a[0]) + " < 0.0 ? -1 : 0)");
            _kernels["Abs"] = (re, a, ae) => ae == "int" ? "unchecked(" + a[0] + " < 0 ? -" + a[0] + " : " + a[0] + ")"
                : ae == "uint" ? a[0] : Cast(re, "System.Math.Abs(" + D(a[0]) + ")");

            // Comparaciones y elección entre dos valores: sirven para cualquier tipo numérico.
            _kernels["Min"] = (re, a, ae) => "(" + a[0] + " < " + a[1] + " ? " + a[0] + " : " + a[1] + ")";
            _kernels["Max"] = (re, a, ae) => "(" + a[0] + " > " + a[1] + " ? " + a[0] + " : " + a[1] + ")";
            _kernels["Clamp"] = (re, a, ae) => "(" + a[0] + " < " + a[1] + " ? " + a[1] + " : (" + a[0] + " > " + a[2] + " ? " + a[2] + " : " + a[0] + "))";
            _kernels["Equal"] = (re, a, ae) => "(" + a[0] + " == " + a[1] + ")";
            _kernels["NotEqual"] = (re, a, ae) => "(" + a[0] + " != " + a[1] + ")";
            _kernels["LessThan"] = (re, a, ae) => "(" + a[0] + " < " + a[1] + ")";
            _kernels["LessThanEqual"] = (re, a, ae) => "(" + a[0] + " <= " + a[1] + ")";
            _kernels["GreaterThan"] = (re, a, ae) => "(" + a[0] + " > " + a[1] + ")";
            _kernels["GreaterThanEqual"] = (re, a, ae) => "(" + a[0] + " >= " + a[1] + ")";
            _kernels["Not"] = (re, a, ae) => "(!" + a[0] + ")";
            _kernels["MatrixComponentMultiply"] = (re, a, ae) => Cast(re, D(a[0]) + " * " + D(a[1]));

            // Enteros y bits.
            Func<string, string> U = x => "unchecked((uint)" + x + ")";
            _kernels["CountOneBits"] = (re, a, ae) => Cast(re, "CpuHelpers.PopCount(" + U(a[0]) + ")");
            _kernels["ReverseBits"] = (re, a, ae) => Cast(re, "CpuHelpers.Reverse(" + U(a[0]) + ")");
            _kernels["CountLeadingZeros"] = (re, a, ae) => Cast(re, "CpuHelpers.Clz(" + U(a[0]) + ")");
            _kernels["CountTrailingZeros"] = (re, a, ae) => Cast(re, "CpuHelpers.Ctz(" + U(a[0]) + ")");
            _kernels["FindLeastSignificantBit"] = (re, a, ae) => Cast(re, "CpuHelpers.FindLsb(" + U(a[0]) + ")");
            _kernels["FindMostSignificantBit"] = (re, a, ae) => Cast(re, ae == "int"
                ? "CpuHelpers.FindMsb(unchecked((uint)(" + a[0] + " < 0 ? ~" + a[0] + " : " + a[0] + ")))"
                : "CpuHelpers.FindMsb(" + a[0] + ")");
            _kernels["ExtractBits"] = (re, a, ae) => ae == "int" ? "CpuHelpers.ExtractInt(" + a[0] + ", (int)" + a[1] + ", (int)" + a[2] + ")"
                : "CpuHelpers.ExtractUint(" + a[0] + ", (int)" + a[1] + ", (int)" + a[2] + ")";
            _kernels["InsertBits"] = (re, a, ae) => ae == "int"
                ? "unchecked((int)CpuHelpers.Insert(" + U(a[0]) + ", " + U(a[1]) + ", (int)" + a[2] + ", (int)" + a[3] + "))"
                : "CpuHelpers.Insert(" + a[0] + ", " + a[1] + ", (int)" + a[2] + ", (int)" + a[3] + ")";

            // Reinterpretar los bits entre float y entero.
            Kernel reinterpret = (re, a, ae) =>
            {
                if (ae == re) return a[0];
                bool aInt = ae == "int" || ae == "uint", rInt = re == "int" || re == "uint";
                if (aInt && rInt) return "unchecked((" + re + ")" + a[0] + ")";
                if (ae == "float" && re == "int") return "CpuHelpers.FloatToInt(" + a[0] + ")";
                if (ae == "float" && re == "uint") return "CpuHelpers.FloatToUint(" + a[0] + ")";
                if (ae == "int" && re == "float") return "CpuHelpers.IntToFloat(" + a[0] + ")";
                if (ae == "uint" && re == "float") return "CpuHelpers.UintToFloat(" + a[0] + ")";
                return null;
            };
            _kernels["FloatBitsToInt"] = reinterpret;
            _kernels["FloatBitsToUint"] = reinterpret;
            _kernels["IntBitsToFloat"] = reinterpret;
            _kernels["UintBitsToFloat"] = reinterpret;
        }
    }

    // ---------------------------------------------------------------- CpuHelpers.g.cs
    // Funciones auxiliares que usan los cuerpos de CPU. Solo usan lo que hay en netstandard2.0 (Spirv apunta a eso).
    static string HelpersFile(string ns, string jsonName)
    {
        const string source = @"
#nullable disable
using System;

namespace __NS__
{
    /// <summary>Apoyo de los cuerpos de CPU de los métodos intrínsecos. No forma parte de la API.</summary>
    internal static class CpuHelpers
    {
        /// <summary>Candado de las operaciones atómicas: las hace atómicas entre sí.</summary>
        internal static readonly object AtomicLock = new object();

        internal static double Clamp(double x, double lo, double hi) { return x < lo ? lo : (x > hi ? hi : x); }
        internal static double Fract(double x) { return x - System.Math.Floor(x); }
        internal static double Mod(double x, double y) { return x - y * System.Math.Floor(x / y); }

        internal static double SmoothStep(double e0, double e1, double x)
        {
            double t = Clamp((x - e0) / (e1 - e0), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>Mantisa en [0,5, 1) y exponente tales que x = mantisa * 2^exponente.</summary>
        internal static double Frexp(double x, out int exponent)
        {
            exponent = 0;
            if (x == 0.0 || double.IsNaN(x) || double.IsInfinity(x)) return x;
            long bits = BitConverter.DoubleToInt64Bits(x);
            int e = (int)((bits >> 52) & 0x7FF);
            if (e == 0)
            {
                // subnormal: se escala para que tenga exponente propio
                x *= 18014398509481984.0; // 2^54
                bits = BitConverter.DoubleToInt64Bits(x);
                e = (int)((bits >> 52) & 0x7FF) - 54;
            }
            exponent = e - 1022;
            bits = (bits & unchecked((long)0x800FFFFFFFFFFFFFUL)) | (1022L << 52);
            return BitConverter.Int64BitsToDouble(bits);
        }

        internal static uint PopCount(uint v)
        {
            v = v - ((v >> 1) & 0x55555555u);
            v = (v & 0x33333333u) + ((v >> 2) & 0x33333333u);
            return (((v + (v >> 4)) & 0x0F0F0F0Fu) * 0x01010101u) >> 24;
        }

        internal static uint Reverse(uint v)
        {
            uint r = 0;
            for (int i = 0; i < 32; i++) { r = (r << 1) | (v & 1u); v >>= 1; }
            return r;
        }

        internal static uint Clz(uint v)
        {
            if (v == 0) return 32;
            uint n = 0;
            while ((v & 0x80000000u) == 0) { v <<= 1; n++; }
            return n;
        }

        internal static uint Ctz(uint v)
        {
            if (v == 0) return 32;
            uint n = 0;
            while ((v & 1u) == 0) { v >>= 1; n++; }
            return n;
        }

        internal static int FindLsb(uint v) { return v == 0 ? -1 : (int)Ctz(v); }
        internal static int FindMsb(uint v) { return v == 0 ? -1 : 31 - (int)Clz(v); }

        internal static int ExtractInt(int v, int offset, int bits)
        {
            if (bits <= 0) return 0;
            if (offset < 0 || offset >= 32) return 0;
            if (offset + bits > 32) bits = 32 - offset;
            return (v << (32 - offset - bits)) >> (32 - bits);
        }

        internal static uint ExtractUint(uint v, int offset, int bits)
        {
            if (bits <= 0) return 0;
            if (offset < 0 || offset >= 32) return 0;
            if (offset + bits > 32) bits = 32 - offset;
            uint mask = bits >= 32 ? 0xFFFFFFFFu : (1u << bits) - 1u;
            return (v >> offset) & mask;
        }

        internal static uint Insert(uint value, uint insert, int offset, int bits)
        {
            if (bits <= 0) return value;
            if (offset < 0 || offset >= 32) return value;
            if (offset + bits > 32) bits = 32 - offset;
            uint mask = (bits >= 32 ? 0xFFFFFFFFu : (1u << bits) - 1u) << offset;
            return (value & ~mask) | ((insert << offset) & mask);
        }

        internal static int FloatToInt(float f) { return BitConverter.ToInt32(BitConverter.GetBytes(f), 0); }
        internal static uint FloatToUint(float f) { return BitConverter.ToUInt32(BitConverter.GetBytes(f), 0); }
        internal static float IntToFloat(int i) { return BitConverter.ToSingle(BitConverter.GetBytes(i), 0); }
        internal static float UintToFloat(uint u) { return BitConverter.ToSingle(BitConverter.GetBytes(u), 0); }

        /// <summary>Los 16 bits de un half (IEEE 754 binary16) redondeando al par más cercano.</summary>
        internal static uint HalfBits(float f)
        {
            uint bits = FloatToUint(f);
            uint sign = (bits >> 16) & 0x8000u;
            int exp = (int)((bits >> 23) & 0xFFu);
            uint mant = bits & 0x7FFFFFu;
            if (exp == 255) return sign | 0x7C00u | (mant != 0 ? 0x200u : 0u);
            int e = exp - 127 + 15;
            if (e >= 31) return sign | 0x7C00u;
            if (e <= 0)
            {
                if (e < -10) return sign;
                mant |= 0x800000u;
                int shift = 14 - e;
                uint half = mant >> shift;
                uint rest = mant & ((1u << shift) - 1u);
                uint middle = 1u << (shift - 1);
                if (rest > middle || (rest == middle && (half & 1u) != 0)) half++;
                return sign | half;
            }
            uint h = ((uint)e << 10) | (mant >> 13);
            uint r = mant & 0x1FFFu;
            if (r > 0x1000u || (r == 0x1000u && (h & 1u) != 0)) h++;
            return sign | h;
        }

        /// <summary>El float que representan los 16 bits de un half.</summary>
        internal static float HalfToFloat(uint h)
        {
            h &= 0xFFFFu;
            uint sign = (h & 0x8000u) << 16;
            uint exp = (h >> 10) & 0x1Fu;
            uint mant = h & 0x3FFu;
            if (exp == 0)
            {
                if (mant == 0) return UintToFloat(sign);
                int e = -1;
                do { e++; mant <<= 1; } while ((mant & 0x400u) == 0);
                mant &= 0x3FFu;
                return UintToFloat(sign | (uint)((127 - 15 - e) << 23) | (mant << 13));
            }
            if (exp == 31) return UintToFloat(sign | 0x7F800000u | (mant << 13));
            return UintToFloat(sign | ((exp + 112u) << 23) | (mant << 13));
        }

        internal static uint PackUnorm(float x, int bits)
        {
            double max = bits >= 32 ? 4294967295.0 : (double)((1u << bits) - 1u);
            return (uint)System.Math.Round(Clamp(x, 0.0, 1.0) * max, MidpointRounding.ToEven);
        }

        internal static uint PackSnorm(float x, int bits)
        {
            double max = (double)((1u << (bits - 1)) - 1u);
            int v = (int)System.Math.Round(Clamp(x, -1.0, 1.0) * max, MidpointRounding.ToEven);
            return (uint)v & ((1u << bits) - 1u);
        }

        internal static double UnpackUnorm(uint v, int shift, int bits)
        {
            uint mask = (1u << bits) - 1u;
            return ((v >> shift) & mask) / (double)mask;
        }

        internal static double UnpackSnorm(uint v, int shift, int bits)
        {
            int field = (int)((v >> shift) & ((1u << bits) - 1u));
            int signed = (field << (32 - bits)) >> (32 - bits);
            return System.Math.Max(signed / (double)((1u << (bits - 1)) - 1u), -1.0);
        }
    }
}
";
        return string.Format(Header, jsonName) + source.Replace("__NS__", ns);
    }

    // ---------------------------------------------------------------- lector de JSON mínimo, sin dependencias
    sealed class Json
    {
        readonly string _s;
        int _i;

        public Json(string text) { _s = text; }

        public object Parse()
        {
            object value = Value();
            Space();
            if (_i != _s.Length) throw Error("sobra texto al final");
            return value;
        }

        Exception Error(string message) { return new FormatException("JSON inválido en la posición " + _i + ": " + message); }

        void Space() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }

        object Value()
        {
            Space();
            if (_i >= _s.Length) throw Error("fin inesperado");
            char c = _s[_i];
            if (c == '{') return Object();
            if (c == '[') return Array();
            if (c == '"') return String();
            if (Literal("true")) return true;
            if (Literal("false")) return false;
            if (Literal("null")) return null;
            return Number();
        }

        bool Literal(string word)
        {
            if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) return false;
            _i += word.Length;
            return true;
        }

        Dictionary<string, object> Object()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            _i++;
            Space();
            if (_s[_i] == '}') { _i++; return result; }
            while (true)
            {
                Space();
                string key = String();
                Space();
                if (_s[_i++] != ':') throw Error("se esperaba ':'");
                result[key] = Value();
                Space();
                char c = _s[_i++];
                if (c == '}') return result;
                if (c != ',') throw Error("se esperaba ',' o '}'");
            }
        }

        List<object> Array()
        {
            var result = new List<object>();
            _i++;
            Space();
            if (_s[_i] == ']') { _i++; return result; }
            while (true)
            {
                result.Add(Value());
                Space();
                char c = _s[_i++];
                if (c == ']') return result;
                if (c != ',') throw Error("se esperaba ',' o ']'");
            }
        }

        string String()
        {
            if (_s[_i] != '"') throw Error("se esperaba una cadena");
            _i++;
            var sb = new StringBuilder();
            while (true)
            {
                char c = _s[_i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = _s[_i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        _i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
        }

        object Number()
        {
            int start = _i;
            while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
            if (start == _i) throw Error("valor no reconocido");
            return double.Parse(_s.Substring(start, _i - start), CultureInfo.InvariantCulture);
        }
    }
}
