# Historial de cambios

<p align="center">
  <a href="../../CHANGELOG.md">English</a> ・
  <a href="CHANGELOG.ja.md">日本語</a> ・
  <a href="CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="CHANGELOG.ko.md">한국어</a> ・
  <a href="CHANGELOG.de.md">Deutsch</a> ・
  <b>Español</b> ・
  <a href="CHANGELOG.fr.md">Français</a> ・
  <a href="CHANGELOG.pt-BR.md">Português (Brasil)</a> ・
  <a href="CHANGELOG.ru.md">Русский</a> ・
  <a href="CHANGELOG.it.md">Italiano</a>
</p>

## v2.1.0

### Nuevas funciones
- Se ha añadido la vista «Calendario», que muestra los archivos por fecha (la vista de mes muestra para cada día una miniatura representativa y el número de archivos, y la vista de año indica el número de archivos con la intensidad del color; se puede elegir entre la fecha de captura, de creación, de modificación o de registro)
- Se ha añadido a GitHub Releases una versión con instalador, que se instala ejecutando `Setup.exe` (el zip de la versión Portable sigue disponible)
- En el Visor web ahora se pueden leer los archivos comprimidos y los PDF página a página (se abren por la última página leída y se puede elegir el sentido de lectura)
- En el Visor web ahora se puede explorar por carpetas, etiquetas y álbumes, y filtrar por clasificación o con los filtros guardados en la aplicación
- En el Visor web ahora se pueden ver las fotos como presentación y consultar datos como la fecha de captura, las etiquetas y la clasificación
- En el Visor web ahora se pueden reanudar los vídeos donde se dejaron en la aplicación, cambiar la velocidad de reproducción y saltar 10 segundos
- Ahora se pueden consultar los dispositivos que han usado recientemente el Visor web y desconectarlos uno a uno (solo se pueden desconectar si «Requerir un PIN» está activado)

### Mejoras
- En el Visor web, las fotos ahora siguen el movimiento del dedo al deslizar y se amplían con un pellizco o un doble toque; también es más rápido pasar a la foto anterior o siguiente
- El Visor web ahora conserva la búsqueda y los filtros al volver a cargar la página, y al cerrar un archivo la lista se desplaza hasta el último que se ha visto
- El Visor web ahora mantiene la sesión iniciada aunque se reinicie la aplicación (tras 30 días sin usarlo hay que iniciar sesión de nuevo)
- El PC ya no se suspende automáticamente mientras se usa el Visor web (se puede desactivar con «Mantener el PC activo durante la visualización»)
- Los cambios en las pestañas, las condiciones de búsqueda y la configuración ahora se guardan automáticamente mientras la aplicación está abierta, por lo que es más difícil perderlos si se cierra de forma inesperada
- En las instalaciones nuevas, las extensiones incluidas ahora contienen WebP, PSD y los formatos RAW de las principales cámaras (si actualiza desde una versión anterior, añádalos a las extensiones incluidas en la configuración)
- Al abrir el Administrador de carpetas, ahora se muestra enseguida la configuración de la primera carpeta

### Correcciones de errores
- Se han corregido problemas con los archivos TIFF y RAW de cámara por los que no se podían leer datos como la fecha de captura o la cámara, y por los que las dimensiones o la miniatura eran incorrectas o se producía un error de lectura (los archivos ya registrados se corrigen con «Volver a analizar»; regenere las miniaturas por separado)
- Se ha corregido un problema del Visor web por el que no se podía avanzar desde el último archivo mientras se cargaba el resto de la lista
- Se ha corregido un problema del Visor web por el que, si no se podía cargar la lista, se volvía a intentar una y otra vez sin pausa

## v2.0.0

