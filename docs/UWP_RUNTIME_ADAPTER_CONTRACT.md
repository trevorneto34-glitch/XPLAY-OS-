# Contrato do adaptador UWP para o runtime Tiramisu

Data: 2026-12-23  
Branch: `integration/tiramisu-uwp-unification`  
Base Tiramisu: `6795ac4c6f7baad1d9455dadd1f61b7b38fe8ff9`

## Estado e limite deste documento

Este é o contrato de engenharia para a próxima fase. **Não significa que o runtime Tiramisu já esteja ligado à DLL**. O `XPlayRuntime.dll` atual continua sendo apenas uma prova de ABI e carregamento. O objetivo é impedir que a interface C# passe a conhecer estruturas internas do TRT ou que o host Tiramisu seja iniciado como um segundo aplicativo.

## Fronteira de arquitetura

- `XPLAY_OS.App` continua sendo o único entry point e dono do ciclo de vida UWP/XAML.
- `RuntimeBridge.cs` é o adaptador gerenciado; deve chamar somente funções C exportadas.
- `XPlayRuntime.dll` é o adaptador nativo em processo. Ele será responsável por criar/deter o contexto TRT e traduzir chamadas UWP para os callbacks do `trt_backend`.
- O núcleo TRT permanece C/C++ interno. Nenhum tipo C++ (std::string, vector, exceptions, classes ou ponteiros de objetos internos) cruza a fronteira ABI.
- A UI XPLAY OS não deve chamar diretamente `trt_map_pe`, gerir memória guest, nem manipular globais do host.

## API pública proposta

A API deve usar símbolos C exportados, calling convention explícita e tipos de tamanho fixo. Todos os buffers são fornecidos pelo chamador; nenhuma string alocada pelo runtime é devolvida para ser libertada em outro CRT.

| Função | Responsabilidade |
|---|---|
| `XPlayRuntime_GetAbiVersion` | Retornar a versão da ABI do adaptador. |
| `XPlayRuntime_GetBuildInfo` | Retornar identificação de build/commit em buffer do chamador. |
| `XPlayRuntime_Create` | Criar um contexto opaco e validar os callbacks de plataforma. |
| `XPlayRuntime_Initialize` | Inicializar subsistemas internos sem criar dashboard nem segundo CoreApplication. |
| `XPlayRuntime_AnalyzeFile` | Analisar um executável e devolver diagnóstico estruturado; não iniciar o jogo. |
| `XPlayRuntime_Start` | Iniciar uma sessão guest através do serviço interno de execução. |
| `XPlayRuntime_GetState` | Consultar estado e erro atual da sessão. |
| `XPlayRuntime_Stop` | Solicitar parada cooperativa e aguardar encerramento seguro. |
| `XPlayRuntime_Destroy` | Libertar sessão, imagens, callbacks e contexto. |

As funções acima são uma proposta de API, não exports existentes. A ABI só deve ser versionada quando os contratos de parâmetros, ownership, erros e threading estiverem definidos e testados.

## Mapeamento do backend TRT

O `trt_backend` de `src/trt/trt.h` exige que o host forneça:

1. `alloc`: reservar memória RW para imagens guest, respeitando alinhamento e base preferida.
2. `protect`: aplicar proteções finais; código executável deve ser RX, nunca RWX.
3. `release`: libertar exatamente as regiões reservadas.
4. `log`: encaminhar mensagens para diagnóstico XPLAY OS sem depender de UI.
5. `register_unwind` / `unregister_unwind`: registar e remover tabelas `.pdata` quando suportado pelo ambiente UWP.

O resolver `trt_resolver` deve ser criado pelo serviço nativo. Importações não resolvidas precisam retornar erro explícito e identificar módulo/símbolo; não devem ser convertidas silenciosamente em sucesso.

## Ciclo de vida e threading

- Contexto: criado uma vez por instância do runtime; não usar singletons globais sem documentar a razão.
- Inicialização: idempotência definida explicitamente; chamadas fora de ordem retornam códigos de estado.
- Sessão: no máximo uma sessão guest ativa inicialmente, até existir prova de isolamento multi-sessão.
- Stop: cooperativo; não terminar thread guest à força enquanto estiver dentro de bridge, loader ou código gráfico.
- Destroy: só permitido depois de a sessão terminar e todos os callbacks deixarem de poder ser chamados.
- Chamadas que bloqueiam (start/stop) não podem congelar a thread UI XAML; a integração C# deverá executá-las fora da thread visual.
- Callbacks do backend não devem guardar referências a buffers temporários fornecidos pelo chamador.

## Gráficos e janela: bloqueio de arquitetura

O adaptador não deve chamar `CoreApplication::Run` nem criar outro `IFrameworkView`. O host precisa de uma interface explícita para receber os recursos de apresentação que o XPLAY OS/UWP realmente disponibilizar. A integração XAML + swapchain guest ainda requer um protótipo separado que prove:
- aquisição e ownership do recurso gráfico;
- compatibilidade do dispositivo D3D e da swapchain;
- apresentação de frames guest sem destruir a janela XAML;
- resize, suspensão, retomada e encerramento;
- input de controle/teclado sem duas bombas de eventos concorrentes.

Até essa prova, a API de análise e diagnóstico pode avançar, mas `Start` não deve ser anunciado como funcional para jogos.

## Erros e observabilidade

Definir enum estável de erros para: argumento inválido, ABI incompatível, estado inválido, falha de memória, falha de inicialização, PE inválido, import ausente, falha de proteção/unwind, falha gráfica, cancelamento e falha interna. Cada chamada deve devolver um código; texto detalhado é consultado em buffer fornecido pelo chamador. Logs não substituem códigos de retorno.

## Critérios de aceite por fase

### Fase A — adaptador
- ABI documentada e testada em x64.
- Contexto opaco e ownership validados.
- Sem dependência de `wWinMain`, `CoreApplication::Run` ou dashboard Tiramisu.

### Fase B — loader/diagnóstico
- Backend UWP implementado e testado com PEs de corpus offline.
- `trt_map_pe`, `trt_seal_image` e `trt_unmap` executados pelo adaptador.
- Import ausente, proteção e unwind reportados corretamente.
- Nenhuma execução de entry point guest nesta fase.

### Fase C — execução guest
- Serviço de sessão extraído do host e sem dependência de UI Tiramisu.
- Thread guest, TLS, bridges e cleanup com ownership claro.
- Testes de start/stop e falhas repetidos sem vazamentos.

### Fase D — apresentação
- Protótipo real de swapchain/input validado em UWP e Xbox Dev Mode.
- Só depois conectar o lançamento de jogos à interface existente do XPLAY OS.

## Próxima ação técnica

Inspecionar a implementação do backend usado pelos testes offline e comparar callback por callback com as APIs permitidas no UWP AppContainer. Em seguida, criar um backend UWP mínimo isolado e um teste de mapeamento PE que não execute código guest. Não copiar o host inteiro nem remover `main.cpp` em bloco.
