# Notas de versão

<p align="center">
  <a href="../../CHANGELOG.md">English</a> ・
  <a href="CHANGELOG.ja.md">日本語</a> ・
  <a href="CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="CHANGELOG.ko.md">한국어</a> ・
  <a href="CHANGELOG.de.md">Deutsch</a> ・
  <a href="CHANGELOG.es.md">Español</a> ・
  <a href="CHANGELOG.fr.md">Français</a> ・
  <b>Português (Brasil)</b> ・
  <a href="CHANGELOG.ru.md">Русский</a> ・
  <a href="CHANGELOG.it.md">Italiano</a>
</p>

## v2.1.0

### Novos recursos
- Adicionada a exibição “Calendário”, que mostra os arquivos por data (a exibição de mês mostra para cada dia uma miniatura representativa e o número de arquivos, e a de ano indica o número de arquivos pela intensidade da cor; é possível escolher entre a data da foto, de criação, de modificação ou de adição)
- Adicionada ao GitHub Releases uma versão com instalador, que é instalada ao executar o `Setup.exe` (o zip da versão Portable continua disponível)
- No Visualizador web, agora é possível ler arquivos compactados e PDFs página por página (eles abrem na última página lida, e o sentido de leitura pode ser escolhido)
- No Visualizador web, agora é possível navegar por pastas, marcas e álbuns e filtrar por classificação ou com os filtros salvos no aplicativo
- No Visualizador web, agora é possível ver as fotos em uma apresentação de slides e consultar informações como data da foto, marcas e classificação
- No Visualizador web, agora é possível continuar os vídeos de onde você parou no aplicativo, alterar a velocidade de reprodução e saltar 10 segundos
- Agora é possível ver os dispositivos que usaram o Visualizador web recentemente e desconectá-los um a um (disponível quando “Exigir um PIN” está ativado)

### Melhorias
- No Visualizador web, as fotos agora acompanham o dedo ao deslizar e podem ser ampliadas com o gesto de pinça ou com um toque duplo; passar para a foto anterior ou seguinte também ficou mais rápido
- O Visualizador web agora mantém a pesquisa e os filtros ao recarregar a página e, ao fechar um arquivo, a lista vai até o último que foi visto
- O Visualizador web agora continua conectado mesmo após reiniciar o aplicativo (depois de 30 dias sem uso, é preciso entrar novamente)
- O PC não é mais suspenso automaticamente durante o uso do Visualizador web (pode ser desativado em “Manter o PC ativo durante a visualização”)
- As alterações em guias, condições de pesquisa e configurações agora são salvas automaticamente durante o uso, o que reduz as perdas se o aplicativo for encerrado de forma inesperada
- Em novas instalações, as extensões incluídas agora contêm WebP, PSD e os formatos RAW das principais câmeras (se você estiver atualizando de uma versão anterior, adicione-os às extensões incluídas nas configurações)
- Ao abrir o Gerenciador de pastas, as configurações da primeira pasta agora são exibidas imediatamente

### Correções de erros
- Corrigidos problemas com arquivos TIFF e RAW de câmera em que informações como data da foto e câmera não podiam ser lidas e em que as dimensões ou a miniatura ficavam incorretas ou ocorria um erro de leitura (use “Analisar novamente” para corrigir os arquivos já adicionados e regenere as miniaturas separadamente)
- Corrigido um problema do Visualizador web em que não era possível avançar a partir do último arquivo enquanto o restante da lista era carregado
- Corrigido um problema do Visualizador web em que o carregamento era repetido sem pausa quando a lista não podia ser carregada

## v2.0.0

