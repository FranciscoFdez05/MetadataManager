<p align="center">
  <img src="docs/images/icon.png" alt="MetadataManager" width="128">
</p>

<h1 align="center">MetadataManager</h1>

<p align="center">
  <a href="https://github.com/FranciscoFdez05/MetadataManager/releases/latest"><img src="https://img.shields.io/github/v/release/FranciscoFdez05/MetadataManager?label=versi%C3%B3n" alt="Última versión"></a>
  <a href="https://github.com/FranciscoFdez05/MetadataManager/actions/workflows/build.yml"><img src="https://github.com/FranciscoFdez05/MetadataManager/actions/workflows/build.yml/badge.svg" alt="CI"></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 | 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue" alt="License: MIT"></a>
</p>

Aplicación de escritorio (WinForms, .NET 10) para **leer, editar, exportar y eliminar** los metadatos
de archivos: EXIF de fotografías, propiedades de documentos de Office y PDF, e información del
sistema de archivos.

![Ventana principal de MetadataManager](docs/images/main.png)

## Descargas

Versión **v2.2.0** para Windows 10 y 11:

| Equipo | Instalador | Portable |
| --- | --- | --- |
| x64 (lo habitual) | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-x64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-x64-portable.exe) |
| x86 (32 bits) | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-x86-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-x86-portable.exe) |
| ARM64 | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-arm64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/MetadataManager-v2.2.0-win-arm64-portable.exe) |

- El **instalador** no pide permisos de administrador, crea un acceso en el menú Inicio y actualiza la
  versión que ya tengas.
- El **portable** es un único archivo: descárgalo y ábrelo.
- Ambos incluyen .NET. El hash de cada archivo está en
  [SHA256SUMS](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.2.0/SHA256SUMS).

## Características

### Lectura
- Datos del sistema de archivos, resumen (cámara, fecha de captura, resolución, coordenadas GPS) y
  volcado completo de los metadatos incrustados que reconoce
  [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet), **agrupados por
  categoría y plegables**.
- **Detección del formato real por los bytes de cabecera**, con aviso si la extensión no coincide
  con el contenido.
- **Huella SHA-256** calculada en segundo plano y cancelable.
- **Vista previa de casi cualquier archivo**: imágenes ya rotadas según su orientación EXIF,
  miniatura de Windows para PDF, Office o vídeo, primeras líneas de los archivos de texto e icono
  del tipo cuando no hay nada mejor. Los ejecutables y scripts esperan a que los autorices.
- La vista previa se puede **ampliar** (doble clic), **girar** y **copiar** desde su menú contextual.
  Girarla solo cambia lo que se ve, no el archivo.
- **Propiedades de PDF y Office sin ExifTool**: título, autor, empresa, fechas, propiedades
  personalizadas y nombres de quienes han comentado o revisado el documento.
- **Análisis de privacidad**: cada archivo muestra un nivel de riesgo y qué lo provoca (ubicación,
  personas, números de serie, comentarios, dispositivo, programa y fechas).
- **Columna de riesgo** en la lista, calculada en segundo plano, con un filtro para ver solo los
  archivos a partir de un nivel.
- Filtro de propiedades, orden de la lista por nombre, tipo, tamaño o riesgo, y exportación individual o
  **de toda la lista en un único informe**.

### Edición
- Propiedades del sistema de archivos: **nombre, ruta completa** (renombra y mueve a otra carpeta),
  fechas de creación, modificación y último acceso, atributos y la marca de solo lectura.
- **Edición rápida**: con ExifTool conectado aparece siempre una categoría con los campos de uso
  habitual (título, autor, descripción, copyright, palabras clave, comentario, fecha de captura y
  coordenadas), **aunque el archivo no los tenga todavía**. Sirve para *añadir* metadatos a una
  imagen o un PDF que no tiene ninguno, no solo para modificar los existentes.
- **Renombrado por lotes** (`Ctrl+R`) con un patrón como `{fecha}_{hora}_{nombre}`, que toma la fecha de
  captura. Muestra el resultado antes de aplicarlo y nunca sobrescribe otro archivo.
