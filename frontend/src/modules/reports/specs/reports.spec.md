# Spec UI — Reportes

Contrato backend: ../../../../../backend/Modules/Reports/specs/reports.spec.md

## Propósito
Descargar reportes del inventario en Excel o PDF.

## Rutas y permisos
- `/reports` (menú "Reportes", grupo Gestión, orden 70): requiere `reports.view`.

## Flujos
- Una tarjeta por reporte: Resumen de activos, Equipos por ubicación, Incidentes abiertos, Mantenimientos realizados y Licencias de software.
- Cada tarjeta tiene botones "Excel" y "PDF" (`GET /api/reports/{reporte}?format=xlsx|pdf`).
- Resumen de activos filtra por estado y tipo (catálogos); Mantenimientos filtra por rango de fechas.
- El archivo se descarga con el nombre que da el servidor (`shared/utils/download.ts`).

## Reglas de UI
- Si la fecha final es anterior a la inicial: "La fecha final no puede ser anterior a la inicial."
- Los botones de descarga se deshabilitan mientras haya una descarga en curso (`busy`).
- Error de descarga: "No se pudo generar el reporte." con `role="alert"`.
- Si el catálogo falla, los filtros quedan vacíos sin romper la pantalla.
- El reporte de licencias no incluye claves.

## Criterios de aceptación
- [ ] Cada reporte descarga en ambos formatos.
- [ ] Los filtros elegidos se envían al reporte correspondiente.
- [ ] Un rango de fechas inválido no genera la descarga.
- [ ] No se pueden lanzar dos descargas a la vez.
- [ ] Sin `reports.view` no hay acceso.
