using YotsubaShader;
using YotsubaShader.Compute;
using YotsubaShader.Compute.Example.Shaders;
using YotsubaShader.Graphics;

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new Exception("FALLO: " + message);
    }

    Console.WriteLine("OK: " + message);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        Console.WriteLine($"OK ({typeof(T).Name}): {message}");
        return;
    }
    catch (Exception exception)
    {
        throw new Exception($"FALLO: se esperaba {typeof(T).Name} ({message}) y llegó {exception.GetType().Name}: {exception.Message}");
    }

    throw new Exception($"FALLO: se esperaba {typeof(T).Name} ({message}) y no lanzó nada.");
}

static int[] Expected() => [12, 14, 16, 18, 30, 32, 34, 36];

static ArrayComputeShader NewShader() => new()
{
    ArrBuff = [1, 2, 3, 4, 5, 6, 7, 8],
    Weights = [10, 10, 10, 10, 20, 20, 20, 20],
};

// ---------------------------------------------------------------- CPU reference
Console.WriteLine("=== Backend CPU (referencia) ===");
YotsubaCompute.LoadReference(GraphicsApi.Metal);
Console.WriteLine($"Backend: {YotsubaCompute.BackendName}, API: {YotsubaCompute.Api}, IsReference: {YotsubaCompute.IsReferenceBackend}");
Check(YotsubaCompute.IsReferenceBackend, "LoadReference usa el backend CPU");
Check(YotsubaCompute.Supports(Feature.Compute), "CPU declara Feature.Compute");
Check(!YotsubaCompute.Supports(Feature.DeviceAddress), "CPU no declara DeviceAddress");
Check(YotsubaCompute.UnsupportedReason(Feature.DeviceAddress) is not null, "CPU explica por qué no hay DeviceAddress");

{
    var shader = NewShader();
    var response = shader.DispatchComputeShader(1, 1, 1, materialize: true);
    Check(response.Succeeded && response.Error is null, "dispatch síncrono CPU tuvo éxito");
    Check(shader.ArrBuff.SequenceEqual(Expected()), "ArrBuff materializado automáticamente: " + string.Join(",", shader.ArrBuff));
    Check(shader.Weights.SequenceEqual([10, 10, 10, 10, 20, 20, 20, 20]), "Weights (solo lectura) intacto");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "segunda materialización tras materialize: true");
    Expect<NotSupportedException>(() => shader.GetWeightsFromGPU(), "GetWeightsFromGPU en buffer de solo lectura");
    Check(response.Weights.Length == 8, "Length de la respuesta es 8");
}

{
    var shader = NewShader();
    var response = shader.DispatchComputeShader(1, 1, 1, materialize: false);
    Check(shader.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "materialize: false deja el campo sin tocar");
    var data = shader.GetArrBuffFromGPU();
    Check(data.SequenceEqual(Expected()), "GetArrBuffFromGPU materializa el resultado");
    Check(ReferenceEquals(data, shader.ArrBuff), "reutiliza el array del campo si el tamaño coincide");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "segunda materialización manual");
    Expect<InvalidOperationException>(() => response.ArrBuff.Materialize(new int[8]), "Materialize(span) tras materializar");
}

{
    var shader = NewShader();
    var response = shader.DispatchComputeShader(1, 1, 1, materialize: false);
    var span = new int[8];
    response.ArrBuff.Materialize(span);
    Check(span.SequenceEqual(Expected()), "Materialize(Span) escribe en el destino");
    Check(shader.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "Materialize(Span) no toca el campo");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "Get tras Materialize(Span) lanza");
    Expect<InvalidOperationException>(() => response.ArrBuff.Materialize(new int[4], 0, 8), "segunda materialización en span lanza");
}

{
    var shader = NewShader();
    var r1 = shader.DispatchComputeShader(1, 1, 1, materialize: false);
    shader.ArrBuff[0] = 100;
    var handle = r1.ArrBuff.Handle;
    Check(handle.IsValid, "handle válido tras el dispatch");
    Expect<NotSupportedException>(() => handle.GetDeviceAddress(), "GetDeviceAddress sin Feature.DeviceAddress");
    var r2 = shader.DispatchComputeShader(1, 1, 1, materialize: false);
    Check(!handle.IsValid, "el handle queda inválido tras un nuevo dispatch");
    Expect<InvalidOperationException>(() => handle.GetDeviceAddress(), "handle inválido lanza InvalidOperationException");
    var r2Handle = shader.GetReferenceArrBuffFromGPU();
    Check(r2Handle.IsValid, "GetReference da un handle nuevo y válido");
    Expect<InvalidOperationException>(() => _ = r1.ArrBuff.Handle, "respuesta antigua reemplazada por otro dispatch lanza al pedir Handle");
    _ = r2;
}

