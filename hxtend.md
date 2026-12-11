# Hxtend XR Project Tracker

Ultima actualizacion: 2026-08-20

## Objetivo General

Hxtend XR integra el dashboard web, Unity Runtime, XREAL/Beam, Hxtend Viewer, monitores quirurgicos STERIS, streams RTSP/HTTP, radar espacial, controles remotos, archivos medicos compartidos y perfiles de usuario para una experiencia fluida de visualizacion quirurgica.

La prioridad tecnica del sistema es:

- Baja latencia real en gafas.
- App ligera y estable aun con varios streams.
- Monitores manipulables libremente sin volver solos a posiciones previas.
- Dashboard sincronizado con lo que realmente esta activo en Unity.
- Interfaz profesional tipo entorno medico/XR.

## Estado Actual

### Unity / Gafas

- Escena runtime principal con monitores XR.
- Monitores con marco STERIS.
- Header dinamico para pulgadas, titulo y boton X.
- Radar Spatial Monitor debajo del menu bar.
- Cono FOV de 52 grados.
- Control de monitores desde dashboard y menu de gafas.
- Soporte para streams RTSP enviados desde dashboard.
- Soporte para archivos compartidos, imagenes y PDFs.
- Panel eyeMAX / control panel activable desde dashboard.
- Aitrol agregado como monitor web.

### Dashboard

- Control principal de monitores.
- Layouts por cantidad de monitores.
- Map para posicion espacial.
- eyeMAX con mostrar/ocultar panel de control.
- Share files para enviar imagenes y PDFs a Unity.
- Perfil Carlos Robles configurado.
- HxtendViewer para visualizacion web.
- Start commands para macOS y Windows.

### Viewer

- HxtendViewer para streams.
- Selector de visitantes STERIS.
- Boton fullscreen en navegador.
- Optimizaciones para dispositivos de bajos recursos.

## Cambios Hechos

### Monitores XR

- Se amplio la arquitectura de monitores hasta 8.
- Se agrego colocacion en arco frente a la main camera.
- Se agrego crecimiento por pulgadas: 43, 50, 60, 70, 80, 90, 120 y 150.
- Cuando un monitor crece, se empuja hacia atras para conservar FOV.
- Se evito que los monitores se monten en layouts.
- Se habilito movimiento libre de monitores.
- Se evito que los monitores vuelvan automaticamente a su pose inicial al ser manipulados.
- Se implemento swap entre monitores.
- Se corrigieron casos donde Monitor 2 no recibia comandos.

### Marco STERIS

- Se agrego frame STERIS.
- Se retiro el overlay anterior `DashboardMonitorTitleCanvas`.
- Se implemento header dinamico para titulo y pulgadas.
- Se mantuvo el stream visible dentro del area central del marco.
- Se agrego boton X funcional en el header.
- Se mejoro tamano y legibilidad del titulo, pulgadas y X.

### Dashboard Map

- El mapa permite mover monitores en tiempo real.
- El mapa permite swap entre monitores.
- El mapa filtra monitores activos para no mostrar pantallas fantasma.
- Se corrigio el flujo para que RTSP de los seis monitores solo aparezca si tiene URL real.
- Se evita que la previsualizacion local marque como activo un monitor que no esta en gafas.

### Streams

- Se agrego envio de RTSP desde dashboard a Unity.
- En Windows se prioriza FFmpeg con CUDA/NVENC para seis salidas H.264 de baja latencia.
- Se agregaron snapshots en dashboard cada 30 segundos.
- Se optimizo el relay para reducir carga en gafas.
- Se limpio el flujo de POV antiguo que ya no se usa.
- Se agrego soporte para previsualizacion en dashboard.

### Radar Spatial Monitor

- Radar visible debajo del menu bar.
- Diseno futurista azul/cian.
- FOV representado.
- User position con foto del usuario activo.
- Monitores mostrados con numero y posicion espacial.
- Snapshots ligeros en monitores del radar.

### Share Files

- Nueva seccion `Share files` en dashboard.
- Carga de imagenes y PDFs.
- Mensaje de confirmacion cuando el archivo se envia a gafas.
- Visualizacion en Unity.
- Paneles movibles en espacio XR.
- PDFs con paginacion/slider vertical.
- Boton X para cerrar desde gafas.

### eyeMAX / Control Panel

- Botones para quirofano/oficina.
- Correccion de botones de oficina.
- Mostrar/ocultar control panel desde dashboard.
- Panel se acomoda con radar bajo el menu bar.

### Hxtend Viewer

- Vista separada para visualizar streams.
- Vista de videos para demostracion.
- Selector de visitantes STERIS.
- Fullscreen para navegador.
- Optimizaciones para Chrome/Beam y dispositivos de bajo recurso.

## Cambios De Esta Iteracion

