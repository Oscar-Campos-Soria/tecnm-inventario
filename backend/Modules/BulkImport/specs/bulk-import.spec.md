# Spec — Carga masiva (BulkImport)

## Propósito

Alta masiva de activos desde **Excel (.xlsx) o CSV**, con revisión previa fila por fila.

## Endpoints (`backend/Modules/BulkImport/`, permiso `assets.create`)

| Método | Ruta | Descripción |
| --- | --- | --- |
| GET | `/api/bulk-import/assets/template.xlsx` | Plantilla: hoja Activos (solo encabezados), hoja Ejemplo (no se importa) y hoja Catálogos (tipos, ubicaciones, fabricantes) |
| POST | `/api/bulk-import/assets/preview` | `multipart/form-data` (`file`): revisa sin escribir; devuelve filas con sus errores |
| POST | `/api/bulk-import/assets/commit` | Mismo archivo: vuelve a revisar y crea todo en una transacción |

## Formato

Encabezados en la fila 1 (sin importar mayúsculas, acentos ni espacios): `codigo_inventario`*, `tipo`* (código o
nombre), `fabricante` (libre; si no existe se crea), `modelo` (libre; si no existe se crea; si se repite entre fabricantes, indicar fabricante), `serie`,
`hostname`, `ubicacion` (código), `notas`. Columnas desconocidas se ignoran; filas vacías se saltan. CSV en
UTF-8, separado por coma o punto y coma, con comillas dobles. Máximo 1000 filas y 5 MB.

## Reglas

- Mismas reglas que el alta individual (`CreateAssetValidator`): código obligatorio, único (también contra borrados)
  y de hasta 40 caracteres; catálogos existentes; longitudes de serie y hostname. Además, un código no puede
  repetirse dentro del archivo.
- **Fabricante y modelo libres:** si no existen (sin distinguir mayúsculas; el modelo, para ese fabricante) se crean al
  confirmar, una sola vez por archivo, y dejan su INSERT en `audit_log`. El modelo toma el tipo de su primera fila. La
  revisión los avisa en `newManufacturer` y `newModel`. Siguen siendo error los eliminados del catálogo y los de más de
  150 caracteres.
- Los activos se crean en `DISPONIBLE`. Cada uno deja su INSERT en `audit_log` con `Source = CARGA_MASIVA` y el
  nombre del archivo.
- **Todo o nada:** si al confirmar hay una sola fila con error (el archivo cambió o alguien tomó un código), no se
  crea ninguno.

## Criterios de aceptación

- [x] Plantilla, revisión y confirmación (prueba de integración con PostgreSQL real)
- [x] Pantalla `/bulk-import` de tres pasos
- [ ] Importar asignaciones o componentes — backlog
- Archivos con otro formato, PDF o fotos: conversión con IA a esta plantilla (bulk-import-ai.spec.md)

## Implementación

- Módulo: `backend/Modules/BulkImport/` (`AssetImportParser`, `AssetImportChecker`)
- Módulo frontend: `frontend/src/modules/bulk-import/`
