using System.Diagnostics;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace ZeroOptimize.Benchmark;

/// <summary>
/// Eigener GPU-Test ueber Direct3D 11: (1) Compute-Shader mit FMA-Ketten -> GFLOPS, (2) Offscreen-Render-Test 1920x1080
/// mit rechenintensivem Pixel-Shader -> Bilder pro Sekunde. Unabhaengig von VSync und Monitor.
/// </summary>
public static class GpuBench
{
    private const string ComputeSrc = @"
RWStructuredBuffer<float> Out : register(u0);
[numthreads(256,1,1)]
void CS(uint3 id : SV_DispatchThreadID)
{
    float a = id.x * 0.000001f, b = 1.0001f, c = 0.9999f, d = 0.5f;
    [loop] for (int i = 0; i < 256; i++)
    {
        a = mad(a, b, c); b = mad(b, c, d); c = mad(c, d, a); d = mad(d, a, b);
        a = mad(a, b, c); b = mad(b, c, d); c = mad(c, d, a); d = mad(d, a, b);
    }
    Out[id.x] = a + b + c + d;
}";

    private const string RenderSrc = @"
float4 VS(uint id : SV_VertexID) : SV_Position
{
    float2 uv = float2((id << 1) & 2, id & 2);
    return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}
float4 PS(float4 pos : SV_Position) : SV_Target
{
    float2 p = pos.xy * 0.0021 - float2(2.0, 1.1);
    float3 c = 0;
    [loop] for (int i = 0; i < 40; i++)
    {
        p = float2(p.x * p.x - p.y * p.y, 2.0 * p.x * p.y) * 0.5 + float2(0.31, 0.47);
        c += 0.025 * float3(sin(p.x + i), cos(p.y - i), sin(p.x * p.y));
    }
    return float4(c, 1);
}";

    public sealed record Result(double Gflops, double RenderFps, string Adapter);

    public static Result Run(double seconds)
    {
        IDXGIAdapter1? adapter = null;
        string adapterName = "";
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
            adapter = factory.EnumAdapterByGpuPreference<IDXGIAdapter1>(0, GpuPreference.HighPerformance);
            adapterName = adapter.Description1.Description;
        }
        catch (Exception ex) { Log.Warn("DXGI-Adapterwahl nicht moeglich, Standardadapter: " + ex.Message); }

        var levels = new[] { FeatureLevel.Level_11_1, FeatureLevel.Level_11_0 };
        var hr = D3D11.D3D11CreateDevice(adapter, adapter == null ? DriverType.Hardware : DriverType.Unknown, DeviceCreationFlags.None, levels,
            out ID3D11Device device, out ID3D11DeviceContext context);
        adapter?.Dispose();
        if (hr.Failure) throw new InvalidOperationException("D3D11-Gerät konnte nicht erstellt werden: " + hr);
        using (device)
        using (context)
        {
            var gflops = Compute(device, context, seconds);
            var fps = Render(device, context, seconds);
            return new Result(gflops, fps, adapterName);
        }
    }

    private static void Sync(ID3D11Device device, ID3D11DeviceContext ctx)
    {
        using var q = device.CreateQuery(QueryType.Event);
        ctx.End(q);
        var sw = Stopwatch.StartNew();
        while (!ctx.GetData<int>(q, out _) && sw.ElapsedMilliseconds < 10000) Thread.SpinWait(200);
    }

    private static double Compute(ID3D11Device device, ID3D11DeviceContext ctx, double seconds)
    {
        const uint groups = 4096, threads = groups * 256;
        var code = Compiler.Compile(ComputeSrc, "CS", "zero_cs", "cs_5_0");
        using var cs = device.CreateComputeShader(code.Span);
        using var buffer = device.CreateBuffer(new BufferDescription(threads * 4, BindFlags.UnorderedAccess, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 4));
        using var uav = device.CreateUnorderedAccessView(buffer);
        ctx.CSSetShader(cs);
        ctx.CSSetUnorderedAccessView(0, uav);
        // Aufwaermen
        ctx.Dispatch(groups, 1, 1); Sync(device, ctx);
        long dispatches = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds)
        {
            for (int i = 0; i < 4; i++) ctx.Dispatch(groups, 1, 1);
            dispatches += 4;
            Sync(device, ctx);
        }
        sw.Stop();
        ctx.CSSetShader(null);
        double flopsPerThread = 256 * 8 * 2;
        return dispatches * threads * flopsPerThread / sw.Elapsed.TotalSeconds / 1e9;
    }

    private static double Render(ID3D11Device device, ID3D11DeviceContext ctx, double seconds)
    {
        const uint w = 1920, h = 1080;
        var vsCode = Compiler.Compile(RenderSrc, "VS", "zero_vs", "vs_5_0");
        var psCode = Compiler.Compile(RenderSrc, "PS", "zero_ps", "ps_5_0");
        using var vs = device.CreateVertexShader(vsCode.Span);
        using var ps = device.CreatePixelShader(psCode.Span);
        using var tex = device.CreateTexture2D(new Texture2DDescription(Format.R8G8B8A8_UNorm, w, h, 1, 1, BindFlags.RenderTarget));
        using var rtv = device.CreateRenderTargetView(tex);
        ctx.OMSetRenderTargets(rtv);
        ctx.RSSetViewport(0, 0, w, h);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.VSSetShader(vs);
        ctx.PSSetShader(ps);
        ctx.Draw(3, 0); Sync(device, ctx);
        long frames = 0;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds)
        {
            for (int i = 0; i < 5; i++) ctx.Draw(3, 0);
            frames += 5;
            Sync(device, ctx);
        }
        sw.Stop();
        return frames / sw.Elapsed.TotalSeconds;
    }
}
