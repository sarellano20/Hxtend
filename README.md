<div align="center">

# Hxtend XR

### Mixed Reality workspace for XREAL, Oculus and spectator experiences

![Unity](https://img.shields.io/badge/Unity-2022.3.35f1-000000?style=for-the-badge&logo=unity&logoColor=white)
![XR](https://img.shields.io/badge/XR-Mixed%20Reality-00D8FF?style=for-the-badge)
![Platform](https://img.shields.io/badge/Platforms-XREAL%20%7C%20Oculus%20%7C%20Spectator-7C3AED?style=for-the-badge)
![Status](https://img.shields.io/badge/status-active-22C55E?style=for-the-badge)

**Hxtend XR convierte un headset en un espacio de trabajo aumentado: pantallas virtuales, control por gestos/voz, dashboard web y experiencias inmersivas listas para evolucionar.**

</div>

---

## Vision

Hxtend XR es una base de investigacion y producto para interfaces espaciales. La idea central es simple: llevar herramientas digitales a un entorno de realidad mixta donde el usuario pueda ver, organizar, controlar y compartir informacion sin quedar atrapado en una pantalla plana.

Este repositorio usa ramas para mantener cada destino limpio:

| Branch | Proyecto | Enfoque |
| --- | --- | --- |
| `main` | `HxtendXR` | Experiencia principal orientada a XREAL / OpenXR |
| `hxtendXR_Oculus` | `HxtendXR_Oculus` | Variante optimizada para Oculus / Meta Quest |
| `hxtendXR_spectator` | `HxtendXR_spectator` | Vista companion para observador, demo o monitoreo |

## Core Features

- Spatial workspace con escenas Unity para mixed reality.
- Integracion XR mediante Unity XR, OpenXR y loaders por plataforma.
- UI inmersiva con MRTK, interacciones, prefabs, recursos y perfiles.
- Dashboard web en `dashboard_hxtend_v2` para extender la experiencia fuera del headset.
- Soporte para assets, modelos, audio, streaming assets e idioma.
- Arquitectura por branches para mantener builds por dispositivo sin mezclar configuraciones.

## Quick Start

1. Clona el repositorio:

```bash
git clone https://github.com/sarellano20/Hxtend.git
cd Hxtend
```

2. Elige la version que quieres abrir:

```bash
git checkout main                 # HxtendXR
git checkout hxtendXR_Oculus      # Oculus / Meta Quest
git checkout hxtendXR_spectator   # Spectator
```

3. Abre la carpeta del repo desde **Unity Hub** usando:

```text
Unity 2022.3.35f1
```

4. Espera a que Unity restaure `Library/` y los paquetes desde `Packages/manifest.json`.

5. Revisa las escenas disponibles en `Assets/Scenes` y las configuraciones XR en:

```text
ProjectSettings/
Assets/XR/
Packages/manifest.json
```

## Recommended Workflow

```bash
git checkout main
git pull
git checkout -b feature/my-xr-idea
```

Trabaja en una rama nueva, valida en Unity y luego abre un pull request hacia la rama de plataforma que corresponda.

## Dashboard

El dashboard vive en:

```text
dashboard_hxtend_v2/
```

Instala dependencias localmente cuando lo necesites:

```bash
cd dashboard_hxtend_v2
npm install
npm run dev
```

`node_modules`, builds web y archivos `.env` se ignoran para mantener el repositorio liviano.

## Build Notes

- No se versionan `Library/`, `Temp/`, `Obj/`, `Builds/`, `Logs/` ni `UserSettings/`.
- Si Unity muestra errores tras cambiar de rama, cierra Unity, borra `Library/` local y vuelve a abrir el proyecto.
- Mantener cada plataforma en su branch evita conflictos entre loaders XR, configuraciones de Android y perfiles de dispositivo.

## Project Map

```text
Assets/                  Unity scenes, scripts, prefabs, materials and XR assets
Packages/                Unity package manifest and lock file
ProjectSettings/         Unity project and XR configuration
dashboard_hxtend_v2/     Companion web dashboard
Manual_Output/           Manual or generated reference output
```

## Credits

Created by **Santiago Arellano** as part of the Hxtend mixed reality ecosystem.

<div align="center">

### Build the interface. Wear the workspace. Extend reality.

</div>
