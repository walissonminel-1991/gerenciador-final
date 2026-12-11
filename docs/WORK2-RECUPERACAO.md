# WORK2 — checkpoint de recuperação entre sessões

Data: 10/12/2026 (UTC-3).
Branch exclusiva: work2/menus-adaptativos-20261210.
HEAD de engenharia preservado: f3a7300239a0dc7f3d76259bccaca30d74c578c2.
Árvore fonte: d2ed6aa80a170a1bb60c03f667f1c9163490d110 (905 arquivos, reconstrução Git conferida).

## Backups privados gerados e verificados

- Laboratorio-DotNet10-Linux-x64.zip — 262484545 bytes; 8 arquivos + SHA256SUMS; SHA-256 `66a4e194ed0496617f081a7c31d1fc0c088561b5ad83cfc0529cd7944dec3c2a`.
- WORK2-GF-Checkpoint-f3a7300.zip — 51719308 bytes; 5518 arquivos + SHA256SUMS; SHA-256 `261e12851b52b64127329014ec67a97f32ca30a3fbfbec667dcdd74c7ab9f014`.

O proprietário deve guardar os dois ZIPs em armazenamento privado. O registro Git
não é uma cópia dos binários. Os manifestos internos foram integralmente conferidos.
Não publicar código privado, pacotes ou evidências em local público.

Kit genérico independente do GF: SDK .NET 10.0.402 Linux x64, runtime 10.0.13,
Roslyn, WindowsDesktop.App.Ref 10.0.13, Windows.SDK.NET.Ref 10.0.26100.57,
YamlDotNet 18.1.0 e WindowsPackageManager.ComInterop 1.29.380.
Recuperação em diretório vazio e smoke comprovados:
PASS SDK 10.0.402 | 5 pacotes íntegros;
PASS LAB_PORTABLE; PASS LAB_WINDOWS_COMPILE (não executado em Linux).
O comando de recuperação é `python3 lab.py --workspace ./ambiente init`.
Use `smoke` para comprovar novo ambiente e `compile` com fontes explícitos
para projetos futuros. Não substitui restore, assinatura NuGet ou publicação.

## Continuidade GF

Extrair checkpoint e kit em diretórios separados. Ler CHECKPOINT.md e
RETOMAR-WORK2.txt. Conferir SHA256SUMS. A fonte do último HEAD de engenharia está
em work2-settings/src. Reconciliar HEAD remoto sem sobrescrever novos commits.
O executor GF já publicado está em tools/Work2LayoutProbe/run-linux.py,
modo --cross, com dependências locais e saída fora da árvore fonte.

Última compilação C#: 244 fontes do GF, 69 de testes, 197 referências; zero erros,
sete avisos anteriores/externos. Recibo atual: 329 entradas fonte, 406 ferramentas,
seis artefatos conferidos. Restore NuGet bloqueado; WinForms não executado em Linux.
10.210 verificações históricas acumuladas (9204+686+249+50+21), não uma suite
integral do HEAD atual. Preservados recibo original de 9204, binários, runners,
fontes, snapshots históricos e recibos cross. Os quatro probes focais posteriores
não têm stdout original separado disponível; não fabricar evidência ou repetir
automaticamente. Recibos cross antigos usam caminhos absolutos: mudança de
caminho pode exigir nova compilação justificada, sem falsificar cache.

6 menus sob demanda: Drivers, Limpeza, Reparo, Sistema, Inicialização, Configurações.
Início e Aplicativos imediatos. Próxima unidade: Aplicativos; desacoplar inventário
e apresentação, preservar atualização e autorizações. Validar focadamente e
compilar antes de publicar. Homologação nativa e desempenho ainda pendentes.

Missão permanente: WIP=1, ZERO ACÚMULO, ZERO RETRABALHO, GASTO ZERO; preservar
BRAVE/CODEX independentes; não usar Windows Lab sem autorização; não integrar
à main sem autorização. Atualizar checkpoint leve por unidade concluída; manter
kit pesado enquanto os pins não mudarem. Este commit contém somente documentação.

## Incremento posterior ao backup f3a7300 — Aplicativos

