# Escopo confirmado: motor Tiramisu interno ao XPLAY OS

Data: 2026-12-23
Branch: integration/tiramisu-uwp-unification

## Requisito do produto

O usuário confirmou que o console deve mostrar e instalar **somente o XPLAY OS**. Tiramisu não deve aparecer como aplicativo separado, marca, tela inicial, dashboard ou launcher. O código do Tiramisu será aproveitado internamente apenas para fornecer os componentes que fazem os jogos funcionarem.

A interface, navegação, identidade visual e experiência principal permanecem as do XPLAY OS. XPLAY OS AI é a camada de otimização integrada, não outro aplicativo.

## Escopo incluído

- Runtime/TRT: carregamento de PE, execução x86, JIT, memória e ABI.
- Bridges Win32/API e resolução de imports.
- VFS, montagem e leitura de arquivos/imagens de jogos.
- Backends e integração gráfica/áudio necessários para a execução.
- Input/controle e mapeamento de controles.
- Mono/FNA e dependências necessárias aos títulos gerenciados.
- Funções indispensáveis do host que inicializam, configuram, executam e encerram o guest, relatam falhas e entregam o controle à UI do XPLAY OS.
- Perfis de compatibilidade e otimização que possam ser chamados pela camada XPLAY OS AI.

## Escopo explicitamente excluído da experiência instalada

- Dashboard, home, shelf e navegação visual do Tiramisu.
- Branding, mascote, splash e textos do Tiramisu.
- Launcher e biblioteca visual próprios do Tiramisu quando duplicarem os recursos do XPLAY OS.
- Painéis Steam, ferramentas, transferência, configurações e demais telas do host que não sejam necessárias ao motor.
- Um segundo pacote, atalho ou identidade de aplicativo Tiramisu.

Arquivos compartilhados entre UI e runtime não devem ser removidos sem análise de dependências. A exclusão é funcional/visual, não uma remoção cega por pasta.

## Descobertas de código confirmadas

No commit fixado `6795ac4c6f7baad1d9455dadd1f61b7b38fe8ff9`:
- `src/trt/` contém o núcleo do runtime, loader, execução x86, bridges, VFS e APIs de suporte.
- `tools/build-host.sh` compila o host e uma lista extensa de fontes TRT, FNA3D, FAudio, Mono e outras dependências para `out/layout/tiramisu.exe`.
- `src/host/main.cpp` não é apenas interface: além de iniciar o ciclo UWP e renderizar o dashboard, contém a orquestração do ciclo de vida do guest, incluindo thread de execução, configuração, tratamento de falhas e despacho de lançamento.
- `src/host/game_library.*` e `dashboard_shelf.*` são ligados à biblioteca/estado do launcher. O modelo de jogo pode ser reaproveitado, mas a apresentação visual não deve ser importada.
- `src/host/swapchain.*` e partes de inicialização gráfica podem ser essenciais ao motor mesmo que a UI do Tiramisu seja descartada.

## Arquitetura desejada

1. XPLAY OS continua sendo o único pacote e o único ponto de entrada apresentado ao usuário.
2. A UI C# atual do XPLAY OS permanece como experiência principal.
3. Criar uma camada nativa interna (biblioteca/API ou integração in-process suportada pelo UWP) para expor operações como inicializar runtime, analisar jogo, preparar perfil, iniciar guest, consultar estado, interromper e recolher diagnóstico.
4. Extrair/reorganizar do host Tiramisu somente o código necessário a essa camada, sem perder dependências do runtime.
5. XPLAY OS AI fornece recomendações/perfis ao runtime por uma API interna definida; não cria processo/aplicativo visível separado.
6. O pacote final contém a UI XPLAY OS, o motor nativo e todos os recursos/dependências exigidos, sob uma única identidade e assinatura.

## Restrição técnica importante

O host atual é um executável UWP nativo com `wWinMain` e `CoreApplication::Run`; a UI atual é um AppContainerExe C# com EntryPoint `XPLAY_OS.App`. O executável não pode ser tratado como biblioteca carregável nem iniciado como filho de processo comum no sandbox UWP.

A integração exigirá uma refatoração explícita do ciclo de vida e do renderizador/host. O primeiro protótipo deve provar que o XPLAY OS C# consegue carregar/inicializar a camada nativa no mesmo processo UWP e executar uma operação pequena do runtime. Depois será integrado o ciclo completo de guest e renderização. Se a execução in-process não for suportada para alguma dependência, isso deve ser demonstrado em teste antes de escolher uma alternativa.

## Próximas tarefas técnicas

1. Inventariar a lista de fontes de `build-host.sh` e separar runtime/guest de launcher/UI, preservando todas as dependências reais.
2. Rastrear o fluxo de lançamento de `g_pending_launch` até `run_game` e listar as APIs de host que precisam virar uma interface nativa estável.
3. Identificar dependências diretas do ciclo gráfico/CoreWindow e determinar o que precisa ser adaptado para coexistir com a UI XAML.
4. Criar um protótipo mínimo de biblioteca nativa UWP e carregamento pelo projeto XPLAY OS, sem alterar o visual da aplicação.
5. Compilar, testar offline e auditar o MSIX único; depois validar instalação e execução no Xbox Dev Mode.

## Critérios de conclusão

- Um único aplicativo/atalho: XPLAY OS.
- Nenhuma tela ou branding Tiramisu exposta ao usuário.
- UI e navegação XPLAY OS preservadas.
- Runtime interno inicializa e executa o fluxo de jogo sem processo filho.
- Dependências e licenças incluídas corretamente.
- Build e testes offline passam; MSIX auditado; instalação e teste real no Xbox confirmados separadamente.

Nenhuma dessas etapas futuras é declarada concluída por este documento. O documento apenas fixa o escopo correto para orientar a implementação.
