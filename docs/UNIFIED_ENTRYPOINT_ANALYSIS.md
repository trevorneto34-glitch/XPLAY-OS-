# Análise do ponto de entrada unificado

Data: 2026-12-23

## Evidências verificadas

### Aplicativo XPLAY OS atual
- `XPLAY-OS.csproj` é um projeto UWP C# com `OutputType=AppContainerExe`.
- O manifesto `Package.appxmanifest` declara `Executable="$targetnametoken$.exe"` e `EntryPoint="XPLAY_OS.App"`.
- A interface principal está em `MainPage.xaml` (986 linhas) e sua lógica em `MainPage.xaml.cs`.
- O projeto inclui páginas/áreas para início, biblioteca, Steam, Epic, fontes de jogos e configurações.
- O workflow `.github/workflows/build.yml` compila esse projeto com MSBuild. Ele valida que o submódulo Tiramisu existe e está no commit esperado, mas não executa `tools/build-host.sh` nem incorpora o executável nativo ao pacote.

### Host Tiramisu no commit fixado
- `src/host/main.cpp` contém a implementação da interface/dashboard nativa e o ciclo de vida UWP.
- O ponto de entrada é `wWinMain`; ele configura handlers, inicializa o apartment e chama `CoreApplication::Run(make<tiramisu_host>())`.
- `tiramisu_host` implementa `IFrameworkViewSource` e `IFrameworkView`, cria a swapchain e processa eventos de `CoreWindow`, teclado e controle.
- `tools/build-host.sh` compila uma grande lista de fontes do host, runtime e dependências para `out/layout/tiramisu.exe`, e prepara bibliotecas/assemblies Mono e FNA no layout.
- O workflow de host em XPLAY-OS-AI é um job Linux de compilação nativa; seu artefato é um relatório/layout do host, não o MSIX final do XPLAY OS.

## Conclusão técnica

Não é correto tentar iniciar `tiramisu.exe` como processo filho a partir do aplicativo C# UWP, nem considerar que copiar o EXE para `AppPackages` conclui a integração.

Há dois ciclos de vida de aplicativo independentes hoje:
1. XPLAY OS: ativação UWP gerenciada pelo entry point `XPLAY_OS.App` e interface XAML.
2. Tiramisu: ativação nativa por `wWinMain` e `CoreApplication::Run`, com sua própria janela/dashboard e loop de eventos.

A integração real exige escolher e implementar um único ciclo de vida para o pacote. As opções a investigar são:

- **Host nativo como aplicativo principal:** manter o Tiramisu como processo/entry point e portar/adaptar a experiência visual e os fluxos do XPLAY OS para o dashboard nativo, reutilizando os serviços e dados da biblioteca. É a opção que melhor aproveita o host já funcional, mas exige trabalho de UI e não pode ser apresentada como preservação pixel a pixel antes de validar.
- **XAML como aplicativo principal com runtime nativo embutido:** transformar/refatorar partes do host para uma biblioteca nativa carregável no mesmo processo e definir uma API de inicialização/controle usando recursos suportados pelo UWP. Isso não é uma simples referência de projeto: o atual `wWinMain`/ `CoreApplication::Run` não pode ser chamado como se fosse uma função de biblioteca, e a propriedade de CoreWindow, swapchain e loop precisa ser redesenhada.

Não selecionar uma opção automaticamente sem um protótipo mínimo de ativação e renderização. A decisão deve considerar o requisito de manter o visual XPLAY OS e o risco de reescrever o dashboard.

## Próximas etapas seguras

1. Mapear as funções de desenho, navegação, biblioteca e lançamento do dashboard Tiramisu.
2. Mapear os painéis e ações reais do XPLAY OS XAML, separando UI, dados e serviços.
3. Escolher o modelo de ponto de entrada após um protótipo que prove ativação UWP e renderização no Xbox.
4. Só então alterar manifesto/projeto e criar o pipeline que compila o host, prepara suas dependências e gera um único MSIX.
5. Auditar o MSIX final: entry point correto, executável/recursos necessários, dependências e assinatura. Rodar testes offline e, por fim, instalação no Dev Mode.

## Estado

Esta análise não altera os projetos de origem nem o layout atual. Nenhuma integração de executáveis foi declarada como concluída. O workflow atual continua sendo apenas uma compilação do app C# com uma auditoria de presença do motor.