O kit genérico e o backup-base continuam válidos. Este incremento adia a projeção
visual do inventário quando Aplicativos está fora da seleção; coleta, resumo,
consulta online e motores permanecem ativos. A estrutura WinForms da página
ainda é criada no startup. A reentrada aplica o estado atual uma única vez.
PASS WORK2_APP_PROJECTION checks=108; 10.318 verificações históricas acumuladas.
PASS WORK2_CROSS_COMPILE product=245 tests=70 refs=197; sete avisos preexistentes.
Três novas verificações de navegação WinForms compiladas, não executadas.
Arquivos de engenharia validados: Program.cs, AppListProjection.cs,
TestesLayout/Work9NavigationTests.cs, TestesLayout/Work2AppProjectionTests.cs.
Próxima unidade: avaliar materialização tardia de Aplicativos somente se os
controles ainda referenciados por serviços tiverem ciclo de vida independente.
Não alterar motores ou repetir regressões aprovadas. Validar Windows nativo
antes de integrar com a linha principal.

## Incremento posterior ao 62b7ae0 — materialização tardia de Aplicativos

A sessão produtiva registra Aplicativos sob demanda. Inventário, preferências de
ordenação, estado dos comandos e motores permanecem no host. A primeira entrada
constrói controles e aplica o inventário vigente; reentradas conservam a view.
AppCommandPresentation conserva legenda, habilitação e trava visual sem iniciar
operações. Atualizações, cancelamentos, autorização e elegibilidade continuam nos
fluxos originais; as chamadas de apresentação toleram ausência da view.
PASS WORK2_APP_COMMANDS checks=61; 10.379 verificações históricas acumuladas.
PASS WORK2_CROSS_COMPILE product=246 tests=71 refs=197; sete avisos anteriores
idênticos, nenhum novo. Os testes de integração WinForms foram compilados,
não executados. Nenhum teste aprovado anterior repetido.
Sete dos oito menus agora têm fábrica sob demanda no modo produtivo.
Início continua imediato. Próxima unidade: integração gráfica nativa e
desempenho, apenas por rota existente elegível e autorizada; sem ampliar a
arquitetura para mascarar a ausência de homologação. Não interferir no BRAVE/CODEX.
Kit genérico e backup-base continuam válidos; aplicar os incrementos em ordem.

## Incremento de homologação portátil — e51e8ff

Restrição permanente: PROIBIDA integração, alteração de branches oficiais,
merge, cherry-pick ou substituição de executáveis oficiais sem autorização
expressa do proprietário. BRAVE e CODEX permanecem independentes.

Executado probe novo sobre a DLL real do GF cross-compilado, sem WinForms.
Identidade: 333/333 entradas da compilação e 6/6 artefatos conferidos.
GF SHA-256: ea160a49ac3f7ffdd80b10fbbfa1932179f73ec4792712cf142cf1638b3f1b8d.
PASS 240 verificações em 15 cenários, 5 repetições por cenário; 30 snapshots,
200/1000/3000 entradas de base e cinco modos de ordenação. Mesmas referências,
ordem e filtro de atualizações no resultado final; exclusões preservadas.
Projeção imediata simulada 30 vezes versus projeção adiada 1 vez.
Medianas dos cinco modos (medianas de 5 amostras por modo):
200 entradas: 0,6842 ms / 0,0158 ms; 66192 / 4120 bytes.
1000 entradas: 3,0125 ms / 0,0794 ms; 209904 / 8888 bytes.
3000 entradas: 12,5164 ms / 0,4385 ms; 569632 / 20896 bytes.
Tempo e alocações da thread medidos apenas no filtro/ordenação/coalescência
portáveis, não startup, RAM residente, WinForms ou desempenho global.
10.619 verificações históricas acumuladas, não uma suíte integral do HEAD.
Nenhum fonte do produto alterado; build GF anterior reutilizado. O probe
foi compilado com Roslyn usando a DLL GF real, assembly de teste TestesLayout
em diretório isolado para InternalsVisibleTo, sem substituir o TestesLayout
gráfico. Fonte fora da inclusão automática do csproj para preservar recibos.
Reprodução: compilar tools/Work2LayoutProbe/benchmark-projection.cs.txt com
Roslyn, referências net10.0 e GerenciadorFinal.dll; executar com runtimeconfig
net10.0/10.0.13 e manter ambos DLLs no mesmo diretório isolado.
Recibo e medições completos no checkpoint incremental; SHA-256 do recibo
registrado pelo manifesto desse ZIP. Sem nova arquitetura ou alteração de motores.
WinForms nativo e proteção dimensional real continuam NOT_RUN; Xvfb não
implementa APIs Windows. Próxima unidade: homologação gráfica somente em
rota isolada gratuita autorizada, sem interromper BRAVE/CODEX.

## Preparação da homologação nativa — ef8e9ed