### Novos recursos
- Adicionados nove idiomas de exibição: chinês simplificado, chinês tradicional, coreano, alemão, espanhol, francês, português (Brasil), russo e italiano (11 idiomas no total, com o japonês e o inglês)
- Adicionado o “Visualizador web”, que permite ver a biblioteca no navegador de um celular ou tablet na mesma rede local (com conexão por código QR, pesquisa, ordenação e conversão dos vídeos que o navegador não consegue reproduzir; também é possível configurar PIN e HTTPS)
- Adicionada a opção “Comparar lado a lado”, que permite comparar de 2 a 4 imagens com zoom e movimento sincronizados
- Agora é possível combinar condições de pesquisa com OR e excluir os itens correspondentes
- Adicionados os álbuns inteligentes, que salvam as condições de pesquisa e mostram os resultados mais recentes sempre que são abertos
- Agora é possível colocar marcas abaixo de uma marca pai (ao pesquisar pela marca pai, os arquivos com as marcas filhas também são encontrados)
- Adicionada uma lista “Marca” no painel esquerdo, para pesquisar na hora pela marca selecionada
- Agora é possível pesquisar por informações como data da foto, câmera e lente, e ordenar e agrupar por data da foto e duração
- Agora é possível voltar e avançar no histórico de pesquisa com os botões voltar e avançar do mouse ou com `Alt+←` / `Alt+→`
- Agora é possível classificar com as teclas numéricas (`1`–`5` para classificar, `0` para deixar sem classificação)
- Agora é possível renomear arquivos (`F2`), movê-los dentro das pastas adicionadas e movê-los para a Lixeira pelo próprio aplicativo
- Agora é possível arrastar e soltar arquivos para adicioná-los a álbuns, atribuir marcas a eles, adicioná-los pelo Explorador de Arquivos e passá-los para outros aplicativos
- Agora é possível copiar arquivos e imagens pelo menu de contexto
- Agora é possível arrastar uma guia para separá-la em uma nova janela ou levá-la para outra janela
- No visualizador de detalhes, agora é possível ampliar e mover imagens, usar a tela cheia (`F11`), ir para o arquivo anterior ou seguinte (`←` / `→`) e iniciar uma apresentação de slides (`F5`)
- No visualizador de detalhes, agora é possível virar uma a uma as páginas de PDFs e as imagens dentro de arquivos compactados
- Adicionados ao player de vídeo a velocidade de reprodução, os saltos de 10 segundos, a repetição do vídeo ou de um trecho e a troca de faixa de áudio e de legenda
- Agora é possível continuar vídeos de 5 minutos ou mais de onde você parou (pode ser desativado nas configurações)
- Ao passar o mouse sobre um vídeo na grade, agora é reproduzida uma prévia sem som (pode ser desativado nas configurações)
- Adicionada a opção “Reproduzir a partir da posição da miniatura” ao menu de contexto dos vídeos, que inicia a reprodução na cena usada na miniatura. Em PDFs e arquivos compactados, escolha “Mostrar a partir da página da miniatura”; programas externos que aceitam uma posição inicial podem ser abertos da mesma forma (não disponível para miniaturas criadas na v1.2.0 ou anterior; para usar, regenere a miniatura)
- Agora há suporte a arquivos compactados 7z e RAR (se você estiver atualizando de uma versão anterior, adicione-os às extensões incluídas nas configurações)
- No mapa, agora é possível listar os arquivos da área exibida e definir o local de arquivos sem informações de localização (o local é salvo somente na biblioteca, e os arquivos não são alterados)
- Adicionadas as “Estatísticas”, que mostram a quantidade e o tamanho por tipo, os anos das fotos, as marcas mais usadas e outras informações
- Adicionada a “Manutenção”, onde é possível fazer backup do banco de dados e restaurá-lo
- Adicionado o “Console de log”, onde é possível consultar e copiar os detalhes dos erros

