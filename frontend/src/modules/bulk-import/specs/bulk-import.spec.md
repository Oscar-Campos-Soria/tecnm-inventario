# Spec UI — Carga masiva

Contrato backend: ../../../../../backend/Modules/BulkImport/specs/bulk-import.spec.md

## Propósito
Dar de alta muchos activos desde un archivo Excel o CSV, revisándolo antes de guardar.

## Rutas y permisos
- `/bulk-import` (menú "Carga masiva", grupo Equipos, orden 25): requiere `assets.create`.

## Flujos
- Paso 1, "Llena la plantilla": "Descargar plantilla" (`template.xlsx`).
- Paso 2, "Sube el archivo": acepta `.xlsx` o `.csv`; se revisa al instante (`preview`) y se muestra una tabla por número de fila con "Lista" o la lista de errores. Si el fabricante o el modelo no están en el catálogo, la fila avisa "Se creará el fabricante/modelo …" (no es error).
- Casilla "Solo filas con errores" para filtrar la tabla; se marca sola si hay filas inválidas.
- Paso 3, "Confirma": pide confirmación ("¿Dar de alta N activos? Quedan DISPONIBLES en las ubicaciones del archivo.") y ejecuta `commit`.
- Tras la carga se pueden generar las etiquetas de los activos creados.

## Reglas de UI
- Extensión distinta de `.xlsx`/`.csv`: "Sube un archivo .xlsx o .csv."
- Tamaño máximo 5 MB, con mensaje que indica el peso del archivo.
- "Confirmar" se deshabilita sin vista previa o con filas con errores.
- Mientras algo se procesa (`busy`) se deshabilitan todos los botones y el selector de archivo (sin doble envío); la plantilla muestra "Descargando…".
- Los errores del servidor se muestran en un bloque `role="alert"`.
- Nada se guarda hasta confirmar.

## Criterios de aceptación
- [ ] Un archivo de otro formato o mayor a 5 MB se rechaza con mensaje.
- [ ] Con una fila con errores, "Confirmar" está deshabilitado.
- [ ] Los errores se listan con su número de fila y el filtro los aísla.
- [ ] Confirmar pide diálogo y no se puede lanzar dos veces.
- [ ] Sin `assets.create` la ruta y el menú no están disponibles.
