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
