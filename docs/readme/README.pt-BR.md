<p align="center">
  <img src="../../MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="../../README.md">English</a> ・
  <a href="README.ja.md">日本語</a> ・
  <a href="README.zh-Hans.md">简体中文</a> ・
  <a href="README.zh-Hant.md">繁體中文</a> ・
  <a href="README.ko.md">한국어</a> ・
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <b>Português (Brasil)</b> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Site</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: explorando uma biblioteca de fotos, refinando com uma pesquisa por marca e abrindo uma foto" />
</p>

---

O MediaDeck é um gerenciador de mídia gratuito e de código aberto para Windows. Indique as pastas onde suas fotos, vídeos, PDFs e arquivos ZIP já estão, e ele cria no seu PC uma biblioteca rápida e fácil de pesquisar. Use marcas do seu jeito, filtre por resolução, classificação ou data, veja em um mapa onde suas fotos foram tiradas e mantenha a biblioteca organizada quando os arquivos mudarem, mesmo com dezenas de milhares de itens.

## Por que o MediaDeck?

- **Seus arquivos ficam onde estão.** O MediaDeck apenas lê as pastas que você adiciona. Nada é importado, copiado ou enviado, e a biblioteca (banco de dados e miniaturas) fica no seu PC.
- **Rápido, mesmo com bibliotecas enormes.** Os resultados aparecem durante o carregamento, então a rolagem e a pesquisa não travam, seja com 500 ou 50.000 arquivos.
- **Pesquise do jeito que você pensa.** Digite uma marca, uma pasta, um álbum ou um local, ou compare propriedades como `prop.Width >= 3840` ou `prop.Rate > 3`, e combine tudo livremente.
- **Marcas que entendem variações de escrita.** Dê a uma marca uma pronúncia e aliases (por exemplo, “Monte Fuji”, “Fujisan”, “富士山”) e encontre-a com qualquer um deles.
- **Tudo em um só lugar.** Fotos (incluindo RAW e HEIF), vídeos, PDFs e arquivos ZIP ficam lado a lado na mesma biblioteca.
- **Gratuito e de código aberto** sob a GNU General Public License v3.0, com interface em 11 idiomas.

## Recursos

### Uma pesquisa que acompanha você

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Barra de pesquisa com uma marca e a caixa de diálogo para criar uma condição prop. (Rate ≥ 3)" />

- As condições de pesquisa viram itens que você pode combinar: marcas, pastas, álbuns, locais e palavras-chave.
- As condições de uma linha são combinadas com AND; as linhas adicionadas com “+ OR” são combinadas com OR. Clique com o botão direito em uma condição (ou digite uma palavra começando com `-`) para excluir as correspondências.
- Comece com `prop.` para comparar resolução, tamanho do arquivo, classificação, datas, tipo de mídia e muito mais.
- Salve filtros e ordenações como predefinições e alterne entre eles com um clique.
- Salve a pesquisa atual como álbum inteligente: ele aparece na árvore de álbuns e mostra os resultados mais recentes sempre que você o abre.

### Marcas com pronúncia e aliases

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Pesquisa sugerindo a marca Mt. Fuji, ao lado do Gerenciador de marcas com a pronúncia e os aliases" />

- Organize as marcas em categorias e dê a cada uma a pronúncia e quantos aliases quiser.
- Coloque marcas abaixo de uma marca pai (por exemplo, Animal > Gato). Ao pesquisar ou filtrar pela marca pai, os arquivos com as marcas filhas também são encontrados.
- Adicione marcas a vários arquivos de uma vez no painel de detalhes, com sugestões enquanto você digita.
- Classifique arquivos, adicione anotações e pesquise por elas.
- Importe as classificações e palavras-chave que você deu às suas fotos no Lightroom, digiKam etc., lidas das imagens e dos arquivos `.xmp`. Você confere antes o que será adicionado, e os arquivos originais nunca são alterados.

### Veja onde suas fotos foram tiradas

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Exibição de mapa com as fotos agrupadas por local" />

- Os dados de localização são lidos automaticamente das suas fotos.
- Fotos próximas são agrupadas e se separam quando você amplia o mapa.
- Pesquise por endereço ou nome do local.
- Liste tudo o que está na área atual do mapa.
- Defina o local das fotos que não têm um clicando com o botão direito no mapa. Ele é salvo apenas na biblioteca; seus arquivos não são alterados.

### Agrupe a biblioteca e vá direto para um grupo

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Grade agrupada por pasta com uma lista de grupos recolhível ao lado" />

