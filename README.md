# Gerenciador Final — GF WPF V2.6.9 | Candidata de testadores

**Prévia de avaliação R40, não é uma versão estável.** O GF é um projeto brasileiro de manutenção, diagnóstico e otimização do Windows. A MAIN passa a apresentar a candidata WPF; a versão WinForms anterior permanece disponível na tag `winforms-main-20261224`.

O objetivo é facilitar a experiência de usuários comuns sem prometer melhorias inexistentes. A edição de avaliação utiliza o tema azul, mantém inventário, informações de hardware, diagnóstico local, ferramentas básicas e operações sujeitas às respectivas confirmações. Monitor independente, intervenções avançadas e testes de conexão estão bloqueados. Nenhum código privado do GF Studio integra esta árvore. Não há instaladores ou executáveis nesta branch.

## Compilar / testar

Windows 10/11 x64 com SDK .NET 10 e Windows SDK alvo restaurado pelo MSBuild. No PowerShell, a partir da raiz:

```powershell
dotnet restore src/GF.Wpf/GerenciadorFinal.csproj -r win-x64 --locked-mode -p:GfProductProfile=tester -p:SelfContained=true
dotnet publish src/GF.Wpf/GerenciadorFinal.csproj -c Release -r win-x64 --self-contained true --no-restore -p:GfProductProfile=tester -o out/testadores
```

O programa não instala drivers automaticamente. Temperatura, consumo e RPM físicos dependem de fontes suportadas; quando disponível, o GF usa NVML e LibreHardwareMonitor/PawnIO previamente em execução. Uma fonte indisponível é registrada como N/D, nunca preenchida com valores estimados. A licença e os avisos estão junto do [código WPF](src/GF.Wpf/THIRD-PARTY-NOTICES.md).

## Ajude a melhorar o GF

1. Use uma cópia de avaliação identificada, sem executar manutenção apenas para testar.
2. Em Configurações, gere o diagnóstico local nos Documentos.
3. Abra o [questionário de avaliação](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml). O arquivo é opcional e a issue é pública: revise o TXT e compartilhe somente aquilo que deseja divulgar. Você pode enviar o relatório privadamente ao mantenedor.

Veja [como contribuir](CONTRIBUTING.md), [privacidade](PRIVACY.md), [segurança](SECURITY.md) e [história do projeto](docs/HISTORIA-E-EVOLUCAO.md).

[English README](README.en.md) · [Licença MIT](LICENSE)
