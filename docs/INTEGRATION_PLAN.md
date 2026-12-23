# XPLAY OS — Plano de unificação

## Objetivo

Unificar o aplicativo XPLAY OS com o runtime/host UWP do Tiramisu em um único pacote instalável para Xbox Dev Mode, preservando a identidade visual e a experiência da interface XPLAY OS.

## Repositórios de origem

- Aplicativo principal: `trevorneto34-glitch/XPLAY-OS-` (branch `main`).
- Runtime/host e ferramentas de compilação: `trevorneto34-glitch/XPLAY-OS-AI` (branch `master`).

## Inventário confirmado

### XPLAY OS
- Projeto UWP C# / XAML: `XPLAY-OS.csproj`.
- Interface: `MainPage.xaml` e `MainPage.xaml.cs`.
- Entrada do aplicativo: `App.xaml` e `App.xaml.cs`.
- Manifesto direcionado à família `Windows.Xbox`: `Package.appxmanifest`.
- Leitor inicial de cabeçalho PE: `XPLAY.Runtime/PE/PeHeaderReader.cs`.
- Banco de perfis: `Database/profiles.json`.

### XPLAY OS AI / Tiramisu
- Runtime e bridges Win32: `src/trt/`.
- Host UWP e interface/runtime de console: `src/host/`.
- Código auxiliar/guest: `src/guest/`.
- Ferramentas de build e testes: `tools/`, `tests/`, `third_party/`.
- Workflow de compilação do host: `.github/workflows/uwp-host-build.yml`.
- O workflow já compilou `out/layout/tiramisu.exe`, mas esse workflow é um build do executável host, não a geração do pacote final integrado.

## Estratégia de integração

1. Manter este repositório como destino principal e preservar `main` intacta durante a integração.
2. Importar o código-fonte necessário do Tiramisu com seu histórico/licenças/avisos de terceiros, scripts, submódulos e dependências fixadas.
3. Reconciliar o modelo de aplicativo UWP. Não presumir que o XAML C# atual pode iniciar `tiramisu.exe` como um processo filho: o host usa CoreWindow/D3D11 e precisa de uma arquitetura de ativação compatível com UWP.
4. Escolher e implementar um único ponto de entrada do pacote. A opção técnica a validar é usar o host Tiramisu como processo principal e integrar nele a experiência visual do XPLAY OS, ou criar uma solução multi-projeto/pacote UWP com ativação suportada. A decisão depende da inspeção do ciclo de vida e dos pontos de extensão do host.
5. Conectar a biblioteca XPLAY OS ao catálogo/runtime por uma API interna tipada (detecção, verificação de arquivos, preparação e lançamento), sem prometer suporte a jogos antes de testes.
6. Integrar o serviço XPLAY OS AI como componente de perfis e recomendações de otimização; separar recomendações automáticas de alterações efetivamente aplicadas e manter reversão por jogo.
7. Criar pipeline único para compilar, empacotar, assinar para Dev Mode e validar o pacote.
8. Executar testes offline, validar o pacote e só então testar instalação/execução no Xbox.

## Regras de segurança do projeto

- Não alterar o layout visual existente sem solicitação explícita.
- Não apagar nem sobrescrever os repositórios de origem.
- Não copiar apenas `tiramisu.exe`: o runtime precisa de dependências, assets, dados, licenças e configuração de build.
- Não declarar integração concluída até o pacote unificado compilar e os testes de instalação/execução serem realizados.
- Manter o suporte e os limites de compatibilidade documentados por jogo.

## Estado

- [x] Inventário inicial dos dois repositórios.
- [x] Criada branch isolada para a integração.
- [ ] Importar e validar fontes/dependências do Tiramisu.
- [ ] Definir e implementar a arquitetura de entrada única UWP.
- [ ] Conectar biblioteca e runtime.
- [ ] Conectar serviço de otimização XPLAY OS AI.
- [ ] Compilar e validar o pacote integrado.
- [ ] Testar no Xbox Series S em Dev Mode.
