# Documentación de MetadataManager

Detalle técnico y de configuración. Para instalarlo y empezar a usarlo, consulta el [README](README.md). [Read in English](DOCUMENTATION.en.md).

- [Arquitectura](#arquitectura)
- [Cómo funciona](#cómo-funciona)
- [Configuración](#configuración)
- [Línea de comandos](#línea-de-comandos)
- [Formatos de los informes](#formatos-de-los-informes)
- [Rendimiento](#rendimiento)
- [Compilar](#compilar)
- [Pruebas](#pruebas)
- [Publicar una versión](#publicar-una-versión)

La documentación describe el código de la rama `main`. Los cambios que aún no están en ninguna release figuran en la sección «Sin publicar» del [historial de cambios](CHANGELOG.md).

## Arquitectura

La solución tiene cuatro proyectos. La lógica vive en `MetadataManager.Core`, que no depende de Windows Forms: se prueba por separado y la comparten la aplicación y la línea de comandos.

```text
MetadataManager/
├── src/
│   ├── MetadataManager.Core/      Librería sin dependencias de Windows Forms
│   │   ├── Models/                MetadataEntry (propiedad) y FileEntry (elemento de la lista)
│   │   ├── Resources/             Textos de los servicios (español neutro e inglés)
│   │   └── Services/              Lectura, edición, limpieza, exportación y vista previa
│   ├── MetadataManager/           Aplicación de escritorio (WinForms)
│   │   ├── Forms/                 Ventana principal, dividida por áreas, y diálogos
│   │   ├── UI/                    Iconos, colores, columnas y menú del Explorador
│   │   ├── Resources/             Textos de la interfaz (español neutro e inglés)
│   │   └── Assets/                Icono de la aplicación
│   └── MetadataManager.Cli/       Línea de comandos
├── tests/MetadataManager.Tests/   Pruebas con xUnit
├── instalador/                    Instalador (Inno Setup), comprobación de los paquetes y winget
├── assets/                        Capturas de los README
├── docs/images/                   Icono para la documentación
├── .github/workflows/             Integración continua y publicación
├── Directory.Build.props          Configuración común y versión del producto
├── Directory.Packages.props       Versiones centralizadas de los paquetes NuGet
├── compilar.cmd, compilar.ps1     Compila, prueba y publica en un paso
├── empaquetar.ps1                 Genera los archivos de una release
├── global.json                    SDK de .NET requerido
└── THIRD-PARTY-NOTICES.txt        Licencias de los componentes incluidos
```

### Servicios de `MetadataManager.Core`

| Archivo | Contenido |
| --- | --- |
| `MetadataService.cs` | Lectura de metadatos (individual y en paralelo) y cálculo del SHA-256 |
| `DocumentMetadataReader.cs`, `MediaMetadataReader.cs` | Lectura de PDF y Office, y de etiquetas y pistas GPS de vídeo y audio |
| `PrivacyAnalyzer.cs` | Detección de datos personales y nivel de riesgo |
| `MetadataEditor.cs`, `QuickEditFields.cs`, `ExifWritableTags.cs` | Validación y escritura de propiedades, campos de edición rápida y etiquetas que se pueden escribir de vuelta |
| `BatchTagEditor.cs`, `BatchRenamer.cs` | Edición de etiquetas, corrección de fechas y renombrado por lotes |
| `MetadataCleaner.cs`, `CleanBatch.cs`, `CleanOptions.cs` | Estrategias de borrado, modos de salida y limpieza de varios archivos |
| `LosslessImageStripper.cs` | Borrado sin recomprimir en JPEG, PNG, GIF y WebP |
| `BmffCleaner.cs`, `BmffReader.cs` | Borrado sin recomprimir en MP4, MOV, HEIC y AVIF |
| `OpenXmlCleaner.cs`, `PdfCleaner.cs` | Limpieza de documentos de Office y PDF |
| `SelectiveJpegCleaner.cs`, `CleanProfile.cs` | Limpieza selectiva en JPEG y perfiles guardados |
| `MetadataComparer.cs` | Diferencias entre los metadatos de antes y de después |
| `UndoHistory.cs` | Historial para deshacer y copias temporales |
| `ExifTool.cs`, `ExifToolSession.cs` | Herramienta externa: procesos persistentes y modo clásico |
| `MetadataExporter.cs` | Exportación individual y por lotes a CSV, JSON y TXT |
| `FileScanner.cs`, `FileTypes.cs` | Recorrido de carpetas y tipos de archivo |
| `SafeFileWriter.cs`, `SharedFile.cs` | Sustitución atómica del contenido y lectura sin bloquear a otros programas |
| `PreviewService.cs`, `ShellThumbnail.cs` | Vista previa de imágenes, texto y miniaturas de Windows |
| `AppSettings.cs`, `Localization.cs`, `ErrorLog.cs` | Preferencias, idioma y registro de errores |
| `UpdateChecker.cs`, `UpdateInstaller.cs` | Consulta de la última versión publicada, descarga e instalación |

### Aplicación de escritorio

| Archivo | Contenido |
| --- | --- |
| `Forms/MainForm.*.cs` | Ventana principal: `Files`, `Metadata`, `Preview`, `Privacy`, `Editing`, `Batch`, `Renaming`, `Cleaning`, `Profiles`, `Updates` y `Export` |
| `Forms/SelectiveCleanForm.cs`, `CleanResultForm.cs` | Limpieza selectiva y resultado con la comparación |
| `Forms/BatchEditForm.cs`, `ShiftDatesForm.cs`, `RenameForm.cs` | Operaciones por lotes |
| `Forms/PreviewForm.cs`, `OptionsForm.cs`, `LicensesForm.cs` | Vista previa ampliada, opciones y licencias |
| `UI/ExplorerMenu.cs`, `UI/PathCollector.cs`, `Forms/QuickCleanForm.cs` | Limpieza desde el Explorador |
| `UI/Palette.cs`, `UI/Glyphs.cs` | Colores del tema claro y oscuro, e iconos |
| `UI/FlatRenderer.cs`, `UI/FlatList.cs`, `UI/FlatField.cs`, `UI/FlatCard.cs`, `UI/FlatPaint.cs` | Aspecto de barras y menús, listas, campos y tarjetas |
| `UI/FlatDialog.cs` | Lleva ese aspecto a los diálogos |
| `UI/ThemeSwitch.cs` | Cambio de tema con la ventana abierta |

### Dependencias

| Paquete | Versión | Uso |
| --- | --- | --- |
| MetadataExtractor | 2.9.0 | Lectura de metadatos incrustados |
| PDFsharp | 6.2.4 | Lectura y limpieza de PDF. No se sube de la 6.2.x: su licencia deja de ser MIT desde la 6.5.0 |
| System.Drawing.Common | 10.0.0 | Imágenes y vista previa |
| System.Security.Cryptography.Pkcs | 10.0.13 | Dependencia de PDFsharp, fijada por seguridad |

## Cómo funciona

### Análisis de privacidad

El riesgo de un archivo es el más alto de los datos que contiene. Si el formato no permite leer metadatos, no se indica ningún nivel.

| Riesgo | Datos |
| --- | --- |
| Alto | Ubicación: coordenadas, ciudad, país |
| Medio | Personas y organizaciones, números de serie, comentarios y descripciones |
| Bajo | Dispositivo, programa y fechas |

### Edición

- Las propiedades del sistema de archivos se cambian directamente. Cambiar la ruta mueve el archivo a otra carpeta.
- Las etiquetas incrustadas se escriben con ExifTool:
  - **EXIF:** autor, copyright, descripción, software, comentarios, marca y modelo de cámara, objetivo, números de serie, valoración, etiquetas XP de Windows, fechas e ISO.
  - **IPTC:** autor, titular, pie de foto, palabras clave, ciudad, país, crédito, fuente, instrucciones y otras.
  - **XMP:** cualquier propiedad simple. `dc:title` se escribe como `XMP-dc:Title`.
  - **Coordenadas:** en la fila «Resumen → Coordenadas», con el formato `latitud, longitud`.
- Un valor vacío elimina la etiqueta.
- Los valores que se muestran con un formato propio (`1/125 sec`, `f/2.8`, `Top, left side`) son de solo lectura: devolverlos tal cual fallaría.
- La categoría «Edición rápida» aparece siempre que hay ExifTool, aunque el archivo no tenga todavía esos campos.

### Renombrado por lotes

El patrón inicial es `{fecha}_{hora}_{nombre}`. El resultado se muestra antes de aplicarlo y nunca se sobrescribe otro archivo: si el nombre está ocupado se añade un número.

| Campo | También | Valor |
| --- | --- | --- |
| `{fecha}` | `{date}` | Fecha de captura o, si no la hay, de modificación (`2026-06-14`) |
| `{hora}` | `{time}` | Hora de esa misma fecha (`21-32-10`) |
| `{camara}` | `{camera}` | Cámara |
| `{nombre}` | `{name}` | Nombre actual, sin extensión |
| `{n}` | | Contador, con tres cifras como mínimo |

### Limpieza

1. Se prepara el archivo de destino según el modo: el original, el original con una copia `.bak`, o una copia `nombre_limpio.ext` (`nombre_clean.ext` en inglés). Si el nombre existe se añade un número.
2. Se borran los metadatos con el método que corresponda al formato.
3. Se normalizan o se restauran las fechas del archivo, según la opción elegida.
4. Se vuelve a leer el resultado. Si quedan datos personales de riesgo medio o alto, pasa a «parcial» y el mensaje dice cuáles.

| Formato | Método preferido |
| --- | --- |
| PDF y Office | El propio. ExifTool no escribe en Office, y en los PDF deja recuperables los datos borrados |
| MP4, M4V, MOV, M4A, 3GP, 3G2, HEIC, HEIF y AVIF | El propio, que también quita las fechas de cada pista y las pistas con GPS |
| Demás imágenes y formatos | ExifTool, si está disponible. Si falla, el propio |

- En los formatos de vídeo y HEIC los bloques con metadatos se sustituyen por bloques vacíos del mismo tamaño: nada cambia de posición y el archivo no encoge.
- Al borrar el EXIF de una imagen se reinserta un bloque mínimo con la etiqueta de orientación. Si la imagen se regenera, el giro se aplica a los píxeles.
- Los subtítulos de los vídeos se conservan. Algunos drones guardan ahí su posición; en ese caso el resultado es parcial.
- Las escrituras se hacen sobre un archivo temporal que después sustituye al original.

La **limpieza selectiva** funciona sin ExifTool en JPEG, PDF y Office. En los demás formatos es necesario.

### Perfiles

Un perfil es una limpieza selectiva con nombre. Se guardan y eliminan en el diálogo de limpieza selectiva y se aplican desde Herramientas, el menú contextual, el Explorador o la línea de comandos. De partida hay dos:

| Perfil | Quita |
| --- | --- |
| Solo ubicación | Ubicación |
| Para redes sociales | Ubicación, personas, números de serie, comentarios y dispositivo |

El nombre admite hasta 40 caracteres, no puede empezar por guion ni contener comillas dobles, `\` o `%`.

### Deshacer

El historial dura hasta cerrar el programa. Un archivo modificado después no se sobrescribe. Las copias de las ediciones por lotes se guardan en `%LOCALAPPDATA%\MetadataManager\deshacer` y se borran al cerrar; las que deje un cierre forzado, en el siguiente arranque.

### ExifTool

Se busca, por este orden, en la ruta conectada a mano, junto al ejecutable (`exiftool.exe` o `exiftool(-k).exe`) y en el `PATH`. Se mantiene abierto con `-stay_open`, con un máximo de cuatro procesos. Si ese modo falla, se usa un proceso por orden. Una orden que no responde se da por fallida a los dos minutos.

### Menú del Explorador

Se registra solo para el usuario actual, en `HKCU\Software\Classes\*\shell\MetadataManager.Limpiar`, con los perfiles en `MetadataManager.Limpiar.Perfiles`. Al desactivar la opción o desinstalar el programa se elimina. Usa estos argumentos del ejecutable:

```powershell
MetadataManager.exe --limpiar "foto.jpg"
MetadataManager.exe --limpiar-perfil "Solo ubicación" "foto.jpg"
```

Sin esos argumentos, las rutas que reciba el programa se añaden a la lista.

### Privacidad y conexiones

- El programa solo se conecta a internet para consultar la última versión en la API de GitHub, si activas el aviso o eliges **Ayuda → Buscar actualizaciones**. La petición no lleva datos tuyos ni de tus archivos.
- Si aceptas actualizar, descarga el archivo de la release y lo comprueba con su `SHA256SUMS`; si no coincide, lo descarta. Una copia instalada se actualiza con el instalador nuevo. Un portable se sustituye por el nuevo y conserva el nombre del archivo. Si la carpeta no permite escribir, se ofrece la página de descarga.
- **Ver en Google Maps** abre las coordenadas en el navegador, solo cuando lo pides.
- Los ejecutables y scripts no se previsualizan hasta que lo autorizas, porque Windows tendría que abrirlos.

## Configuración

Las preferencias se guardan en `%APPDATA%\MetadataManager\settings.ini`. Se puede editar a mano con el programa cerrado; los comentarios añadidos se pierden. Una clave que falte o no se entienda toma su valor por defecto.

| Sección | Clave | Por defecto | Valores |
| --- | --- | --- | --- |
| `General` | `Language` | `auto` | `auto`, `es`, `en` |
| `General` | `Theme` | `Auto` | `Auto`, `Light`, `Dark` |
| `General` | `CheckUpdates` | `false` | Consulta GitHub como máximo una vez al día |
| `General` | `LastUpdateCheck` | vacío | Día de la última consulta |
| `General` | `ShowThumbnail` | `true` | Muestra la vista previa |
| `General` | `LastFolder` | vacío | Última carpeta usada |
| `General` | `RenamePattern` | `{fecha}_{hora}_{nombre}` | Último patrón de renombrado |
| `Limpieza` | `NormalizationDate` | `2000-01-01 00:00:00` | `yyyy-MM-dd HH:mm:ss` |
| `Limpieza` | `OutputMode` | `Backup` | `Backup`, `Copy`, `Overwrite` |
| `Limpieza` | `PreserveOrientation` | `true` | Conserva la orientación de las imágenes |
| `Limpieza` | `ResetFileDates` | `true` | Normaliza las fechas del sistema de archivos |
| `Perfiles` | `ProfileCount`, `Profile1`… | Los dos de partida | `Location,Person\|Nombre` |
| `ExifTool` | `UseExifTool` | `true` | Usa ExifTool para limpiar |
| `ExifTool` | `ExifToolPath` | vacío | Ruta elegida a mano |
| `Ventana` | `Width`, `Height` | `1100`, `650` | Tamaño en píxeles |
| `Ventana` | `Maximized` | `false` | Ventana maximizada |
| `Ventana` | `SplitterDistance` | `340` | Ancho de la lista |

Los tipos de datos de un perfil son `Location`, `Person`, `SerialNumber`, `Comment`, `Device`, `Software` y `Date`. El `settings.json` de las versiones anteriores a la 1.4.0 se convierte en el primer arranque.

El idioma se aplica al reiniciar y el tema, al momento. Los errores inesperados se registran en `errores.log`, en la misma carpeta, solo en el equipo.

## Línea de comandos

La línea de comandos no usa el modo ni la fecha elegidos en Opciones: parte siempre del modo copia. Sí toma de las preferencias el idioma, la ruta de ExifTool y los perfiles.

| Orden | En inglés | Qué hace |
| --- | --- | --- |
| `analizar <rutas>` | `analyze` | Muestra qué revela cada archivo |
| `limpiar <rutas>` | `clean` | Borra los metadatos |
| `licencias` | `licenses` | Muestra las licencias |
| `ayuda` | `help` | Muestra todas las opciones |
| `--version` | `--version` | Muestra la versión |

| Opción | En inglés | Para | Qué hace |
| --- | --- | --- | --- |
| `-r`, `--recursivo` | `--recursive` | Ambas | Incluye las subcarpetas |
| `--json` | `--json` | Ambas | Escribe el resultado en JSON |
| `--modo` | `--mode` | `limpiar` | `copia` (por defecto), `bak` o `sobrescribir`; en inglés, `copy`, `bak` u `overwrite` |
| `--perfil` | `--profile` | `limpiar` | Quita solo los datos de un perfil |
| `--tipos` | `--kinds` | `limpiar` | Quita solo esos datos, separados por comas |
| `--fecha` | `--date` | `limpiar` | Fecha neutra que se escribe (`2000-01-01` por defecto) |
| `--conservar-fechas` | `--keep-dates` | `limpiar` | No cambia las fechas del archivo en el disco |
| `--sin-exiftool` | `--no-exiftool` | `limpiar` | No usa ExifTool |

- Los tipos son `ubicacion`, `personas`, `serie`, `comentarios`, `dispositivo`, `programa` y `fechas`; en inglés, `location`, `people`, `serial`, `comments`, `device`, `software` y `dates`. No se pueden combinar `--perfil` y `--tipos`.
- De una carpeta solo se limpian los formatos admitidos, y en modo copia se saltan las copias ya limpias.
- Usa `--` antes de una ruta que empiece por guion.

| Código de salida | Significado |
| --- | --- |
| 0 | Todo correcto |
| 1 | Algún archivo no se encontró o no quedó limpio del todo |
| 2 | Orden incorrecta |
| 130 | Cancelado con `Ctrl+C` |

### Salida JSON

Las claves y los valores fijos están siempre en español, sea cual sea el idioma. `analizar --json`:

```json
[
  {
    "archivo": "C:\\Fotos\\valle.jpg",
    "riesgo": "bajo",
    "datos": [
      { "tipo": "dispositivo", "propiedad": "Exif IFD0 - Make", "valor": "NIKON" }
    ]
  }
]
```

`riesgo` es `alto`, `medio`, `bajo`, `ninguno` o `null` si el formato no se puede leer. `limpiar --json`:

```json
[
  {
    "archivo": "C:\\Fotos\\valle.jpg",
    "resultado": "C:\\Fotos\\valle.jpg",
    "copia_seguridad": "C:\\Fotos\\valle.jpg.bak",
    "estado": "completo",
    "mensaje": "Metadatos eliminados sin recomprimir la imagen."
  }
]
```

`estado` es `completo`, `parcial`, `solo_fechas` o `error`. Si falla, `resultado` es `null`.

## Formatos de los informes

| Formato | Un archivo | Toda la lista |
| --- | --- | --- |
| CSV | `Categoria;Propiedad;Valor` | `Archivo;Categoria;Propiedad;Valor` |
| JSON | `archivo`, `generado` y `propiedades` | `generado` y `archivos`, cada uno con `archivo` y `propiedades` |
| TXT | Propiedades agrupadas por categoría | Un bloque por archivo |

- Cada elemento de `propiedades` tiene `categoria`, `propiedad` y `valor`.
- El CSV usa punto y coma y UTF-8 con BOM para que Excel lo abra bien. Con la interfaz en inglés, la cabecera se traduce.
- Los valores que Excel ejecutaría como fórmula llevan un apóstrofo delante.

## Rendimiento

- ExifTool se mantiene abierto entre órdenes. En las mediciones del proyecto, diez ediciones seguidas pasaron de unos 4,6 s a unos 60 ms.
- La limpieza procesa hasta cuatro archivos a la vez, según los núcleos disponibles, y la exportación por lotes lee en paralelo conservando el orden de la lista.
- Las rutas añadidas se comprueban en segundo plano y el tamaño de cada archivo se lee una sola vez.
- Los informes se escriben directamente al disco, sin montarlos en memoria.
- La tabla se construye en bloque con estilos compartidos, y el filtro se aplica al dejar de escribir.
- El SHA-256 se calcula por bloques de 1 MB en segundo plano y se puede cancelar. La orientación EXIF se toma de los datos ya cargados.
- La limpieza y la exportación por lotes se pueden cancelar: lo terminado se conserva.

## Compilar

Hace falta el SDK de .NET 10 o posterior.

```powershell
.\compilar.cmd                                                  # compila, prueba y publica
.\compilar.ps1 -SinPublicar                                     # solo compila y prueba
dotnet build                                                    # compila la solución
dotnet run --project src/MetadataManager                        # abre la aplicación
dotnet run --project src/MetadataManager -- "C:\ruta\foto.jpg"  # la abre con archivos ya cargados
dotnet run --project src/MetadataManager.Cli -- ayuda           # línea de comandos
```

Para generar un ejecutable único que no necesita .NET instalado:

```powershell
dotnet publish src/MetadataManager -c Release -r win-x64 -p:PublishSingleFile=true
```

En VS Code, `Ctrl+Mayús+B` compila y `F5` depura.

## Pruebas

```powershell
dotnet test
```

Son 330 pruebas con xUnit. Ocho usan ExifTool real y se omiten salvo que `EXIFTOOL_PATH` apunte al ejecutable:

```powershell
$env:EXIFTOOL_PATH = 'C:\herramientas\exiftool.exe'; dotnet test
```

En cada cambio en `main` y en cada pull request, `build.yml` compila con los avisos como errores, pasa las pruebas y genera los paquetes. Después instala, actualiza y desinstala cada uno en una máquina limpia de su arquitectura con `instalador\comprobar.ps1`.

## Publicar una versión

1. Cambia `<Version>` en `Directory.Build.props`.
2. En `CHANGELOG.md`, pasa lo que haya en «Sin publicar» a una sección `## [X.Y.Z] - AAAA-MM-DD`. Sin ella la publicación falla.
3. Actualiza la insignia y los enlaces de descarga en `README.md` y `README.en.md`.
4. Sube la etiqueta `vX.Y.Z`, que debe coincidir con la versión.
5. `release.yml` repite todas las comprobaciones y crea la release **en borrador** con el texto del historial y las instrucciones de instalación. Revísala y publícala a mano.
6. Opcional: `.\instalador\winget.ps1` genera los manifiestos de winget en `publish\winget\`, listos para enviarlos a [winget-pkgs](https://github.com/microsoft/winget-pkgs).

Para generar los mismos archivos en local:

```powershell
.\empaquetar.ps1
```

Los deja en `publish\X.Y.Z\`: instalador, portable y línea de comandos para x64, x86 y ARM64, y `SHA256SUMS`. Si no se indica otro con `-Iscc`, descarga Inno Setup 7.1.1 y comprueba su hash.

| Parámetro | Uso |
| --- | --- |
| `-Arquitecturas x64` | Genera solo las indicadas |
| `-Iscc <ruta>` | Usa un compilador de Inno Setup ya instalado |
| `-Certificado <huella>` | Firma los ejecutables con un certificado de firma de código del usuario actual |
| `-SelloDeTiempo <url>` | Servidor de sello de tiempo para la firma |

El instalador no pide permisos de administrador, puede crear un icono en el escritorio y conserva las preferencias al actualizar y al desinstalar.
