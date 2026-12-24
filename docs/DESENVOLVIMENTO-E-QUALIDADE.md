# Desenvolvimento e qualidade / Development and quality

[Português](#português) · [English](#english)

## Português

O Gerenciador Final é um projeto independente. O mantenedor usa assistentes de IA, incluindo o Codex, como ferramentas de engenharia para estudar código existente, implementar alterações, preparar testes, revisar regressões e organizar documentação. A responsabilidade pelas decisões, revisão e publicação permanece com o mantenedor. Isso não implica patrocínio, aprovação, parceria ou participação confirmada em programa da OpenAI.

### Como uma alteração avança

1. Identificar o comportamento original e um problema ou requisito reproduzível.
2. Preparar mudanças isoladas e preservar as proteções do produto; reutilizar o que funciona.
3. Compilar, testar o caminho alterado e verificar regressões antes de acumular novas mudanças.
4. Registrar revisão, ambiente, resultados e limites. Falhas e resultados pendentes permanecem explícitos.
5. Revisar licenças, dependências, dados privados e procedência antes de publicar uma candidata.

### Onde conferir evidências públicas

- [Histórico e evolução visual](HISTORIA-E-EVOLUCAO.md) e [changelog](../CHANGELOG.md): evolução e contexto das versões.
- [Plano Mestre público](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/PLANO-MESTRE-PUBLICO.md) e [roadmap](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md): objetivos e critérios, não certificados de conclusão.
- [Workflow Windows](../.github/workflows/build-wpf-tester.yml) e [execuções de CI](https://github.com/walissonminel-1991/gerenciador-final/actions): verificações automatizadas executadas em revisões identificadas.
- [Roteiro de testes](TESTES.md): procedimentos para validar o software, não prova de testes já realizados.
- [Segurança](../SECURITY.md): limitações, investigação de alertas e divulgação responsável.

Cada contribuição deve especificar a versão ou commit, o cenário, comparação esperada, resultado observado e limitações. As metas de navegação de 2/5 ms referem-se ao envio nativo; um cronômetro de código isolado não prova o tempo até a tela. Resultados sintéticos, compilação e execução real em Windows são evidências diferentes. A base pública atual continua WinForms; as evidências privadas da candidata WPF não constituem homologação pública.

## English

GF is an independent project. Its maintainer uses AI assistants, including Codex, as engineering tools to study existing code, implement changes, prepare tests, review regressions and organize documentation. The maintainer remains responsible for decisions, review and publication. This does not imply sponsorship, endorsement, partnership or confirmed participation in an OpenAI program.

### How changes move forward

1. Identify the original behavior and a reproducible problem or requirement.
2. Keep changes focused, reuse existing working mechanisms and preserve safety protections.
3. Build, test the affected path and check regressions before adding further changes.
4. Record revision, environment, results and limitations. Keep failed or pending checks explicit.
5. Review licenses, dependencies, private data and provenance before publishing a candidate.

### Public evidence

- [Development history](HISTORIA-E-EVOLUCAO.md) and [changelog](../CHANGELOG.md): version history and context.
- [Public master plan](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/PLANO-MESTRE-PUBLICO.md) and [roadmap](https://github.com/walissonminel-1991/gerenciador-final/blob/winforms-main-20261224/docs/ROADMAP.md): goals and acceptance criteria, not completion certificates.
- [Windows workflow](../.github/workflows/build-wpf-tester.yml) and [CI runs](https://github.com/walissonminel-1991/gerenciador-final/actions): automated checks tied to identifiable revisions.
- [Test guide](TESTES.md): procedures, not proof of tests already performed.
- [Security](../SECURITY.md): limitations, alert investigation and responsible disclosure.

Each contribution should identify its version or commit, scenario, expected comparison, observed results and limitations. The 2/5 ms navigation targets apply to native frame submission; an internal timer alone does not prove physical screen timing. Synthetic checks, builds and real Windows execution are distinct forms of evidence. The public source remains WinForms; private WPF candidate results do not establish public release approval.

