# Registro de cambios

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); el proyecto sigue
[versionado semántico](https://semver.org/lang/es/).

## [v2.2.0] - 2026-12-23

### Cambiado
- La descarga deja de ser un único `MetadataManager.exe` para equipos de 64 bits. Ahora hay un instalador y
  un portable para cada tipo de equipo, con la versión y la arquitectura en el nombre del archivo.
- El título de la ventana y «Acerca de» muestran la versión con «v» delante: `MetadataManager v2.2.0`.
- Las propiedades de los ejecutables indican el editor, el copyright y una descripción del programa. Antes la
  descripción era solo el nombre, y la versión del producto llevaba detrás el identificador del commit.

### Añadido
- **Instalador**: `MetadataManager-v2.2.0-win-x64-setup.exe`, `MetadataManager-v2.2.0-win-x86-setup.exe` y
  `MetadataManager-v2.2.0-win-arm64-setup.exe`. No pide permisos de administrador, crea un acceso en el menú
  Inicio y, si quieres, un icono en el escritorio. Al instalar una versión posterior se actualiza la que ya
  tengas y se conservan las preferencias.
- **Portable para más equipos**: además de `MetadataManager-v2.2.0-win-x64-portable.exe`, hay versión para
  Windows de 32 bits (`MetadataManager-v2.2.0-win-x86-portable.exe`) y para ARM de 64 bits
  (`MetadataManager-v2.2.0-win-arm64-portable.exe`). Es un solo archivo que no necesita instalar nada.
- Al desinstalar se retira también «Limpiar metadatos» del menú del Explorador, si lo tenías activado. Las
  preferencias se quedan en `%APPDATA%\MetadataManager`.
- **Ayuda → Licencias** muestra la licencia del programa y las de los componentes que incluye.
- `SHA256SUMS`, con el hash de cada archivo para comprobar la descarga.

### Corregido
- Al deshacer una limpieza, el archivo podía quedarse con la fecha de creación normalizada (por defecto,
  01/01/2000) en lugar de recuperar la original.

## [2.1.0] - 2026-12-22

### Corregido
- **La vista previa ya no sale boca abajo.** Ocurría con las miniaturas que genera Windows (PDF, Office,
  vídeo, HEIC…): sus filas vienen en orden inverso al de los iconos, pero con la misma cabecera.
- Limpiar un GIF animado sin ExifTool lo reducía a un fotograma, y un TIFF de varias páginas, a la
  primera. El GIF conserva ahora la animación y el TIFF múltiple no se modifica.
- Limpiar un PNG animado eliminaba la animación.
- Los JPEG RGB o CMYK con el marcador de Adobe podían cambiar de color al limpiarlos.
- Los datos añadidos tras el final de un JPEG (vídeo de las fotos en movimiento, miniaturas con su
  propio EXIF) sobrevivían a la limpieza.
- La orientación de los PNG se perdía al limpiar.
- Si fallaba la sustitución de un archivo en una unidad de red, el original podía perderse.
- Limpiar un documento de Office fallaba con una fecha de normalización anterior a 1980.
- Las propiedades XMP no aparecían en la tabla, así que tampoco se podían editar.
- Los `.jfif` se marcaban como extensión incorrecta y los textos ANSI se previsualizaban sin acentos.
- Un corte durante el guardado podía dejar vacías las preferencias.
- Un ejecutable que no respondiera podía bloquear la búsqueda de ExifTool.
- Leer los metadatos de un archivo impedía que otros programas lo guardaran en ese momento.

### Añadido
- **Deshacer** la última limpieza, edición o cambio de nombre por lotes. No sobrescribe archivos
  modificados después. El historial dura mientras la aplicación está abierta.
- **Limpieza selectiva**: elige qué quitar (por ejemplo, solo la ubicación) y conserva el resto.
- **Edición de etiquetas** en varios archivos a la vez y **corrección de la fecha de captura**
  (requieren ExifTool).
- Columna de **riesgo** en la lista, calculada en segundo plano, y filtro por nivel.
- Entrada «Limpiar metadatos» en el menú contextual del Explorador, que se activa en Opciones.
- Comparación de los metadatos antes y después de limpiar.
- Análisis de privacidad de cada archivo, con nivel de riesgo.
- Lectura de las propiedades de PDF y Office sin ExifTool.
- Verificación del archivo tras limpiarlo, con aviso si quedan datos personales.
- Limpieza de WebP sin ExifTool y sin recomprimir.
- Vista previa: ampliar, girar y copiar la imagen.
- Renombrado por lotes con la fecha de captura, la cámara, el nombre original y un contador.
- Registro de errores inesperados en `%APPDATA%\MetadataManager\errores.log`.
- `F5` vuelve a leer el archivo y `Ctrl+A` selecciona toda la lista.

### Seguridad
- Los informes CSV neutralizan los valores que Excel ejecutaría como fórmulas.

### Rendimiento
- Seleccionar muchos archivos a la vez provoca una sola lectura en lugar de una por archivo.

### Compilación
- `compilar.cmd` compila, prueba y publica en un paso; tareas y depuración para VS Code.
- La publicación genera un único archivo, sin `.pdb` sueltos.
- `global.json` acepta también versiones del SDK posteriores a la 10.

## [2.0.0] - 2026-10-19

### Cambios importantes
- La aplicación requiere ahora **.NET 10** (versión de soporte largo). El soporte de .NET 8 termina
  el 10 de noviembre de 2026. El ejecutable autocontenido sigue sin necesitar nada instalado.

### Rendimiento
- ExifTool se mantiene abierto entre órdenes (`-stay_open`) con un pool de hasta 4 procesos. Diez
  ediciones seguidas pasan de ~4,6 s a ~60 ms. Si el modo persistente falla, o un valor contiene
  saltos de línea, se usa automáticamente un proceso por orden como antes.
- Las rutas de archivo con cualquier carácter Unicode se pasan a ExifTool en UTF-8.

### Añadido
- Nuevo icono: un documento con foto y una etiqueta de metadatos. Cada tamaño (16 a 256 px) se
  dibuja por separado y los pequeños usan una versión simplificada.
- Iconos de la barra de herramientas rediseñados y centrados sobre una rejilla común. Se dibujan al
  tamaño real en píxeles de la pantalla (y se redibujan al cambiar de monitor), así que ya no se ven
  borrosos con el escalado de Windows.
- Botón **Cancelar** en la barra de estado (y tecla `Esc`) para la limpieza y la exportación por lotes.
  Una copia limpia a medias se elimina al cancelar.

### Corregido
- Con la interfaz en inglés, los nombres de las propiedades, los tipos de archivo, los mensajes de
  error y los informes exportados seguían en español: la capa de servicios tiene ahora sus propios
  recursos (`CoreStrings`) en ambos idiomas.
- La fila de coordenadas y la del SHA-256 se identifican por una clave estable, no por su texto.
- El mensaje de error inesperado y el estado al cancelar una exportación usaban textos fijos o incorrectos.

### Seguridad
- Se fuerza `System.Security.Cryptography.Pkcs` 10.0.13, que corrige GHSA-2fmv-rv2c-59x7 y
  GHSA-846f-f764-76mx. La versión 8.0.1 vulnerable llegaba como dependencia de PDFsharp.

### Pruebas
- Las pruebas fijan el español como idioma, de modo que no dependen del idioma del equipo.
- Nuevas pruebas de traducción y de integración con ExifTool real (182 en total).

## [1.5.0] - 2026-10-19

### Rendimiento
- Las rutas añadidas se comprueban en segundo plano y la lista se rellena de una vez; añadir una
  carpeta con miles de archivos ya no congela la ventana.
- El tamaño de cada archivo se lee una vez: ordenar por tamaño no consulta el disco en cada comparación.
- La limpieza procesa varios archivos en paralelo (hasta 4) y ya no prepara las copias en el hilo
  de la interfaz.
- La exportación por lotes lee los metadatos en paralelo y escribe el informe directamente al disco.
- La tabla de propiedades se construye en bloque con estilos compartidos; se corrige una fuga de
  fuentes GDI que se producía en cada repintado. El filtro espera a que se deje de escribir.
- SHA-256 por bloques de 1 MB sin búfer intermedio; la orientación EXIF se reutiliza de los datos ya
  cargados en la limpieza y la vista previa.
- El recorrido recursivo de carpetas ya no entra en enlaces simbólicos ni uniones, que podían
  formar ciclos.

### Estructura
- Código reorganizado en `src/` y `tests/`, con una librería `MetadataManager.Core` sin
  dependencias de Windows Forms y la aplicación en `MetadataManager`.
- `MainForm` dividido en archivos parciales por área funcional.
- Configuración común en `Directory.Build.props`, versiones de paquetes centralizadas en
  `Directory.Packages.props`, `global.json` y `.editorconfig`.
- La integración continua compila y prueba la solución completa.

### Pruebas
- Nuevas pruebas para `FileScanner`, `FileEntry` y la lectura en paralelo (171 en total).