{
    var shader = NewShader();
    var response = shader.DispatchComputeShaderFor(8, 1, 1);
    Check(response.Succeeded && shader.ArrBuff.SequenceEqual(Expected()), "DispatchComputeShaderFor(8) calcula 2 grupos de 4");
    var shader2 = NewShader();
    var response2 = shader2.DispatchComputeShaderFor(5, 3, 1);
    Check(response2.Succeeded, "DispatchComputeShaderFor(5,3,1) con división hacia arriba");
}

{
    var shader = NewShader();
    var response = shader.DispatchComputeShader(2, 1, 1); // 16 hilos, el shader corta en i >= Length
    Check(response.Succeeded && shader.ArrBuff.SequenceEqual(Expected()), "grupos de más: el guard i >= Length evita desbordar");
}

{
    var shader = NewShader();
    var response = shader.DispatchComputeShader(1, 1, 1, materialize: false);
    Expect<InvalidOperationException>(() => shader.GetExtraFromGPU(), "GetExtraFromGPU (no usado en Compute, estado None) lanza");
    Expect<InvalidOperationException>(() => shader.GetReferenceExtraFromGPU(), "handle de Extra tras estado None lanza");
    Expect<InvalidOperationException>(() => response.Extra.Materialize(new float[1]), "Materialize de Extra en estado None lanza");
    Check(shader.Extra.Length == 0, "el campo Extra no se toca");
}

{
    var shader = NewShader();
    shader.LoadResourcesFromCpuToGpu();
    shader.ArrBuff[0] = 100; // mutar en sitio no se detecta
    shader.UploadArrBuff();
    var response = shader.DispatchComputeShader(1, 1, 1);
    Check(response.Succeeded && shader.ArrBuff[0] == 210, "UploadArrBuff re-sube el array mutado en sitio");
}

Console.WriteLine("=== Async CPU ===");
{
    var shader = NewShader();
    ArrayComputeShaderResponse? callbackResponse = null;
    bool ranBeforeEndFrame = false;
    shader.DispatchComputeShaderAsync(1, 1, 1, response =>
    {
        ranBeforeEndFrame = true;
        callbackResponse = response;
        Check(shader.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "el campo aún no está materializado dentro del callback");
        response.ArrBuff.Materialize(new Span<int>(new int[8]));
    });
    Check(!ranBeforeEndFrame, "el callback no se ejecuta dentro de DispatchComputeShaderAsync");
    YotsubaCompute.EndFrame();
    Check(ranBeforeEndFrame && callbackResponse is { Succeeded: true }, "el callback corre en EndFrame");
    Check(shader.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "el callback Materialize(Span) impide la materialización automática");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "materialización automática no ocurrió tras el callback");
}

{
    var shader = NewShader();
    shader.DispatchComputeShaderAsync(1, 1, 1, response => response.ArrBuff.NoMaterialize());
    YotsubaCompute.EndFrame();
    Check(shader.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "NoMaterialize() en callback evita la materialización");
    // Referenced aún admite una primera materialización manual (el resultado no se consumió).
    var data = shader.GetArrBuffFromGPU();
    Check(data.SequenceEqual(Expected()), "Get tras NoMaterialize materializa una vez");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "segunda materialización tras NoMaterialize + Get lanza");
}

{
    var shader = NewShader();
    shader.DispatchComputeShaderAsync(1, 1, 1, response => { });
    YotsubaCompute.EndFrame();
    Check(shader.ArrBuff.SequenceEqual(Expected()), "sin reclamar en el callback, EndFrame materializa automáticamente");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "Get tras materialización automática de async lanza");
}

