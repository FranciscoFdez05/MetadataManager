<p align="center">
	<a href="README.md"><img src="https://img.shields.io/badge/Espa%C3%B1ol-238636?style=for-the-badge" alt="Español (idioma actual)" /></a>
	<a href="README.en.md"><img src="https://img.shields.io/badge/English-30363D?style=for-the-badge" alt="Read in English" /></a>
</p>

<p align="center">
	<img src="docs/images/icon.png" alt="Logo de MetadataManager" width="140" />
</p>

<h1 align="center">MetadataManager</h1>

<p align="center">
	<a href="https://github.com/FranciscoFdez05/MetadataManager/releases/latest"><img src="https://img.shields.io/badge/versi%C3%B3n-2.4.0-3DDC97" alt="Versión 2.4.0" /></a>
	<a href="https://github.com/FranciscoFdez05/MetadataManager/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/FranciscoFdez05/MetadataManager/build.yml?branch=main&label=CI&logo=github" alt="Estado del CI" /></a>
	<a href="LICENSE"><img src="https://img.shields.io/badge/licencia-MIT-blue" alt="Licencia MIT" /></a>
</p>

<p align="center">
	<img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 y 11" />
	<img src="https://img.shields.io/badge/arquitectura-x64%20%7C%20x86%20%7C%20ARM64-6E7681" alt="Arquitecturas x64, x86 y ARM64" />
	<img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" />
	<img src="https://img.shields.io/badge/ExifTool-compatible-3DDC97" alt="Compatible con ExifTool" />
</p>

MetadataManager es una aplicación de escritorio para leer, editar, exportar y eliminar los metadatos de fotos, vídeos, PDF y documentos de Office. Está pensada para quien quiere saber qué revela un archivo (ubicación, autor, cámara, fechas) y quitarlo antes de compartirlo.

> [!NOTE]
> MetadataManager es un proyecto independiente. No es un producto oficial de Microsoft ni está respaldado por esa empresa.

<p align="center">
	<img src="assets/preview.png" alt="Ventana principal de MetadataManager" width="840" />
</p>

## ✨ Características ✨

### Lectura

- Datos del archivo, resumen (cámara, fecha de captura, resolución, coordenadas) y todos los metadatos incrustados que reconoce [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet), en categorías plegables.
- **Análisis de privacidad**: nivel de riesgo de cada archivo y qué lo provoca, con una columna en la lista y un filtro por nivel.
- **PDF y Office sin ExifTool**: título, autor, empresa, fechas, propiedades personalizadas y nombres de quienes han comentado o revisado.
- **MP4, MOV y M4A**: título, autor, ubicación, dispositivo y aviso si hay una pista con el recorrido GPS.
- Formato real según el contenido, con aviso si no coincide con la extensión, y huella SHA-256.
- **Vista previa** de imágenes, texto y miniaturas de Windows, que se puede ampliar, girar y copiar.
- Exportación a CSV, JSON o TXT de un archivo o de toda la lista.

### Edición

- Nombre, ruta, fechas, atributos y solo lectura, sin ningún programa adicional.
- **Etiquetas EXIF, IPTC y XMP** con ExifTool. La edición rápida permite añadir título, autor, descripción, copyright, palabras clave, comentario, fecha de captura y coordenadas a archivos que no los tienen.
- **Por lotes**: renombrar con un patrón, editar etiquetas de varios archivos y corregir la fecha de captura.
- **Deshacer** la última limpieza, edición o cambio de nombre por lotes.

### Borrado de metadatos

| Formato | Resultado sin ExifTool |
| --- | --- |
| JPEG, PNG, GIF, WebP | Completo, sin recomprimir y conservando las animaciones |
| MP4, MOV, M4A, 3GP | Completo y sin recomprimir: etiquetas, fechas, nombres de pista y pistas de datos con GPS |
| HEIC, AVIF | Completo y sin recomprimir: EXIF, XMP y descripciones |
| PDF | Completo: diccionario `/Info` y bloque XMP |
| DOCX, XLSX, PPTX | Completo: autor, empresa, fechas y propiedades personalizadas |
| BMP, TIFF | La imagen se regenera, lo que implica recomprimirla. Un TIFF de varias páginas necesita ExifTool |
| Resto | Solo se normalizan las fechas; hace falta ExifTool |