- Agrupe por data, pasta, resolução, tamanho do arquivo, classificação e muito mais.
- Uma lista de grupos recolhível permite ir para qualquer um deles em bibliotecas grandes.

### Trabalhe com guias, veja do seu jeito

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Várias guias na barra de título, com a exibição de lista e o painel de detalhes" />

- Exibições de grade, lista, detalhes, mapa e calendário, que você alterna quando quiser.
- Guias e várias janelas, como em um navegador. Cada guia lembra sua própria pesquisa, ordenação e layout.
- Visualizadores integrados para imagens, vídeos e PDFs, ou abra os arquivos no aplicativo de sua preferência.
- Selecione de 2 a 4 imagens e escolha “Comparar lado a lado” no menu de contexto para compará-las com zoom e movimento sincronizados. Sem sair da comparação, você pode classificá-las, adicionar marcas ou remover as candidatas uma a uma até restar a última.
- Comece direto na miniatura: reproduza um vídeo a partir do momento mostrado na miniatura ou abra um PDF ou um arquivo compactado na página usada para ela. Programas externos que aceitam uma posição inicial podem fazer o mesmo.
- Reproduza uma prévia sem som apenas passando o mouse sobre um vídeo na grade. Você pode desativar essa opção nas configurações.

### Navegue pelo celular ou tablet

- Inicie o “Visualizador web” pelo menu e leia o código QR. A biblioteca abre no navegador, sem instalar nenhum aplicativo no dispositivo.
- Pesquise com sugestões de marcas e pastas, mude a ordenação e veja fotos e vídeos.
- Formatos que os navegadores não conseguem exibir, como HEIC, RAW, MKV e WMV, são convertidos na hora.
- Somente dispositivos na mesma rede local podem se conectar. Você também pode exigir um PIN e ativar o HTTPS. Use apenas em uma rede confiável, como a da sua casa.

### Mantenha a biblioteca organizada

| Detector de arquivos duplicados | Confirmação de sincronização de arquivos |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Detector de arquivos duplicados listando arquivos idênticos" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Janela listando arquivos movidos ou excluídos fora do MediaDeck" /> |

- Encontre arquivos idênticos mesmo quando os nomes são diferentes.
- Arquivos movidos, renomeados ou excluídos no Explorador de Arquivos são detectados, e você escolhe quais alterações aplicar.
- Escolha qualquer quadro de um vídeo como miniatura ou gere as miniaturas novamente em lote.
- Em “Estatísticas”, veja a quantidade e o tamanho por tipo, as fotos por ano e as marcas mais usadas. Clique em um item, como os arquivos sem marcas, para pesquisá-lo.

### Em sintonia com o Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck nos temas claro e escuro com diferentes cores de destaque" />

- Design Fluent com temas claro e escuro e opção de cor de destaque.
- Disponível em inglês, japonês, chinês simplificado, chinês tradicional, coreano, alemão, espanhol, francês, português do Brasil, russo e italiano.
- Atualização pelo próprio aplicativo (versões da Microsoft Store e portátil).

## Arquivos compatíveis

| Tipo | Formatos |
| --- | --- |
| Imagens | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm e outros (WebP, PSD e RAW só entram nas extensões incluídas em novas instalações, portanto usuários existentes devem adicioná-las nas configurações) |
| Vídeos | MP4, MKV, AVI, MOV, WebM, WMV e outros formatos que o FFmpeg consegue ler |
| PDF | Visualização de páginas e miniaturas |
| Arquivos compactados | ZIP, 7z, RAR (uma imagem do arquivo é usada como miniatura; 7z e RAR só entram nas extensões incluídas em novas instalações, portanto usuários existentes devem adicioná-las nas configurações) |

## Primeiros passos

**Requisitos:** Windows 10 versão 1809 ou posterior, ou Windows 11.

1. **Instale** pela [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4) ou baixe o zip mais recente em [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) e extraia-o.
2. **Adicione suas pastas** no “Gerenciador de pastas”. O MediaDeck as verifica em segundo plano, e você já pode começar a navegar.
3. **Pesquise, marque e explore.** Digite na barra de pesquisa, adicione marcas no painel de detalhes ou mude para a exibição de mapa.

## Atalhos de teclado

