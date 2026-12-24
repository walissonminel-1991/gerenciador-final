# História e evolução visual do Gerenciador Final

**16 de outubro a 24 de dezembro de 2026 · registro público de desenvolvimento**

O Gerenciador Final nasceu de um problema prático: facilitar a atualização e a desinstalação de programas no Windows para quem não domina comandos de terminal. A primeira ideia foi apresentada por Walisson Minel em 16/10/2026; o objetivo era transformar um esboço em uma aplicação gráfica com botões clicáveis. O projeto evoluiu por testes, feedback, correções e mudanças de arquitetura, até a reconstrução WPF em andamento hoje.

As imagens abaixo distinguem **esboço reconstruído**, **capturas históricas**, **prévia de autoria** e **candidata em bancada**. Elas documentam a evolução, não representam versões estáveis disponíveis para download.

## Outubro — do menu de texto ao aplicativo portátil

### 16/10 — o primeiro esboço

O menu original em lote reunia cinco opções: listar aplicativos, desinstalar por seleção, atualizar, limpar temporários e sair. Também havia uma tentativa inicial de interface HTML/HTA. O primeiro protótipo gráfico transformou essas opções em botões, lista e registro de operações.

![Reconstituição estática do menu textual original](../Assets/evolucao/01-esboco-menu.svg)

*Reconstituição visual a partir do texto original de 16/10, não uma captura de tela nem um script executável.*

### 16–17/10 — migração para .NET e primeira janela portátil

As primeiras versões encontraram dificuldades de distribuição, abertura de janelas auxiliares, leitura de atualizações, codificação de caracteres e layout. A resposta foi evoluir para uma aplicação .NET portátil e centralizar as operações na própria interface. O runtime do aplicativo distribuído não deveria depender de o usuário instalar ferramentas de desenvolvimento.

![Primeira interface .NET do Gerenciador de Aplicativos, captura histórica em 17/10](../Assets/evolucao/02-primeira-interface-dotnet.png)

*Captura histórica da primeira fase .NET, durante correções de abertura e controles. Não era uma versão publicada.*

### 17/10 — tema escuro, ferramentas e navegação unificada

O feedback visual levou a cartões em vez de planilhas, destaque de seleção, pesquisa, barras de rolagem coerentes e explicações antes de operações. A versão portátil v5.4.2 ilustra a etapa de refinamento inicial; as marcações mostram as barras que precisavam ser corrigidas.

![Gerenciador de Aplicativos v5.4.2 em revisão do tema escuro](../Assets/evolucao/03-v542-dark.png)

*Captura histórica de uma revisão em curso, com as marcações originais do feedback.*

Entre v5.6 e v5.8, foram incorporadas áreas internas de diagnóstico, informações do computador, inicialização e consulta de atualizações. A organização de Aplicativos passou por uma proposta de lista única, reduzindo redundância. Na mesma madrugada, o projeto recebeu o nome **Gerenciador Final** (v5.9), reorganizou as ferramentas em abas e ampliou o controle de energia e hibernação.

### 17–22/10 — código aberto, segurança e consolidação WinForms

