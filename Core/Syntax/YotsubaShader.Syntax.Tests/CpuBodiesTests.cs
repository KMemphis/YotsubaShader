using System.Reflection;
using Hlsl = YotsubaShader.HlslSyntax.Methods;
using Glsl = YotsubaShader.GlslSyntax.Methods;
using Spirv = YotsubaShader.SpirvSyntax.Methods;
using Msl = YotsubaShader.MslSyntax.Methods;
using Wgsl = YotsubaShader.WgslSyntax.Methods;
using float2 = YotsubaShader.HlslSyntax.Types.float2;
using float3 = YotsubaShader.HlslSyntax.Types.float3;
using float2x2 = YotsubaShader.HlslSyntax.Types.float2x2;
using vec2 = YotsubaShader.GlslSyntax.Types.vec2;
using mat2 = YotsubaShader.GlslSyntax.Types.mat2;

namespace YotsubaShader.Syntax.Tests;

/// <summary>Los métodos intrínsecos generados corren en la CPU con el resultado correcto y sin lanzar excepciones.</summary>
public class CpuBodiesTests
{
    private const float Tolerance = 1e-5f;

    [Fact]
    public void Scalar_math_matches_System_Math()
    {
        Assert.Equal(MathF.Sin(0.5f), Hlsl.Math.sin(0.5f), Tolerance);
        Assert.Equal(0.25f, Hlsl.Math.frac(2.25f), Tolerance);
        Assert.Equal(2.5f, Hlsl.Math.lerp(0f, 10f, 0.25f), Tolerance);
        Assert.Equal(0.5f, Hlsl.Math.smoothstep(0f, 1f, 0.5f), Tolerance);
        Assert.Equal(2.5f, Glsl.Math.mix(0f, 10f, 0.25f), Tolerance);
        Assert.Equal(1f, Spirv.Math.FMin(1f, 2f), Tolerance);
    }

    [Fact]
    public void Vector_math_is_componentwise()
    {
        float3 n = Hlsl.Math.normalize(new float3(3f, 0f, 4f));
        Assert.Equal(0.6f, n.X, Tolerance);
        Assert.Equal(0.8f, n.Z, Tolerance);

        float3 c = Hlsl.Math.cross(new float3(1f, 0f, 0f), new float3(0f, 1f, 0f));
        Assert.Equal(new[] { 0f, 0f, 1f }, new[] { c.X, c.Y, c.Z });
        Assert.Equal(11f, Hlsl.Math.dot(new float2(1f, 2f), new float2(3f, 4f)), Tolerance);
    }

    [Fact]
    public void Matrix_products_use_math_notation()
    {
        // filas [1 2; 3 4]: se guarda por columnas
        var m = new float2x2 { C0 = new float2(1f, 3f), C1 = new float2(2f, 4f) };
        float2 columnProduct = Hlsl.Math.mul(m, new float2(1f, 1f));
        float2 rowProduct = Hlsl.Math.mul(new float2(1f, 1f), m);
        Assert.Equal(new[] { 3f, 7f }, new[] { columnProduct.X, columnProduct.Y });
        Assert.Equal(new[] { 4f, 6f }, new[] { rowProduct.X, rowProduct.Y });
        Assert.Equal(-2f, Hlsl.Math.determinant(m), Tolerance);
        Assert.Equal(2f, Hlsl.Math.transpose(m).C0.Y, Tolerance);
    }

    [Fact]
    public void Matrix_inverse_undoes_the_matrix()
    {
        var m = new mat2 { C0 = new vec2(4f, 3f), C1 = new vec2(2f, 1f) };   // [4 2; 3 1]
        mat2 inverse = Glsl.Math.inverse(m);
        Assert.Equal(-0.5f, inverse.C0.X, Tolerance);
        Assert.Equal(1.5f, inverse.C0.Y, Tolerance);
        Assert.Equal(1f, inverse.C1.X, Tolerance);
        Assert.Equal(-2f, inverse.C1.Y, Tolerance);
    }

    [Fact]
    public void Out_parameters_are_assigned()
    {
        Hlsl.Math.sincos(0f, out float s, out float c);
        Assert.Equal(0f, s, Tolerance);
        Assert.Equal(1f, c, Tolerance);

        float mantissa = Hlsl.Math.frexp(8f, out float exp);
        Assert.Equal(0.5f, mantissa, Tolerance);
        Assert.Equal(4f, exp, Tolerance);

        float fraction = Hlsl.Math.modf(3.75f, out float whole);
        Assert.Equal(0.75f, fraction, Tolerance);
        Assert.Equal(3f, whole, Tolerance);

        Assert.Equal(0f, Msl.Math.sincos(0f, out float mslCos), Tolerance);
        Assert.Equal(1f, mslCos, Tolerance);
    }