Estado: COMPILED_NOT_RUN. Nenhum novo PASS funcional nem alteração do GF.
Fonte tools/Work2LayoutProbe/native-geometry.cs.txt compilado separadamente
com Roslyn 10.0.402, 197 referências e a DLL GF anterior intacta; zero avisos.
A sonda se chama TestesLayout somente dentro de diretório isolado para acesso
InternalsVisibleTo. Não substitui a suíte gráfica oficial nem o produto.
GF SHA-256 ea160a49ac3f7ffdd80b10fbbfa1932179f73ec4792712cf142cf1638b3f1b8d;
sonda SHA-256 ec4e9bc20db0fc145ad5989f35714fbb2026770a27645e4413615dec5a5cb6e2.
Pacote privado WORK2-Homologacao-Nativa-ef8e9ed.zip (9081097 bytes),
SHA-256 14f1397cf15f1635dcc7202b7c680805ce6d322a3defe4d27a80ba9dc8d14f00;
11 arquivos internos verificados, manifesto e recibo COMPILED_NOT_RUN.
Contém runtimeconfig, dependências gerenciadas fixadas, instruções e fonte.
A suficiência das dependências em execução Windows ainda não foi comprovada.
Sonda sintética startServices=false; Drivers e Reparo imediatos nesse modo.
Oito páginas, interface 90/100/110 e texto 100/115, até 48 capturas reais
previstas; geometria, identidade das views, contenção da janela, sobreposição
dos cabeçalhos Aplicativos/Sistema e tempos sintéticos. Não mede startup
produtivo e não valida todos os conteúdos, fontes ou DPI sem inspeção nativa.
Executar somente em desktop Windows de teste dedicado, autorizado, sem
elevação, desbloqueado e desobstruído, com .NET Desktop Runtime 10.0.13 x64.
Comando no diretório extraído: dotnet .\TestesLayout.dll .\evidencia-nova
A saída deve ser nova. Não utilizar pasta/perfil oficial, nem a VM em uso
por BRAVE/CODEX. Não há watchdog externo nesse pacote; execução supervisionada.
A ausência de captura elegível ou falha não permite PASS. Preservar imagens
e JSON privados; inspeção visual ainda necessária.
Linux verificado: Xvfb disponível; Wine, Mono e QEMU não encontrados;
KVM indisponível, resolução DNS de repositório Debian sem resultado.
Nenhuma instalação, infraestrutura paralela ou publicação de código oficial.
10.619 verificações históricas e ganhos portáveis anteriores preservados.
Próxima unidade WIP=1: execução nativa quando houver rota isolada elegível.
Não gerar outras candidatas nem repetir probes para compensar a ausência de host.

## Correção focal — barra lateral, posterior às capturas nativas

Evidência de base WORK2-EVIDENCIAS(1).zip SHA-256
d07f6e453707025f845ae32ed53432efa82eef665921932dc69123a52561f955.
48 PNGs originais, DPI 120, 258 verificações geométricas anteriores PASS,
mas inspeção visual REPROVADA: rótulos cortados e rolagem branca.
Não confundir geometria anterior com homologação visual.

A barra lateral agora reserva a palavra mais larga, mede o texto em negrito,
adota ícones compactos quando largura/altura insuficientes, prioriza os oito
comandos sobre o rodapé opcional e utiliza DarkVScrollBar existente se houver
overflow. Viewport explícito, rolagem por roda e foco, sem AutoScroll nativo.
A largura reservada também é usada na negociação do painel de detalhes.
Nenhum motor, serviço, ferramenta Windows, token ou política de segurança alterado.

PASS WORK2_COMPACT_NAVIGATION checks=6537 (somente nova política dimensional).
PASS WORK2_CROSS_COMPILE product=246 tests=71 refs=197; sete avisos anteriores,
nenhum novo. GF SHA-256 bee8874fb0c3db1df510a6d1d209633ea46e10000afabe4d5dbd6312de8053d1.
A sonda existente foi refocada em rótulos, linhas, viewport e rolagem da barra
lateral, quatro páginas por seis escalas (24 PNGs previstos), sem repetir
verificações alheias ao defeito; compilada com zero avisos.
Sonda SHA-256 9a67580256be8b5469a3a21f4a1f13f71a422d7b2a794e7d64e20330fe4c355e.
Estado WIP=1: COMPILED_NOT_RUN para a correção visual. Executar apenas com o
Sandbox já operacional, reutilizando runtimes e GuestStart, mudando somente
a identidade do pacote da sonda no launcher. Não reabrir a infraestrutura.
Aprovações históricas e evidências anteriores preservadas. Não declarar
PASS visual até inspeção das novas capturas. Proibida integração oficial.

