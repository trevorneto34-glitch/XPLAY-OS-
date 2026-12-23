# Mapa de extração do motor Tiramisu para uso interno no XPLAY OS

Data: 2026-12-23
Base analisada: XPLAY-OS-AI commit `6795ac4c6f7baad1d9455dadd1f61b7b38fe8ff9`
Destino: branch `integration/tiramisu-uwp-unification` do repositório XPLAY-OS.

## Objetivo confirmado

O pacote e a experiência visível serão somente XPLAY OS. O Tiramisu será código interno de runtime; não haverá launcher, atalho, dashboard ou identidade de aplicativo Tiramisu.

## Situação atual do XPLAY OS

O projeto é um UWP C# x64:
- `OutputType=AppContainerExe`
- `AssemblyName=XPLAY-OS`
- `TargetPlatformVersion=10.0.19041.0`
- `App.xaml.cs` ativa a janela XAML e navega para `MainPage`.
- O manifesto tem uma aplicação, com `Executable="$targetnametoken$.exe"` e `EntryPoint="XPLAY_OS.App"`, e alvo `Windows.Xbox`.
- O csproj ainda não compila nem referencia uma biblioteca nativa do TRT.

## Separação preliminar de componentes

### Núcleo do runtime — manter e compilar

O script `Tiramisu/tools/build-host.sh` lista os componentes que formam o executável host atual. A parte de runtime inclui, entre outros:

- Loader e imagens: `src/trt/pe_loader.cpp`, `module_table.cpp`, `images.cpp`, `pe_exports.cpp`, `x86_image.cpp`.
- Execução x86/JIT: `x86_32.cpp`, `x86_exec.cpp`, `x86_bridge.cpp`, `x86_jit.cpp`, `x86_heap.cpp`.
- VFS e imagens: `vfs.cpp`, `vfs_remote.cpp`, `iso.cpp`.
- Bridges Win32/API: `bridge_*.cpp`, `dynamic_api.cpp`, `thunk.cpp`, `apiset.cpp`, `input.cpp`.
- Gráficos e áudio: `bridge_d3d*.cpp`, `bridge_dsound.cpp`, `bridge_audio.cpp`, `bridge_wasapi.cpp`, `fna3d_host.cpp`, FNA3D, FAudio e MojoShader.
- Managed runtime: `mono_host.cpp`, `fna_platform.cpp`, Mono e assemblies FNA empacotados.
- Suporte de memória e plataforma: `bridge_membudget.cpp`, `bridge_esram.cpp`, `bridge_system_native.cpp`, entre outros.

A lista acima é uma classificação inicial, não uma lista de build final. Os includes, símbolos, macros, bibliotecas, objetos e dependências transitivas precisam ser obtidos do build real e validados por linker/testes.

### Host/orquestração — refatorar em serviço interno

`src/host/main.cpp` contém código essencial e código exclusivo do launcher no mesmo arquivo (mais de 7.500 linhas). Não deve ser removido inteiro.

O fluxo encontrado:
- `pending_launch_request` armazena nome, diretório, executável e modo seguro.
- O loop do host consome `g_pending_launch`.
- Resolve a entrada do jogo e cria `g_guest_thread`.
- A thread chama `run_game(...)`.
- `run_game` prepara perfis, backend/resolver, carrega o PE via `trt_map_pe`, trata plugins/arquivos e chama `run_guest_trapped`.
- O estado de execução é comunicado ao host por flags, logs e estado de UI.

Esse fluxo precisa ser separado em uma camada sem UI, com estado de sessão e funções de ciclo de vida bem definidas. O serviço interno deve expor operações de alto nível (inicializar, analisar, iniciar, consultar estado, parar, obter diagnóstico), não expor globais internas nem exigir que C# controle ponteiros de runtime.

### UI Tiramisu — não levar para a experiência XPLAY OS

Excluir do produto final como experiência visual:
- dashboard/shelf e desenho da UI;
- navegação, overlays, telas de ferramentas, settings visuais;
- branding, splash e textos do Tiramisu;
- painel Steam e fluxos de launcher que sejam duplicados pela interface XPLAY OS.

Algumas unidades host aparentemente visuais também podem conter infraestrutura de runtime. Exemplo: `swapchain.cpp` gerencia D3D11/D3D12, CoreWindow, buffers do guest e restauração do pipeline gráfico. Não é seguro descartá-lo como “só UI”; precisa ser refatorado para preservar o backend gráfico e remover apenas o desenho do dashboard.

### Biblioteca de jogos — reaproveitar lógica, não a tela

`src/host/game_library.cpp` faz varredura de diretórios/imagens, seleção de executáveis, análise de compatibilidade e cache/veredictos. A lógica de descoberta/análise pode ser convertida para API consumida pela biblioteca XPLAY OS. A apresentação e ordenação visual da shelf não precisam ser importadas.

## Primeiro protótipo recomendado

Não começar pela remoção de centenas de arquivos. Criar uma prova pequena, em branch de integração, com estas etapas:

1. Definir uma DLL nativa UWP x64 mínima e uma API C ABI estável, sem inicializar o dashboard Tiramisu.
2. Referenciar a DLL no csproj C# e confirmar que o pacote inclui a arquitetura x64 e carrega a DLL em processo no Xbox/UWP compatível.
3. Exportar uma função de diagnóstico inofensiva (versão do motor/build ID) e chamá-la a partir de XPLAY OS.
4. Após provar carregamento, migrar inicialização de TRT e testes offline para a biblioteca, em pequenos grupos de dependências.
5. Em etapa separada, migrar a criação do CoreWindow/swapchain e o ciclo de vida de guest, preservando o renderizador do jogo e deixando a UI XPLAY OS como experiência principal.

## Atenção à renderização

O host Tiramisu atual cria sua própria swapchain para CoreWindow e a usa também para exibir os frames do jogo. A UI XAML usa o modelo de janela UWP do XPLAY OS. A convivência entre XAML e a apresentação do jogo deve ser demonstrada num protótipo gráfico; uma DLL carregada com sucesso não prova que o renderizador pode assumir a tela sem interromper a UI.

Não se deve trocar o manifesto para o entry point Tiramisu nem adicionar um segundo app. O alvo é manter `XPLAY_OS.App` como entry point e carregar o runtime internamente, caso o protótipo comprove esse modelo.

## Critérios para avançar

- O XPLAY OS segue sendo o único pacote, identidade e entry point.
- A DLL nativa carrega no processo do XPLAY OS em UWP x64.
- O núcleo TRT inicializa sem dashboard/launcher Tiramisu.
- O fluxo de jogo é acionado por API interna.
- A apresentação gráfica do guest funciona sem criar outro aplicativo.
- Build, offline tests e auditoria MSIX passam; instalação real em Xbox é verificada separadamente.

Nenhuma compilação de DLL, integração de runtime ou execução de jogos é declarada concluída por este documento. Ele registra o mapa e a sequência segura de implementação.
