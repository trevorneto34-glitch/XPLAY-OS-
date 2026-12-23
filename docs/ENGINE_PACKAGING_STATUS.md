# Auditoria de empacotamento do Tiramisu

## Estado verificado

O workflow do XPLAY OS baixa e valida o submódulo Tiramisu e compila o projeto UWP C# existente. Isso, por si só, não compila nem incorpora o executável nativo do host ao MSIX.

A execução 51418612154 gerou um MSIX válido para o projeto XPLAY OS. A inspeção do artefato mostrou que o pacote não contém `tiramisu.exe`.

## Por que não basta copiar o EXE

O manifesto atual declara `XPLAY-OS.exe` como ponto de entrada do pacote. Aplicativos UWP/AppContainer não podem presumir que podem iniciar outro executável arbitrário como processo filho. A integração precisa escolher um modelo de ativação suportado e compatível com o host nativo (por exemplo, consolidar a experiência visual no processo principal do host ou validar um modelo de pacote/ativação suportado).

## Verificação automática

O workflow agora inspeciona o MSIX após a compilação e registra se `tiramisu.exe` está presente. A ausência é um aviso explícito, não uma falsa aprovação da integração completa.

## Próxima etapa técnica

1. Analisar o ciclo de vida e a inicialização do host UWP nativo.
2. Determinar o ponto de entrada único do pacote e como a UI XPLAY OS será apresentada nesse processo.
3. Definir e implementar a ponte entre a biblioteca C# e o motor nativo.
4. Só então compilar, empacotar e testar o MSIX unificado no Xbox Dev Mode.

A compilação do app e a presença do código-fonte são verificações parciais; não comprovam que jogos sejam executados no Xbox.