- **Limpieza selectiva**: quita solo la ubicación, las personas, los números de serie, los comentarios, el dispositivo, el programa o las fechas.
- **Perfiles**: guarda una limpieza selectiva con un nombre para repetirla.
- **Verificación**: el archivo limpio se vuelve a leer y el resultado avisa si quedan datos personales. También compara los metadatos de antes y después.
- La orientación de las fotos se conserva para que no se vean giradas.
- **Menú del Explorador** opcional y **línea de comandos** para scripts.

### Interfaz

- Español e inglés, incluidos los informes y los mensajes de error.
- Tema claro u oscuro, compatible con lectores de pantalla y manejable con el teclado.
- Arrastrar y soltar, selección múltiple y operaciones largas que se pueden cancelar.
- Aviso de versiones nuevas, desactivado por defecto. Con tu permiso, descarga la nueva, comprueba su hash y la instala. No envía datos tuyos.

## 🖥 Requisitos

| Para | Necesitas |
| --- | --- |
| Usarlo | Windows 10 u 11 (x64, x86 o ARM64). Las descargas incluyen .NET |
| Editar etiquetas EXIF, IPTC y XMP | [ExifTool](https://exiftool.org/), opcional para lo demás |
| Compilarlo | SDK de .NET 10 o posterior |
| Ejecutar una compilación sin publicar | [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), que ya viene con el SDK de .NET 10 |

## 📦 Guía de instalación ⚙

### Instalador

1. Descarga el instalador de tu equipo:

   | Equipo | Instalador | Portable | CLI |
   | --- | --- | --- | --- |
   | x64 (lo habitual) | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x64-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-x64.exe) |
   | x86 (32 bits) | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x86-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x86-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-x86.exe) |
   | ARM64 | [Instalador](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-arm64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-arm64-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-arm64.exe) |

2. Ábrelo y sigue los pasos. No pide permisos de administrador.
3. Abre MetadataManager desde el menú Inicio.

Para actualizar, usa **Ayuda → Buscar actualizaciones** (desde la 2.4.0) o instala la versión nueva encima. Las preferencias se conservan.

### Portable

Es un único archivo: descárgalo de la tabla anterior y ábrelo.

### Comprobar la descarga

Compara el resultado con el archivo [SHA256SUMS](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/SHA256SUMS):

```powershell
Get-FileHash .\MetadataManager-2.4.0-win-x64-setup.exe -Algorithm SHA256
```

### Compilar desde el código

```powershell
git clone https://github.com/FranciscoFdez05/MetadataManager.git
cd MetadataManager
.\compilar.cmd
```

Compila, pasa las pruebas y deja el ejecutable en `publish\MetadataManager.exe`. La línea de comandos se ejecuta con `dotnet run --project src/MetadataManager.Cli -- ayuda`.

## 📋 Guía de uso 🕹

### Primeros pasos

1. Arrastra archivos a la ventana o pulsa **Añadir archivos**.
2. Selecciona uno para ver sus metadatos y su nivel de riesgo.
3. Para cambiar un valor, haz doble clic en un valor que tenga un lápiz.
4. Para borrar los metadatos, selecciona los archivos y pulsa **Limpiar metadatos**.
5. Revisa el resultado: muestra qué tenía cada archivo antes y qué queda.

<p align="center">
	<img src="assets/result.png" alt="Resultado de limpiar cinco archivos, con los metadatos de antes y después" width="620" />
</p>

### Qué pasa con el original

Depende del modo elegido en **Herramientas → Opciones**:

| Modo | Original | ¿Se puede deshacer? |
| --- | --- | --- |
| Copia de seguridad (por defecto) | Se limpia y antes se guarda una copia `.bak` | Sí: con `Ctrl+Z` hasta cerrar el programa y, después, con el `.bak` |
| Copia limpia | No se toca | Sí: `Ctrl+Z` elimina la copia creada |
| Sobrescribir | Se limpia sin guardar ninguna copia | **No** |

La copia `.bak` conserva todos los metadatos: no la compartas.

### Atajos