### Nuevas funciones
- Se han añadido nueve idiomas de visualización: chino simplificado, chino tradicional, coreano, alemán, español, francés, portugués (Brasil), ruso e italiano (11 idiomas en total, con el japonés y el inglés)
- Se ha añadido el «Visor web», que permite ver la biblioteca en el navegador de un teléfono o una tableta de la misma red local (con conexión mediante código QR, búsqueda, ordenación y conversión de los vídeos que el navegador no puede reproducir; también se pueden configurar un PIN y HTTPS)
- Se ha añadido «Comparar en paralelo», que permite comparar de 2 a 4 imágenes con el zoom y el desplazamiento sincronizados
- Ahora se pueden combinar condiciones de búsqueda con OR y excluir las coincidencias
- Se han añadido los álbumes inteligentes, que guardan las condiciones de búsqueda y muestran los resultados más recientes cada vez que se abren
- Ahora se pueden colocar etiquetas bajo una etiqueta principal (al buscar por la principal, también se encuentran los archivos con sus etiquetas secundarias)
- Se ha añadido una lista «Etiqueta» en el panel izquierdo para buscar al momento por la etiqueta seleccionada
- Ahora se puede buscar por datos como la fecha de captura, la cámara o el objetivo, y ordenar y agrupar por fecha de captura y duración
- Ahora se puede retroceder y avanzar por el historial de búsqueda con los botones de atrás y adelante del ratón o con `Alt+←` / `Alt+→`
- Ahora se puede clasificar con las teclas numéricas (`1`–`5` para clasificar, `0` para dejar sin clasificar)
- Ahora se puede cambiar el nombre de los archivos (`F2`), moverlos dentro de las carpetas registradas y moverlos a la papelera de reciclaje desde la propia aplicación
- Ahora se pueden arrastrar y soltar archivos para añadirlos a álbumes, etiquetarlos, registrarlos desde el Explorador y pasarlos a otras aplicaciones
- Ahora se pueden copiar archivos e imágenes desde el menú contextual
- Ahora se puede arrastrar una pestaña para separarla en una ventana nueva o llevarla a otra ventana
- En el visor de detalles ahora se pueden ampliar y desplazar las imágenes, usar la pantalla completa (`F11`), pasar al archivo anterior o siguiente (`←` / `→`) e iniciar una presentación (`F5`)
- En el visor de detalles ahora se pueden pasar una a una las páginas de los PDF y las imágenes de los archivos comprimidos
- Se han añadido al reproductor de vídeo la velocidad de reproducción, los saltos de 10 segundos, la reproducción en bucle, la repetición de un fragmento y el cambio de pista de audio y de subtítulos
- Ahora se pueden reanudar los vídeos de 5 minutos o más donde se dejaron (se puede desactivar en la configuración)
- Al pasar el ratón sobre un vídeo en la cuadrícula, ahora se reproduce una vista previa sin sonido (se puede desactivar en la configuración)
- Se ha añadido «Reproducir desde la posición de la miniatura» al menú contextual de los vídeos, que inicia la reproducción en la escena usada para la miniatura. Con los PDF y los archivos comprimidos se puede elegir «Mostrar desde la página de la miniatura», y los programas externos que admiten una posición inicial se pueden abrir del mismo modo (no está disponible para las miniaturas creadas con v1.2.0 o anterior; para usarlo, regenere la miniatura)
- Ahora se admiten los archivos comprimidos 7z y RAR (si actualiza desde una versión anterior, añádalos a las extensiones incluidas en la configuración)
- En el mapa ahora se pueden ver en una lista los archivos del área mostrada y establecer la ubicación de los archivos que no la tienen (la ubicación se guarda solo en la biblioteca y los archivos no se modifican)
- Se han añadido las «Estadísticas», que muestran la cantidad y el tamaño por tipo, los años de captura, las etiquetas más usadas y otros datos
- Se ha añadido «Mantenimiento», donde se puede hacer una copia de seguridad de la base de datos y restaurarla
- Se ha añadido la «Consola de registro», donde se pueden consultar y copiar los detalles de los errores

