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
