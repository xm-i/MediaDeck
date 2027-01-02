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
  <b>Español</b> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Sitio web</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: explorar una biblioteca de fotos, acotarla con una búsqueda por etiqueta y abrir una foto" />
</p>

---

MediaDeck es un gestor multimedia gratuito y de código abierto para Windows. Indíquele las carpetas donde ya están sus fotos, vídeos, PDF y archivos ZIP, y creará en su PC una biblioteca rápida y fácil de buscar. Etiquete a su manera, filtre por resolución, clasificación o fecha, vea en un mapa dónde se tomaron sus fotos y mantenga la biblioteca en orden cuando los archivos cambien, incluso con decenas de miles de elementos.

## ¿Por qué MediaDeck?

- **Sus archivos se quedan donde están.** MediaDeck solo lee las carpetas que usted registra. No se importa, copia ni sube nada, y la biblioteca (base de datos y miniaturas) se guarda en su PC.
- **Rápido, incluso con bibliotecas enormes.** Los resultados aparecen mientras se cargan, así que el desplazamiento y la búsqueda no se bloquean, tanto con 500 archivos como con 50 000.
- **Busque tal como piensa.** Escriba una etiqueta, una carpeta, un álbum o un lugar, o compare propiedades como `prop.Width >= 3840` o `prop.Rate > 3`, y combínelos libremente.
- **Etiquetas que entienden las variantes.** Asigne a una etiqueta una pronunciación y varios alias (por ejemplo, «Monte Fuji», «Fujisan», «富士山») y podrá encontrarla con cualquiera de ellos.
- **Todo en un mismo lugar.** Fotos (incluidas RAW y HEIF), vídeos, PDF y archivos ZIP conviven en la misma biblioteca.
- **Gratuito y de código abierto** bajo la GNU General Public License v3.0, con la interfaz en 11 idiomas.

## Funciones

### Una búsqueda que le sigue el ritmo

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Barra de búsqueda con una etiqueta y el cuadro de diálogo para crear una condición prop. (Rate ≥ 3)" />

- Las condiciones de búsqueda se convierten en elementos combinables: etiquetas, carpetas, álbumes, lugares y palabras clave.
- Las condiciones de una fila se combinan con AND; las filas agregadas con «+ OR» se combinan con OR. Haga clic con el botón derecho en una condición (o escriba una palabra que empiece por `-`) para excluir las coincidencias.
- Empiece por `prop.` para comparar la resolución, el tamaño del archivo, la clasificación, las fechas, el tipo de medio y más.
- Guarde filtros y criterios de orden como preajustes y cambie entre ellos con un clic.
- Guarde la búsqueda actual como álbum inteligente: aparece en el árbol de álbumes y muestra los resultados más recientes cada vez que lo abre.

### Etiquetas con pronunciación y alias

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Búsqueda que sugiere la etiqueta Mt. Fuji, junto al Administrador de etiquetas con su pronunciación y sus alias" />

- Organice las etiquetas en categorías y asigne a cada una su pronunciación y todos los alias que quiera.
- Coloque etiquetas bajo una etiqueta principal (por ejemplo, Animal > Gato). Al buscar o filtrar por la principal, también se encuentran los archivos con sus etiquetas secundarias.
- Agregue etiquetas a muchos archivos a la vez desde el panel de detalles, con sugerencias mientras escribe.
- Clasifique los archivos, agregue notas y búsquelos por esos datos.
- Importe las clasificaciones y palabras clave que asignó a sus fotos en Lightroom, digiKam, etc., leídas de las imágenes y de los archivos `.xmp`. Primero revisa lo que se agregará, y los archivos originales nunca se modifican.

### Vea dónde se tomaron sus fotos

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Vista de mapa con las fotos agrupadas por ubicación" />

- Los datos de ubicación se leen automáticamente de las fotos.
- Las fotos cercanas se agrupan y se separan al acercar el mapa.
- Busque por dirección o nombre de lugar.
- Vea en una lista todo lo que hay en el área actual del mapa.
- Establezca la ubicación de las fotos que no la tienen haciendo clic con el botón derecho en el mapa. Solo se guarda en la biblioteca; sus archivos no se modifican.

### Agrupe la biblioteca y vaya directo a un grupo

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Cuadrícula agrupada por carpeta con una lista de grupos contraíble al lado" />

- Agrupe por fecha, carpeta, resolución, tamaño de archivo, clasificación y más.
- Una lista de grupos contraíble le permite ir a cualquiera de ellos en bibliotecas grandes.