## Resultado nativo focal — barra lateral 654fa35

WORK2-EVIDENCIAS(2).zip SHA-256
11de7acfa1254419c25d36f5154c90aaf1b078ddbd949378b078fd3929a51a65.
ZIP íntegro; pacote executado coincide com sonda-lateral-654fa35.zip SHA-256
085bfe909a551e2cd45e51317a7b42650af409e0b7133e3a03b962a356713210.
guest-terminal: EXITED/EXPORT, exitCode=0, elevated=false, integridade média.
PASS_SIDEBAR_GEOMETRY: 1276 checks, zero failures, 24 PNGs reais, DPI 120.
Inspeção das 24 capturas e comparação com evidência anterior: rótulos legíveis
horizontalmente, sem barra branca; rolagem temática comprovada. Em 90/115,
parte inferior exige rolagem, inclusive comando auxiliar Abrir painel em
Sistema; não declarar todos os comandos simultaneamente visíveis. A sonda
não comprova interação manual com a roda ou teclado. Limitação vertical
residual deve ser tratada na mesma unidade se exigida eliminação do overflow.
Comparação de medianas de reentrada (ms) anterior / atual: Início 102,6/125,7;
Aplicativos 180,6/239,5; Configurações 146,4/183,3; Sistema 1760,9/2209,7.
Sessões distintas, ordem/carga diferentes, sem controle de variabilidade;
não atribuir causalidade nem declarar ganho de desempenho. Nenhum teste
produtivo ou integração oficial. Não repetir instalação ou sonda aprovada.
Preservar pacote original e evidências; próxima intervenção focal apenas
sobre distribuição vertical residual, antes de outra unidade.

## Frente exclusiva de desempenho — correções de custo na thread gráfica

Ordem do proprietário: suspender testes Windows e alterações de aparência.
Foco exclusivo em frames, fluidez e latência. A correção lateral de 654fa35
foi reprovada pelo proprietário; suas evidências e referência são preservadas,
sem considerá-la aprovada visualmente. Nesta unidade a geometria existente
permanece inalterada nas fórmulas; não é uma nova revisão visual.

Correções concretas: (1) cache local limitado de métricas GDI por texto,
identidade da fonte, DPI, restrições e flags; mantém resultados nas alternâncias
de largura, não guarda falhas e preserva overloads; (2) Reflow evita
PerformLayout duplicado por resize quando tamanho e visibilidade da barra
não mudam, mantendo reconciliação explícita, DPI, inserções e reexibição;
(3) linhas de Windows Update reutilizam medidas e só aplicam bounds diferentes;
(4) comandos de Limpeza reutilizam medidas e chave de valor sem concatenação;
(5) RAM evita reentrada e reaplicação da grade de comandos quando o plano
não muda; Sistema só escreve novas alturas de linha quando diferem.

PASS WORK2_FRAME_COST checks=625; executado no Linux contra a DLL real
de GF experimental: seis chaves alternadas em 100 ciclos, 600 solicitações,
seis chamadas à função sintética de medição, resultados idênticos.
Verifica ainda limites, chaves novas, evicção e falhas. Não mede GDI,
frames ou FPS reais. PASS WORK2_CROSS_COMPILE product=248 tests=72 refs=197,
sete avisos idênticos aos anteriores, nenhum novo. 327 entradas de compilação
anteriores intactas; seis fontes alterados, três adicionados; nenhuma entrada
removida. Não executar Windows nem solicitar instalação ou execução ao
proprietário por enquanto; acumular apenas correções de desempenho validadas
em laboratório, preservando recibos. Testes nativos não repetidos.
Próxima unidade: eliminar trabalho de layout/repintura duplicado em transições
e temporizadores da UI, preservando cadência de operações, acessibilidade,
estado e desenho. Integração oficial proibida; BRAVE e CODEX intocados.

## Desempenho — eliminar reflow redundante do editor nativo

V269TextScrollHost fazia full-width e overflow a cada Reflow, mesmo quando
o texto e a geometria permaneciam iguais. Agora conserva somente a última
geometria reconciliada, com chave de revisão de texto/fonte/HWND/DPI e
propriedades do editor/viewport, confere bounds/visibilidade/alcance reais,
e sincroniza a posição de leitura sem alternar larguras. Invalida antes de
medir; não confirma uma revisão mudada durante a transação. Não altera
fórmulas, aparência, autorização, motores, timers de operações ou scroll
nativo de leitura. Adiciona teste focal à regressão WinForms já existente:
20 Reflow idênticos, zero SizeChanged e mesma posição, ainda NOT_RUN.

