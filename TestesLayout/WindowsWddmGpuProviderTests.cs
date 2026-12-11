using GerenciadorAplicativos;

internal static class WindowsWddmGpuProviderTests
{
    internal static void Run(bool probeNative = false)
    {
        static void Check(bool condition, string reason)
        { if (!condition) throw new InvalidOperationException("WDDM GPU: " + reason); }

        const string gpuA = "luid_0x00000001_0x00001234_phys_0";
        const string gpuB = "luid_0x00000002_0x00005678_phys_0";
        const string engine3D = "pid_101_" + gpuA + "_eng_0_engtype_3D";
        const string engineCopy = "pid_201_" + gpuA + "_eng_1_engtype_Copy";
        const string another3D = "pid_202_" + gpuA + "_eng_0_engtype_3D";
        Check(WindowsWddmGpuProvider.TryEngineKey(engine3D, out var key, out var engine) &&
              key == new WddmGpuKey(1, 0x1234, 0) && engine == "0:3D",
            "identidade de engine por LUID/phys e número não foi preservada");
        Check(WindowsWddmGpuProvider.TryMemoryKey(gpuB, out var keyB) &&
              keyB == new WddmGpuKey(2, 0x5678, 0), "identidade de GPU B divergente");
        foreach (string invalid in new[]
        {
            "GPU Engine", "pid_X_" + gpuA + "_eng_0_engtype_3D",
            "pid_1_luid_0x01_0x02_phys_64_eng_0_engtype_3D",
            "pid_1_luid_0x01_0x02_phys_0_eng_-1_engtype_3D",
            "pid_1_luid_0x01_0x02_phys_0_eng_0_engtype_3D-suffix"
        })
            Check(!WindowsWddmGpuProvider.TryEngineKey(invalid, out _, out _),
                "nome inválido aceito: " + invalid);
        Check(WindowsWddmGpuProvider.TryEngineKey(
                "pid_1_luid_0x01_0x02_phys_0_eng_0_engtype_3D_suffix",
                out var suffixKey, out var suffixType) &&
              suffixKey == new WddmGpuKey(1, 2, 0) &&
              suffixType == "0:3D_SUFFIX",
            "nome com sufixo alfanumérico deve ser reconhecido sem perder a identidade");
        Check(!WindowsWddmGpuProvider.TryMemoryKey("luid_0x01_0x02_phys_64", out _) &&
              !WindowsWddmGpuProvider.TryMemoryKey("luid_0x01_0x02", out _),
            "memória sem phys válido foi aceita");
        Check(WindowsWddmGpuProvider.Counter((ulong)42) == 42 &&
              WindowsWddmGpuProvider.Counter("42") == 42 &&
              WindowsWddmGpuProvider.Counter(0) == 0 &&
              WindowsWddmGpuProvider.Counter(null) is null &&
              WindowsWddmGpuProvider.Counter(-1) is null &&
              WindowsWddmGpuProvider.Counter("42.9") is null &&
              WindowsWddmGpuProvider.Counter(double.NaN) is null,
              "leitura de contador não foi validada");

        var aggregated = WindowsWddmGpuProvider.Join(
            [
                new(engine3D, 12UL),
                new(another3D, 18UL),
                new(engineCopy, 6UL),
                new("pid_303_" + gpuB + "_eng_0_engtype_3D", 71UL)
            ],
            [
                new(gpuB, 1_234_000UL, 5_000UL),
                new(gpuA, 2_000_000UL, 100_000UL)
            ]);
        Check(aggregated.State == HardwareDiscoveryState.Complete &&
              aggregated.Adapters.Count == 2 &&
              aggregated.Adapters[0].Key == key &&
              aggregated.Adapters[0].BusiestEnginePercent.Value == 30 &&
              aggregated.Adapters[0].DedicatedUsedBytes.Value == 2_000_000 &&
              aggregated.Adapters[1].BusiestEnginePercent.Value == 71 &&
              aggregated.Adapters[1].DedicatedUsedBytes.Value == 1_234_000,
            "GPU por LUID confundiu adaptadores ou somou engines diferentes");

        // O Windows pode relatar várias engines por GPU; 3D, cópia,
        // compute e vídeo não são frações somáveis de uma engine única.
        var multiEngine = WindowsWddmGpuProvider.Join(
            [
                new(engine3D, 12UL), new(another3D, 18UL),
                new(engineCopy, 6UL),
                new("pid_15_" + gpuA + "_eng_2_engtype_Compute_0", 53UL),
                new("pid_16_" + gpuA + "_eng_3_engtype_VideoDecode", 24UL),
                new("pid_17_" + gpuA + "_eng_4_engtype_VideoEncode", 0UL),
                new("pid_18_" + gpuA + "_eng_5_engtype_3D", 41UL)
            ], [new(gpuA, 1_234_567UL, 12_345UL)]);
        var detail = multiEngine.Adapters.Single();
        Check(multiEngine.State == HardwareDiscoveryState.Complete &&
              detail.Engines.Count == 6 &&
              detail.BusiestEnginePercent.Value == 53 &&
              detail.BusiestOfType("3D").Value == 41 &&
              detail.BusiestOfType("COPY").Value == 6 &&
              detail.BusiestOfType("COMPUTE_0").Value == 53 &&
              detail.BusiestOfType("COMPUTE").Value == 53 &&
              detail.BusiestOfType("VIDEODECODE").Value == 24 &&
              detail.BusiestOfType("VIDEOENCODE").Value == 0 &&
              detail.BusiestOfType("RAYTRACING").Value is null,
            "as engines por tipo devem ser medidas separadamente, sem inventar somas");
        Check(detail.Engines.Select(x => x.EngineType).Distinct().Count() >= 5 &&
              detail.Engines.All(x => !x.EngineIndex.Contains("pid_", StringComparison.OrdinalIgnoreCase)),
            "snapshot de engines não deve expor IDs de processos");
        var enginesPartiais = WindowsWddmGpuProvider.Join(
            [new(engine3D, 99UL), new(another3D, 90UL), new(engineCopy, 4UL)], []);
        Check(enginesPartiais.State == HardwareDiscoveryState.Partial &&
              enginesPartiais.Adapters.Single().BusiestOfType("3D").Value is null &&
              enginesPartiais.Adapters.Single().BusiestOfType("COPY").Value == 4,
            "engine impossível não pode contaminar os demais motores válidos");
        var zeroMeasured = WindowsWddmGpuProvider.Join([new(engine3D, 0UL)], []);
        Check(zeroMeasured.Adapters.Single().BusiestOfType("3D").Value == 0 &&
              zeroMeasured.Adapters.Single().BusiestOfType("COMPUTE").Value is null,
            "0% medido difere de engine não oferecido");

        var incomplete = WindowsWddmGpuProvider.Join(
            [new(engine3D, 99), new(another3D, 90), new(engineCopy, 16)],
            [new(gpuA, 60, 70), new(gpuA, 80, 90)]);
        Check(incomplete.State == HardwareDiscoveryState.Partial &&
              incomplete.Adapters.Count == 1 &&
              incomplete.Adapters[0].BusiestEnginePercent.Value == 16 &&
              incomplete.Adapters[0].DedicatedUsedBytes.Value is null &&
              incomplete.Adapters[0].SharedUsedBytes.Value is null,
            "engine >100 ou memória duplicada deveria ser inconclusiva");
        var empty = WindowsWddmGpuProvider.Join([], []);
        Check(empty.State == HardwareDiscoveryState.Unavailable &&
              empty.Adapters.Count == 0 &&
              !string.IsNullOrEmpty(empty.Limitation),
            "sem contador WDDM, não inventar GPU ociosa");

        RunEngineIdentityRegressions(Check);

        if (probeNative && OperatingSystem.IsWindows())
        {
            var actual = WindowsWddmGpuProvider.Capture(CancellationToken.None);
            Check(actual.CapturedAtUtc.Offset == TimeSpan.Zero &&
                  actual.Adapters.Count <= 4096 &&
                  actual.Adapters.All(a => a.BusiestEnginePercent.Value is null ||
                      a.BusiestEnginePercent.Value is >= 0 and <= 100),
                "captura WDDM violou estado/limites");
            Console.WriteLine($"WDDM probe estado={actual.State} adaptadores={actual.Adapters.Count}");
        }
        Console.WriteLine("OK WDDM GPU: AMD/Intel/NVIDIA por LUID e utilização por engine.");
    }

