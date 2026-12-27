# motogp3-recomp

Port a PC de **MotoGP 3** (PS2, versión europea SCES_509.82) por recompilación estática con
[PS2Recomp](https://github.com/ran-j/PS2Recomp). No es un emulador: el programa del juego se
traduce a C++ y se compila para Windows.

> **Versión 0.1.0, de prueba.** Se puede jugar, pero solo se ha probado en un ordenador.
> Habrá fallos: si encuentras uno, [cuéntalo](https://github.com/xianDT01/motogp3-recomp/issues).

**Aquí no hay nada del juego**: ni ISO, ni archivos, ni BIOS, ni un `.exe` ya hecho, porque
llevaría dentro el código del juego. Hace falta tu propia copia, y el instalador prepara el juego
a partir de ella en tu ordenador.

*English: static recompilation of MotoGP 3 (PS2, PAL SCES_509.82) for Windows. Early test version.
No game files or prebuilt executable are included: drag your own ISO onto `Preparar.cmd` and it
downloads the tools and builds the game locally. The game itself can be played in English.*

## Instalar

Hace falta:

- Windows 10 u 11 de 64 bits, un procesador con AVX2 y, recomendado, 16 GB de memoria.
- 15 GB libres y conexión a internet: baja algo más de 1 GB de herramientas.
- Tu ISO de MotoGP 3 **europeo** (SCES_509.82). La americana y la japonesa no valen.

Pasos:

1. Baja el código (`Source code (zip)` en
   [Releases](https://github.com/xianDT01/motogp3-recomp/releases)) y descomprímelo en una ruta
   corta y sin espacios ni acentos, por ejemplo `C:\motogp3`.
2. Arrastra tu ISO encima de `Preparar.cmd` y espera: unos 15 minutos en un
   Ryzen 7 5700X con las herramientas ya bajadas; bastante más en un ordenador modesto.
3. Abre `Jugar.cmd`.

No instala nada en Windows: todo queda en esa carpeta, y para quitarlo basta con borrarla. La ISO
solo se lee. Si se corta, repite el paso 2 y sigue por donde iba.

## Qué funciona y qué falta por probar

- Funciona: menús, partidas guardadas, los modos de un jugador, de dos a cuatro jugadores a
  pantalla partida, música, sonido y mandos, a 50 imágenes por segundo casi siempre (es la
  velocidad del juego europeo).
- Sin probar a fondo: temporadas completas, todos los desafíos, la repetición tras la carrera,
  tarjetas gráficas AMD e Intel, y otros mandos que no sean los más comunes.
- El gallego está a medias en esta versión: los mensajes sí, los rótulos dibujados de los menús
  siguen en español.

Al avisar de un fallo, di qué estabas haciendo, tu procesador y tu tarjeta gráfica, y añade una
captura. No subas la ISO, archivos del juego ni el `.exe`.

## Jugar

Doble clic en `Jugar.cmd`.

| PS2 | Teclado | Mando de Xbox |
| --- | --- | --- |
| Cruceta | Flechas | Cruceta |
| Cruz (acelerar) | X | A |
| Start | Intro | Menú |
| Ajustes del port | Esc | View + Menú |
| Pantalla completa | F11 o Alt+Intro | |

El resto de teclas se ven y se cambian en Esc > Controles. Los ajustes se
guardan en `game\ajustes.ini`. También están en el menú de opciones del propio juego,
cada uno junto a lo suyo; las páginas al lado de una opción se abren con derecha:

- Configuración > **Mandos**: teclas, botones, gatillos, jugadores y vibración.
- Sonido > **Volumen y pausa**.
- Pantalla: resolución, detalle 3D, forma, efectos y más imagen.
- Velocidad > **Idioma**.

El juego trae cinco idiomas (inglés, francés, alemán, italiano y español). La primera vez
que se abre pregunta cuál usar; con «Preguntar al abrir» lo pregunta siempre.

El port añade el **gallego**, que se elige en el mismo sitio. El instalador lo prepara a partir de
tu copia del juego. Las traducciones están en `config\galego-textos.txt`; si las cambias, vuelve a
crearlo con:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\galego.ps1
```

En Esc > Controles se elige qué usa cada jugador. Con un solo mando pueden jugar
cuatro: jugador 1 «Solo teclado», jugador 2 «Mando», jugador 3 «Teclado I J K L»
y jugador 4 «Teclado numérico».

## Gráficos

En Esc > Imagen:

- **Detalle 3D**: la tarjeta gráfica dibuja el juego a 2, 4, 6 u 8 veces su resolución.
  «Original» lo dibuja el procesador, como en la consola, y es lo más lento.
- **Filtrado de texturas**: hasta 16x; aclara el asfalto y los carteles vistos de lado.
- **Forma de la imagen**: 16:9 real enseña más pista a los lados, sin estirar.
- **Texturas HD**: con «Guardar las originales», las texturas que van saliendo se copian a
  `game\texturas\volcado`. Retocadas o ampliadas, a cualquier tamaño, se ponen en
  `game\texturas` con los mismos 16 primeros caracteres del nombre y el juego usa esas.
- **Efectos**: bordes suaves, brillo o tele antigua.

Los mandos Bluetooth que Windows no trata como mandos de Xbox (GameSir y
parecidos) también valen, pero en ese modo solo envían botones y no pueden
vibrar. Para que vibren, conéctalos con cable, con su adaptador USB o en modo
Switch. «Probar vibración», en la página de mandos, dice si el tuyo puede.

El estado del trabajo está en [PROGRESO.md](PROGRESO.md).

## Licencia

El código de este repositorio tiene licencia [GPL-3.0](LICENSE), como PS2Recomp. MotoGP 3 es de sus
dueños; este proyecto no tiene relación con ellos.
