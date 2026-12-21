# Dynamic Farming — Meitou

Un trabajo permanente para todas las granjas de una base. Probado con MeitouClient 0.43.2 y 0.43.0. Requiere Meitou.

## Uso

1. Activa DynamicFarming-Meitou en el lanzador de Meitou y carga la partida.
2. Selecciona uno o más personajes y abre el menú con clic derecho sobre una granja propia terminada.
3. Elige **Asignar agricultor** y ordena **Agricultor** en la lista de trabajos. No hace falta mantener Mayús.

La parcela elegida identifica la base. Repetir la orden cambia esa referencia sin duplicar el trabajo. Si desmontas la parcela de referencia, vuelve a asignarlo desde otra. Se respetan la facción, el alcance de trabajo de Meitou y los puestos disponibles. Las granjas de varios puestos pueden recibir varios trabajadores.

El agricultor termina la tarea actual antes de cambiar. Al elegir, prioriza las cosechas maduras en riesgo, luego el riego y finalmente la limpieza de cultivos muertos. A igualdad de prioridad elige la parcela más cercana en línea recta. Si no hay trabajo disponible, pasa al siguiente de la lista. El suministro y almacenamiento dependen de las reglas normales de Meitou, incluido el transporte automático.

## Compilar y probar

Con Bash, Python 3 y el SDK de .NET 11, ejecuta `./build.sh`. Usa las DLL oficiales de Meitou 0.43.2 en `~/.local/share/Meitou/versions/0.43.2` o exporta `MeitouDirectory` con la ruta del cliente extraído. La simulación de prueba incluye dos asentamientos, dos trabajadores, cosecha, riego, prioridades y persistencia de trabajos.

El ZIP queda en `artifacts/DynamicFarming-Meitou.zip`. Ejecuta `./deploy.sh` para instalar los tres archivos verificados en la carpeta de mods de Kenshi en Steam. Se puede pasar otra carpeta de mods como primer argumento. El script conserva la selección de mods del usuario.

El tipo de trabajo 27431 usa las API de trabajos de Meitou. La comprobación de disponibilidad llama al método interno `ProductionSystem.OperateBlocked` mediante `UnsafeAccessor`. Repetir las pruebas al actualizar Meitou por si cambia la firma.
