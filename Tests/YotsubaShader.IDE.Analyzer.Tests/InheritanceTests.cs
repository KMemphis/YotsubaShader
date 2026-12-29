namespace YotsubaShader.IDE.Analyzer.Tests;

public class InheritanceTests
{
    [Fact]
    public void Resources_of_a_base_class_are_checked()
    {
        AnalyzerHarness.Expect("""
            public class Base { [DescriptorSet(0)] [Binding(1)] public Texture2D A; }
            public class S : Base { [DescriptorSet(0)] [Binding(1)] public SamplerState B; [ShaderStage(Stage.Fragment)] public float FS() { return 1f; } }
            """, "YS0302");
    }

    [Fact]
    public void Plain_fields_of_a_base_class_are_not_reported()
    {
        AnalyzerHarness.ExpectNone("""
            public class Base { public float CpuOnly; }
            public class S : Base { [ShaderStage(Stage.Fragment)] public float FS() { return 1f; } }
            """, "YS0310");
    }
}