{
    var shader = NewShader();
    var task = shader.DispatchComputeShaderAsync(1, 1, 1);
    Check(!task.IsCompleted, "Task pendiente hasta EndFrame");
    YotsubaCompute.EndFrame();
    var response = task.GetAwaiter().GetResult();
    Check(response.Succeeded && shader.ArrBuff.SequenceEqual(Expected()), "Task<Response> se completa en EndFrame y el campo se materializa");
}

{
    var shader = NewShader();
    int calls = 0;
    shader.DispatchComputeShaderAsync(1, 1, 1, _ => calls++);
    YotsubaCompute.EndFrame();
    YotsubaCompute.EndFrame();
    Check(calls == 1, "el callback solo se ejecuta una vez");
}

Console.WriteLine("=== Liberación diferida CPU ===");
{
    var shader = NewShader();
    shader.DispatchComputeShader(1, 1, 1);
    var handle = shader.GetReferenceArrBuffFromGPU();
    Check(handle.IsValid, "handle válido antes de release");
    shader.ReleaseResources();
    Check(!handle.IsValid, "ReleaseResources invalida handles");
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "Get tras Release lanza");
    YotsubaCompute.EndFrame();
    var shader2 = NewShader();
    shader2.DispatchComputeShader(1, 1, 1);
    Check(shader2.ArrBuff.SequenceEqual(Expected()), "el shader sigue funcionando tras liberar y reasignar");
}

YotsubaCompute.Unload();
Check(!YotsubaCompute.IsLoaded, "Unload descarga el runtime");

