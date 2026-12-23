# Gerenciador Final · GF

**Ferramenta gratuita e de código aberto para Windows 10/11 x64**, destinada a tornar tarefas de manutenção de aplicativos e do sistema mais compreensíveis para pessoas sem experiência técnica.

![Prévia histórica da identidade visual GF](Assets/GerenciadorFinal-preview.png)

**Código desta branch pública:** v5.13.11.0 CANDIDATA (WinForms) · **[Histórico de versões e desenvolvimento](CHANGELOG.md)** · **Estado:** não é uma versão estável nem aprovada pelo AVG.

## Desenvolvimento atual — 22 de dezembro de 2026

O Gerenciador Final continua em desenvolvimento ativo. A próxima geração da interface foi reconstruída em **WPF**, com foco em responsividade, acessibilidade e preservação dos motores de manutenção existentes. A candidata em desenvolvimento ainda não está disponível nesta branch nem nos downloads públicos.

Avanços do trabalho em andamento:

- Reconstrução da navegação e das áreas de manutenção, com consultas pesadas fora da troca de abas e painel contextual para confirmação, progresso, cancelamento antes da execução e histórico de operações.
- Reintegração das fontes de inventário e monitoramento de CPU, RAM e GPU, com dados indisponíveis apresentados como N/D em vez de estimativas.
- Reintegração controlada de operações de aplicativos Win32/MSIX, drivers elegíveis, inicialização, Windows Update, limpeza seletiva, otimização individual de volumes, diagnósticos e reparo. As operações continuam condicionadas à identidade do alvo, às permissões e à confirmação.
- Evolução da compilação e dos testes automatizados: até esta data, uma linha de desenvolvimento acumulou **365 verificações** de integração, contratos e regressões (incluindo casos sintéticos), e compilação cruzada sem erros ou avisos. Isso não é um resultado da branch pública atual, nem comprova execução gráfica ou homologação Windows da candidata consolidada.

**Próximo marco:** concluir a integração e homologar um único pacote Windows x64 independente, com procedência, hashes, fidelidade visual, segurança e desempenho medido até a apresentação do quadro. A publicação será feita apenas quando as verificações exigidas forem atendidas.

- **[Plano Mestre público — visão, arquitetura e critérios](docs/PLANO-MESTRE-PUBLICO.md)**
- [Roadmap atualizado](docs/ROADMAP.md)
- [Histórico de desenvolvimento](CHANGELOG.md)
- [Revisão pública anterior da interface WinForms (PR #113, rascunho)](https://github.com/walissonminel-1991/gerenciador-final/pull/113)

A imagem acima e os recursos abaixo documentam a base pública anterior, não a aparência final da nova interface.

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

Leia [CONTRIBUTING.md](CONTRIBUTING.md) antes de abrir uma contribuição. Relatos de vulnerabilidades devem seguir [SECURITY.md](SECURITY.md). O projeto está sob a [licença MIT](LICENSE), sujeita à revisão final pelo titular do código e dos recursos gráficos antes de sua primeira publicação.

## Sobre o nome e o ícone

**Gerenciador Final** e **GF** identificam este projeto. A licença de código e dos recursos gráficos incluídos permite reutilização conforme `LICENSE`, ressalvados direitos de terceiros. Não sugere aprovação ou associação à Microsoft ou aos fornecedores de antivírus.
