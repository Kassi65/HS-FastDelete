# HS-FastDelete

[English](README.md) · [Deutsch](README.de.md) · **Español** · [Français](README.fr.md)

Elimine archivos y carpetas en un instante: definitivamente o a la papelera.

HS-FastDelete (abreviado **HS-fDel**) elimina carpetas grandes con muchos archivos varias veces más rápido que el Explorador de Windows. Se maneja desde su ventana, con el botón derecho en el Explorador o desde la línea de comandos.

<p>
  <img src="docs/screenshot-es-hell.png" alt="HS-FastDelete, apariencia clara" width="49%">
  <img src="docs/screenshot-es-dunkel.png" alt="HS-FastDelete, apariencia oscura" width="49%">
</p>

## Funciones

- **Eliminar definitivamente** o mover **a la papelera** (predeterminado). Las unidades de red y los soportes extraíbles no tienen papelera: allí se elimina definitivamente tras pedir confirmación.
- **Menú contextual del Explorador:** «Eliminar con HS-FastDelete» para archivos y carpetas; la ventana se abre con todos los elementos seleccionados (Windows 11: en «Mostrar más opciones»).
- **Línea de comandos** `HS-fDel.exe` para scripts, con códigos de salida y Ctrl+C para cancelar.
- **Listas guardadas** (`*.fdel`): guarde rutas (también con comodines como `*.tmp`) y opciones, ejecútelas de nuevo y automatícelas con el Programador de tareas de Windows. La última lista utilizada vuelve a aparecer en el siguiente inicio.
- **Repetir tras errores:** si lo desea, hasta 100 pasadas más hasta que no haya errores; por ejemplo, cuando un archivo estuvo bloqueado un momento o un servidor no respondió.
- **Registro** tras cada eliminación: entradas, resultado, inicio, fin y duración, todos los errores.
- **Seguro:** los enlaces (uniones, enlaces simbólicos) se eliminan solo como enlace; su destino no se toca. Las unidades y las carpetas de Windows, de programas y de usuario están protegidas. El programa pide confirmación antes de eliminar definitivamente. Si no lo desea, desactívela en *Herramientas → Pedir confirmación antes de eliminar definitivamente*; la elección se recuerda. Si está elegido «A la papelera» y hay elementos en una unidad de red, se pregunta siempre.
- **Se respeta la protección contra escritura:** los archivos de solo lectura (p. ej. en `.git\objects`) **no** se eliminan definitivamente de forma predeterminada: permanecen junto con sus carpetas, la entrada se considera «parcial» (no es un error) y el registro enumera cada uno de ellos. Para eliminarlos también, active *Herramientas → Eliminar archivos de solo lectura (quitar la protección)* (se recuerda) o use `/readonly`.
- **Cuatro idiomas:** español, alemán, inglés y francés; en el primer inicio como Windows (si no, inglés), modificable en el menú *Idioma*; también en la instalación, la línea de comandos y el menú contextual del Explorador
- Apariencia clara y oscura (de forma predeterminada sigue a Windows), temas de contraste de Windows
- Accesible: contraste mínimo según WCAG 2.1 AA, la letra sigue el tamaño de texto de Windows, manejo completo con el teclado, mensajes de estado para lectores de pantalla
- Programa de 64 bits, no hace falta instalar ningún entorno de ejecución

## ¿Cuánto de rápido?

Medido con `tools\Benchmark.ps1` en un SSD NVMe (Intel Core i7-10750H, 6 núcleos/12 subprocesos, Windows 11), mediana de 3 ejecuciones, con datos recién creados cada vez:

| Escenario | Explorador definitivo | `rd /s /q` | HS-fDel definitivo | Explorador papelera | HS-fDel papelera |
|---|---:|---:|---:|---:|---:|
| 100.000 archivos pequeños en 1.111 carpetas | 39,39 s | 19,48 s | **5,99 s** (6,6×) | 20,37 s | **0,22 s** (92×) |
| 29.500 archivos en 9.841 carpetas (proyecto de desarrollo) | 37,11 s | 9,01 s | **2,89 s** (12,8×) | 13,33 s | **0,51 s** (26×) |
| 1.100 archivos de 2 MB | 1,03 s | 0,53 s | **0,17 s** (6,0×) | 0,35 s | **0,09 s** (4,0×) |
| Unidad de red (NAS FRITZ!Box): 1.560 archivos en 156 carpetas, 1 ejecución | 19,80 s | 15,34 s | **11,02 s** (1,8×) | – | – |

