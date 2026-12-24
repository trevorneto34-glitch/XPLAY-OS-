# XPLAY OS — migração para o host nativo

## Decisão

O aplicativo final terá um único ponto de entrada UWP: o host nativo do Tiramisu.
A shell XAML antiga não será iniciada como segundo aplicativo nem será usada para
abrir o host como processo filho. A interface e os fluxos do XPLAY OS serão
portados/adaptados para o dashboard nativo, preservando o nome, a identidade e
a biblioteca do produto.

## Trabalho iniciado

Repositório da engine: `trevorneto34-glitch/XPLAY-OS-AI`  
Branch de integração: `integration/xplay-os-native-shell`

Alterações já feitas nessa branch:
- textos visíveis do dashboard nativo passam a usar a marca XPLAY OS;
- manifesto UWP passa a declarar identidade `XPLAYOS`, publisher
  `CN=CloudPlayX` e nome de exibição XPLAY OS;
- empacotador gera `XPLAY-OS.msix` e certificado de desenvolvimento com
  publisher correspondente;
- o executável de teste offline deixa de ser incluído no pacote distribuível
  por padrão (pode ser incluído explicitamente para diagnóstico);
- gerador de assets aceita caminhos externos para a arte da marca;
- workflow de auditoria verifica manifesto, script de pacote, marca da shell e
  executa a suíte offline do runtime.

## O que ainda NÃO está concluído

- a compilação do host UWP completo nesta branch;
- a geração e auditoria de um MSIX XPLAY OS com o host nativo;
- a substituição da arte atual do Tiramisu por assets finais do XPLAY OS;
- a migração dos fluxos e dados da biblioteca do XPLAY OS para os serviços do
  host nativo;
- instalação e teste real no Xbox Series S.

A alteração da identidade do pacote não prova que o host compila ou que jogos
iniciam no console. O build do host depende do toolchain UWP Linux/Wine/xwin,
do Mono UWP, do FNA e das bibliotecas nativas listadas em
`tools/build-host.sh`.

## Próximas etapas

1. Validar o workflow de auditoria da branch da engine.
2. Preparar um pipeline reprodutível que construa o host completo e empacote o
   MSIX XPLAY OS, sem copiar um segundo executável para dentro do app antigo.
3. Auditar o conteúdo do MSIX: identidade, entry point nativo, recursos,
   assemblies Mono/FNA e ausência de artefatos de teste.
4. Adaptar o dashboard para a experiência XPLAY OS e integrar a biblioteca
   persistente.
5. Só então instalar no Xbox e testar inicialização, navegação, importação e
   lançamento real de um jogo de teste compatível.

A branch estável e a `main` permanecem intocadas. Nenhum PR foi mesclado.