### Melhorias
- A licença mudou da MIT License para a GNU General Public License v3.0 (as versões até a v1.2.0 continuam sob a MIT License)
- Novo formato de armazenamento da biblioteca (na primeira vez que o aplicativo é iniciado, um backup é criado e a biblioteca é atualizada automaticamente; depois de atualizada, ela não pode ser aberta na v1.2.0 ou anterior)
- Agora é possível ocultar o painel esquerdo e o de detalhes (`Ctrl+B` / `Ctrl+Shift+B`), e a ordenação, o agrupamento e os filtros continuam disponíveis em janelas estreitas
- A posição e o tamanho das janelas agora são lembrados e restaurados na próxima vez que elas são abertas
- Ao selecionar vários arquivos, o painel de detalhes agora mostra totais, intervalos e a quantidade de arquivos por valor
- No detector de arquivos duplicados, agora é possível comparar miniaturas e informações lado a lado para escolher quais arquivos manter
- As condições na caixa de pesquisa ficaram mais fáceis de distinguir, e os tamanhos de arquivo podem ser digitados com unidade, como “400MB”
- Os arquivos dentro de grupos de pastas não aparecem mais um a um nos resultados da pesquisa (você pode alternar com “Mostrar o conteúdo dos grupos de pastas”)
- A regeneração de miniaturas em massa agora continua mesmo com a janela fechada e pode usar a mesma cena ou página da miniatura atual (miniaturas criadas na v1.2.0 ou anterior são recriadas da mesma forma que na adição do arquivo, mesmo que você tenha escolhido a cena ou a imagem)
- Arquivos que não podem ser lidos agora também são adicionados e identificados com um erro de leitura
- Agora é possível definir, para cada pasta, se ela é verificada automaticamente ao iniciar
- O carregamento das listas, a adição de arquivos, a alteração da classificação em massa e a exibição no visualizador de detalhes ficaram mais rápidos, com menor uso de memória
- O progresso das tarefas em segundo plano ficou mais fácil de ver, e elas agora são interrompidas com segurança ao sair do aplicativo
- Melhorias no uso somente com o teclado e na leitura por leitores de tela, com explicações adicionadas aos itens difíceis de entender
- As datas, os números, os tamanhos de arquivo e as notas de versão da notificação de atualização agora seguem o idioma de exibição

### Correções de erros
- Corrigido um problema da versão Portable em que a atualização do aplicativo apagava os dados da biblioteca quando o local era indicado por um caminho relativo, como `--base data`. Não é possível evitar isso ao atualizar da v1.2.0; por isso, antes de atualizar, saia do aplicativo e mova o local que está dentro da pasta `current` (`current\data` no caso de `--base data`) para o mesmo lugar do `Update.exe`
- Corrigidos problemas da versão Portable em que uma atualização podia ser informada como concluída mesmo tendo falhado e em que iniciar o aplicativo de novo com uma atualização pendente forçava o encerramento do aplicativo em execução
- Corrigido um problema em que, com filtros adicionados, as guias abertas depois de fechar outra guia ficavam vazias
- Corrigido um problema em que as configurações podiam voltar ao estado inicial se o arquivo delas não pudesse ser lido ao iniciar
- Corrigido um problema em que um arquivo com conteúdo diferente podia ser confundido com um arquivo movido, fazendo com que as marcas e a classificação fossem para o arquivo errado
- Corrigidos problemas em que o aplicativo travava ao remover uma condição de pesquisa com `Backspace` e em que um número digitado virava 0 ao pressionar `Enter`
- Corrigido um problema em que os arquivos sem classificação não eram encontrados ao indicar a classificação 0 na pesquisa ou em um filtro
- Corrigido um problema em que os arquivos das subpastas não eram encontrados ao pesquisar em uma pasta escolhida nas sugestões ou localizada diretamente na raiz de uma unidade
- Corrigido um problema em que vídeos e fotos feitos na vertical podiam ser adicionados como horizontais (use “Analisar novamente” para corrigir os arquivos já adicionados)
- Corrigidos problemas em que criar uma marca com nome diferente apenas em maiúsculas e minúsculas causava um erro, a marcação falhava ao coincidir com uma alteração em outra guia e o número de usos das marcas ficava desatualizado
- Corrigido um problema em que os programas externos configurados para grupos de pastas eram perdidos ao reiniciar o aplicativo
- Corrigido um problema em que podia não aparecer nenhuma mensagem quando uma operação feita na lista falhava
- Corrigidos problemas em que as janelas abriam pequenas demais em telas com escala alta, as estrelas da classificação apareciam cortadas na exibição em lista e o seletor do painel esquerdo aparecia sempre em inglês
- Reduzido um problema em que o uso de memória continuava aumentando ao pesquisar ou ao abrir e fechar repetidamente janelas como a de configurações

## v1.2.0

