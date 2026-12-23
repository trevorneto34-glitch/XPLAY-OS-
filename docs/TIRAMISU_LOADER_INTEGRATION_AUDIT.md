# Auditoria de integração do loader TRT no XPLAY OS

Data: 2026-12-23  
Branch: `integration/tiramisu-uwp-unification`  
Submodule esperado: `6795ac4c6f7baad1d9455dadd1f61b7b38fe8ff9`

## Resultado da inspeção

O cabeçalho público `Tiramisu/src/trt/trt.h` confirma que o núcleo já oferece:

- `trt_map_pe(be, rs, file, file_size, &image)`: mapeia PE64 e encaminha PE32 ao caminho PE32.
- `trt_seal_image(be, image)`: aplica as proteções finais às seções; o loader mantém a disciplina RW -> RX, sem RWX.
- `trt_unmap(be, image)`: libera imagem e mapeamento.
- `trt_errstr(code)`: converte códigos de erro em diagnóstico.
- `trt_resolver_default(&resolver)`: prepara o resolver padrão do motor.

O `trt_backend` exige callbacks de alocação, proteção, liberação, log e registro/desregistro de unwind. O adaptador UWP precisa implementar todos com regras AppContainer e ownership explícitos.

## Limites que precisam permanecer claros

- O `XPlayRuntime.dll` atual ainda é somente uma ponte ABI/diagnóstico; não liga nem chama `trt_map_pe`.
- O analisador C# `PeHeaderReader` é uma pré-validação somente leitura, não é o loader.
- Mapear e selar uma imagem não equivale a iniciar um jogo. Esta etapa não deve chamar o entry point nem callbacks TLS do executável.
- O cabeçalho documenta PE32 como LOAD-ONLY; não devemos anunciar execução x86.
- O resolver padrão precisa ser auditado para o ambiente UWP. Imports ausentes devem falhar explicitamente, sem stubs silenciosos tratados como compatibilidade.
- O host Tiramisu com `CoreApplication::Run`/dashboard não pode ser iniciado como segundo aplicativo dentro do XPLAY OS.

## Próxima implementação segura

1. Extrair/compilar somente o conjunto mínimo de fontes TRT necessário ao loader PE64, sem copiar o host/dashboard.
2. Criar backend UWP isolado: alocação RW via APIs permitidas, proteção final RX, liberação e log; unwind só será habilitado após teste dedicado.
3. Implementar um export ABI de análise/mapeamento que receba bytes e tamanho, retorne estado/erro e mantenha ownership opaco da imagem.
4. Testar um PE de fixture conhecido no CI: mapear, selar, consultar diagnóstico e descarregar, sem executar código guest.
5. Só depois planejar resolução real de imports, dependências DLL e serviço de sessão.

## Critério de aceite desta fase

Um teste nativo deve demonstrar que o XPLAY OS chama de fato `trt_map_pe`, `trt_seal_image` e `trt_unmap` através do backend UWP. Até esse teste passar, a integração do loader deve ser descrita como pendente.