    internal static void RunEngineIdentityRegressions(Action<bool, string> check)
    {
        const string gpuA = "luid_0x00000001_0x00001234_phys_0";
        const string gpuB = "luid_0x00000002_0x00005678_phys_0";
        const string engine = "pid_101_" + gpuA + "_eng_0_engtype_3D";
        const string copy = "pid_201_" + gpuA + "_eng_1_engtype_Copy";
        const string alias = "pid_00101_luid_0x1_0x1234_phys_00_eng_00_engtype_3d";
        foreach (var repeated in new[] { new WddmEngineCounterRow(engine, 20UL),
            new WddmEngineCounterRow(engine, 27UL), new WddmEngineCounterRow(alias, 20UL) })
        {
            var result = WindowsWddmGpuProvider.Join([new(engine, 20UL), repeated,
                new(copy, 7UL), new("pid_303_" + gpuB + "_eng_0_engtype_3D", 43UL)],
                [new(gpuA, 2000UL, 100UL)]);
            var first = result.Adapters[0];
            check(result.State == HardwareDiscoveryState.Partial && first.BusiestOfType("3D").Value is null &&
                first.BusiestEnginePercent.Value == 7 && first.DedicatedUsedBytes.Value == 2000 &&
                result.Adapters[1].BusiestEnginePercent.Value == 43,
                "instância repetida torna apenas sua engine inconclusiva, sem somar PID duas vezes: " + repeated.Name + "/" + repeated.UtilizationPercentage);
        }
        var normalized = WindowsWddmGpuProvider.Join([new(engine, 12UL),
            new("pid_202_luid_0x1_0x1234_phys_00_eng_00_engtype_3d", 18UL)], []);
        check(normalized.State == HardwareDiscoveryState.Complete && normalized.Adapters.Single().Engines.Count == 1 &&
            normalized.Adapters.Single().BusiestEnginePercent.Value == 30,
            "índices numéricos equivalentes unem processos distintos da mesma engine");
        check(WindowsWddmGpuProvider.TryEngineKey(alias, out var key, out var engineKey) &&
            key == new WddmGpuKey(1, 0x1234, 0) && engineKey == "0:3D",
            "normalização numérica preserva a chave pública da engine");
        check(!WindowsWddmGpuProvider.TryEngineKey("pid_4294967296_" + gpuA + "_eng_0_engtype_3D", out _, out _),
            "PID fora do intervalo DWORD não identifica um processo Windows");
        check(!WindowsWddmGpuProvider.TryEngineKey("pid_101_" + gpuA + "_eng_4294967296_engtype_3D", out _, out _),
            "índice de engine fora do intervalo UINT não identifica um motor");
        check(!WindowsWddmGpuProvider.TryEngineKey(engine + "\n", out _, out _) &&
            !WindowsWddmGpuProvider.TryMemoryKey(gpuA + "\n", out _),
            "identificadores de contadores exigem correspondência integral");
    }
}
