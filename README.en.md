<div align="center">

<img src="Assets/GF-public-banner.svg" alt="Gerenciador Final (GF) — Windows maintenance with clarity and control" width="100%" />

**Free · Open source · Windows 10/11 x64**

[Português](README.md) · [Contribute](CONTRIBUTING.md#english) · [Public roadmap (PT)](docs/ROADMAP.md) · [Report an issue](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose)

</div>

> [!IMPORTANT]
> GF is actively developed. The current public source is the prior **WinForms v5.13.11.0 candidate**. The next-generation WPF application is being integrated and tested; it is not yet a stable public release.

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

## Build from source

For the **current public WinForms source** only, use Windows x64 and the .NET 10 SDK. From the repository root:

```bat
Compilar-OSS-Windows-x64.bat
```

Alternatively:

```powershell
dotnet publish GerenciadorAplicativos.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o Distribuicao
```

The portable output is `Distribuicao\GerenciadorFinal.exe`; keep the adjacent published files together. Use an isolated test environment and begin with read-only functions. See the [portable guide](docs/USO-PORTATIL.md) and [test guide](docs/TESTES.md) (Portuguese).

The public repository has GitHub Actions workflows for Windows builds and regression checks. Build artifacts are unsigned test artifacts, not stable releases. See the [candidate validation workflow](.github/workflows/validar-candidata-windows.yml) and [Actions results](https://github.com/walissonminel-1991/gerenciador-final/actions).

## Safety, privacy and release status

- GF does not promise faster PCs or replace backups, antivirus or professional support. Administrative actions can affect services, settings or data; read every confirmation.
- Do not disable antivirus, add exclusions, or bypass Windows security warnings. Investigation of a prior AVG behavioral alert is pending; the project is not approved by SignPath Foundation.
- The current public version has no project-operated telemetry service; network and update tools can contact external services when invoked. See [privacy](PRIVACY.md) and [security](SECURITY.md) (Portuguese).
- The current WinForms drivers tab is read-only. The WPF work described in the roadmap is still under validation. No unverified or experimental capability is represented here as publicly released.

## License and project governance

Source is published under the [MIT license](LICENSE); third-party licenses remain applicable. The maintainer reviews contributions and the project is not endorsed by Microsoft or antivirus vendors. See [contributing](CONTRIBUTING.md#english) for review expectations and [security](SECURITY.md) for vulnerability reports.