### Mejoras
- La licencia ha cambiado de la MIT License a la GNU General Public License v3.0 (las versiones hasta la v1.2.0 siguen bajo la MIT License)
- Se ha renovado el formato en que se guarda la biblioteca (la primera vez que se inicia la aplicación, se crea una copia de seguridad y después se actualiza automáticamente; una biblioteca actualizada no se puede abrir con v1.2.0 o anterior)
- Ahora se pueden ocultar el panel izquierdo y el de detalles (`Ctrl+B` / `Ctrl+Mayús+B`), y la ordenación, la agrupación y los filtros siguen disponibles en ventanas estrechas
- Ahora se recuerdan la posición y el tamaño de las ventanas y se restauran la próxima vez que se abren
- Al seleccionar varios archivos, el panel de detalles ahora muestra totales, intervalos y la cantidad de archivos por valor
- En la búsqueda de archivos duplicados ahora se pueden comparar en paralelo las miniaturas y los datos para elegir qué archivos conservar
- Las condiciones del cuadro de búsqueda ahora se distinguen mejor y los tamaños de archivo se pueden escribir con unidades, por ejemplo «400MB»
- Los archivos de los grupos de carpetas ya no aparecen uno a uno en los resultados de búsqueda (se puede cambiar con «Mostrar el contenido de los grupos de carpetas»)
- La regeneración masiva de miniaturas ahora continúa aunque se cierre la ventana y puede usar la misma escena o página que la miniatura actual (las miniaturas creadas con v1.2.0 o anterior se vuelven a crear de la misma forma que al registrar el archivo, aunque usted hubiera elegido la escena o la imagen)
- Los archivos que no se pueden leer ahora también se registran y se marcan con un error de lectura
- Ahora se puede configurar en cada carpeta si se escanea automáticamente al iniciar
- Se han acelerado la carga de las listas, el registro de archivos, el cambio de clasificación de varios archivos y la visualización en el visor de detalles, y se ha reducido el uso de memoria
- Ahora se ve mejor el progreso de las tareas en segundo plano, que además se detienen de forma segura al salir de la aplicación
- Se han mejorado el uso solo con el teclado y la lectura con lectores de pantalla, y se han añadido explicaciones a los elementos difíciles de entender
- Las fechas, los números, los tamaños de archivo y las notas de la versión del aviso de actualización ahora se adaptan al idioma de visualización

### Correcciones de errores
- Se ha corregido un problema de la versión Portable por el que, al actualizar la aplicación, se perdían los datos de la biblioteca si la ubicación se había indicado con una ruta relativa como `--base data`. No se puede evitar al actualizar desde v1.2.0, así que, antes de actualizar, salga de la aplicación y mueva la ubicación que está dentro de la carpeta `current` (`current\data` en el caso de `--base data`) al mismo lugar donde está `Update.exe`
- Se han corregido problemas de la versión Portable por los que se podía indicar que la actualización se había realizado aunque hubiera fallado, y por los que, al volver a iniciar la aplicación con una actualización pendiente, se cerraba a la fuerza la que estaba en ejecución
- Se ha corregido un problema por el que, si había filtros registrados, las pestañas abiertas después de cerrar otra aparecían vacías
- Se ha corregido un problema por el que la configuración podía volver a sus valores iniciales si no se podía leer su archivo al iniciar la aplicación
- Se ha corregido un problema por el que un archivo con otro contenido se podía confundir con un archivo movido, de modo que las etiquetas y la clasificación pasaban al archivo equivocado
- Se han corregido problemas por los que la aplicación se bloqueaba al quitar una condición de búsqueda con `Retroceso` y un número escrito pasaba a ser 0 al pulsar `Enter`
- Se ha corregido un problema por el que no se encontraban los archivos sin clasificar al indicar una clasificación de 0 en la búsqueda o en un filtro
- Se ha corregido un problema por el que no se encontraban los archivos de las subcarpetas al buscar en una carpeta elegida entre las sugerencias o situada directamente en la raíz de una unidad
- Se ha corregido un problema por el que los vídeos y las fotos en vertical se podían registrar como horizontales (los archivos ya registrados se corrigen con «Volver a analizar»)
- Se han corregido problemas por los que se producía un error al crear una etiqueta que solo se diferenciaba de otra en las mayúsculas y minúsculas, el etiquetado fallaba si coincidía con un cambio en otra pestaña y el número de usos de las etiquetas no se actualizaba
- Se ha corregido un problema por el que los programas externos configurados para los grupos de carpetas se perdían al reiniciar la aplicación
- Se ha corregido un problema por el que podía no mostrarse nada cuando fallaba una operación de la lista
- Se han corregido problemas por los que las ventanas se abrían demasiado pequeñas en pantallas con un escalado alto, las estrellas de la clasificación aparecían cortadas en la vista de lista y el selector del panel izquierdo se mostraba siempre en inglés
- Se ha mitigado un problema por el que el uso de memoria seguía aumentando al buscar o al abrir y cerrar repetidamente ventanas como la de configuración

## v1.2.0