// ---------------------------------------------------------------- Metal
Console.WriteLine("=== Backend Metal ===");
YotsubaCompute.Load(IntPtr.Zero, GraphicsApi.Metal);
Console.WriteLine($"Backend: {YotsubaCompute.BackendName}, API: {YotsubaCompute.Api}, IsReference: {YotsubaCompute.IsReferenceBackend}");
if (YotsubaCompute.IsReferenceBackend)
{
    Console.WriteLine("AVISO: Metal no disponible; se ejecutó la referencia CPU.");
}
else
{
    Check(YotsubaCompute.Supports(Feature.Compute), "Metal declara Feature.Compute");
    Check(YotsubaCompute.Supports(Feature.AsyncReadback), "Metal declara AsyncReadback");
    Check(!YotsubaCompute.Supports(Feature.DeviceAddress), "Metal no declara DeviceAddress (honesto)");
    Check(YotsubaCompute.UnsupportedReason(Feature.DeviceAddress) is not null, "Metal explica el motivo de DeviceAddress");

    var shader = NewShader();
    var response = shader.DispatchComputeShader(1, 1, 1, materialize: true);
    Check(response.Succeeded, "dispatch Metal tuvo éxito: " + response.Error?.Message);
    Check(shader.ArrBuff.SequenceEqual(Expected()), "Metal ArrBuff: " + string.Join(",", shader.ArrBuff));
    Expect<InvalidOperationException>(() => shader.GetArrBuffFromGPU(), "segunda materialización en Metal");
    Expect<NotSupportedException>(() => shader.GetWeightsFromGPU(), "GetWeightsFromGPU en Metal (solo lectura)");

    var shader2 = NewShader();
    var r = shader2.DispatchComputeShader(1, 1, 1, materialize: false);
    var span = new int[8];
    r.ArrBuff.Materialize(span);
    Check(span.SequenceEqual(Expected()), "Metal Materialize(Span)");
    r.ArrBuff.NoMaterialize();

    var shaderAsync = NewShader();
    var task = shaderAsync.DispatchComputeShaderAsync(1, 1, 1);
    // La tarea se completa en el primer EndFrame en que la GPU ya terminó (en un juego, cada frame).
    for (int frame = 0; frame < 1000 && !task.IsCompleted; frame++)
    {
        Thread.Sleep(1);
        YotsubaCompute.EndFrame();
    }

    Check(task.IsCompleted, "la tarea asíncrona se completa tras el fence");
    var asyncResponse = task.GetAwaiter().GetResult();
    Check(asyncResponse.Succeeded, "dispatch asíncrono Metal tuvo éxito: " + asyncResponse.Error?.Message);
    Check(shaderAsync.ArrBuff.SequenceEqual(Expected()), "Metal async ArrBuff: " + string.Join(",", shaderAsync.ArrBuff));
    Expect<InvalidOperationException>(() => shaderAsync.GetArrBuffFromGPU(), "GetArrBuffFromGPU tras la materialización automática de la tarea lanza");

    // Callback + bombeo de frames: NoMaterialize dentro del callback deja el campo sin tocar.
    var shaderCallback = NewShader();
    ArrayComputeShaderResponse? callbackResult = null;
    shaderCallback.DispatchComputeShaderAsync(1, 1, 1, response =>
    {
        callbackResult = response;
        response.ArrBuff.NoMaterialize();
    });
    for (int frame = 0; frame < 1000 && callbackResult is null; frame++)
    {
        Thread.Sleep(1);
        YotsubaCompute.EndFrame();
    }

    Check(callbackResult is { Succeeded: true }, "callback asíncrono Metal ejecutado: " + callbackResult?.Error?.Message);
    Check(shaderCallback.ArrBuff.SequenceEqual([1, 2, 3, 4, 5, 6, 7, 8]), "NoMaterialize en callback Metal deja el campo sin tocar");
    var materialized = shaderCallback.GetArrBuffFromGPU();
    Check(materialized.SequenceEqual(Expected()), "GetArrBuffFromGPU tras NoMaterialize en Metal: " + string.Join(",", materialized));

    // Textura PNG 2x2 (rojo, verde / azul, blanco) + sampler combinado: muestreo lineal en (0.5, 0.5).
    const string PngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAEklEQVR4nGP4z8DwHwyBNBgAAEnICff5q7YNAAAAAElFTkSuQmCC";
    var texture = new Texture(Convert.FromBase64String(PngBase64), ImageFormat.Png);
    Check(texture.Dimension == TextureDimension.Texture2D && texture.Width == 2 && texture.Height == 2, "Texture PNG decodificada 2x2");

    var texShader = new TextureComputeShader();
    try
    {
        texShader.DispatchComputeShader(1, 1, 1);
        throw new Exception("FALLO: Dispatch sin textura debía lanzar");
    }
    catch (InvalidOperationException exception) when (exception.Message.Contains("Tex", StringComparison.Ordinal))
    {
        Console.WriteLine("OK (InvalidOperationException): Dispatch sin textura nombra el recurso Tex");
    }

    texShader.SetTex(texture);
    // El tamaño del buffer lo fija el array del campo en el momento del dispatch.
    texShader.Out = new YotsubaShader.GlslSyntax.Types.vec4[4];
    var texResponse = texShader.DispatchComputeShader(1, 1, 1, materialize: true);
    Check(texResponse.Succeeded, "dispatch de textura Metal tuvo éxito: " + texResponse.Error?.Message);
    Check(texShader.Out.Length == 4, "Out materializado con 4 elementos: " + texShader.Out.Length);
    bool sampled = texShader.Out.All(v =>
        MathF.Abs(v.X - 0.5f) < 1e-4f && MathF.Abs(v.Y - 0.5f) < 1e-4f && MathF.Abs(v.Z - 0.5f) < 1e-4f && MathF.Abs(v.W - 1f) < 1e-4f);
    Check(sampled, "muestreo lineal de la textura 2x2 da (0.5, 0.5, 0.5, 1): " + string.Join("; ", texShader.Out.Select(v => $"({v.X},{v.Y},{v.Z},{v.W})")));
    Expect<InvalidOperationException>(() => texShader.GetOutFromGPU(), "GetOutFromGPU tras materialize: true lanza");

    // Dispose de la textura: el siguiente dispatch debe fallar con un error claro que nombre Tex.
    texture.Dispose();
    try
    {
        texShader.DispatchComputeShader(1, 1, 1);
        throw new Exception("FALLO: Dispatch con textura liberada debía lanzar");
    }
    catch (ObjectDisposedException exception) when (exception.Message.Contains("Tex", StringComparison.Ordinal))
    {
        Console.WriteLine("OK (ObjectDisposedException): Dispatch con textura liberada nombra Tex");
    }

    Expect<NotSupportedException>(() => new Texture([0xFF, 0xD8, 0xFF, 0xD9], ImageFormat.Jpeg), "JPEG no soportado (decodificador no incluido)");
    SamplerState.Default.Dispose();
    Check(!SamplerState.Default.IsDisposed, "SamplerState.Default.Dispose es no-op");
}

YotsubaCompute.Unload();
Console.WriteLine("TODO OK");
