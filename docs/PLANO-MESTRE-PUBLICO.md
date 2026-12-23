# Plano Mestre — Gerenciador Final

**Visão pública do projeto · 22 de dezembro de 2026**

O Gerenciador Final (GF) é um projeto gratuito e de código aberto que busca tornar a manutenção do Windows acessível, compreensível e verificável, principalmente para quem não possui formação técnica. Este documento descreve a direção do produto e os critérios para sua evolução. Não é um anúncio de release, uma promessa de compatibilidade universal ou a publicação do plano operacional interno.

## 1. Visão do produto

O GF deve reunir em uma interface única as tarefas que hoje muitas vezes exigem múltiplos utilitários, configurações do Windows e consultas manuais: inventário de aplicativos e drivers, atualizações, desinstalação, limpeza seletiva, diagnóstico e reparo, informações do computador, monitoramento e gerenciamento da inicialização.

A experiência deve ser guiada por três princípios:

- **Segurança e controle do usuário:** identificação do alvo, explicação do impacto, confirmação antes de ações que alteram o sistema, revalidação e resultado verificável. Nenhuma manutenção destrutiva automática nem recomendação de desativar proteções.
- **Clareza:** separar o que foi observado, o que está disponível para ação e o que não pôde ser confirmado. Um campo sem fonte confiável é N/D, não zero inventado nem um diagnóstico de falha.
- **Fluidez:** navegar sem reconstruir desnecessariamente a interface ou aguardar consultas de inventário. Carregar primeiro a experiência inicial e compartilhar as leituras de sensores com o Monitor.

## 2. Arquitetura e método de desenvolvimento

A nova geração do GF está sendo construída com uma camada visual WPF, reaproveitando os motores funcionais e as proteções já desenvolvidas. A separação entre apresentação e lógica operacional permite evoluir a aparência sem perder o comportamento existente.

O **GF Studio** é a ferramenta de autoria e engenharia utilizada no desenvolvimento. Sua missão é editar e inspecionar o projeto real, preservar identificadores e eventos, gerar alterações C# revisáveis, compilar e validar o GF. O produto distribuído deve executar de forma independente do Studio, sem exigir o ambiente de desenvolvimento. A reconstrução da interface é um caso concreto desse fluxo de trabalho; ela ainda exige homologação do pacote consolidado.

A integração é feita de forma incremental e verificável:

1. Identificar a versão e o comportamento original que devem ser preservados.
2. Implementar mudanças isoladas e reversíveis, evitando duplicação de motores.
3. Executar verificações e regressões adequadas ao tipo de alteração.
4. Registrar a versão das fontes, o ambiente, o resultado e as limitações.
5. Promover uma candidata somente após a aprovação dos critérios correspondentes.

## 3. Marcos de evolução

| Marco | Objetivo | Critério para considerar concluído |
| --- | --- | --- |
| Etapa 1 — Fundação e integridade | Preservar o projeto, o histórico, as dependências e a possibilidade de recuperação. | Código e artefatos identificados; alterações revisáveis e recuperação demonstrável. |
| Etapa 2 — Interface e autoria | Reconstruir e finalizar a interface WPF, com navegação, temas e edição vinculada ao projeto real. | Oito abas principais e opções do Monitor utilizáveis, comportamento original preservado e fidelidade verificada. |
| Etapa 3 — Integração funcional | Conectar os motores existentes aos controles da nova interface. | Ações e leituras distinguíveis; confirmação, progresso, resultado e histórico corretos; nenhuma função simulada apresentada como real. |
| Etapa 4 — Entrega independente | Compilar e exportar uma versão Windows x64 do GF por meio do GF Studio. | Pacote único, rastreável, executável independente, manifesto e hashes; testes do mesmo pacote em Windows limpo. |
| Etapa 5 — Evolução e maturidade | Refinar experiência, ampliar temas, ícones e animações, melhorar ferramentas de autoria e automação. | Benefícios demonstrados sem regressão funcional, perda de estabilidade, acessibilidade ou segurança. |

**Prioridade presente:** finalizar as etapas 2 e 3, depois concluir a etapa 4 e validar o executável resultante. A etapa 5 é uma direção posterior, não um motivo para adiar a consolidação da versão em andamento.

## 4. Critérios públicos de qualidade

| Dimensão | Direção e verificações |
| --- | --- |
| Funcionalidade | Reaproveitar os serviços originais; conferir ação por ação, inclusive estados indisponíveis, cancelamento, resultado e histórico. |
| Desempenho | Metas de até 2 ms sem animação e 5 ms com animação até o envio nativo do quadro. Medir separadamente seleção, layout, envio nativo, apresentação física e disponibilidade dos dados. 720p/60 Hz é o piso de compatibilidade, com foco em 1080p e QHD e atenção a computadores modestos. Não confundir um envio nativo rápido com apresentação física. |
| Interface e acessibilidade | Conferir temas claro, escuro e Azul GF, navegação por teclado, foco, legibilidade, redimensionamento e diferentes escalas de DPI. |
| Segurança | Limitar operações ao escopo autorizado, preservar dados, validar identidades e integridade, separar leitura de mutação e informar limitações. |
| Distribuição | Compilação rastreável, manifesto e SHA-256, execução independente em instalação Windows limpa, avaliação de assinatura e antivírus antes de release estável. |

Os resultados de compilação, verificações de código e casos sintéticos são úteis, mas não substituem testes funcionais no Windows. A meta de desempenho é um objetivo a comprovar no escopo correto, não uma garantia já estabelecida. A situação de assinatura e avisos de antivírus permanece documentada em [Segurança](../SECURITY.md) e no [README](../README.md).

## 5. Acompanhamento e contribuição

O [roadmap público](ROADMAP.md) registra os estados e próximos critérios de aceite. O [changelog](../CHANGELOG.md) documenta a evolução preservando a distinção entre versões em desenvolvimento e publicadas. Consulte [CONTRIBUTING.md](../CONTRIBUTING.md) para contribuir e os canais de [issues](https://github.com/walissonminel-1991/gerenciador-final/issues) para relatar problemas reproduzíveis ou sugerir melhorias.

O objetivo é desenvolver um produto útil e sustentável, com decisões transparentes e resultados que possam ser verificados, sem sacrificar qualidade para acelerar uma publicação.