En la red, el límite lo pone sobre todo el servidor. Cada archivo cuesta allí una petición, y los servidores pequeños, como el NAS de un router, solo responden a unos cientos por segundo. La ventaja es por eso menor que en local, pero sigue siendo clara. El modo automático usa 8 subprocesos en la red; más no sirven de nada en servidores pequeños, y algunos rechazan las peticiones si llegan muchas a la vez. HS-FastDelete espera entonces un momento y lo vuelve a intentar. Si aun así se producen errores, reduzca el ajuste «Simultáneos».

El factor entre paréntesis se refiere al Explorador con el mismo modo de eliminación. Se midió el motor de eliminación del Explorador (shell de Windows, como con Supr o Mayús+Supr) sin su ventana de progreso y sin el recuento previo del cuadro de diálogo; en el Explorador real suele tardar más. Al crear los datos de prueba, Microsoft Defender analiza cada archivo nuevo; para sus propias mediciones se recomienda un Dev Drive o una exclusión temporal de Defender para la carpeta de pruebas.

## ¿Por qué es tan rápido?

| Explorador | HS-FastDelete |
|---|---|
| cuenta antes todos los archivos (progreso, tamaño de la papelera) | sin recuento previo al eliminar definitivamente |
| un subproceso | varios subprocesos, preferentemente en carpetas distintas |
| abre cada archivo por su ruta completa | abre cada carpeta **una vez** y elimina los archivos en relación con ella (`NtOpenFile` con `RootDirectory`): Windows no tiene que resolver la ruta para cada archivo |
| eliminación clásica (el archivo desaparece al cerrarse todos los identificadores) | eliminación POSIX (`FileDispositionInformationEx`): el nombre desaparece al instante, también en los archivos de solo lectura sin paso adicional, si deben eliminarse |
| papelera: cuenta y comprueba cada archivo | papelera: calcula el tamaño en paralelo y cambia el nombre del elemento en la propia unidad para moverlo a la papelera; «Restaurar» funciona como siempre |

## Manejo

1. Arrastre archivos y carpetas a la ventana o elíjalos con «Añadir archivos …» o «Añadir carpetas …»; o haga clic derecho en el Explorador: «Eliminar con HS-FastDelete».
2. Elija el modo: **A la papelera** o **Eliminar definitivamente**. En **Repetir** se fija cuántas pasadas más como máximo habrá tras errores (0 a 100). Solo se repiten las entradas cuya eliminación falló. Entre pasadas el programa espera un segundo.
3. Haga clic en **Eliminar**. «Ver registro» abre después el registro.

### Listas guardadas y automatización

*Archivo › Guardar lista* guarda las entradas junto con el modo, el número de subprocesos, las repeticiones y «cerrar la ventana» en un archivo `*.fdel`. En el siguiente inicio normal, HS-FastDelete vuelve a abrir la última lista utilizada; al llamarlo desde el menú contextual del Explorador muestra solo los elementos seleccionados allí. Las entradas que ya no existen en una ejecución posterior se omiten; no es un error.

Ejecución automática, p. ej. en el Programador de tareas de Windows (*Herramientas › Copiar comando para el Programador de tareas* deja el comando en el portapapeles):

```powershell
HS-fDel.exe "D:\Listas\Limpieza.fdel" /yes /silent   # sin ventana
HS-FastDelete.exe "D:\Listas\Limpieza.fdel" /auto    # con ventana, se cierra al terminar
```

Las ejecuciones automáticas no piden confirmación. Los elementos en unidades de red solo se eliminan entonces si la lista indica «definitivamente».

Una lista guardada es un archivo de texto sencillo (los nombres de las claves son iguales en todos los idiomas):

```text
# Lista de HS-FastDelete
#Mode = Permanent
#Parallel = 0
#Close = 0
#Retries = 3
D:\Proyectos\App\obj
D:\Proyectos\App\bin
D:\Temp\*.tmp
```

`#Mode` es el modo (`Recycle` = papelera, `Permanent` = definitivamente), `#Close` cierra la ventana al terminar y `#Retries` es el número de reintentos. Los ajustes con las claves alemanas de versiones anteriores se siguen abriendo; al guardar se escriben las claves en inglés, que las versiones anteriores a la 1.5 no entienden (usarían la papelera).

### Registro

Tras cada eliminación (ventana y línea de comandos) se crea un registro en `%LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle` con la lista, el modo, inicio, fin, duración, cada entrada con su resultado, el resumen, todos los errores y todos los archivos de solo lectura (conservados o sin protección). Se conservan los últimos 200 registros.

