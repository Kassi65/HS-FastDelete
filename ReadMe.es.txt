HS-FastDelete 1.5.0
===================
HubeSoft – Licencia MIT – https://hubesoft.de

Elimine archivos y carpetas en un instante: definitivamente o a la papelera

HS-FastDelete (abreviado HS-fDel) elimina carpetas grandes con muchos archivos
varias veces más rápido que el Explorador de Windows: a la papelera o
definitivamente. Las unidades de red y los soportes extraíbles no tienen
papelera; allí siempre se elimina definitivamente.

Instalación
-----------
Requisito: Windows 10 u 11 (64 bits).

Con el programa de instalación (recomendado):
  Ejecute HS-FastDelete_Setup.exe y siga el asistente. No se necesitan permisos
  de administrador. Después HS-FastDelete aparece en el menú Inicio; se quita en
  Configuración de Windows > Aplicaciones.

Aviso sobre Windows SmartScreen:
  Ni el programa ni la instalación están firmados digitalmente. Por eso, en el
  primer inicio Windows puede indicar "Windows protegió su PC" o "Editor
  desconocido". Inícielo con "Más información" > "Ejecutar de todas formas".

Sin instalación (portátil):
  Descomprima el archivo ZIP y haga doble clic en HS-FastDelete.exe.

Idioma
------
Español, alemán, inglés y francés. En el primer inicio se usa el idioma de
Windows (otros idiomas: inglés); se cambia en el menú "Idioma". La elección vale
también para la línea de comandos y para la entrada del menú contextual del
Explorador. Para un solo inicio: /lang:de|en|es|fr.

Manejo
------
1. Arrastre archivos y carpetas a la ventana o elíjalos con "Añadir archivos"
   o "Añadir carpetas".
2. Elija el modo: "A la papelera" (predeterminado) o "Eliminar
   definitivamente". "Repetir": tras errores, hasta ese número de pasadas más
   (0 a 100) hasta que no haya errores. Solo se repiten las entradas cuya
   eliminación falló.
3. Haga clic en "Eliminar". Antes de eliminar definitivamente el programa pide
   confirmación. Se puede desactivar en Herramientas > "Pedir confirmación
   antes de eliminar definitivamente" (se recuerda). Solo si está elegido "A la
   papelera" y hay elementos en una unidad de red, se pregunta siempre.
   "Cancelar" detiene al instante; lo ya eliminado sigue eliminado.
4. "Ver registro" abre el registro de la eliminación.

Archivos de solo lectura:
  De forma predeterminada, los archivos de solo lectura (p. ej. en
  .git\objects) NO se eliminan definitivamente. Permanecen junto con sus
  carpetas; la entrada se considera "parcial" (no es un error) y el registro
  enumera cada uno de ellos. Para eliminarlos también: Herramientas > "Eliminar
  archivos de solo lectura (quitar la protección)" (se recuerda) o /readonly en
  la línea de comandos. Esto no se aplica al mover a la papelera, desde la que
  todo se puede restaurar.

Listas guardadas (*.fdel) para eliminaciones repetidas:
  "Archivo > Guardar lista" guarda la lista con el modo, los subprocesos, las
  repeticiones y "cerrar la ventana". La última lista utilizada vuelve a
  aparecer en el siguiente inicio normal (no al llamar desde el menú contextual
  del Explorador). Se admiten comodines como D:\Temp\*.tmp; las entradas que no
  existan en una ejecución posterior se omiten.
  Ejecución automática (p. ej. Programador de tareas de Windows;
  "Herramientas > Copiar comando para el Programador de tareas" deja el comando
  en el portapapeles):
    HS-fDel.exe "D:\Listas\Limpieza.fdel" /yes /silent   (sin ventana)
    HS-FastDelete.exe "D:\Listas\Limpieza.fdel" /auto    (con ventana)
  Las ejecuciones automáticas no preguntan; los elementos en unidades de red
  solo se eliminan si la lista indica "definitivamente".

Registro:
  Tras cada eliminación se crea un registro (entradas, resultado, inicio, fin,
  duración, errores, archivos de solo lectura) en
  %LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle
  Se conservan los últimos 200 registros.