### Trabaje con pestañas y elija la vista

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Varias pestañas en la barra de título, con la vista de lista y el panel de detalles" />

- Vistas de cuadrícula, lista, detalles, mapa y calendario, que puede cambiar en cualquier momento.
- Pestañas y varias ventanas, como en un navegador web. Cada pestaña recuerda su propia búsqueda, orden y diseño.
- Visores integrados para imágenes, vídeos y PDF, o abra los archivos en la aplicación que prefiera.
- Seleccione de 2 a 4 imágenes y elija «Comparar en paralelo» en el menú contextual para compararlas con el zoom y el desplazamiento sincronizados. Sin salir de la comparación, puede clasificarlas, etiquetarlas o ir quitando candidatas una a una hasta quedarse con la última.
- Empiece justo en la miniatura: reproduzca un vídeo desde el momento que muestra su miniatura o abra un PDF o un archivo comprimido en la página usada para ella. Los programas externos que admiten una posición inicial pueden hacer lo mismo.
- Basta con pasar el ratón sobre un vídeo de la cuadrícula para reproducir una vista previa sin sonido. Puede desactivar esta opción en la configuración.

### Explore desde el teléfono o la tableta

- Inicie el «Visor web» desde el menú y escanee el código QR. La biblioteca se abre en el navegador, sin instalar ninguna aplicación en el dispositivo.
- Busque con sugerencias de etiquetas y carpetas, cambie el orden y vea fotos y vídeos.
- Los formatos que los navegadores no pueden mostrar, como HEIC, RAW, MKV y WMV, se convierten al momento.
- Solo pueden conectarse los dispositivos de la misma red local. También puede exigir un PIN y activar HTTPS. Úselo solo en una red de confianza, como la de su casa.

### Mantenga la biblioteca en orden

| Buscar archivos duplicados | Confirmación de sincronización de archivos |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Ventana de búsqueda de duplicados con una lista de archivos idénticos" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Ventana con los archivos movidos o eliminados fuera de MediaDeck" /> |

- Encuentre archivos idénticos aunque tengan nombres distintos.
- Se detectan los archivos movidos, renombrados o eliminados en el Explorador de archivos, y usted elige qué cambios aplicar.
- Elija cualquier fotograma de un vídeo como miniatura o vuelva a generar miniaturas en bloque.
- En «Estadísticas» puede ver la cantidad y el tamaño por tipo, las fotos por año y las etiquetas más usadas. Haga clic en un elemento, como los archivos sin etiquetas, para buscarlo.

### Integrado en Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck con los temas claro y oscuro y distintos colores de énfasis" />

- Diseño Fluent con temas claro y oscuro y colores de énfasis a elegir.
- Disponible en inglés, japonés, chino simplificado, chino tradicional, coreano, alemán, español, francés, portugués de Brasil, ruso e italiano.
- Se actualiza desde la propia aplicación (versiones de Microsoft Store y portátil).

## Archivos compatibles

| Tipo | Formatos |
| --- | --- |
| Imágenes | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm y más (WebP, PSD y RAW solo figuran entre las extensiones incluidas en instalaciones nuevas, por lo que los usuarios existentes deben agregarlas en la configuración) |
| Vídeos | MP4, MKV, AVI, MOV, WebM, WMV y otros formatos que FFmpeg puede leer |
| PDF | Vista previa de páginas y miniaturas |
| Archivos comprimidos | ZIP, 7z, RAR (se usa una imagen del interior como miniatura; 7z y RAR solo figuran entre las extensiones incluidas en instalaciones nuevas, por lo que los usuarios existentes deben agregarlas en la configuración) |

## Primeros pasos

**Requisitos:** Windows 10 versión 1809 o posterior, o Windows 11.

1. **Instale** MediaDeck desde [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), o descargue el zip más reciente de [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) y extráigalo.
2. **Agregue sus carpetas** en el «Administrador de carpetas». MediaDeck las escanea en segundo plano y puede empezar a explorar de inmediato.
3. **Busque, etiquete y explore.** Escriba en la barra de búsqueda, agregue etiquetas desde el panel de detalles o cambie a la vista de mapa.

## Atajos de teclado

