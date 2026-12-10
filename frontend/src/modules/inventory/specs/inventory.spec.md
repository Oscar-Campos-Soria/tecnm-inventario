# Spec UI — Levantamiento físico

Contrato backend: ../../../../../backend/Modules/InventorySessions/specs/inventory.spec.md

## Propósito
Contar físicamente los equipos de un área, cerrar el conteo y conciliar las diferencias una por una.

## Rutas y permisos
- `/inventory` (menú "Levantamiento", grupo Equipos, orden 35): requiere `inventory.manage`.
- `/inventory/:sessionId`: escaneo (conteo abierto) o conciliación (cerrado); mismo permiso.
- Conciliar usa además movimientos (`assets.move`, motivo `AJUSTE_INVENTARIO`) e incidentes (`incidents.create`, tipo `ROBO_EXTRAVIO`).

## Flujos
- Lista de conteos con avance y paginación; "Nuevo conteo" pide nombre (máx. 150) y área.
- Registrar equipo: escribir o escanear el código (QR o barras con `CameraScanner`, solo si el navegador soporta `BarcodeDetector`) y pulsar "Registrar".
- Renglones en páginas de 50, ordenados por resultado (pendientes primero); el filtro y la página los resuelve el servidor. El avance y los totales son del conteo completo.
- Por renglón: "Sí está" (pendiente o no encontrado; lo registra en su ubicación esperada) y "No está".
- Cerrar el conteo (con confirmación) y cancelarlo con motivo.
- Conciliación: por cada diferencia, ajustar ubicación, reportar faltante (crea incidente) o "Sin cambio".

## Reglas de UI
- Nuevo conteo sin nombre o área: "Ponle nombre y elige qué área se va a contar."; el botón muestra "Abriendo…".
- "Registrar" se deshabilita sin código o mientras escanea; el resultado se muestra como acierto, aviso o error.
- Cancelar exige motivo de al menos 5 caracteres.
- Cada ajuste se confirma por separado y se bloquea mientras se aplica; "Quedan N diferencia(s) por resolver".
- Un 409 al cerrar, cancelar o ajustar muestra un mensaje de versión.
- Estados: "Cargando conteo…", "Aún no hay conteos…" y "No se pudo cargar el conteo." (también no encontrado).

## Criterios de aceptación
- [ ] Un conteo nuevo aparece en la lista con su avance.
- [ ] Un código inexistente o repetido muestra la retroalimentación correspondiente.
- [ ] Cerrar pide confirmación y cancelar sin motivo válido lo impide.
- [ ] Cada diferencia se resuelve individualmente y no se aplica dos veces.
- [ ] Sin `inventory.manage` no hay acceso a ninguna de las dos rutas.