### Nuevas funciones
- Se ha añadido la agrupación, que muestra los elementos multimedia por grupos (con un panel de índice de grupos que se puede contraer, un botón para ir a un grupo y divisiones más precisas por resolución y tamaño de archivo)
- Se han añadido las actualizaciones desde la propia aplicación (para la versión Portable y la de Microsoft Store, con comprobación periódica, opción de omitir una versión y notificación del resultado)
- Se han añadido métodos abreviados de teclado para las acciones habituales (`Enter` para abrir, `Supr` para quitar de la base de datos, `Ctrl+F` para ir al cuadro de búsqueda, `Ctrl+T` para abrir una pestaña nueva y `Ctrl+W` para cerrar una pestaña)
- Ahora se puede elegir el color de énfasis de la aplicación en la configuración
- Ahora se pueden generar miniaturas en tamaño original (alta resolución) y de varios tipos multimedia a la vez
- Ahora se puede cambiar el orden de las opciones de filtro, ordenación y agrupación
- Se ha añadido una opción para ocultar el botón Cerrar de las pestañas
- Ahora se conservan el volumen y el estado de silencio al reproducir vídeos
- Ahora se guarda y se restaura en cada pestaña qué carpetas y álbumes están expandidos en el árbol

### Mejoras
- Se ha rediseñado toda la aplicación (pestañas integradas en la barra de título, menú reunido en un solo botón, ordenación, agrupación y filtros en la misma barra de herramientas que el cuadro de búsqueda, y mejoras de aspecto y uso en el panel de detalles, la vista de lista, las tarjetas de la cuadrícula, la barra de estado, el árbol de carpetas, las etiquetas y la configuración)
- Los cambios en la configuración, el panel de detalles y los administradores de filtros, ordenación y agrupación ahora se aplican al momento y se guardan automáticamente
- Se ha añadido un aviso cuando la búsqueda no da resultados y se ha unificado la forma de mostrar los archivos no encontrados en todas las vistas
- Se han mejorado el uso con el teclado, la accesibilidad con lectores de pantalla y la visibilidad en los temas de contraste alto
- Cuando la aplicación se muestra en japonés, los elementos que llevan a la configuración de idioma ahora incluyen también el texto en inglés para que sea más fácil encontrarla
- Se han mejorado la velocidad de inicio y cierre, el uso de memoria al registrar imágenes, la agrupación de marcadores en el mapa y la actualización del árbol de carpetas durante el escaneo
- Las tareas en segundo plano ahora tienen prioridades: el registro de archivos, la actualización de metadatos y la aplicación de cambios en los archivos se procesan antes, incluso durante el escaneo de carpetas o la comprobación de duplicados
- Se han reforzado la estabilidad y la protección de los datos (copia de seguridad automática de la base de datos antes de actualizar, guardado más seguro de los archivos de configuración y de estado con aislamiento automático si se dañan, eliminación automática de las miniaturas que ya no se usan y avisos cuando falla una operación)
- Al enviar comentarios, los registros ya no se adjuntan de forma predeterminada y se ocultan los nombres de usuario que aparecen en sus rutas
- Se ha establecido un tamaño mínimo para la ventana

### Correcciones de errores
- Se ha corregido un problema por el que, al cambiar el idioma, un solo reinicio no bastaba para actualizar todos los textos
- Se ha corregido un problema por el que el árbol de carpetas se contraía al actualizarse la lista de archivos
- Se han corregido problemas con la lectura de metadatos de vídeos e imágenes, la proporción de las miniaturas de PDF, los PDF que no se pueden leer y el registro que se detenía cuando el procesamiento de vídeo no respondía
- Se han corregido problemas por los que las etiquetas creadas en el panel de detalles no se aplicaban a los archivos seleccionados, las etiquetas mostradas no se actualizaban o se añadían dos veces al pulsar Enter
- Se han corregido problemas con el orden de los grupos, los elementos que seguían en su grupo anterior después de editarlos y los elementos duplicados u omitidos al cargar más
- Se han corregido problemas con la precisión de la detección de archivos duplicados, las condiciones de búsqueda que no se actualizaban al cambiar el nombre de un álbum o eliminarlo, y las condiciones de ordenación o los nombres de etiqueta duplicados
- Se han corregido problemas con la supervisión de carpetas que no se reanudaba tras desconectar una unidad o producirse un error, el indicador de escaneo de las carpetas anidadas y el escaneo que se interrumpía cuando fallaba alguna carpeta
- Se han corregido los marcadores que no aparecían en áreas del mapa que cruzan la línea internacional de cambio de fecha, los cierres inesperados al abrir archivos inaccesibles o al cerrar la configuración mientras se escribía, las ventanas vacías y muchos otros problemas de estabilidad y traducción

## Versiones anteriores

Para v1.1.1 y versiones anteriores, consulte el historial de cambios en [inglés](../../CHANGELOG.md) o en [japonés](CHANGELOG.ja.md).