- **Edición por lotes** (`Ctrl+E`) de título, autor, descripción, copyright, palabras clave, comentario
  y coordenadas. Solo cambian los campos marcados. Requiere ExifTool.
- **Corregir la fecha de captura** de varias fotos sumando o restando días, horas y minutos, para
  cuando la cámara tenía mal la hora. Requiere ExifTool.
- **Deshacer** (`Ctrl+Z` en la lista) la última limpieza, edición o cambio de nombre por lotes. Un
  archivo modificado después no se sobrescribe.
- **Etiquetas incrustadas** cuando ExifTool está conectado:
  - EXIF: autor, copyright, descripción, software, comentarios, marca y modelo de cámara, objetivo,
    números de serie, valoración, etiquetas XP de Windows, todas las fechas y el ISO.
  - IPTC: autor, titular, pie de foto, palabras clave, ciudad, país, crédito, fuente, instrucciones…
  - XMP: cualquier propiedad simple (`dc:title` se escribe como `XMP-dc:Title`).
  - Coordenadas GPS desde la fila «Resumen → Coordenadas», en formato `latitud, longitud`.
  - Un valor vacío **elimina** la etiqueta del archivo.
- Solo se ofrece editar lo que se puede escribir de vuelta: los valores que MetadataExtractor
  reformatea para mostrarlos (`1/125 sec`, `f/2.8`, `Top, left side`) quedan de solo lectura, porque
  devolverlos tal cual fallaría.