| Tecla | Acción |
| --- | --- |
| `Ctrl+O` | Añadir archivos |
| `Ctrl+S` | Guardar los metadatos en un informe |
| `Ctrl+L` | Limpiar metadatos |
| `Ctrl+Mayús+L` | Limpieza selectiva |
| `Ctrl+E` | Edición por lotes |
| `Ctrl+R` | Renombrar por lotes |
| `Ctrl+Z` | Deshacer (en la lista) |
| `Ctrl+A` | Seleccionar toda la lista |
| `F5` | Volver a leer |
| `Supr` | Quitar de la lista |
| `Esc` | Cancelar la operación en curso |

### Opciones

| Ajuste | Por defecto |
| --- | --- |
| Archivos originales | Crear copia de seguridad `.bak` |
| Fecha de normalización | `2000-01-01 00:00:00` |
| Conservar la orientación de las imágenes | Sí |
| Normalizar también las fechas del sistema de archivos | Sí |
| Usar ExifTool cuando esté disponible | Sí |
| Idioma | El del sistema |
| Tema | El de Windows |
| Mostrar la vista previa del archivo | Sí |
| «Limpiar metadatos» en el menú del Explorador | No |
| Avisar de versiones nuevas | No |

Se guardan en `%APPDATA%\MetadataManager\settings.ini`. En Windows 11, la entrada del Explorador está dentro de «Mostrar más opciones».

### Conectar ExifTool

El programa lo busca junto a su ejecutable y en el `PATH`. Si no lo encuentra, pulsa **ExifTool** en la barra y elige `exiftool.exe`: la ruta se recuerda.

### Línea de comandos

Es un ejecutable aparte, la columna CLI de las [descargas](#instalador), que analiza y limpia sin interfaz. En los ejemplos se ha renombrado a `metadatamanager-cli.exe`. Por defecto no toca los originales: crea una copia limpia de cada uno.

```powershell
metadatamanager-cli analizar C:\Fotos --json
metadatamanager-cli limpiar C:\Fotos --recursivo
metadatamanager-cli limpiar foto.jpg --perfil "Solo ubicación" --modo bak
metadatamanager-cli ayuda
```

### Limitaciones y problemas frecuentes

| Situación | Explicación |
| --- | --- |
| No se pueden editar las etiquetas | Hace falta ExifTool |
| Un valor aparece como solo lectura | Se muestra con un formato (`1/125 sec`, `f/2.8`) que no se puede escribir de vuelta |
| La limpieza selectiva falla en un formato | Sin ExifTool solo funciona en JPEG, PDF y Office |
| Un vídeo limpio avisa de que quedan datos | Los subtítulos se conservan, y algunos drones guardan ahí su posición |
| Quedan datos visibles en la imagen | No se toca lo que la cámara haya grabado dentro de la imagen o del vídeo |
| No aparece la vista previa de un ejecutable | Se bloquea por seguridad hasta que la autorices |
| Windows avisa al abrir la descarga | Los ejecutables publicados no están firmados. Comprueba su hash |
| Error inesperado | El detalle queda en `%APPDATA%\MetadataManager\errores.log` |

### Documentación

- [Documentación completa](DOCUMENTACION.md)
- [Historial de cambios](CHANGELOG.md)

## 🤝 Contribuciones 🤝

1. Abre una [incidencia](https://github.com/FranciscoFdez05/MetadataManager/issues) para contar el fallo o la mejora.
2. Haz el cambio en una bifurcación, con pruebas y con los textos en español y en inglés.
3. Comprueba que compila sin avisos y que pasan las pruebas, igual que en el CI:

   ```powershell
   dotnet build -c Release -warnaserror
   dotnet test -c Release --no-build
   ```

4. Abre un pull request contra `main`.

Las pruebas que usan ExifTool se omiten si la variable `EXIFTOOL_PATH` no apunta al ejecutable.

Para publicar una versión se cambia el número en `Directory.Build.props`, se describe en `CHANGELOG.md` y se sube la etiqueta `vX.Y.Z`. GitHub Actions prueba los paquetes y deja la release en borrador. El proceso completo está en la [documentación](DOCUMENTACION.md#publicar-una-versión).

## 📜 Licencia

[MIT](LICENSE). Las licencias de los componentes incluidos están en [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) y, dentro del programa, en **Ayuda → Licencias**.

---

<p align="center">Developed with ❤ by <a href="https://github.com/FranciscoFdez05">Francisco</a></p>
