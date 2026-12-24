<div align="center">

<img src="Assets/GF-public-banner.svg" alt="Gerenciador Final (GF) — Windows maintenance with clarity and control" width="100%" />

**Free · Open source · Windows 10/11 x64**

**[Download the R41 tester candidate](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores)** · [Share feedback](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml)

[Português](README.md) · [Contribute](CONTRIBUTING.md#english) · [Public roadmap (PT)](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md) · [Report an issue](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose)

</div>

> [!IMPORTANT]
> GF is actively developed. MAIN now contains the WPF V2.6.9 tester candidate, not a stable release. The prior WinForms v5.13.11.0 is preserved in the [historical tag](https://github.com/walissonminel-1991/gerenciador-final/tree/winforms-main-20261224).

## Become a GF tester in three steps

No programming knowledge, maintainer approval or .NET installation required. Windows 10/11 x64.

1. **[Download GF R41 (ZIP, 77.5 MB)](https://github.com/walissonminel-1991/gerenciador-final/releases/download/gf-v2.6.9-r41-testadores/GF-V2.6.9-R41-TESTADORES-AUTONOMO-CANDIDATA-win-x64.zip)**. Extract the entire archive and open **GerenciadorFinal.exe** (blue GF icon). This is an unsigned candidate; do not disable security protections.
2. Explore the pages and read-only features. In **Settings → Generate diagnostic**, create the TXT in Documents. The 12-character export code is at the end of the filename.
3. **[Complete the feedback form](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml)**. Sign in to GitHub, enter the export code, answer the questions, optionally attach the reviewed TXT, and submit the issue. Responses and attachments are public. Do not share personal information.

If the app or diagnostic fails, [report the issue here](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose). See [release details and SHA-256](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores).

## What is Gerenciador Final?

GF brings Windows maintenance, diagnostics and hardware information into one interface designed for people who are not necessarily technical experts. Users should understand what will change, authorize actions and see their outcome.

| Maintenance | Information & monitoring | User control |
|---|---|---|
| Application inventory, eligible updates and removals, selective cleanup, network diagnostics and Windows repair. | Hardware details, RAM monitoring, storage and startup information. | Explicit confirmation, target identity checks, revalidation and clear reporting of unavailable data. |

The project began as a small terminal menu in October 2026 and is independently maintained by [Walisson Minel](https://github.com/walissonminel-1991). See the [development history (Portuguese)](docs/HISTORIA-E-EVOLUCAO.md).

| Earlier WinForms interface | WPF development preview |
|---|---|
| ![Earlier GF version](Assets/evolucao/03-v542-dark.png) | ![WPF candidate V27](Assets/evolucao/06-wpf-v27-inicializacao.png) |

These images show development stages, not stable releases. The goal of WPF is to preserve the original functional engines while improving layout and responsiveness.

## Why contribute?

Windows maintenance should be understandable and controlled. GF aims to disclose what is known, what is uncertain and what an operation may change instead of offering opaque one-click optimizations. It prioritizes accessible and responsive interfaces, including older computers. The target is 720p/60 Hz as a compatibility floor, with 1080p and QHD as focus resolutions. Native frame submission targets are below 2 ms without animation and 5 ms with animation; physical display presentation is measured separately. These are engineering targets, not claims of universal hardware performance.

**You do not need to write code.** Useful contributions include documentation edits, translations, accessibility feedback and reproducible reports about compatibility, DPI and responsiveness. See the [contribution guide](CONTRIBUTING.md#english) and [development and evidence policy](docs/DESENVOLVIMENTO-E-QUALIDADE.md#english).

## Test and build from source

The [R41 tester candidate](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores) is available in [Releases](https://github.com/walissonminel-1991/gerenciador-final/releases) as clearly identified pre-releases when ready. Verify the SHA-256, extract the full ZIP and open **GerenciadorFinal.exe**. The tester edition uses the blue theme only; advanced operations, the independent monitor and network speed tests/analysis are blocked. Generate diagnostics locally from Settings and voluntarily [share feedback](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml). Public issue attachments are visible to others.

Windows x64 and the .NET 10 SDK are needed only to build:

```powershell
dotnet restore src/GF.Wpf/GerenciadorFinal.csproj -r win-x64 --locked-mode -p:GfProductProfile=tester -p:SelfContained=true
dotnet publish src/GF.Wpf/GerenciadorFinal.csproj -c Release -r win-x64 --self-contained true --no-restore -p:GfProductProfile=tester -o out/testadores
```

Keep published files together. The [WPF build workflow](.github/workflows/build-wpf-tester.yml) checks compilation; binaries are not committed to MAIN. The R40 candidate completed eight pages and 672/672 native frame submissions within target in a Windows VM at 720p/125%, 1080p and QHD; these do not prove physical display presentation or all hardware compatibility.

## Safety, privacy and release status

- GF does not promise faster PCs or replace backups, antivirus or professional support. Administrative actions can affect services, settings or data; read every confirmation.
- Do not disable antivirus, add exclusions, or bypass Windows security warnings. Investigation of a prior AVG behavioral alert is pending; the project is not approved by SignPath Foundation.
- The current public version has no project-operated telemetry service; network and update tools can contact external services when invoked. See [privacy](PRIVACY.md) and [security](SECURITY.md) (Portuguese).
- Driver actions and advanced capabilities are restricted in the WPF tester edition. The prior WinForms drivers tab was read-only. No unverified capability is represented as a stable release.

## License and project governance

Source is published under the [MIT license](LICENSE); third-party licenses remain applicable. The maintainer reviews contributions and the project is not endorsed by Microsoft or antivirus vendors. See [contributing](CONTRIBUTING.md#english) for review expectations and [security](SECURITY.md) for vulnerability reports.