| Tecla | Ação |
| --- | --- |
| `Enter` | Abrir o arquivo selecionado |
| `F2` | Renomear o arquivo selecionado (a classificação e as marcas são mantidas) |
| `Delete` | Remover os arquivos selecionados da biblioteca (os arquivos em si são mantidos) |
| `Ctrl+F` | Ir para a barra de pesquisa |
| `Ctrl+T` | Nova guia |
| `Ctrl+W` | Fechar a guia |
| `Ctrl+B` | Mostrar ou ocultar o painel esquerdo |
| `Ctrl+Shift+B` | Mostrar ou ocultar o painel de detalhes |
| `Enter` / `Ctrl+Enter` | Pesquisar só pelo valor selecionado no painel esquerdo etc. / adicioná-lo às condições de pesquisa (clique / Ctrl+clique também funcionam) |
| `Alt+←` / `Alt+→` | Voltar / avançar no histórico de pesquisa |
| `←` / `→` | Arquivo anterior / próximo no visualizador de detalhes |
| `Shift+←` / `Shift+→` | Voltar / avançar 5 segundos em um vídeo no visualizador de detalhes |
| `F11` | Visualização em tela inteira no visualizador de detalhes (`F11` ou `Esc` para sair) |
| `F5` | Apresentação de slides a partir do arquivo atual no visualizador de detalhes (`Space` para pausar, `Esc` para encerrar) |
| `PageUp` / `PageDown` | Virar as páginas de um PDF ou de um arquivo ZIP / 7z / RAR no visualizador de detalhes (a roda do mouse também funciona) |
| `←` / `→` | Alternar a imagem a classificar e marcar na exibição de comparação (`Esc` para fechar) |
| `Esc` | Voltar à lista a partir de um arquivo aberto no MediaDeck (as teclas do visualizador de detalhes também funcionam) |
| `1`–`5` / `0` | Classificar os arquivos selecionados / deixá-los sem classificação na grade, na lista, no visualizador de detalhes (inclusive em tela cheia e na apresentação de slides) e na exibição de comparação (o teclado numérico também funciona) |
| `F1` | Abrir a lista de atalhos de teclado |
| `Ctrl+,` | Abrir as configurações |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | Alternar para a 1ª a 8ª guia a partir da esquerda / para a última guia |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | Alternar a exibição (na ordem dos botões no canto inferior direito) |
| `Ctrl+R` | Pesquisar novamente com as condições atuais |
| `Ctrl++` / `Ctrl+-` | Miniaturas maiores / menores |
| `Shift+Delete` | Mover para a Lixeira |
| `Ctrl+C` / `Ctrl+Shift+C` | Copiar os arquivos / copiar os caminhos dos arquivos |
| `Ctrl+E` | Abrir pasta |
| `Ctrl+M` | Mover para outra pasta |
| `Ctrl+D` | Comparar lado a lado |
| `F` | Adicionar aos favoritos / remover dos favoritos |
| `Space` | Reproduzir / pausar o vídeo (durante uma apresentação de slides, pausar / retomar a apresentação) |
| `M` | Ativar / desativar o mudo do vídeo |
| `,` / `.` | Voltar / avançar um quadro em um vídeo |

## Configurações e opções de linha de comando

As configurações são criadas na primeira inicialização e podem ser alteradas no aplicativo: pastas e tipos de arquivo verificados, quantidade de itens por carregamento, programas externos por tipo de mídia (por exemplo, VLC), exibição e tamanho das miniaturas, cor de destaque e idioma de exibição. Os arquivos são abertos no MediaDeck, a menos que um programa externo seja o padrão para o tipo de mídia.

Para manter a biblioteca em uma pasta específica (as configurações, os arquivos de estado, as miniaturas e o banco de dados ficam dentro dela), inicie o MediaDeck com `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`, `--base=<path>` e `/base:<path>` são aceitos.

## Comentários

Encontrou um bug ou tem uma ideia? Envie comentários pelo aplicativo ou abra uma [issue](https://github.com/xm-i/MediaDeck/issues).

## Licença

O MediaDeck é distribuído sob a [GNU General Public License v3.0](../../LICENSE) (GPL-3.0-only). Você pode obter o código-fonte de cada versão neste repositório e nas [tags de versão](https://github.com/xm-i/MediaDeck/tags).

As versões até a v1.2.0 foram distribuídas sob a MIT License e continuam sob ela.

As bibliotecas usadas pelo MediaDeck e suas licenças estão listadas em [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

As fotos e os vídeos de exemplo das capturas de tela são do [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 ou domínio público). Os autores e as licenças estão em [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Desenvolvimento

As tecnologias, a estrutura do projeto e as instruções de compilação estão no [README em inglês](../../README.md#development). As regras para colaboradores e assistentes de IA estão em [AGENTS.md](../../AGENTS.md) (em japonês).