- Se reviso el video donde al mover un monitor desde el Map aparecian monitores no agregados y parpadeaban.
- Unity ahora guarda una firma de la ultima pose enviada por dashboard.
- Si el dashboard vuelve a mandar la misma pose/tamano, Unity no toca el monitor.
- Esto evita snapback, flicker y reaparicion de monitores fantasma durante drag.
- Si el dashboard si manda una nueva posicion real, Unity la aplica.
- Si el monitor se mueve manualmente en Unity, no se fuerza de vuelta por polls repetidos.
- El dashboard ahora filtra mejor los monitores activos:
  - Monitores 3 al 8 solo activos con RTSP real.
  - Monitores 1 y 2 solo activos si su mapping indica conexion real.
- Se mejoro legibilidad del header STERIS.
- Se aumento empuje hacia atras para monitores grandes, ayudando a conservar FOV.

## Flujo Esperado

### Inicio

1. Se abre dashboard con el comando de Windows (`start_dashboard_windows.bat`, `.cmd` o `.ps1`).
2. Se inicia Unity Runtime.
3. Dashboard detecta dispositivos/monitores conectados.
4. El Map muestra solo monitores realmente activos.
5. El usuario puede mover, escalar, acercar, alejar y hacer swap.

### Agregar RTSP

1. Seleccionar monitor disponible del 3 al 8.
2. Escribir nombre de procedimiento.
3. Escribir URL RTSP.
4. Enviar a gafas.
5. Unity crea/activa ese monitor.
6. El titulo y pulgadas deben actualizarse en el marco.
7. El stream debe verse dentro del frame STERIS.
8. El radar y dashboard map deben reflejar su posicion.

### Mover Desde Map

1. Arrastrar monitor en dashboard map.
2. Unity recibe posicion.
3. Solo ese monitor se mueve.
4. No aparecen otros monitores.
5. No hay parpadeo.
6. No se vuelve a una pose anterior.

### Hacer Grande

1. Seleccionar monitor desde controles.
2. Cambiar pulgadas.
3. Ese monitor aumenta.
4. Ese monitor se empuja hacia atras.
5. Los demas monitores no deben montarse.
6. El header muestra nuevas pulgadas.

## Pendientes Importantes

- Verificar en Unity Editor que el stream RTSP queda visible despues de retirar fondos/overlays STERIS antiguos.
- Confirmar que el nombre enviado desde dashboard sobrescribe cualquier titulo quemado de prefabs viejos.
- Probar drag del Map con 1, 2, 3, 5 y 8 monitores.
- Medir FPS y latencia en Beam/XREAL con varios RTSP simultaneos.
- Confirmar que no quedan objetos antiguos `DashboardMonitorTitleCanvas` en escenas/prefabs.
- Confirmar que `SterisReferenceFrameQuad` no tapa el material de stream.
- Revisar logs de RTSP relay cuando Teradek rechaza conexion o cambia IP.
- Probar start dashboard en Windows y macOS en red real.
- Recibir stream del transmisor que hara Juan Carlos y Gabriel Lara para ya no usar `Teradek`
- Realizar instalador portable del sistema de HXTEND en linux y windows.


## Riesgos Tecnicos

- Cero delay absoluto no existe fisicamente; el objetivo realista es latencia minima perceptible.
- RTSP depende de red, Teradek, codec, bitrate, GOP, transporte TCP/UDP y hardware del Beam.
- Muchos streams simultaneos pueden calentar el dispositivo si las gafas decodifican en vez de recibir relay optimizado.
- Si un endpoint RTSP rechaza conexion, Unity no puede mostrar video aunque el monitor aparezca.
- Si dashboard y gafas usan sesiones/perfiles distintos, el estado puede parecer desincronizado.

## Reglas De Calidad

- Nunca mostrar monitores no activos en map.
- Nunca montar monitores al aplicar layouts.
- Nunca bloquear movimiento libre manual.
- Nunca forzar snapback por polling repetido.
- Nunca tapar el stream con el marco STERIS.
- Titulo, pulgadas y X siempre visibles.
- X debe cerrar/eliminar monitor.
- Layouts deben entrar en FOV y subir lo necesario para no quedar detras del menu bar.
- Radar debe ser referencia visual, no control accidental.
- Dashboard debe mostrar confirmacion cuando un comando/archivo fue enviado.

## Checklist De Prueba Rapida

- Abrir dashboard.
- Abrir Unity Runtime.
- Confirmar que no aparecen monitores extra.
- Agregar monitor 3 con RTSP.
- Confirmar titulo personalizado.
- Confirmar stream visible.
- Arrastrar monitor 3 en Map.
- Confirmar que no parpadea.
- Cambiar monitor 3 a 70 in.
- Confirmar que se hace grande y se va hacia atras.
- Hacer swap monitor 1 con monitor 3.
- Cerrar monitor 3 con X.
- Confirmar que desaparece de Unity y dashboard map.
- Enviar PDF desde Share files.
- Confirmar mensaje enviado y visualizacion en Unity.
