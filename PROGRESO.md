# Progreso

Última actualización: 2026-12-27 (rama `port-windows`, equipo principal)

## Estado por fases

| Fase | Estado |
|---|---|
| 1. Compilar PS2Recomp | Hecha: 571/571 pruebas con LLVM-MinGW |
| 2. Analizar el ELF con Ghidra | Hecha: 6.089 funciones |
| 3. Recompilar a C++ | Hecha: unos 36.000 archivos |
| 4. Compilar el resultado | Hecha |
| 5. Arrancar y resolver llamadas | Hecha |
| 6. Primera imagen | Hecha: logo de Namco |
| 7. Menú | Hecha con teclado; el mando, solo con pruebas automáticas |
| 8. Carrera jugable | Hecha: un jugador, y de dos a cuatro a pantalla partida, casi siempre a 50 |

## Equipo y herramientas
- Ryzen 7 5700X, 16 GB de RAM, RTX 5060, Windows 11.
- Todo es portátil y está en la carpeta del repo (`tools\`, ignorada por Git):
  MinGit 2.56.1.2, CMake 4.5.2, Ninja, llvm-mingw 20261215 (ucrt x86_64),
  Temurin JDK 25, Ghidra 12.2 y ghidra-emotionengine-reloaded 2.1.39.
- Ghidra 12.2 exige JDK 25; con el 21 o el 22 no sirve.
- PS2Recomp en el commit d21b8ac6, con los parches de `patches\`.

## Cómo se repite
`scripts\preparar.ps1 <ISO>` hace todo esto seguido, también en una carpeta recién bajada (probado: 14 minutos, mismo C++). Paso a paso:

1. `scripts\build-ps2recomp.ps1`: compila las herramientas y las pruebas.
2. Extraer la ISO en `game\` y ejecutar `scripts\analyze.ps1` (Ghidra).
3. `scripts\recompile.ps1`: genera el C++ en `generated\`.
4. `scripts\recompile-vu1.ps1`: traduce los microprogramas de la VU1 a `generated-vu1\`.
5. `scripts\build-game.ps1`: compila el juego.
6. `scripts\run-game.ps1`: lo arranca (`-Seconds 20` hace una prueba con capturas).

## Hallazgos
- El ELF no tiene nombres. Sin conectar el SDK, el juego se queda en bucle en
  `sceSifInitRpc` (0x2BE688) y la ventana sale magenta (el GS no ha dibujado).
- `ps2_analyzer` trae una base de datos de firmas del SDK de Sony: reconoce 637
  funciones, 259 con sustituto en el runtime. `recompile.ps1` las une a las 52
  llamadas al sistema que encuentra Ghidra.
- Los registros detallados del runtime anotan cada función ejecutada; están
  desactivados porque lo hacen lentísimo.
- FFmpeg se descarga aparte (SHA-256 comprobado); sin `tools\ffmpeg` se compila sin vídeo.

## Arranques
| N.º | Hasta dónde llegó | Causa y arreglo |
|---|---|---|
| 2-4 | Salto a funciones que no existían | Ghidra no detecta 1.217 funciones: `scripts\FunctionGaps.cs` completa el mapa |
| 5-6 | Llamada nula en el bucle principal | `SetupThread` con pila -1 daba la base del bloque; las interrupciones pisaban la pila (relacionado con ran-j/PS2Recomp#298) |
| 7-8 | Espera un aviso de fin de transferencia de sonido | Llamadas del IOP al EE (sid 0x80000704) sin implementar, y `sceSdRemote` sustituida por una imitación |
| 9 | Un segundo de espera por cada orden de sonido | `sceSifBindRpc` del IOP reintentaba sin dormir |
| 10-11 | **Logo de Namco**, tarjeta de memoria, vídeo de introducción | Los hilos del vídeo no corrían: `InitThread` no bajaba el principal a prioridad 1 |
| 12 | Vídeo de introducción | Faltaba el decodificador: FFmpeg 8.1 de BtbN en `tools\ffmpeg` |
| 13 | Imagen aplastada y basura debajo | En modo `FFMD=1` el búfer tiene la mitad de líneas y cada una se repite |
| 14 | El vídeo avanzaba a unos 3 fotogramas por segundo | Ceder el turno entre hilos casi no sumaba ciclos: 7 pulsos de pantalla por segundo. Con 1.500 ciclos por cesión (valor estimado) son unos 56 |
| 15-16 | **La introducción se ve**; dos minutos sin cierres | El sonido era ruido: los paquetes de audio que el juego rechazaba (búfer lleno) se perdían; ahora se le ofrecen otra vez |
| 19-22 | Sonido con eco | El reloj del IOP se adelantaba en cada llamada síncrona; ese tiempo se le cobra ahora al EE. El pulso pasa a 50 Hz en PAL |
| 25-26 | Vídeo al 70 % de velocidad | `SifCallRpc` y `RotateThreadReadyQueue` cambiaban de hilo con excepciones de C++, muy lentas en Windows; ahora vuelven con normalidad. 50 pulsos por segundo |
| 27-32 | Pantalla negra al pulsar START | Una cadena DMA sin datos (solo la etiqueta de fin) no avisaba al terminar y el juego la esperaba siempre |
| 33 | Primer menú, solo con "OK" / "DELETE" | El juego pedía 20 MB seguidos y no había hueco: sceMpegCreate dejaba 0x600 bytes reservados en medio de la memoria. Ahora los toma del búfer de trabajo, como la biblioteca original |
| 41-42 | **Pantalla de título e introducción del nombre completas**; el mando escribe | Pendiente: el menú va a 25 pulsos por segundo |
| 43-46 | El juego se cerraba al empezar una carrera | `malloc` devolvía 0: el runtime retenía casi 1 MB. El montón llega ahora hasta la pila principal, como en la consola, y las zonas del runtime pasan a la parte del sistema (por debajo de 0x100000) |
| 47-54 | La carrera de demostración se congelaba y no había motos | `vsqi`/`vsqd` guardaban el registro equivocado, y `vlqi`/`vsqi`/`vlqd`/`vsqd` usaban la RAM en lugar de la memoria de la VU0 |
| 55-56 | **La carrera de demostración corre, con motos** | Pendiente: 2-3 pulsos por segundo, casi todo en el intérprete de la VU1; huecos en el cielo |
| 57-63 | La carrera iba a 2-3 pulsos por segundo | Los 21 microprogramas de la VU1 se traducen a C++ por adelantado (`vu1recomp\`, `scripts\recompile-vu1.ps1`). `PS2X_VU1_VERIFY=1` los compara con el intérprete: 260.000 ejecuciones con los mismos datos y paquetes gráficos. Ahora 8-20 pulsos; **se ve la cámara de la moto** |
| 64-75 | Menús a 40-47 y parrilla de salida a 8-10 pulsos por segundo | Dibujo por CPU: los sprites y los búferes que se tocan ya no se dibujan de uno en uno, filtro de texturas con SSE4.1 y microprograma de la VU0 traducido. Menús a 50, carrera a 22-50 |
| 76-80 | La demo se bloqueaba en la primera curva: las motos caían por debajo del asfalto | `CVT.W.S` redondeaba y la PS2 siempre trunca, así que el juego buscaba el suelo en otra casilla del circuito. También `VDIV`/`VSQRT`/`VRSQRT` de la VU0 (`VRSQRT` ignoraba el dividendo). **La demo sigue más allá de la primera curva** (prueba de 100 s). Pendiente: cielo mal dibujado en una cámara |
| 81-87 | La imagen parpadeaba un poco | El juego dibuja 512 líneas y luego las encoge a 256, con un desplazamiento distinto en cada campo de la tele. Ahora se muestra la imagen completa de 512 líneas (con el mismo aumento de brillo que aplica el juego). Diferencia entre fotogramas de un menú quieto: antes 3,62; ahora 0,00. Siempre en 4:3 y al ritmo del juego (50 Hz) |
| 88-90 | Cielo con agujeros negros o restos de imágenes anteriores en algunas cámaras | `MAX`, `MINI` y `ABS` de la VU no tocan los bits: el juego usa `LOI 0x80` + `MINI` para copiar un entero y se le ponía a cero, así que el cielo salía transparente. Corregido en `vu1recomp`, en el intérprete y en la VU0 |
| 91-95 | Al empezar una carrera desde los menús, pantalla negra: el juego saltaba a 0x4F8000 | Cada modo de carrera es un módulo de código que el juego carga del principio de `MOTOGP.DAT` (12 módulos, misma dirección). `scripts\Overlays.cs` los separa y se traducen como el resto; el runtime usa el que esté en memoria (`ps2_overlays.cpp`). **Ya se puede correr una carrera de Arcade desde los menús** |
| 96 | Sin ajustes, Esc cerraba el juego | Menú propio con Esc: imagen, sonido, teclas, botones del mando, gatillos como pedales, vibración. Pausa el juego. F11 o Alt+Intro: pantalla completa. Se guarda en `ajustes.ini`, junto al juego |
| 97-103 | La carrera iba a 20-30 de 50 | Un diagnóstico ya borrado seguía en el ejecutable (archivo restaurado con fecha antigua); esperas inútiles al cargar «paletas» de texturas que no tienen; dibujos a solas por límites calculados con un píxel de más; reparto entre hilos por pares de líneas; píxeles de 8 en 8. **Ahora 50 casi siempre; 33-42 en los 10 primeros segundos** |
| 104-106 | Sombra negra enorme al lado de la moto | Las sombras cuentan caras sumando 8 y 248, y la suma debe dar la vuelta a 0 (registro COLCLAMP, que se ignoraba). Ahora salen con la forma de la moto. Probados Arcade, Season, Time Trial, Challenge y Legends: todos arrancan y se conducen; pausa, continuar, reiniciar y volver al menú también |
| 107-110 | La repetición tras la carrera bajaba a 10 de 50 | El desenfoque de esas cámaras son unas 50.000 tiras de 16x2 puntos por cuadro, dibujadas punto a punto. Ahora los rectángulos se leen y escriben por filas y las tiras reutilizan su recorrido. **Repetición a 20-34 en las peores cámaras y a 50 en el resto.** Comprobado con 4 grabaciones de órdenes de dibujo: memoria de vídeo idéntica a la de antes. Carrera de 2 vueltas completa: meta, repetición, resultados y vuelta al menú |
| 111-119 | Multiplayer se paraba al elegir la moto del jugador 2 | Esa pantalla solo obedece al segundo mando, y con un teclado y un mando los dos eran del jugador 1. Ajuste nuevo en Controles, «Jugador 2»: segundo mando, primer mando o teclado (I J K L, N, B, M, H, P). Probados VS y Grand Prix con dos jugadores en el teclado: pantalla partida a 50; en VS, también la pausa. Pendiente: al salir, unos 2 segundos, la zona bajo el mapa no se oscurece con el resto; sin probar con mandos reales ni hasta la meta |
| 120-122 | No se podía elegir 3 ni 4 jugadores; la vibración no hacía nada | El juego pone a los jugadores 2 a 4 en las tres primeras ranuras de un multitap en el puerto 2; el port solo atendía la primera y decía que siempre había mando. Ahora las atiende todas, y cada jugador tiene su ajuste en Controles: mando, teclado I J K L o teclado numérico (el jugador 1, teclado con o sin mando). `scePadSetActDirect` estaba vacía: ahora hace vibrar el mando de cada jugador. Carreras VS de 3 y 4 jugadores a 48-51. Sin probar con mandos reales |
| 123-128 | El menú y las carreras no tenían música | La música la abre el propio programa de sonido del juego por su nombre en el disco (`ioman`), y esas funciones no existían. Además, el IOP y el EE ven ahora los mismos sectores. Comprobado voz a voz: música, motor propio y rivales suenan en carrera |
| 129-140 | La salida de la carrera bajaba a 35-38 y el sonido petardeaba | Los triángulos sin textura se dibujan por filas, las subidas de texturas ya no vacían la cola de dibujo, las órdenes pasan al otro hilo en grupos de 64 y el desempaquetado de datos para la VU1 usa SSE. **50 toda la carrera y 0 cortes de sonido en la última medida**; en las cargas quedan 0-2 cortes cada 5 s |
| 141-143 | Se veía la pista sin terminar un instante antes de la carrera | El fundido a negro usa la profundidad máxima (0xFFFFFFFF); al pasar por `float` daba la vuelta a 0 y quedaba detrás de todo |
| 144-146 | «Resolución» en el menú original | Options > Screen tiene una tercera fila, hecha con `PS2_REGISTER_GAME_OVERRIDE` sobre `0x179218` (`game_override_motogp3.cpp`). El cursor es el del juego; la fila la dibuja el port. Cambia el tamaño de la ventana, no el detalle interno |
| 147-149 | Los ajustes del port solo estaban en su menú aparte | Options > Screen tiene cinco filas más: Resolución, Forma, Nitidez, Efectos y «Mandos y más», que abre el menú del port. «Efectos» es un pase final por GPU (`ps2_picture.cpp`): bordes suaves (tipo FXAA), brillo y tele antigua |
| 150 | Mandos leídos con raylib/GLFW y vibración solo por XInput | SDL3 3.4.22, solo su parte de mandos (`ps2_gamepads.cpp`): conexión en caliente, recorrido de los gatillos y vibración. La presión de R1 y L2 estaba cruzada en PS2Recomp. Hace falta dejar activo el sonido de SDL aunque no se use: sin él se queda sin DirectInput, la vía de muchos mandos Bluetooth. Probado con un mando virtual; faltan mandos reales |
| 151-155 | Sin 16:9 | El juego trae modo panorámico (byte `0x34E259`), pero recorta por arriba y por abajo. «Forma: 16:9 real» lo activa y además abre la cámara 4/3 con un gancho en la tangente (`0x29D280`), que también usan las comprobaciones de visibilidad: misma altura que en 4:3 y más pista a los lados, sin deformar. La posición del interruptor viene del parche público de Arapapa para PCSX2. Visto en una carrera; sin mirar en repeticiones ni pantalla partida |
| 156-170 | Imagen a la resolución de la PS2 y caídas a 37 en la parrilla | **Dibujado por GPU** (`gs_hd_recorder.cpp`, `gs_hd_player.cpp`): el hilo del GS convierte las órdenes en paquetes y la ventana los dibuja a 2x-8x con filtrado hasta 16x. Con una escena grabada, a 1x: 0,35 % de puntos distintos de la CPU. Tras 25 imágenes sin necesitar la memoria de la CPU, esta deja de dibujar (de 29 a 6,5 ms por cuadro, misma imagen exacta); si algo la necesita, vuelve y se mantiene la última imagen buena 4 cuadros. **Carrera a 4x en 16:9 a 50 desde la parrilla, sin cortes de sonido.** `PS2X_HD_LOG=1` dice qué habría necesitado a la CPU. La pantalla partida comparte un búfer con texturas y lo borra por mitades: se lleva la cuenta por filas de páginas y solo se recarga lo que se usa (de 19,5 a 3,9 ms por cuadro, misma imagen); **50 desde la salida**. Sin comprobar: la repetición |
| - | Texturas HD | `gs_hd_textures.cpp`: guarda las originales en `game\texturas\volcado` y usa las PNG de `game\texturas`, con nombre por contenido. Probado dentro del juego: 326 guardadas y 60 cambiadas en una carrera a pantalla partida |
| 171-180 | «Mandos y más» abría el menú del port, con otro aspecto y el juego en pausa | Páginas dentro del menú del juego, dibujadas sobre su rejilla de diez filas (`drawGameMenuPage`): Mandos junto a Configuration, Volumen y pausa junto a Sound, Idioma junto a Speed y la imagen en Screen. La lista de Options es `0x1788F0` (cursor en `+0x244`). El juego sigue; sus mandos se leen sueltos mientras tanto. El GameSir-Nova Lite no vibra en su modo Bluetooth para PC (`3537:1041`): su descriptor HID no tiene informes de salida. El menú lo avisa |
| 176-180 | El juego salía siempre en inglés | El disco trae cinco idiomas. `0x12A850` pregunta el idioma a la consola (0 inglés, 1 francés, 2 alemán, 3 italiano, 4 español) al arrancar y al crear partida; se sustituye por el ajuste del port, y la primera vez espera ahí a que el jugador elija. En marcha se cambian el byte `0x34E26B` y `0x31B950`: las pantallas que se cargan después ya salen en el idioma nuevo |
| 181-190 | Los ajustes del port seguían en español al cambiar de idioma | Todos sus textos están en seis idiomas (`ps2_texts.cpp`) |
| 181-190 | Sin gallego | Para el juego es español, con los textos cambiados en memoria. `scripts\Galego.cs` lee los mensajes y los rótulos (dibujos de 4 bits) de `MOTOGP.DAT`, compone los nuevos con las letras del propio juego y guarda solo las diferencias, con una suma de lo que sustituyen. Los paquetes comprimidos se descomprimían a trozos después del aviso de carga (`0x108218`): `0x2EB5E0` se hace ahora de una vez y ahí se aplican. Entre español y gallego el juego no recarga nada, así que se cambia lo ya cargado. Vistos: menús, opciones, temporada hasta elegir equipo, guardar y cargar, carrera y pausa. Sin ver dentro del juego: resultados, desafíos y errores de la Memory Card |
| - | Las pruebas usaban la partida y los ajustes de verdad | `PS2X_MC_DIR`, `PS2X_SETTINGS` y `PS2X_NO_GAMEPAD`; `scripts\run-game.ps1` usa una copia de la partida y espera su turno (`Local\recomp-prueba`) si hay otra prueba en marcha |
| - | Fallos de la base común encontrados en otro port | Contrastados con el código traducido de este juego. Corregidos: una llamada recursiva interrumpida se tomaba por terminada (`dispatchGuestBranch`; 15 funciones del juego se llaman a sí mismas), el DMA del SIF ignora los 4 bits bajos del destino, y PRE/PRIM solo cuentan en modo PACKED. Sin efecto aquí, y sin aplicar: instrucciones MMI (`PABS*`, `PINTH`, `PEXEH`, `PMFHI`...), marcas MAC y `VCLIP` de la VU0 (el juego no las usa), interrupciones del GS y de VIF1 (solo registra la causa 2) y `JR`/`JALR` de la VU1 (los microprogramas salen idénticos; una prueba de PS2Recomp da por bueno lo contrario). Tampoco: `sceMcGetDir` con máximo negativo (la única llamada del juego pide 32) ni el solape del montón (empieza en `0x504000`, alineado) |
| - | La demostración bajaba a 39-40 unos 10 segundos en una cámara junto a la pista | El juego corrige los colores de la imagen acabada leyéndola como textura de 8 bits: página a página, un color cada vez, por una tabla de 256 (unas 32.000 tiras por imagen). `HdRecorder::grade` reconoce las tiras que leen el mismo byte que escriben y las deja en un rectángulo por página, todo en un dibujo. Contra el procesador, diferencia media de 0,6 sobre 255. **Demostración a 50 sin cortes de sonido** |
| - | Con ese efecto, una franja a media altura y otra abajo se quedaban sin corregir, también dibujando el procesador | El programa de la VU1 que lo dibuja pasa de 70.000 ciclos y se cortaba a los 65.536 (55 páginas de 64). La consola no tiene límite; el del port solo está para salir de un programa colgado y ahora es de 4 millones |
| - | En la portada, el rótulo de START salía cortado a la mitad | El fondo y el rótulo son planos con menos de un paso de profundidad entre un lado y otro. La GS corta la profundidad a enteros y la tarjeta la comparaba con decimales. Ahora esos dibujos llevan una sola profundidad (`gs_hd_recorder.cpp`) |

## Pruebas
- `ps2x_tests`: 582/582. El de `SetupThread` esperaba el puntero de pila antiguo; se corrigió esa expectativa.
- IOP (`ps2xIOP`, con `-D_POSIX_C_SOURCE=200112L` en Windows): 5/5 grupos.
- `gs_cache`: 43/45. Fallan `memory.alias_lanes` y `memory.physical_tag_aliases`, en código que los parches no tocan.
  Puede afectar a texturas.

## Proyectos de referencia (solo lectura, no se copia código)
- TheBozos/Moto_GP4_Recomp: misma saga; notas de carrera, VU0/VU1 y desenfoque.
- thiagordsfx/urban-reign-recomp: Namco, mismo runtime; pantalla negra, mando y tarjeta de memoria.
- PotatoRecomp/MotoGP08-PS2Recomp: publica configuración, sin licencia declarada.
