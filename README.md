<div align="center">

<img src="Assets/GF-public-banner.svg" alt="Gerenciador Final — manutenção do Windows com clareza e controle" width="100%" />

**Gratuito · Código aberto · Windows 10/11 x64**

[English version](README.en.md) · [Primeira contribuição / First contribution](CONTRIBUTING.md)

[História e evolução](docs/HISTORIA-E-EVOLUCAO.md) · [Plano Mestre](docs/PLANO-MESTRE-PUBLICO.md) · [Roadmap](docs/ROADMAP.md) · [Changelog](CHANGELOG.md) · [Contribuir](CONTRIBUTING.md) · [Reportar problema](https://github.com/walissonminel-1991/gerenciador-final/issues)

</div>

> [!IMPORTANT]
> **O GF está em desenvolvimento ativo.** A próxima geração WPF está em integração e homologação. O código desta branch pública é a candidata anterior WinForms **v5.13.11.0**. Não há lançamento estável público da nova geração.

## O que é o GF?

O Gerenciador Final reúne manutenção, diagnóstico e informações do computador em uma interface que busca ser acessível até para quem não tem experiência técnica. O usuário deve saber o que será alterado, autorizar a operação e compreender seu resultado.

O GF é mantido por [Walisson Minel](https://github.com/walissonminel-1991), que iniciou o projeto de forma independente. Colaborações em documentação, acessibilidade, compatibilidade e testes são bem-vindas, mesmo sem experiência em C# ou WPF.

**[Veja como ajudar em poucos minutos →](CONTRIBUTING.md)** · [Relate um problema](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose) · [Método de desenvolvimento e evidências](docs/DESENVOLVIMENTO-E-QUALIDADE.md)

| Manutenção | Informações e monitoramento | Segurança e controle |
| --- | --- | --- |
| Aplicativos e drivers, atualizações, limpeza seletiva, energia e reparo do Windows. | Início com dados de hardware, Monitor GF, uso de recursos e diagnóstico consultivo. | Confirmações, identidade do alvo, revalidação, histórico e indicação clara de dados indisponíveis. |

## De um esboço à nova geração

Em 16/10/2026, o projeto começou como um pequeno menu de terminal para listar, atualizar, desinstalar aplicativos e limpar temporários. Em 17/10, o GF chegou ao GitHub; em novembro a referência V2.6.9 definiu o menu lateral e os três temas. Em dezembro começou a reconstrução WPF.

| Primeiros passos WinForms · outubro | Candidata WPF · dezembro |
| --- | --- |
| ![Gerenciador de Aplicativos portátil v5.4.2](Assets/evolucao/03-v542-dark.png) | ![Interface WPF V27, aba Inicialização](Assets/evolucao/06-wpf-v27-inicializacao.png) |

As imagens registram etapas de desenvolvimento e não constituem releases estáveis.

**[Explore a história completa e a evolução visual →](docs/HISTORIA-E-EVOLUCAO.md)**

## Nova geração do GF

**Atualização de desenvolvimento: 22 de dezembro de 2026**

A interface foi reconstruída em WPF para reduzir o custo de navegação, preservando os motores funcionais já desenvolvidos. A autoria e compilação evoluem dentro do GF Studio; o objetivo é que o GF distribuído funcione de forma independente dele.

| Frente de desenvolvimento | Situação |
| --- | --- |
| Interface WPF | Reconstruída, em refinamento e validação comparativa |
| Motores funcionais | Reintegração e regressões em andamento |
| Testes automatizados | 365 verificações cumulativas em uma linha de desenvolvimento, incluindo contratos e casos sintéticos |
| Compilação | Cruzada, sem erros ou avisos no mesmo recorte de desenvolvimento |
| Pacote independente Windows x64 | Homologação do candidato consolidado pendente |
| Publicação estável | Pendente de validação funcional, gráfica e de segurança |

O trabalho inclui monitoramento compartilhado de CPU/RAM/GPU; ações de aplicativos Win32/MSIX, drivers elegíveis, Inicialização e Windows Update; limpeza seletiva, otimização de volume, diagnósticos, reparo e energia. Os motores preservam confirmação e revalidação de alvos. Esses resultados descrevem o desenvolvimento da próxima geração, **não o código WinForms público atual**.

## Nossa direção

- **Fluidez:** consultas pesadas fora da navegação, com metas de 2 ms sem animação e 5 ms com animação até o envio nativo do quadro. A apresentação física é medida separadamente. O objetivo é funcionar a partir de 720p/60 Hz, com foco em 1080p e QHD, inclusive em computadores modestos.
- **Confiabilidade:** preservar motores, identidades e contratos, sem transformar leituras incompletas em permissões de manutenção.
- **Independência:** compilar e exportar uma versão Windows x64 do GF que não precise do ambiente de autoria.
- **Transparência:** distinguir testes de código, compilação, execução real e aprovação de release.

**[Conheça o Plano Mestre público →](docs/PLANO-MESTRE-PUBLICO.md)**

Acompanhe a [evolução documentada](CHANGELOG.md), os [critérios de entrega](docs/ROADMAP.md) e a [revisão pública anterior da interface WinForms (PR #113)](https://github.com/walissonminel-1991/gerenciador-final/pull/113).

<details>
<summary>Ver recursos e captura da base pública WinForms</summary>

## Recursos da base pública

- Inventário independente do catálogo de atualizações (Win32 e MSIX/Store), busca de versões por RuckZuck e fontes oficiais HTTPS com identidade de produto/editor, ações de atualização verificadas e desinstalação com confirmação.
- Limpeza seletiva de arquivos temporários, Lixeira e caches, com informações de unidades e otimização pelo Windows.
- Diagnóstico de rede, reparos específicos mediante consentimento, redefinição avançada e reparo do Windows por DISM/SFC.
- Planos de energia e hibernação com opções explícitas.
- Gráfico de RAM com acompanhamento na bandeja, limpeza opcional apenas de caches internos do GF (não de memória de outros aplicativos), inicialização, Windows Update e informações do computador.
- Aba DRIVERS de consulta somente leitura com histórico local de dispositivos/INF; não instala, remove nem reverte drivers.
- Auditoria histórica de possíveis resíduos somente leitura, com proteção de instalações, dados pessoais e fabricantes compartilhados.
- Interface Windows Forms em português, tema escuro e ícone **GF** azul.

**Atenção:** uma ferramenta de manutenção não substitui backups, proteção antivírus ou suporte especializado. Operações administrativas podem causar alterações de rede, reinicializações ou perda de dados não salvos. Leia cada confirmação. Não há ganho de desempenho garantido.

![Identidade visual original GF](Assets/GerenciadorFinal-preview.png)

</details>

## Para usuários finais

Após termos uma versão revisada e liberada, os downloads oficiais serão publicados em **Releases** neste repositório. Não execute instaladores encontrados em outros sites. Consulte o arquivo `SECURITY.md` e verifique hashes SHA-256 divulgados junto ao download.

**Situação da assinatura:** o projeto **não está assinado pela SignPath Foundation**. A inscrição será considerada depois da publicação e revisão. Versões sem assinatura podem apresentar avisos do Windows ou de antivírus. Não desative proteções nem configure exclusões para instalar o programa.

O instalador do Windows usa **Inno Setup** e instala uma aplicação .NET **self-contained**, portanto o usuário final **não precisa instalar o SDK .NET**. Algumas funções dependem de recursos do próprio Windows, como WinGet/App Installer.

## Código-fonte e compilação

Requisitos **somente para desenvolver/compilar**: Windows x64 e SDK do .NET 10. Para gerar o pacote portátil local:

```bat
Compilar-OSS-Windows-x64.bat
```

Ou diretamente no terminal:

```powershell
dotnet publish GerenciadorAplicativos.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o Distribuicao
```

O resultado estará em `Distribuicao\GerenciadorFinal.exe`. **Mantenha os arquivos adjacentes ao EXE**; ele depende da DLL e demais componentes publicados. Para uso portátil, consulte [o guia resumido](docs/USO-PORTATIL.md); para validação, siga [o roteiro de testes](docs/TESTES.md). Para um instalador de teste consulte `docs/PUBLICACAO.md`. Os fluxos antigos `Criar-Instalador-Windows-x64.bat`, `Assinar-GF.cmd` e `GerenciadorFinal-Instalador.iss` continuam exigindo certificado Authenticode próprio; **não fazem parte da assinatura gratuita da SignPath**.

O GitHub Actions compila com um runner Windows hospedado pelo GitHub e conserva **artefatos de teste não assinados** com nome versionado, `BUILD-INFO.txt` e `SHA256SUMS.txt`. O workflow de validação candidata executa regressões de inventário, fontes, instaladores, drivers, resíduos, RAM e segurança. Nenhum desses testes valida o alerta do AVG ou equivale a uma Release pública. Consulte `.github/workflows/build-windows.yml`, `.github/workflows/validar-candidata-windows.yml` e [o roadmap](docs/ROADMAP.md).

**Estado de segurança:** há investigação pendente sobre alerta comportamental `IDP.Generic` no AVG. A amostra foi encaminhada pelo mantenedor. Não desative proteções nem tente executar um arquivo em quarentena. A assinatura SignPath segue pendente.

## Segurança e privacidade

- Operações que alteram configurações solicitam confirmação e, quando necessário, permissão UAC.
- O instalador não adiciona exceções de antivírus nem regras de firewall.
- A análise de rede faz DNS e teste de conectividade com `www.microsoft.com`, além de testes locais; recursos WinGet e Windows Update interagem com provedores externos quando acionados.
- Consulte [PRIVACY.md](PRIVACY.md) e [SECURITY.md](SECURITY.md) para detalhes e divulgação responsável.

## Code signing policy

**Status: solicitação futura, ainda não aprovado.** As assinaturas públicas planejadas serão feitas apenas de artefatos gerados por workflow verificável a partir deste repositório, após aprovação manual. Todas as versões devem manter metadados coerentes de produto e versão. A equipe do projeto terá papéis de autor/revisor/aprovador documentados antes da inscrição. O arquivo [docs/SIGNPATH.md](docs/SIGNPATH.md) explica o procedimento e suas restrições.

Se o projeto for aceito, a política será atualizada para registrar o provedor e o certificado autorizados, com o crédito exigido pela SignPath Foundation. **Nenhuma assinatura ou aprovação é afirmada aqui.**

## Como contribuir

Comece pelo [guia de contribuição](CONTRIBUTING.md): não é necessário saber programar. Um relato reproduzível com a versão, resolução e comportamento observado já ajuda. Para código, abra uma Issue antes de mudanças grandes e faça PRs pequenos, com evidências. Relatos de vulnerabilidades devem seguir [SECURITY.md](SECURITY.md).

O projeto utiliza a [licença MIT](LICENSE). Licenças de dependências e recursos de terceiros continuam aplicáveis; a candidata WPF passa por auditoria própria antes da publicação.

## Sobre o nome e o ícone

**Gerenciador Final** e **GF** identificam este projeto. A licença de código e dos recursos gráficos incluídos permite reutilização conforme `LICENSE`, ressalvados direitos de terceiros. Não sugere aprovação ou associação à Microsoft ou aos fornecedores de antivírus.
