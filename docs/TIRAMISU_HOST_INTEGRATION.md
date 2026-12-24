# XPLAY OS — integração do host de execução do Tiramisu

## Estado confirmado

Base de trabalho: `integration/tiramisu-uwp-unification` no commit
`95d4835039c2b845bd7d908820f11958076bdca4`.

Tiramisu oficial fixado: release `v0.2.54.0`, commit
`a02aadf887aca91cf027fe745935daa2d0aa2d7a`.

A DLL `XPlayRuntime.dll` atual compila o backend de memória UWP e partes do
loader TRT. O `RuntimeBridge.cs` atual chama diagnósticos que mapeiam, selam e
desmapeiam um PE de teste. **Ela ainda não executa código convidado.**

## Descoberta importante no código oficial

O fluxo real de execução não está apenas em `src/trt/pe_loader.cpp`.
O host oficial está em `src/host/main.cpp` e é uma aplicação UWP completa
(`IFrameworkViewSource` / `IFrameworkView`). Ele reúne:

- criação da janela, swapchain D3D11 e UI;
- eventos de teclado, mouse e controle;
- inicialização e encerramento de áudio;
- biblioteca e preparação dos arquivos do jogo;
- síntese do perfil do jogo, resolução de imports e preflight;
- inicialização do runtime TRT, VFS e runtime depot;
- caminhos distintos para PE64, PE32 e executáveis gerenciados;
- execução do guest e tratamento de falhas.

O fluxo nativo chama `trt_runtime_init`, prepara o resolver e os serviços,
mapeia o executável e então despacha para o executor PE64 ou para o caminho
PE32/Mono. Portanto, copiar somente `main.cpp` ou chamar `trt_map_pe` não
constitui integração de execução.

## Arquitetura escolhida para o XPLAY OS

Manter um único aplicativo instalável e visível: **XPLAY OS**.

A interface C#/UWP continua sendo a casca do produto. O runtime nativo deve
ser hospedado no mesmo processo por uma API C ABI explícita em
`XPlayRuntime.dll`. Não iniciar `tiramisu.exe` como processo filho e não
criar um segundo aplicativo visível.

A extração do host precisa respeitar o ciclo de vida UWP: janela/CoreWindow,
thread de UI, renderização, eventos de entrada, áudio, armazenamento e
encerramento. A interface gerenciada não deve bloquear a thread que bombeia
eventos do host.

## Etapas de implementação

### H1 — inventário e contrato do host

- Mapear as funções do host oficial que pertencem ao ciclo de vida, ao
  lançamento e ao bombeamento de eventos.
- Identificar dependências nativas efetivamente necessárias e suas
  restrições UWP.
- Definir exports C ABI versionados para inicializar, iniciar jogo, consultar
  estado e encerrar o runtime.
- Definir propriedade de threads, callbacks, buffers e erros.

### H2 — host nativo dentro da DLL

- Portar o núcleo de inicialização e os serviços necessários do host oficial
  para uma unidade hospedável, sem o entrypoint de aplicativo separado.
- Ligar o CoreWindow/swapchain e os serviços de input/áudio ao ciclo de vida
  da aplicação XPLAY OS.
- Ligar VFS, runtime depot, resolver e engine synthesizer.
- Preservar os shims de compatibilidade UWP e a política de memória sem RWX.

### H3 — biblioteca com diretório completo

O importador foi evoluído nesta branch para copiar recursivamente a pasta que
contém o `.exe` selecionado, preservando DLLs, assets e subpastas, e persistir
o caminho do executável e a raiz do jogo em `games.json`. Essa mudança ainda
precisa passar pela build UWP e por validação no Xbox; pastas muito grandes
podem exigir futuramente progresso, cancelamento e limites de espaço.

### H4 — primeira execução controlada

- Executar primeiro um guest de teste mínimo, não um jogo comercial aleatório.
- Confirmar entrada no entrypoint, bombeamento de mensagens, apresentação de
  frame, áudio e encerramento.
- Depois testar um conjunto pequeno de títulos compatíveis e registrar
  imports ausentes, APIs ainda stubadas e falhas de engine.

### H5 — compatibilidade e otimização progressivas

- Usar o relatório de imports/preflight por jogo para priorizar lacunas reais.
- Melhorar bridges de APIs, gráficos, áudio, memória e input com testes
  direcionados.
- Só aplicar perfis de otimização quando houver telemetria que comprove
  benefício e estabilidade.

## Critérios para declarar execução funcional

Uma build verde ou um PE mapeado não é prova de execução. A etapa só será
considerada funcional quando um guest de teste entrar no entrypoint e
apresentar pelo menos um frame no Xbox, receber input e encerrar sem derrubar
o XPLAY OS. Jogos comerciais serão classificados individualmente por
compatibilidade.

## Segurança de integração

- Trabalhar nesta branch de integração; não alterar `main` nem a branch de
  checkpoint estável.
- Fixar a revisão oficial do Tiramisu por commit.
- Atualizações upstream passam por análise, build e testes antes de serem
  incorporadas.
- Não substituir o host por stubs que reportem sucesso sem executar o guest.
