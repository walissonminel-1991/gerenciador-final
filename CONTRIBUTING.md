# Como contribuir / Contributing

[Português](#português) · [English](#english)

## Português

O GF nasceu como um projeto independente, mantido por [Walisson Minel](https://github.com/walissonminel-1991). Sua contribuição é bem-vinda, inclusive se você nunca programou.

### Escolha por onde começar

| Se você... | Pode ajudar com... |
|---|---|
| Usa Windows | Relatar uma dificuldade ou comportamento inesperado, sem executar manutenção para provocar falhas. |
| Tem computador mais antigo ou monitor diferente | Informar resolução, escala DPI, versão do Windows e problemas de fluidez ou legibilidade. |
| Gosta de escrever ou traduzir | Corrigir documentação, esclarecer uma instrução, revisar o português ou inglês. |
| Programa em C#/.NET | Revisar lógica, escrever testes consultivos e corrigir um defeito reproduzível. |

1. Leia o [README](README.md) para identificar a versão pública e o estado da próxima geração.
2. Procure uma [Issue existente](https://github.com/walissonminel-1991/gerenciador-final/issues). Se não houver, [abra uma nova](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose) com um exemplo concreto.
3. Se for enviar código, combine o escopo na Issue antes de uma alteração grande. Faça um fork, crie uma branch e envie um PR pequeno com o motivo, os testes e o resultado.

### Qualidade e segurança

- Use Windows 10/11 x64 e .NET SDK 10 para compilar a base pública atual. Veja [compilação](README.md#compilar--testar) e [roteiro de testes](docs/DESENVOLVIMENTO-E-QUALIDADE.md).
- Comece por consultas, testes automatizados e ambientes isolados. Não execute reparos, limpezas, instalações ou desinstalações só para testar a interface em uma máquina de uso diário.
- Preserve confirmação, revalidação de alvo, tratamento de falhas e acessibilidade. Não proponha desativar Defender, antivírus, UAC, firewall, logs, restauração ou serviços em massa.
- Não inclua executáveis, certificados, tokens, senhas, dados pessoais ou caminhos locais identificáveis. A MAIN contém a candidata WPF de testadores; a versão anterior está preservada.
- Separe o que observou do que inferiu; indique versão, commit, ambiente e testes. Não declare medição física de tela a partir de apenas um cronômetro interno.
- Vulnerabilidades devem seguir a [política de segurança](SECURITY.md), não um relato público detalhado.
- Use ferramentas de IA se desejar, mas revise o resultado, confira dependências e licenças e informe quais testes realmente executou. O mantenedor revisa e aprova alterações antes de integrar.

Trate outros participantes com respeito. Divergências técnicas devem ser resolvidas com evidências; assédio, ataques pessoais ou divulgação de dados privados não são aceitáveis.

## English

GF started as an independent project maintained by [Walisson Minel](https://github.com/walissonminel-1991). First-time contributors, including non-programmers, are welcome.

### Choose a starting point

| If you... | You can help with... |
|---|---|
| Use Windows | Report a reproducible problem without triggering unsafe maintenance operations. |
| Have older hardware or a different display | Report Windows version, resolution, DPI scaling, responsiveness and readability. |
| Enjoy writing or translating | Improve documentation or review Portuguese and English text. |
| Write C#/.NET | Review logic, add read-only tests or fix a reproducible defect. |

1. Read the [English README](README.en.md) for the public baseline and next-generation status.
2. Search [existing issues](https://github.com/walissonminel-1991/gerenciador-final/issues); [open a new one](https://github.com/walissonminel-1991/gerenciador-final/issues/new/choose) if needed.
3. Discuss large changes in an issue first. Fork, create a branch and submit a focused PR with the reason, test steps and results.

### Quality and safety

- Build the current public baseline on Windows 10/11 x64 with the .NET 10 SDK; see the [build guide](README.en.md#build-from-source) and [test guide (Portuguese)](docs/DESENVOLVIMENTO-E-QUALIDADE.md).
- Prefer read-only and automated tests in isolated environments. Do not run repairs, installs, removals or file cleanup on a daily-use PC just to exercise the UI.
- Preserve explicit confirmation, target revalidation, errors and accessibility. Do not propose disabling security protections or mass modification of Windows services.
- Do not commit binaries, credentials, certificates, private data or personal paths. The WPF candidate will be published separately after review.
- Separate observation from inference; provide version, commit, environment and test evidence. Internal timings are not physical display timings.
- Report vulnerabilities via the [security policy](SECURITY.md), not detailed public issues.
- AI-assisted contributions are welcome when independently reviewed and tested. Respect licenses and identify actual checks; the maintainer reviews and approves changes before merging.

Be respectful. Technical disagreements should rely on evidence; harassment, personal attacks and disclosure of private data are not acceptable.

