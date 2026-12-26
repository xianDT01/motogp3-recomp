# Progreso

Última actualización: 2026-12-26

## Fase actual: 1 (equipo y compilación de PS2Recomp), sin terminar

### Comprobado
- Equipo: Windows 11 x64, Intel N100 (4 núcleos), 11,7 GB de RAM, gráfica
  integrada UHD, 20,3 GB libres en disco.
- ISO leída en solo lectura: PAL, versión 1.01, 3.181.379.584 bytes.
- ELF SCES_509.82: 3.899.508 bytes, entrada 0x00100008, .text en 0x00100000
  (2.127.760 bytes), .vutext en 0x00307790 (81.696 bytes), 77 secciones DVP.
- Instalado: Git, JDK 22.0.1, Python 3.14.
- No encontrado: Visual Studio Build Tools, CMake, Ninja, Ghidra.

### Leído en el código de PS2Recomp, sin probar
- El runtime abre una ventana de 640x448 con raylib 5.5 y copia en ella la
  salida del GS en cada vsync.
- GS por CPU, mando y teclado por raylib, intérprete de IOP para módulos IRX.
- El README avisa de un rendimiento "very bad for VU and GS".
- La raíz pide CMake 3.21. Al configurar descarga raylib y FFmpeg.

### Pendiente o en riesgo
- PS2Recomp no está clonado ni compilado.
- Disco y RAM justos para compilar el código generado.
- Velocidad jugable dudosa en este procesador.
- Sin verificar: compatibilidad de Ghidra con JDK 22.

## Siguiente paso
Con permiso del usuario, instalar Build Tools (C++ y CMake) y Ghidra, clonar
PS2Recomp y compilarlo en Release.