| Tecla | Acción |
| --- | --- |
| `Enter` | Abrir el archivo seleccionado |
| `F2` | Cambiar el nombre del archivo seleccionado (se conservan la clasificación y las etiquetas) |
| `Supr` | Quitar de la biblioteca los archivos seleccionados (los archivos en sí se conservan) |
| `Ctrl+F` | Ir a la barra de búsqueda |
| `Ctrl+T` | Nueva pestaña |
| `Ctrl+W` | Cerrar la pestaña |
| `Ctrl+B` | Mostrar u ocultar el panel izquierdo |
| `Ctrl+Mayús+B` | Mostrar u ocultar el panel de detalles |
| `Enter` / `Ctrl+Enter` | Buscar solo por el valor seleccionado en el panel izquierdo, etc. / agregarlo a las condiciones de búsqueda (también con clic / Ctrl+clic) |
| `Alt+←` / `Alt+→` | Atrás / adelante en el historial de búsqueda |
| `←` / `→` | Archivo anterior / siguiente en el visor de detalles |
| `Mayús+←` / `Mayús+→` | Retroceder / avanzar 5 segundos en un vídeo en el visor de detalles |
| `F11` | Vista previa a pantalla completa en el visor de detalles (`F11` o `Esc` para salir) |
| `F5` | Presentación desde el archivo actual en el visor de detalles (`Space` para pausar, `Esc` para finalizar) |
| `PageUp` / `PageDown` | Pasar las páginas de un PDF o de un archivo ZIP / 7z / RAR en el visor de detalles (también con la rueda del ratón) |
| `←` / `→` | Cambiar la imagen que se clasifica y etiqueta en la vista de comparación (`Esc` para cerrar) |
| `Esc` | Volver a la lista desde un archivo abierto en MediaDeck (también funcionan las teclas del visor de detalles) |
| `1`–`5` / `0` | Clasificar los archivos seleccionados / dejarlos sin clasificar en la cuadrícula, la lista, el visor de detalles (incluidas la pantalla completa y la presentación) y la vista de comparación (también con el teclado numérico) |
| `F1` | Abrir la lista de métodos abreviados de teclado |
| `Ctrl+,` | Abrir la configuración |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | Cambiar a la pestaña 1 a 8 desde la izquierda / a la última pestaña |
| `Ctrl+Mayús+1`–`Ctrl+Mayús+5` | Cambiar la vista (en el orden de los botones de la parte inferior derecha) |
| `Ctrl+R` | Volver a buscar con las condiciones actuales |
| `Ctrl++` / `Ctrl+-` | Miniaturas más grandes / más pequeñas |
| `Mayús+Supr` | Mover a la papelera de reciclaje |
| `Ctrl+C` / `Ctrl+Mayús+C` | Copiar los archivos / copiar las rutas de archivo |
| `Ctrl+E` | Abrir carpeta |
| `Ctrl+M` | Mover a otra carpeta |
| `Ctrl+D` | Comparar en paralelo |
| `F` | Agregar a favoritos / quitar de favoritos |
| `Space` | Reproducir / pausar el vídeo (durante una presentación, pausarla / reanudarla) |
| `M` | Silenciar el vídeo / activar el sonido |
| `,` / `.` | Retroceder / avanzar un fotograma en un vídeo |

## Configuración y opciones de línea de comandos

La configuración se crea en el primer inicio y se puede cambiar en la aplicación: carpetas y tipos de archivo que se escanean, cantidad de elementos por carga, programas externos por tipo de medio (por ejemplo, VLC), visualización y tamaño de las miniaturas, color de énfasis e idioma de la interfaz. Los archivos se abren en MediaDeck, salvo que haya un programa externo predeterminado para el tipo de medio.

Para guardar la biblioteca en una carpeta concreta (en ella se almacenan la configuración, los archivos de estado, las miniaturas y la base de datos), inicie MediaDeck con `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

Se admiten `--base <path>`, `--base=<path>` y `/base:<path>`.

## Comentarios

¿Ha encontrado un error o tiene una idea? Envíe comentarios desde la aplicación o abra una [incidencia](https://github.com/xm-i/MediaDeck/issues).

## Licencia

MediaDeck se publica bajo la [GNU General Public License v3.0](../../LICENSE) (GPL-3.0-only). Puede obtener el código fuente de cada versión en este repositorio y en sus [etiquetas de versión](https://github.com/xm-i/MediaDeck/tags).

Las versiones hasta la v1.2.0 se publicaron bajo la MIT License y siguen bajo ella.

Las bibliotecas que usa MediaDeck y sus licencias figuran en [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Las fotos y los vídeos de ejemplo de las capturas de pantalla proceden de [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 o dominio público). Los autores y las licencias figuran en [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Desarrollo

Las tecnologías, la estructura del proyecto y las instrucciones de compilación están en el [README en inglés](../../README.md#development). Las normas para colaboradores y asistentes de IA están en [AGENTS.md](../../AGENTS.md) (en japonés).
