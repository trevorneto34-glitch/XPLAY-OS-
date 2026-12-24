# XPLAY OS — inventário técnico do host Tiramisu v0.2.54.0

Revisão upstream analisada: `xanstomper/Tiramisu` em
`a02aadf887aca91cf027fe745935daa2d0aa2d7a` (release v0.2.54.0).

## Resultado da leitura do host oficial

O host não é uma função simples que possa ser chamada depois de
`trt_map_pe`. `src/host/main.cpp` coordena três partes diferentes:

1. **Ciclo de vida UWP e shell**: `tiramisu_host`, `CoreApplication::Run`,
   `CoreWindow`, janela ativa, loop de eventos, foco e encerramento.
2. **Preparação do runtime por jogo**: perfil do jogo, provisionamento
   autônomo de bridges, `trt_runtime_init`, content root, runtime depot,
   resolver, auditoria/preflight e registro de imagens.
3. **Execução do guest**: PE32 segue por `x86_cpu_init` e
   `x86_run_pe32`; PE64 segue por `run_guest_trapped` após mapear,
   selar e registrar a imagem.

A função `trt_map_pe` sozinha apenas mapeia a imagem. A API pública em
`src/trt/trt.h` separa explicitamente mapeamento, selagem e unmap; ela não
substitui a camada de execução/host.

## Comparação com o XPLAY OS atual

O projeto `native/XPlayRuntime/XPlayRuntime.vcxproj` é uma DLL UWP, não
um executável. Atualmente compila o loader TRT e alguns arquivos auxiliares,
mas não incorpora o conjunto completo de bridges e serviços do host oficial.
O `RuntimeBridge.cs` atual faz probes de ABI, backend de memória e loader;
o fixture PE é mapeado/selado/desmapeado, sem chamar o entrypoint convidado.

A branch também possui o importador que copia a pasta do jogo, mas a cópia
de arquivos não equivale a preparar o ambiente Tiramisu nem executar o jogo.

## Fronteiras de portabilidade

| Área oficial | Responsabilidade | Tratamento no XPLAY OS |
|---|---|---|
| UWP lifecycle / CoreWindow | janela, eventos, foco e loop | reutilizar o ciclo de vida da página/app XPLAY OS; não criar segundo app |
| swapchain / D3D | apresentar frames | bridge com superfície/swapchain pertencente ao app |
| input | gamepad, teclado, mouse | adaptar eventos UWP para a API de input do TRT |
| áudio | iniciar, parar e alimentar áudio | serviço nativo com ciclo de vida explícito |
| runtime bootstrap | backend, bridges, resolver, VFS, depot | núcleo hospedável dentro de XPlayRuntime.dll |
| launch worker | mapear, selar, preparar e executar guest | API nativa assíncrona com estado/cancelamento |
| telemetry/crash | erros, logs e encerramento | encaminhar para diagnóstico do XPLAY OS |

## Próxima fatia de implementação

A primeira fatia não deve importar indiscriminadamente todos os arquivos de
dashboard/Steam/transferência do host. Deve separar e compilar o **núcleo de
bootstrap e lançamento** com dependências explícitas:

- backend UWP de memória e unwind;
- registro dos módulos/bridges e resolver;
- inicialização TRT, VFS e runtime depot;
- carregamento das dependências PE do diretório do jogo;
- execução PE64 pelo caminho oficial e PE32 pelo interpretador;
- callbacks de estado/log/erro para C#.

Antes de expor a API, mapear os símbolos e dependências transitivas de
`boot_all`, `trt_autonomous_provision_runtime`, `run_guest_trapped` e
do worker de lançamento. A API deve retornar estados reais
(`unsupported`, `initializing`, `running`, `failed`, `stopped`) e nunca
reportar execução concluída quando apenas houve mapeamento.

## Validação já disponível

No commit que adicionou a importação de pasta completa, a build UWP/MSIX e
o teste offline do Tiramisu passaram. Isso não é ainda uma validação de
execução no Xbox. O PR permanece draft e não deve ser mesclado antes da
implementação do host hospedável e de uma validação funcional no console.
## Auditoria de código da próxima etapa

Na revisão linha a linha do release fixado, foram confirmados estes pontos:

- `src/host/main.cpp` contém `run_game(...)`, que prepara o ambiente por título:
  reseta estado do guest, instala backend de memória/unwind, chama
  `trt_bridge_boot`, registra bridges e rotas SYSTEM, configura o pump,
  monta os drives C:/Z:, sintetiza o perfil, provisiona bridges, inicializa
  o runtime, prepara o depot, executa preflight e então carrega o PE.
- O caminho PE32 chama `x86_cpu_init` e `x86_run_pe32`.
- O caminho PE64 chama `run_guest_trapped`, que executa TLS callbacks e
  entrypoint com tratamento SEH, traps de saída e watchdog.
- O mesmo `main.cpp` também declara `tiramisu_host` como
  `IFrameworkViewSource`/`IFrameworkView` e cria a própria `CoreWindow`,
  swapchain, entrada e áudio. Portanto, copiar esse arquivo inteiro para a
  DLL do XPLAY OS não é uma integração válida: ele tenta ser o host UWP
  principal e conflita com o ciclo de vida que já pertence ao XPLAY OS.
- A DLL atual compila apenas uma seleção pequena de fontes TRT. Ela não
  compila o host `run_game`, o executor PE64 `run_guest_trapped`, o
  interpretador `x86_exec.cpp`, nem o conjunto de bridges/serviços que o
  bootstrap oficial registra. O comentário do `pe_loader.cpp` também
  deixa claro que o loader isolado é load-only; a execução é coordenada
  pelo host oficial.

### Decisão técnica

A integração deve ser feita por extração/adaptação do núcleo de lançamento,
não por inclusão integral do `main.cpp` e não por chamada a um processo
filho. O adaptador hospedado precisa receber do XPLAY OS os recursos que
normalmente pertencem ao host (janela/superfície gráfica, input, áudio,
diretórios e callbacks), inicializar os serviços TRT e manter o worker do
guest sob controle do ciclo de vida do app.

A próxima alteração de código só deve ser feita depois de identificar as
dependências reais do bootstrap e do executor. Não adicionar exports
“StartGame” que apenas retornem sucesso, nem marcar um jogo como running
antes de o guest entrar no caminho de execução.


## PE32 guest-memory portability slice

Commit `25788142197f537813fa331b00702a38ae3b9080` extends the release-pinned
UWP compatibility patch for `src/trt/x86_exec.cpp`:

- The Windows 4 GiB guest reservation now uses `VirtualAllocFromApp` for both
  reservation and page commitment, rather than desktop `VirtualAlloc`.
- The reservation remains sparse. The old implementation committed and marked
  the full 4 GiB range immediately; the patched implementation leaves pages
  uncommitted until `x86_mem_commit()` requests the loader, stack, TLS, or
  guest pages.
- The Linux path retains its existing `mmap`/`mprotect` reservation and now
  also benefits from the same lazy-commit policy.

This is a prerequisite portability fix for the PE32 executor, **not yet an
execution integration**. The current XPlayRuntime project still does not compile
and expose the complete `x86_exec.cpp` execution path, and no guest entrypoint
is called by this change. The patch must pass the pinned offline gate and the
Windows UWP build before we treat the memory adaptation as validated. Xbox
runtime address-space availability and real guest execution still require
device validation.
