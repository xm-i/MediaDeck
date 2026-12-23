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