### Línea de comandos

```text
HS-fDel.exe <ruta> [<ruta> ...] [/recycle | /permanent] [/yes] [/parallel:<n>] [/silent]
HS-fDel.exe <lista.fdel> [/yes] [/silent] [otros modificadores sustituyen a la lista]
HS-fDel.exe /contextmenu:on | /contextmenu:off
```

| Modificador | Significado |
|---|---|
| `/recycle` | mover a la papelera (predeterminado) |
| `/permanent` | eliminar definitivamente (pregunta s/n, salvo con `/yes`) |
| `/yes` | sin confirmación, para scripts |
| `/parallel:<n>` | número de subprocesos, 1–64 (predeterminado: automático) |
| `/readonly` | eliminar también los archivos de solo lectura (quitar la protección); sin él permanecen y figuran en el registro |
| `/retry:<n>` | tras errores, hasta n pasadas más hasta que no haya errores (0–100, predeterminado 0) |
| `/silent` | mostrar solo el resultado |
| `/save:<archivo.fdel>` | guardar rutas y opciones como lista sin eliminar |
| `/nolog` | no escribir registro |
| `/contextmenu:on\|off` | añadir o quitar el menú contextual del Explorador para el usuario actual |
| `/lang:de\|en\|es\|fr` | idioma de esta llamada (también para `HS-FastDelete.exe`) |

Sin `/lang` se aplica el idioma elegido en el programa y, si no, el de Windows. Los modificadores alemanes de versiones anteriores (`/endgueltig`, `/ja`, `/ruhig`, `/papierkorb`, `/schreibschutz`, `/wiederholen`, `/speichern`, `/keinprotokoll`, `/kontextmenue:ein|aus`) se siguen admitiendo: los scripts y tareas programadas existentes funcionan sin cambios.

Se admiten comodines en la última parte de la ruta (`D:\Temp\*.tmp`). Las rutas indicadas directamente deben existir; las rutas inexistentes de una lista se omiten. Códigos de salida: 0 = sin errores, 1 = con errores, 2 = cancelado, 3 = llamada, ruta o modo no válidos.

```powershell
HS-fDel.exe "D:\Proyectos\antiguo"                  # a la papelera
HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
HS-fDel.exe \\nas\datos\temp /permanent
HS-fDel.exe D:\Build\obj D:\Temp\*.tmp /permanent /save:D:\Listas\Limpieza.fdel
```

## Descarga e instalación

Requisito: Windows 10 u 11 (64 bits). El .NET Framework 4.8 necesario forma parte de Windows.

| Archivo | Descripción |
|---|---|
| `HS-FastDelete_Setup.exe` | Programa de instalación (recomendado), en cuatro idiomas. Instala para el usuario actual sin permisos de administrador, añade si lo desea el menú contextual del Explorador y abre las listas `*.fdel` con doble clic; se desinstala en *Configuración › Aplicaciones*. |
| `HS-FastDelete.zip` | Versión portátil: descomprima e inicie `HS-FastDelete.exe`. Menú contextual en *Herramientas › Añadir al menú contextual del Explorador*. |

Los archivos están en [Releases](../../releases).

> **Aviso sobre SmartScreen:** ni el programa ni la instalación están firmados digitalmente. Por eso Windows puede indicar «Windows protegió su PC» en el primer inicio. Inícielo con *Más información › Ejecutar de todas formas*.

## Compilar

Se necesita un [SDK de .NET](https://dotnet.microsoft.com/download) actual y, para la instalación, [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup --scope user`).

```powershell
.\build.ps1                                   # pruebas, programa, ZIP e instalación → dist\
powershell -File tools\Benchmark.ps1          # medición propia frente al Explorador
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Kassi65](https://github.com/Kassi65)
- Approvers: [Kassi65](https://github.com/Kassi65)

Los archivos del programa y la instalación se compilan desde este repositorio con GitHub Actions ([release.yml](.github/workflows/release.yml)) y se firman a través de SignPath; cada firma se aprueba manualmente.

Privacidad: el programa no transmite ninguna información a otros sistemas de la red, salvo que lo solicite expresamente el usuario o la persona que lo instala o maneja. (Original: «This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.»)

## Licencia

HS-FastDelete se publica bajo la [licencia MIT](LICENSE.txt) – © 2026 [HubeSoft](https://hubesoft.de).
Página del programa: [hubesoft.de/projekte/hs-fastdelete](https://hubesoft.de/projekte/hs-fastdelete/)
