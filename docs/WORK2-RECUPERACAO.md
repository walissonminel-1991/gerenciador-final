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