    [Fact]
    public void Bit_operations()
    {
        Assert.Equal(8u, Hlsl.Math.countbits(0xF0F0u));
        Assert.Equal(4, Hlsl.Math.firstbithigh(0x10));
        Assert.Equal(1.5f, Hlsl.Math.asfloat(Hlsl.Math.asint(1.5f)), Tolerance);
        Assert.Equal(0x3C00u, Hlsl.Math.f32tof16(1f));
        Assert.Equal(-2f, Hlsl.Math.f16tof32(0xC000u), Tolerance);
        Assert.Equal(13u, Glsl.Math.bitfieldExtract(0xB4u, 2, 4));
        Assert.Equal(0xC0003C00u, Glsl.Math.packHalf2x16(new vec2(1f, -2f)));
        Assert.Equal(-2f, Glsl.Math.unpackHalf2x16(0xC0003C00u).Y, Tolerance);
    }

    [Fact]
    public void Extended_arithmetic()
    {
        Glsl.Math.umulExtended(0xFFFFFFFFu, 2u, out uint msb, out uint lsb);
        Assert.Equal(1u, msb);
        Assert.Equal(0xFFFFFFFEu, lsb);

        uint sum = Glsl.Math.uaddCarry(0xFFFFFFFFu, 1u, out uint carry);
        Assert.Equal(0u, sum);
        Assert.Equal(1u, carry);
    }

    [Fact]
    public void Rounding_depends_on_the_language()
    {
        Assert.Equal(2f, Hlsl.Math.round(2.5f), Tolerance);   // al par más cercano
        Assert.Equal(3f, Msl.Math.round(2.5f), Tolerance);    // MSL se aleja de cero
    }

    [Fact]
    public void Select_picks_by_condition()
    {
        Assert.Equal(2f, Hlsl.Math.select(true, 2f, 1f), Tolerance);
        Assert.Equal(1f, Hlsl.Math.select(false, 2f, 1f), Tolerance);
        Assert.Equal(2f, Wgsl.Math.select(1f, 2f, true), Tolerance);
    }

    [Fact]
    public void Atomics_return_and_store()
    {
        int value = 10;
        Hlsl.Intrinsic.InterlockedAdd(ref value, 5, out int original);
        Assert.Equal(10, original);
        Assert.Equal(15, value);

        uint other = 7u;
        Assert.Equal(7u, Glsl.Intrinsic.atomicAdd(ref other, 3u));
        Assert.Equal(10u, other);
    }

    [Fact]
    public void Shader_only_operations_do_not_throw()
    {
        Assert.Equal(0f, Hlsl.Intrinsic.ddx(1.5f));
        Hlsl.Intrinsic.clip(-1f);
        Hlsl.Intrinsic.GroupMemoryBarrierWithGroupSync();
        Assert.Equal(default, Hlsl.Intrinsic.Sample(default, default, new float2(0.5f, 0.5f)));
    }

    public static IEnumerable<object[]> Syntaxes() => new[]
    {
        new object[] { "HLSL", new[] { typeof(Hlsl.Math), typeof(Hlsl.Intrinsic) }, 0 },
        new object[] { "GLSL", new[] { typeof(Glsl.Math), typeof(Glsl.Intrinsic) }, 0 },
        new object[] { "SPIR-V", new[] { typeof(Spirv.Math), typeof(Spirv.Intrinsic) }, 0 },
        // MSL y WGSL tienen tipos de relleno (atomic<T>, interpolant, resultados de frexp/modf) sin datos que operar.
        new object[] { "MSL", new[] { typeof(Msl.Math), typeof(Msl.Intrinsic) }, 40 },
        new object[] { "WGSL", new[] { typeof(Wgsl.Math), typeof(Wgsl.Intrinsic) }, 70 },
    };

    [Theory]
    [MemberData(nameof(Syntaxes))]
    public void Every_generated_method_runs_without_throwing(string syntax, Type[] classes, int allowedUnsupported)
    {
        int unsupported = 0, called = 0;
        foreach (MethodInfo method in classes.SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Static)))
        {
            if (method.IsGenericMethodDefinition) continue;
            object?[] args = method.GetParameters()
                .Select(p => { Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType; return t.IsValueType ? Activator.CreateInstance(t) : null; })
                .ToArray();
            try { method.Invoke(null, args); called++; }
            catch (TargetInvocationException e) when (e.InnerException is NotSupportedException) { unsupported++; }
            catch (TargetInvocationException e) { Assert.Fail(syntax + ": " + method + " threw " + e.InnerException); }
        }
        Assert.True(called > 500, syntax + " only ran " + called + " methods");
        Assert.InRange(unsupported, 0, allowedUnsupported);
    }
}
