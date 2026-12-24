# Roteiro de testes — candidata R40 (24/12/2026)

A edição pública é uma candidata, não uma homologação universal de hardware. Teste na máquina de uso normal apenas a interface e consultas sem alterações; intervenções exigem decisão explícita e devem ser homologadas em ambiente isolado.

## Evidências desta revisão

- Build Windows x64 self-contained, .NET 10.0.16; restore com lockfile aprovado. Consulta ao catálogo oficial de avisos NuGet, diretas e transitivas: nenhum aviso de vulnerabilidade conhecido na data da auditoria.
- VM Windows com dois CPUs lógicos: abertura autônoma sem runtime instalado no diretório do sistema, oito abas navegadas, limitações do perfil verificadas e fechamento normal. TXT GF-DIAG-1 efetivamente gerado (17.667 bytes) com código no nome, sem publicação do relatório da máquina de teste.
- Motor físico do GF no PC de referência: temperatura CPU, potência, fan RPM, chipset, VRM medidos a partir dos sensores existentes; sem elevação, leitura física indisponível em vez de zero inventado. Nenhum driver instalado pela candidata. Cobertura de diferentes placas, CPUs e máquinas sem PawnIO ainda precisa de diversidade de testes de campo.
- Campanha do binário público na VM: 672/672 recibos nativos de envio (224 por geometria, 112 sem e 112 com animação). Os números são até a entrega do quadro na rota nativa; não são a latência física do monitor.

| Geometria simulada | Envio máx. sem animação | Envio máx. com animação | Rota inteira máx. sem/com |
|---|---:|---:|---:|
| 720p/125%, software | 0,6742 ms | 0,3759 ms | 1,4046 / 0,6255 ms |
| 1080p | 0,6888 ms | 0,2230 ms | 1,3082 / 1,7921 ms |
| QHD | 0,7104 ms | 0,3259 ms | 1,3564 / 1,0699 ms |

## Como colaborar

Relate versão do Windows, resolução/DPI, ação e efeito observado. Não reproduza falhas destrutivas no computador diário. Gere o diagnóstico local em Configurações; o arquivo é opcional no questionário público, portanto revise os dados antes de anexar. Não divulgue dados pessoais ou segredos. [Questionário](https://github.com/walissonminel-1991/gerenciador-final/issues/new?template=avaliacao-gf.yml) · [Contribuição](../CONTRIBUTING.md).

O código WinForms e a documentação histórica anterior continuam na tag `winforms-main-20261224`.
