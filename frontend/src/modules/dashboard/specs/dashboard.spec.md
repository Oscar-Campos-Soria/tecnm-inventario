# Spec UI — Inicio e indicadores

Contrato backend: ../../../../../backend/Modules/Dashboard/specs/dashboard.spec.md

## Propósito
Pantalla de inicio con accesos según el rol, métricas del inventario y un panel de operación.

## Rutas y permisos
- `/` ("Inicio"): visible para todos; los accesos se filtran por permiso (`tickets.create`, `assets.view`, `inventory.manage`, `maintenance.view`, `incidents.view`).
- `/panel` ("Indicadores"): requiere `dashboard.view`.
- `DashboardMetrics` en el inicio requiere `dashboard.view`.

## Flujos
- Inicio: saludo y accesos directos; para quien no administra tickets cambia el texto del acceso a Tickets.
- Métricas: frase resumen y banda por estado del ciclo de vida (cada estado abre `/assets?status=CODIGO` con `assets.view`); avisos de incidentes abiertos, preventivos vencidos y licencias por vencer (enlazan solo con `incidents.view`, `maintenance.manage` o `software.manage`; licencias abre `/software?vencen=1`); equipos por tipo y 10 ubicaciones con más equipos.
- Panel: indicadores, tickets (por prioridad, más antiguos sin asignar primero), inventario (activos por estado y tipo), mantenimiento próximo y botón de actualizar.
- Historial de 12 meses (`DashboardHistory`): incidentes y tickets por mes.

## Reglas de UI
- El color no es el único dato: cada estado lleva número, símbolo y explicación.
- Los dados de baja van fuera de la banda.
- Carga: "Cargando panel…" y "Cargando historial…"; error con `role="alert"` y "Reintentar" en el panel.
- Estados vacíos: "No hay tickets abiertos.", "Sin activos.", "Sin activos en servicio."
- El botón de actualizar se deshabilita mientras carga.
- El servidor cachea el resumen 60 s.

## Criterios de aceptación
- [ ] Cada rol ve solo los accesos que sus permisos permiten.
- [ ] Un estado de la banda abre el listado filtrado.
- [ ] Un aviso no es enlace si falta el permiso de su pantalla.
- [ ] Un fallo del panel muestra el error y "Reintentar" lo recarga.
- [ ] Sin `dashboard.view` no aparecen métricas ni `/panel`.