### Novos recursos
- Adicionado o agrupamento, que mostra as mídias em grupos (com um painel recolhível com a lista de grupos em forma de sumário, um botão para ir a um grupo e divisões mais detalhadas por resolução e tamanho do arquivo)
- Adicionada a atualização pelo próprio aplicativo (para a versão Portable e a da Microsoft Store, com verificação periódica, opção de ignorar uma versão e notificação do resultado)
- Adicionados atalhos de teclado para as ações mais comuns (`Enter` para abrir, `Delete` para remover do banco de dados, `Ctrl+F` para ir à caixa de pesquisa, `Ctrl+T` para abrir uma nova guia, `Ctrl+W` para fechar uma guia)
- Agora é possível escolher a cor de destaque do aplicativo nas configurações
- Agora é possível gerar miniaturas no tamanho original (alta resolução) e gerar em massa miniaturas de vários tipos de mídia
- Agora é possível reordenar as opções de filtro, ordenação e agrupamento
- Adicionada uma opção para ocultar o botão Fechar das guias
- O volume e o estado sem som agora são mantidos na reprodução de vídeos
- As pastas e os álbuns expandidos na árvore agora são salvos e restaurados em cada guia

### Melhorias
- Redesenho de todo o aplicativo (guias integradas à barra de título, menu reunido em um único botão, ordenação, agrupamento e filtros na mesma barra de ferramentas da caixa de pesquisa, além de melhorias visuais e de uso no painel de detalhes, na exibição em lista, nos cartões da grade, na barra de status, na árvore de pastas, nas marcas e nas configurações)
- As alterações nas configurações, no painel de detalhes e nos gerenciadores de filtros, ordenação e agrupamento agora são aplicadas na hora e salvas automaticamente
- Adicionado um aviso para quando a pesquisa não tem resultados e padronizada a exibição de arquivos não encontrados em todos os modos de exibição
- Melhorias no uso com o teclado, na acessibilidade com leitores de tela e na visibilidade em temas de alto contraste
- Quando o aplicativo está em japonês, os itens que levam às configurações de idioma agora também mostram o nome em inglês, para facilitar encontrá-las
- Melhorias na velocidade de inicialização e encerramento, no uso de memória ao adicionar imagens, no agrupamento de marcadores do mapa e na atualização da árvore de pastas durante a verificação
- As tarefas em segundo plano agora têm prioridades: a adição de arquivos, a atualização de metadados e a aplicação de alterações nos arquivos são processadas primeiro, mesmo durante a verificação de pastas ou de arquivos duplicados
- Mais estabilidade e proteção dos dados (backup automático do banco de dados antes das atualizações, salvamento mais seguro dos arquivos de configuração e de estado com isolamento automático em caso de dano, exclusão automática de miniaturas que não são mais usadas e avisos quando uma operação falha)
- Ao enviar comentários, os logs não são mais anexados por padrão, e os nomes de usuário nos caminhos dos logs são ocultados
- Definido um tamanho mínimo para a janela

### Correções de erros
- Corrigido um problema em que, após mudar o idioma, reiniciar uma única vez não atualizava todos os textos
- Corrigido um problema em que a árvore de pastas se recolhia quando a lista de arquivos era atualizada
- Corrigidos problemas na leitura de metadados de vídeos e imagens, na proporção das miniaturas de PDF, no tratamento de PDFs que não podem ser lidos e na adição de arquivos, que parava quando o processamento de vídeo não respondia
- Corrigidos problemas em que as marcas criadas no painel de detalhes não eram aplicadas aos arquivos selecionados, as marcas exibidas ficavam desatualizadas ou eram adicionadas em duplicidade ao pressionar Enter
- Corrigidos problemas na ordem dos grupos, em itens que continuavam no grupo antigo após a edição e em itens duplicados ou ausentes ao carregar mais
- Corrigidos problemas na precisão da detecção de arquivos duplicados, nas condições de pesquisa que não eram atualizadas após renomear ou excluir um álbum e em condições de ordenação ou nomes de marcas duplicados
- Corrigidos problemas no monitoramento de pastas, que não era retomado após a desconexão de uma unidade ou um erro, no indicador de verificação de pastas aninhadas e na verificação, que era interrompida quando alguma pasta falhava
- Corrigidos os marcadores que não apareciam em áreas do mapa que cruzam a linha internacional de data, os fechamentos inesperados ao abrir arquivos inacessíveis ou ao fechar as configurações durante a digitação, as janelas vazias e vários outros problemas de estabilidade e tradução

## Versões anteriores

Para a v1.1.1 e versões anteriores, consulte as notas de versão em [inglês](../../CHANGELOG.md) ou em [japonês](CHANGELOG.ja.md).