En el Explorador (clic derecho):
  Al instalar (o en el programa con "Herramientas > Añadir al menú contextual
  del Explorador") aparece "Eliminar con HS-FastDelete" en el menú contextual
  de archivos y carpetas. En Windows 11 la entrada está en "Mostrar más
  opciones" (o Mayús+F10). La ventana se abre con todos los elementos
  seleccionados.

Línea de comandos (sin ventana, para scripts):
  HS-fDel.exe <ruta> [<ruta> ...] [/recycle | /permanent] [/yes]
              [/parallel:<n>] [/silent]
  HS-fDel.exe <lista.fdel> [/yes] [/silent]
  HS-fDel.exe /contextmenu:on | /contextmenu:off
  Otros modificadores: /readonly (eliminar también los archivos de solo
  lectura), /retry:<n> (tras errores, hasta n pasadas más, 0-100),
  /save:<archivo.fdel> (crear una lista sin eliminar), /nolog,
  /lang:de|en|es|fr (idioma de esta llamada).
  Los modificadores alemanes de versiones anteriores (/endgueltig, /ja,
  /ruhig, /papierkorb, /schreibschutz, /wiederholen, /speichern,
  /keinprotokoll, /kontextmenue:ein|aus) se siguen admitiendo.
  Ejemplos:
    HS-fDel.exe "D:\Proyectos\antiguo"             (a la papelera)
    HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
  Códigos de salida: 0 = sin errores, 1 = con errores, 2 = cancelado,
                     3 = llamada, ruta o modo no válidos.
  Ayuda completa: HS-fDel.exe /?

¿Por qué es tan rápido?
  - Cada carpeta se abre y se lee una sola vez; los archivos se eliminan en
    relación con ella: Windows no tiene que resolver la ruta completa para cada
    archivo.
  - Varios subprocesos eliminan a la vez en carpetas distintas.
  - No hay un largo recuento previo como en el Explorador.
  - Papelera: el elemento se mueve a la papelera cambiando su nombre en la
    propia unidad (como hace Windows); "Restaurar" funciona como siempre.

Seguridad:
  - Los enlaces (uniones, enlaces simbólicos) se eliminan solo como enlace; su
    destino no se toca.
  - No se eliminan unidades, recursos compartidos, la carpeta de Windows, las
    carpetas de programas ni el perfil de usuario con sus carpetas principales.
  - Si algo no cabe en la papelera, Windows pregunta en lugar de eliminarlo
    definitivamente sin avisar.

Indicaciones
------------
- Menú "Apariencia": "Sistema" (predeterminado) sigue el ajuste de Windows para
  el modo claro u oscuro; como alternativa "Claro" u "Oscuro". La elección se
  guarda en %APPDATA%\HubeSoft\HS-FastDelete\einstellungen.ini
- El modo, el número de subprocesos y las repeticiones se guardan en el mismo
  archivo.
- Teclado: Alt muestra las teclas de acceso; Tab cambia de campo.
- Accesibilidad: la letra sigue el ajuste "Tamaño del texto" de Windows (mínimo
  10 pt), todos los textos cumplen el contraste mínimo de WCAG 2.1 AA y los
  mensajes de estado se anuncian a los lectores de pantalla. Un tema de
  contraste de Windows se aplica automáticamente.

Licencia
--------
HS-FastDelete: licencia MIT, Copyright (c) 2026 HubeSoft (véase LICENSE.txt).

Página del programa: https://hubesoft.de/projekte/hs-fastdelete/
Descripción: https://github.com/Kassi65/HS-FastDelete/blob/main/README.es.md

Versiones
---------
1.5.0  Los ajustes (.fdel) usan ahora claves en inglés (Mode, Close,
       Retries). Los ajustes con claves alemanas se siguen abriendo; las
       versiones anteriores a la 1.5 no entienden las claves nuevas y usarían
       la papelera.
1.4.0  Multilingüe: español, alemán, inglés y francés en la ventana, la línea
       de comandos, los registros y la instalación; menú "Idioma",
       modificador /lang.
1.3.0  Línea de comandos con modificadores en inglés (/permanent, /yes,
       /silent, /recycle, /readonly, /retry, /save, /nolog,
       /contextmenu:on|off); los alemanes siguen funcionando.
1.2.1  Menú Ayuda: página del programa en hubesoft.de y descripción en GitHub;
       corregida una tecla de acceso duplicada en el menú Ayuda.
1.2.0  De forma predeterminada, los archivos de solo lectura no se eliminan
       definitivamente y figuran en el registro; se eliminan con Herramientas o
       /readonly (también en un NAS FRITZ!Box y otros servidores Samba). Nueva
       opción "Repetir": hasta 100 pasadas más tras errores.
1.1.1  Corregido un fallo al quitar los elementos seleccionados; los archivos
       elegidos directamente cuentan su tamaño al eliminarlos definitivamente.
1.1.0  Se puede desactivar la confirmación antes de eliminar definitivamente
       (Herramientas, se recuerda).
1.0.0  Primera versión.