Em [17/10, a v5.12.3 chegou ao GitHub](https://github.com/walissonminel-1991/gerenciador-final/commit/a49e401f677e7462630fbfa1839571479532b2b8), como primeiro registro público encontrado. O [ícone GF](https://github.com/walissonminel-1991/gerenciador-final/commit/c89b0fbe137d3652246de06aafde2a2eda542912) foi incorporado na mesma data.

<img src="../Assets/GerenciadorFinal-preview.png" alt="Identidade visual GF adicionada em outubro de 2026" width="160" />

As séries v5.12 e v5.13 ampliaram os testes, inventário independente, fontes de atualização, verificação de identidades, segurança de operações, diagnósticos e layout responsivo. A candidata WinForms [v5.13.11.0](https://github.com/walissonminel-1991/gerenciador-final/commit/9ac3dc167b9e67ac50628749d5ad33c563c09376), de 20/10, é a base de código mantida nesta branch pública. O histórico detalhado está preservado no [changelog](../CHANGELOG.md).

## Novembro — a referência visual V2.6.9

Em 23/11, um protótipo interativo offline estabeleceu a identidade de uma nova interface: menu lateral, oito abas principais, três temas, painel direito de revisão/confirmação/progresso/histórico e controles com estados claros.

- [Protótipo visual V2.6.9 — PR #109](https://github.com/walissonminel-1991/gerenciador-final/pull/109)
- [Fundação nativa WinForms — PR #111](https://github.com/walissonminel-1991/gerenciador-final/pull/111)
- [Fidelidade visual e recuperação das páginas — PR #113](https://github.com/walissonminel-1991/gerenciador-final/pull/113)

A referência HTML definiu o desenho, mas não substituiu o código do aplicativo. A implementação em WinForms, preservando motores e confirmações reais, tornou-se o ponto de partida para o trabalho seguinte.

## Dezembro — GF Studio e reconstrução WPF

A evolução da interface mostrou que a velocidade de troca de páginas e a preservação das funcionalidades precisavam ser tratadas estruturalmente. O desenvolvimento passou a empregar o GF Studio para importar e editar interfaces reais, inspecionar componentes, produzir alterações de código revisáveis e compilar a próxima geração do GF.

![Prévia do Gerenciador Final importado no designer do GF Studio](../Assets/evolucao/04-gf-studio-dezembro.png)

*Prévia de autoria registrada em 19/12: a interface legada importada no GF Studio, não um pacote de distribuição.*

O projeto optou por reconstruir a apresentação WPF, reaproveitando os motores existentes. As consultas de hardware e inventário foram separadas da navegação; a evolução passou a preservar a confirmação e o progresso dentro do painel do GF, além de distinguir leitura, simulação, operação concedida e resultado confirmado.

## 22/12 — candidatas WPF V22 e V27

As duas imagens seguintes são capturas de bancadas de desenvolvimento, com o número de revisão usado no trabalho interno (V22 e V27, não números de releases oficiais).

| V22 — Drivers, layout compacto | V27 — Inicialização, layout largo |
| --- | --- |
| ![Aba Drivers em candidata WPF compacta](../Assets/evolucao/05-wpf-v22-drivers.png) | ![Aba Inicialização em candidata WPF V27 com dados de bancada](../Assets/evolucao/06-wpf-v27-inicializacao.png) |

A V22 refinou o layout para dimensões menores, preservando controles e informações. A V26 explorou o shell permanente, regiões de conteúdo e estados de navegação retidos. A V27 avançou a apresentação da Inicialização. Essas linhas de interface ainda devem ser reconciliadas com os motores reintegrados na linha funcional. As medições intermediárias não comprovam a apresentação física integral de cada quadro: existe trabalho a concluir na homologação.

Paralelamente, o trabalho de reintegração funcional recuperou fontes de hardware, inventários, ações MSIX, drivers, Windows Update, diagnóstico de dispositivos, limpeza, energia, RAM, reparo e otimização individual de unidades. Até 22/12, uma linha separada de desenvolvimento registrou 365 verificações de integração, contratos e regressões, com compilação cruzada sem erros ou avisos. Isso não constitui resultado da mesma compilação visual exibida nas imagens, nem uma aprovação final do produto.

## 24/12 — código WPF e candidata de testadores

A MAIN pública recebeu o código WPF da candidata R40, com a geração WinForms preservada na tag `winforms-main-20261224`. A edição objetiva para testadores foi compilada para Windows x64, autônoma, com diagnóstico local identificável e formulário público de avaliação. O Monitor independente, opções avançadas e testes de rede permanecem bloqueados nessa edição. A campanha na VM registrou 672/672 envios nativos dentro das metas, sem equivaler a aprovação universal de hardware ou apresentação física. A publicação de um pacote de avaliação não é uma versão estável.

## Próximos capítulos

1. Consolidar interface e motores em um único candidato.
2. Compilar pelo GF Studio e exportar o GF independente para Windows x64.
3. Homologar o mesmo pacote, incluindo funcionalidade, segurança, acessibilidade e desempenho visual.
4. Publicar o resultado somente quando os critérios forem satisfeitos, e continuar a evolução de identidade visual, temas e animações.

Esta página será ampliada conforme surgirem marcos verificáveis, preservando imagens e decisões históricas. Veja o [Plano Mestre público](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/PLANO-MESTRE-PUBLICO.md) e o [roadmap](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md) para o acompanhamento atual.
