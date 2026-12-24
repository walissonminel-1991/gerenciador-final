# Gerenciador Final — GF WPF V2.6.9 | Tester candidate

**R40 evaluation preview, not a stable release.** A Brazilian open-source Windows maintenance and diagnostics project. MAIN now contains the WPF tester candidate; the previous WinForms branch is preserved as tag `winforms-main-20261224`.

The tester profile uses the blue theme, read-only inventory, basic tools and local diagnostics. Independent monitoring, network testing and advanced operations are restricted. No GF Studio private code or executable is stored in this source branch. Physical sensors are consulted only when supported; no drivers are automatically installed.

Build with .NET 10 on Windows x64:

```powershell
dotnet restore src/GF.Wpf/GerenciadorFinal.csproj -r win-x64 --locked-mode -p:GfProductProfile=tester -p:SelfContained=true
dotnet publish src/GF.Wpf/GerenciadorFinal.csproj -c Release -r win-x64 --self-contained true --no-restore -p:GfProductProfile=tester -o out/testadores
```

Generate a local diagnostics report in Settings and optionally complete the [public feedback form](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml). Review data before sharing; public attachments are optional. See [Portuguese README](README.md), [contributing](CONTRIBUTING.md), [third-party notices](src/GF.Wpf/THIRD-PARTY-NOTICES.md) and [MIT license](LICENSE).