### Borrado de metadatos
| Formato | Alcance sin ExifTool |
| --- | --- |
| JPEG, PNG, GIF, WebP | Completo y **sin recomprimir**: se descartan los bloques de metadatos y se conservan las animaciones |
| PDF | Completo: diccionario `/Info` y bloque XMP (mediante [PDFsharp](https://www.pdfsharp.net/)) |
| DOCX, XLSX, PPTX | Completo: autor, empresa, fechas y propiedades personalizadas |
| BMP, TIFF | La imagen se regenera sin metadatos (implica recomprimir). Un TIFF de varias páginas no se toca: hace falta ExifTool |
| Resto | Solo se normalizan las fechas; hace falta ExifTool |

- Si [ExifTool](https://exiftool.org/) está disponible se usa siempre primero, con vuelta atrás
  automática al método interno si falla.
- **La orientación de las imágenes se conserva**: al borrar el EXIF se reinserta un bloque mínimo con
  la etiqueta de orientación, para que las fotos verticales no se vean giradas.
- **Verificación posterior**: el archivo limpio se vuelve a leer y, si aún quedan datos personales
  (por ejemplo, los autores de los comentarios de un Word), el resultado lo indica.
- **Limpieza selectiva** (`Ctrl+Mayús+L`): quita solo lo que elijas (ubicación, personas, números de
  serie, comentarios, dispositivo, programa o fechas). Funciona sin ExifTool en JPEG, PDF y Office.
- **Comparación** de los metadatos antes y después de cada limpieza.
- **Desde el Explorador**: si lo activas en Opciones, «Limpiar metadatos» aparece en el menú contextual
  de los archivos. En Windows 11 está dentro de «Mostrar más opciones».
- Tres modos de trabajo sobre los originales: sobrescribir, **crear copia de seguridad `.bak`**
  (por defecto) o **dejar el original intacto y generar una copia limpia**.

### Interfaz
- Español e inglés, seleccionables en las opciones. Todo se traduce: menús, nombres de las
  propiedades, tipos de archivo, mensajes de error e informes exportados.
- Preferencias persistentes (tamaño de ventana, divisor, última carpeta, modo de limpieza, fecha de
  normalización), guardadas en `%APPDATA%\MetadataManager\settings.ini`, editable a mano.
- Arrastrar y soltar, selección múltiple, menús contextuales, apertura de coordenadas en Google Maps
  y barra de estado con el progreso de cada operación.

## Requisitos

- Windows 10 u 11 de 64 bits, 32 bits o ARM64. Las descargas no necesitan nada instalado; para ejecutar una
  compilación propia hace falta el [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- Opcional: [ExifTool](https://exiftool.org/). La aplicación lo busca en la ruta que hayas conectado
  a mano, junto a su propio ejecutable y en el `PATH`. Si no lo tienes en el `PATH`, pulsa el botón
  **ExifTool** de la barra (o haz clic en el indicador de la barra de estado) y seleccionas
  `exiftool.exe`: la ruta se valida ejecutándolo y se recuerda entre sesiones. Sin él no está
  disponible la edición de etiquetas EXIF.

## Rendimiento

- **ExifTool se mantiene abierto** (`-stay_open`) entre órdenes, con hasta 4 procesos a la vez:
  cada edición o limpieza ya no paga el arranque del intérprete de Perl. En las pruebas, 10
  ediciones seguidas pasan de unos 4,6 s a unos 60 ms.
- Las operaciones largas (limpieza y exportación por lotes) se pueden **cancelar** desde la barra
  de estado o con `Esc`; lo ya terminado se conserva.
- Las rutas añadidas (arrastrar, diálogos, carpetas completas) se comprueban **en segundo plano** y
  la lista se rellena de una sola vez; el tamaño de cada archivo se lee una vez y se reutiliza al
  ordenar.
- La limpieza procesa **varios archivos a la vez** (hasta 4, según los núcleos disponibles) y la
  exportación por lotes **lee los metadatos en paralelo**, conservando el orden de la lista.
- Los informes se escriben **directamente al disco**, sin montarlos completos en memoria.
- La tabla de propiedades se construye en bloque, con estilos compartidos, y el filtro se aplica al
  dejar de escribir.
- El SHA-256 se calcula por bloques de 1 MB sin búfer intermedio, y la orientación EXIF se toma de
  los datos ya cargados en lugar de volver a analizar el archivo.

## Compilar, probar y publicar

Lo más rápido es hacer doble clic en `compilar.cmd`: compila, pasa las pruebas y deja el ejecutable
único en `publish\MetadataManager.exe`. En VS Code, `Ctrl+Mayús+B` compila y `F5` depura.

Requiere el SDK de .NET 10 o posterior.

```bash
dotnet build                                            # compila la solución
dotnet run --project src/MetadataManager                # ejecuta la aplicación
dotnet run --project src/MetadataManager -- "C:\ruta\foto.jpg"   # abre con archivos ya cargados
dotnet test                                             # 263 pruebas automatizadas

# Ejecutable único que no requiere el runtime de .NET
dotnet publish src/MetadataManager -c Release -r win-x64 -p:PublishSingleFile=true
```

Para generar los archivos de una release (instaladores, portables y `SHA256SUMS`) en `publish\vX.Y.Z\`:

```powershell
.\empaquetar.ps1
```

Al subir una etiqueta `vX.Y.Z`, GitHub Actions repite las pruebas, instala y actualiza cada paquete en una
máquina limpia y deja la release **en borrador** con el texto de `CHANGELOG.md`.

Las pruebas de integración con ExifTool real se omiten salvo que la variable `EXIFTOOL_PATH`
apunte al ejecutable:

```powershell
$env:EXIFTOOL_PATH = 'C:\herramientas\exiftool.exe'; dotnet test
```

## Estructura del proyecto

```
MetadataManager/
├── src/
│   ├── MetadataManager.Core/      Librería sin dependencias de Windows Forms
│   │   ├── Models/                MetadataEntry (propiedad) y FileEntry (elemento de la lista)
│   │   ├── Resources/             Textos de los servicios (español neutro e inglés)
│   │   └── Services/              Lectura, edición, limpieza, exportación y vista previa
│   └── MetadataManager/           Aplicación de escritorio (WinForms)
│       ├── Forms/                 MainForm (dividido por áreas) y OptionsForm
│       ├── UI/                    Iconos dibujados y reparto de columnas
│       ├── Resources/             Textos de la interfaz (español neutro e inglés)
│       └── Assets/                Icono de la aplicación
├── tests/MetadataManager.Tests/   Pruebas con xUnit
├── instalador/                    Instalador (Inno Setup) y comprobación de los paquetes
├── docs/images/                   Capturas e icono para la documentación
├── Directory.Build.props          Configuración común y versión del producto
├── Directory.Packages.props       Versiones centralizadas de los paquetes NuGet
├── compilar.cmd, compilar.ps1     Compila, prueba y publica en un paso
├── empaquetar.ps1                 Genera los archivos de una release
├── THIRD-PARTY-NOTICES.txt        Licencias de los componentes incluidos
├── global.json                    SDK de .NET requerido
└── .editorconfig                  Estilo de código
```

| Componente | Contenido |
| --- | --- |
| `Services/MetadataService.cs` | Lectura de metadatos (individual y en paralelo) y cálculo del SHA-256. |
| `Services/MetadataEditor.cs` | Validación y escritura de propiedades y etiquetas. |
| `Services/MetadataCleaner.cs` | Estrategias de borrado, modos de salida y fechas. |
| `Services/LosslessImageStripper.cs` | Borrado sin recomprimir en JPEG, PNG, GIF y WebP. |
| `Services/DocumentMetadataReader.cs` | Lectura de propiedades de PDF y Office. |
| `Services/PrivacyAnalyzer.cs` | Detección de datos personales y nivel de riesgo. |
| `Services/OpenXmlCleaner.cs`, `PdfCleaner.cs` | Limpieza de documentos de Office y PDF. |
| `Services/ExifTool.cs`, `ExifToolSession.cs` | Herramienta externa: pool de procesos persistentes y modo clásico. |
| `Services/ExifWritableTags.cs` | Etiquetas que se pueden escribir de vuelta. |
| `Services/MetadataExporter.cs` | Exportación individual y por lotes a CSV, JSON y TXT. |
| `Services/FileScanner.cs` | Recorrido de carpetas y alta de rutas en la lista. |
| `Services/SafeFileWriter.cs` | Sustitución atómica del contenido de un archivo. |
| `Services/PreviewService.cs`, `ShellThumbnail.cs` | Vista previa de imágenes, texto y miniaturas del shell. |
| `Services/AppSettings.cs`, `Localization.cs`, `FileTypes.cs` | Preferencias (.ini), idioma y tipos de archivo. |
| `Forms/MainForm.*.cs` | Ventana principal: `Files`, `Metadata`, `Preview`, `Privacy`, `Editing`, `Batch`, `Renaming`, `Cleaning` y `Export`. |
| `Services/BatchRenamer.cs`, `Forms/RenameForm.cs` | Renombrado por lotes. |
| `Forms/PreviewForm.cs` | Vista previa ampliada. |
| `Services/SelectiveJpegCleaner.cs`, `Forms/SelectiveCleanForm.cs` | Limpieza selectiva. |
| `Services/BatchTagEditor.cs`, `Forms/BatchEditForm.cs`, `ShiftDatesForm.cs` | Edición y corrección de fechas por lotes. |
| `Services/UndoHistory.cs` | Historial para deshacer y copias temporales. |
| `Services/CleanBatch.cs`, `MetadataComparer.cs`, `Forms/CleanResultForm.cs` | Limpieza de varios archivos y comparación de resultados. |
| `UI/ExplorerMenu.cs`, `PathCollector.cs`, `Forms/QuickCleanForm.cs` | Limpieza desde el Explorador. |

La lógica vive en `MetadataManager.Core`, que no depende de Windows Forms: se prueba por separado y
podría reutilizarse desde otra interfaz o una herramienta de línea de comandos.

## Aviso

El borrado de metadatos **modifica los archivos de forma irreversible** salvo que uses el modo de
copia de seguridad o el de copia limpia; si eliges sobrescribir, tampoco se puede deshacer. Comprueba el modo activo en Herramientas → Opciones.

## Licencia

MIT. Consulta el archivo [LICENSE](LICENSE). Las licencias de los componentes incluidos están en
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) y, dentro del programa, en Ayuda → Licencias.
