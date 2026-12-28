namespace GerenciadorAplicativos;
internal static class GpuMetadataPolicy {
private static string Gib(ulong value) => $"{value / 1073741824d:0.##} GiB";
internal static string V269BarEvidence(DxgiGpuIdentity adapter, NvidiaGpuSensorSample? nvidia)
    {
        if (!adapter.IsSoftware && adapter.DiscreteGpuUploadHeapSupported == true)
            return GfTesterProfile.Enabled ? "N/D · VRAM acessível (D3D12)" : "Ativo (D3D12)";
        return nvidia?.Bar1TotalBytes is { } bar ? "N/D · BAR1 " + Gib(bar) : "N/D";
    }

    internal static string? V269GpuMemoryType(NvidiaGpuSensorSample gpu, ulong dedicatedBytes) =>
        gpu.PciIdentity?.Vendor == 0x10de && gpu.ReportedArchitecture == "Blackwell" &&
        string.Equals(gpu.Name, "NVIDIA GeForce RTX 5060 Ti", StringComparison.OrdinalIgnoreCase) &&
        (dedicatedBytes == 8UL << 30 || dedicatedBytes == 16UL << 30)
        ? "GDDR7" : null;

    }
