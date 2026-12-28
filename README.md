<div align="center">

<img src="Assets/GF-public-banner.svg" alt="Gerenciador Final — manutenção do Windows com clareza e controle" width="100%" />

**Gratuito · Código aberto · Windows 10/11 x64**

**[Baixar a candidata de testadores R41](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores)** · [Avaliar o GF](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml)

[English version](README.en.md) · [Primeira contribuição / First contribution](CONTRIBUTING.md)

[História e evolução](docs/HISTORIA-E-EVOLUCAO.md) · [Plano Mestre](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/PLANO-MESTRE-PUBLICO.md) · [Roadmap](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md) · [Changelog](CHANGELOG.md) · [Contribuir](CONTRIBUTING.md) · [Reportar problema](https://github.com/walissonminel-1991/gerenciador-final/issues)

</div>

> [!IMPORTANT]
> **O GF está em desenvolvimento ativo.** A MAIN contém a candidata WPF V2.6.9 de testadores, ainda não estável. A geração anterior WinForms v5.13.11.0 foi preservada integralmente na [tag histórica](https://github.com/walissonminel-1991/gerenciador-final/tree/winforms-main-20261224).

## Seja um testador do GF — em 3 passos

Não é preciso saber programar, pedir acesso ao mantenedor ou instalar o .NET. Use Windows 10/11 x64.

1. **[Baixe o GF R41 (ZIP, 77,5 MB)](https://github.com/walissonminel-1991/gerenciador-final/releases/download/gf-v2.6.9-r41-testadores/GF-V2.6.9-R41-TESTADORES-AUTONOMO-CANDIDATA-win-x64.zip)**. Extraia todo o conteúdo e abra **GerenciadorFinal.exe** (ícone azul GF). Não abra o programa diretamente de dentro do ZIP. Esta é uma candidata não assinada; não desative proteções do Windows ou do antivírus.
2. **Experimente o GF.** Navegue pelas abas e teste as consultas; não faça manutenções, instalações ou remoções apenas por causa do questionário. Em **Configurações → Gerar diagnóstico**, salve o TXT em Documentos. O código de 12 caracteres está no final do nome do arquivo.
3. **[Responda ao questionário de avaliação](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml)**. Entre em sua conta GitHub, informe o código, responda às perguntas e, se desejar, anexe o TXT já revisado. As respostas e os anexos são públicos; o envio do relatório é voluntário. Ao finalizar, clique em **Submit new issue** (Enviar nova issue).

Se o GF não iniciar ou não gerar o diagnóstico, [relate o problema aqui](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose). Veja os [detalhes e SHA-256 da versão](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores).


### Próxima versão de testes — melhorias em homologação

A candidata R41 continua disponível. A próxima versão será publicada separadamente, preservando o histórico.

- Inicialização opcional com o Windows e abertura na bandeja.
- Elevação via UAC com preservação da sessão atual até a nova janela estar pronta; cancelamento não encerra o GF.
- Preferências de Configurações revisadas, sem novas restrições de edição.
- Catálogo de hardware independente do layout, com artes de famílias de CPU, GPU e Windows e ilustrações representativas de RAM e placa-mãe.
- Índice de hardware otimizado e refinamentos nas consultas de aplicativos, pacotes MSIX e drivers.
- Melhorias nos diagnósticos de hardware, armazenamento, USB, chipset e tela azul.
- Revalidação do escopo de limpeza e da prévia da Lixeira antes da execução.
- Alívio manual de RAM com medição da redução observada e verificação de segurança do processo.
- Verificações aprimoradas de entradas de inicialização e atualização de aplicativos.

O layout permanece preservado. A validação em Windows está pendente antes da distribuição da nova candidata.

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

**Atualização de desenvolvimento: 24 de dezembro de 2026**

A interface foi reconstruída em WPF para reduzir o custo de navegação e recuperar os motores funcionais já desenvolvidos. A autoria evolui dentro do GF Studio; o GF público é independente dele e não contém seu código privado.

| Frente de desenvolvimento | Situação |
| --- | --- |
| Interface WPF | Candidata pública, em avaliação e refinamento |
| Motores funcionais | Reintegrados com verificações e guardas; recursos avançados bloqueados na edição de testes |
| Testes em Windows | R40: oito abas e diagnóstico real; R41: 672/672 envios nativos dentro das metas em 720p/125%, 1080p e QHD simulados na VM |
| Pacote independente Windows x64 | Autônomo, sem instalação de .NET; identificação, licenças e hashes verificados |
| Publicação estável | Pendente de avaliação por testadores e correções; não confundir envio nativo com apresentação física |

A edição para testadores usa exclusivamente o tema azul e mantém inventário, informações de hardware, diagnóstico local e ferramentas básicas com confirmações. Monitor independente, opções avançadas e testes de conexão estão bloqueados. Leituras físicas dependem de fontes e permissões compatíveis: N/D significa ausência de leitura confiável, não temperatura zero.

**Ajude a testar:** gere o diagnóstico em Configurações (ele será salvo em Documentos) e preencha o [questionário de avaliação](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml). Relatórios são voluntários; a Issue é pública, então revise antes de anexar ou envie privadamente ao mantenedor.

## Nossa direção

- **Fluidez:** consultas pesadas fora da navegação, com metas de 2 ms sem animação e 5 ms com animação até o envio nativo do quadro. A apresentação física é medida separadamente. O objetivo é funcionar a partir de 720p/60 Hz, com foco em 1080p e QHD, inclusive em computadores modestos.
- **Confiabilidade:** preservar motores, identidades e contratos, sem transformar leituras incompletas em permissões de manutenção.
- **Independência:** compilar e exportar uma versão Windows x64 do GF que não precise do ambiente de autoria.
- **Transparência:** distinguir testes de código, compilação, execução real e aprovação de release.

**[Conheça o Plano Mestre público →](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/PLANO-MESTRE-PUBLICO.md)**

Acompanhe a [evolução documentada](CHANGELOG.md), os [critérios de entrega](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md) e a [revisão pública anterior da interface WinForms (PR #113)](https://github.com/walissonminel-1991/gerenciador-final/pull/113).

<details>
<summary>Ver recursos e captura da geração anterior WinForms</summary>

## Recursos da geração anterior WinForms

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

A [candidata R41](https://github.com/walissonminel-1991/gerenciador-final/releases/tag/gf-v2.6.9-r41-testadores) já está disponível em [Releases](https://github.com/walissonminel-1991/gerenciador-final/releases), identificadas como pré-releases de avaliação, não versões estáveis. Verifique o SHA-256 divulgado. Extraia todo o ZIP e abra **GerenciadorFinal.exe**; mantenha os arquivos adjacentes. Não é necessário instalar o SDK .NET.

**Situação da assinatura:** o projeto não está assinado pela SignPath Foundation. Versões sem assinatura podem apresentar avisos do Windows ou do antivírus; não desative proteções nem configure exclusões para executar o programa.

## Código-fonte e compilação

Requisitos somente para desenvolver/compilar: Windows x64, SDK .NET 10 e SDK Windows alvo restaurado pelo MSBuild.

```powershell
dotnet restore src/GF.Wpf/GerenciadorFinal.csproj -r win-x64 --locked-mode -p:GfProductProfile=tester -p:SelfContained=true
dotnet publish src/GF.Wpf/GerenciadorFinal.csproj -c Release -r win-x64 --self-contained true --no-restore -p:GfProductProfile=tester -o out/testadores
```

O resultado está em `out/testadores/GerenciadorFinal.exe`. O [workflow WPF](.github/workflows/build-wpf-tester.yml) verifica a compilação pública, sem publicar executáveis na MAIN. Consulte [TESTES](docs/TESTES.md), as [licenças de dependências](src/GF.Wpf/THIRD-PARTY-NOTICES.md) e o [histórico do desenvolvimento](docs/HISTORIA-E-EVOLUCAO.md). Os procedimentos de compilação, instalador e validação WinForms antigos continuam disponíveis na tag histórica.

**Estado de segurança:** permanece registrada a investigação anterior sobre o alerta comportamental `IDP.Generic` do AVG. Não tente contornar bloqueios do antivírus. A assinatura SignPath segue pendente.

## Segurança e privacidade

- Operações que alteram configurações solicitam confirmação e, quando necessário, permissão UAC.
- A edição portátil não instala drivers, não adiciona exceções de antivírus nem regras de firewall.
- Testes de conexão e análise de rede estão bloqueados na edição de testadores; provedores de atualização podem ser consultados quando acionados.
- Consulte [PRIVACY.md](PRIVACY.md) e [SECURITY.md](SECURITY.md) para detalhes e divulgação responsável.

## Code signing policy

**Status: solicitação futura, ainda não aprovado.** As assinaturas públicas planejadas serão feitas apenas de artefatos gerados por workflow verificável a partir deste repositório, após aprovação manual. Todas as versões devem manter metadados coerentes de produto e versão. A equipe do projeto terá papéis de autor/revisor/aprovador documentados antes da inscrição. O arquivo [docs/SIGNPATH.md](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/SIGNPATH.md) explica o procedimento e suas restrições.

Se o projeto for aceito, a política será atualizada para registrar o provedor e o certificado autorizados, com o crédito exigido pela SignPath Foundation. **Nenhuma assinatura ou aprovação é afirmada aqui.**

## Como contribuir

Comece pelo [guia de contribuição](CONTRIBUTING.md): não é necessário saber programar. Um relato reproduzível com a versão, resolução e comportamento observado já ajuda. Para código, abra uma Issue antes de mudanças grandes e faça PRs pequenos, com evidências. Relatos de vulnerabilidades devem seguir [SECURITY.md](SECURITY.md).

O projeto utiliza a [licença MIT](LICENSE). Licenças de dependências e recursos de terceiros continuam aplicáveis; a candidata WPF passa por auditoria própria antes da publicação.

## Sobre o nome e o ícone

**Gerenciador Final** e **GF** identificam este projeto. A licença de código e dos recursos gráficos incluídos permite reutilização conforme `LICENSE`, ressalvados direitos de terceiros. Não sugere aprovação ou associação à Microsoft ou aos fornecedores de antivírus.