PASS WORK2_REFLOW_STAMP checks=615; executado contra a DLL real do GF no
Linux. No modelo portátil, 600 solicitações estáveis exigem uma aplicação;
mudanças de chave, geometria externa e invalidação exigem nova aplicação.
Não mede FPS, TextBox, mensagens Windows ou latência real.
PASS WORK2_CROSS_COMPILE product=248 tests=72 refs=197; 331 entradas
anteriores idênticas, cinco modificadas; sete avisos anteriores, nenhum novo.
GF SHA-256 e071f93be782036fca069581f529b13af5457bafcfef65a6312492f9b748e980.
Nenhum teste anteriormente aprovado repetido. Correção validada no escopo
portátil e compilada; validação nativa fica suspensa por ordem do proprietário.
Próxima unidade de desempenho: investigar custo repetido do layout do
painel direito durante navegação/progresso, com invalidação conservadora
e sem alterar a geometria. Não usar Sandbox, BRAVE, CODEX ou Windows Lab;
não alterar versão oficial ou infraestrutura.

## Desempenho — preservar controles de detalhes quando o conteúdo não muda

O proprietário exige ganhos reais, não percentuais de chamadas sintéticas.
A reconstrução anterior comparava listas por referência, mesmo com conteúdo
idêntico; Present descartava controles e refazia layout nesses casos.
HasSamePresentation compara todos os campos, ordem, histórico, ícones e
delegate de dispensa. A igualdade semântica evita entrar no ramo de
reconstrução; mudanças reais continuam a ser publicadas. Não altera aparência
ou autorização. Escopo: publicações equivalentes no mesmo painel; não promete
eliminar reconstruções ao trocar de página.

PASS WORK2_EQUIVALENT_DETAILS checks=23, executado contra a DLL real do GF
experimental. Comparação da DLL testada com a DLL final: SHA-256 idêntico
926a4f6826fa98cf1c3819c63ca3207c116bd1b5e5e9818cd45bc7f1f643d429.
PASS WORK2_CROSS_COMPILE product=248 tests=72 refs=197, mesmas sete advertências
(conjunto idêntico, ordem variável). 336 entradas de compilação anteriores
conferidas; três alteradas, nenhuma adicionada/removida. Dois testes WinForms
de identidade e descarte dos controles compilados, NOT_RUN.
Não há medição de FPS, CPU ou latência Windows nesta unidade. Benefício real
ainda NÃO COMPROVADO. Nenhuma repetição dos testes históricos. Sem solicitação
de execução ao proprietário, alteração de aparência ou integração oficial.
Próxima unidade: localizar custos de publicação e layout do painel direito
que sejam independentes de mudança de conteúdo; medir custos portáveis
quando viável, sem extrapolar. Preservar todos os checkpoints.

## Desempenho — relatório de Limpeza sem reconstrução de linhas estáveis

CleanupReportHeight recalculava medidas GDI de todos os rótulos quando
somente uma categoria mudava e removia/recriava RowStyles mesmo sem alteração
da topologia. Reutilizar V269TextMeasurementCache por Label, com associação
fraca e limite de 64 entradas por rótulo. Chaves existentes conservam texto,
identidade da fonte, DPI, largura e flags. Mesmas fórmulas de altura e largura;
manter RowStyles quando quantidade/topologia permanece, alterando só valores
diferentes. Guardas equivalentes nas alturas do relatório e resumo de discos.
Não altera conteúdo, cadência de progresso, autorizações, motor ou aparência.

Laboratório recuperado: 336/336 entradas do recibo anterior íntegras.
PASS WORK2_CROSS_COMPILE product=248 tests=72 refs=197; 333 entradas idênticas,
três alteradas, nenhuma nova/removida. Ferramentas idênticas, sete avisos
anteriores, nenhum novo. Todos seis artefatos conferidos por SHA-256.
GF SHA-256 6705e8484eb2ec9d0943e7bba47f915d3e37f9a6a5c084034a7ee35d69ebf5dc.
Não executar testes portáveis já aprovados sobre cache inalterado; nenhum
teste funcional novo alegado. GDI, interação, latência e FPS nativos NOT_RUN.
Benefício de desempenho NÃO COMPROVADO. Preservar resultados e recibos.
Próxima unidade focal: Sistema e Reparo, trabalho de layout/repintura nas
transições, sem execução Windows ou alteração visual. Integração oficial
proibida. BRAVE e CODEX independentes.
