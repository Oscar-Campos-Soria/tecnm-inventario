# Respaldos: pruebas de fallos reales (Task 11)

Corrida del 2026-12-15 en Windows 11 con Docker Desktop. Plan: `plans/2026-12-14-respaldos-programados.md`, Task 11.

**Instalación de prueba:** copia del repositorio con compose propio (`name: tecnm-fallos`, API solo en `127.0.0.1:6910`),
base copiada de desarrollo (220 MB, 100,018 activos) y hasta 2,504 documentos (~2.4 GB). El compose de producción fija
`name: tecnm-prod`: una copia sin cambiar ese nombre actuaría sobre producción.

## Resultados

| Caso | Cómo se provocó | Resultado |
|---|---|---|
| Corte del proceso | Terminar `tecnm backup run --force` a 1, 3 y 5 s y otra vez publicando documentos | Ningún punto a medias; la corrida siguiente terminó y `verify --full` quedó limpio. Lo ya publicado se reutilizó |
| Unidad que desaparece | Unidad `subst` quitada con 308 documentos copiados (no es una USB real) | Ningún manifiesto en el segundo; el respaldo siguiente salió bien con la copia `pendiente`; al volver, `sync` terminó |
| Carpeta de red caída | Recurso SMB en un contenedor, desconectado a media copia | Salió a los 124 s sin punto a medias; respaldo con la red caída: 34 s, copia `pendiente`; al volver, 7 puntos copiados |
| Destino lleno | Recurso SMB de 50 MB | `plan set` lo rechaza; forzado en el archivo: `sin espacio: faltan 2741 MB`, ningún dato escrito, principal intacto |
| Corrupción | Byte cambiado en un documento, `base.dump` y `manifiesto.json` truncados en el principal | `sync` no copió el daño; `verify --full` reparó todo igual al segundo y dejó 3 archivos en `cuarentena/` |
| Carpeta equivocada | Carpeta con archivos ajenos y unidad inexistente | Rechazadas sin guardar el plan; carpeta ajena sin cambios |
| Dos a la vez | Dos manuales y una programada | La programada se omite; la segunda manual espera su turno (hasta 10 min) y termina |
| Restaurar sin el principal | Principal renombrado, 600 documentos borrados y uno ajeno agregado | Restauró desde el segundo en 59 s; documentos idénticos por SHA-256 |
| Prueba de restauración | Punto sano y punto con el dump truncado | Sano: 21.7 s, bien. Dañado: sale con 1 y `tecnm status` lo avisa |
| Consumo | 500 documentos nuevos (500 MB) con prioridad baja | API: mediana 3 ms en reposo y durante el respaldo (p95 22 y 24 ms), 0 errores en 216 consultas. `tecnm`: 75 MB de RAM como máximo |

Después de restaurar, la base no es idéntica al dump, y es correcto: se aplican los scripts de la versión actual
(columnas, permisos, `notifications`) y la API cierra tickets vencidos (200, firmados por `system`). Comparadas las 56
tablas del dump, solo cambiaron `audit_log`, `permissions`, `role_permissions`, `tickets` y `ticket_comments`.

## Fallos encontrados y corregidos

- `tecnm backup verify` revisaba solo el principal: con el segundo destino dañado respondía que todo estaba bien. Ahora
  revisa y repara los dos, y sale con 1 si uno no se pudo revisar.
- `tecnm backup sync` a mano no quedaba en el historial (la copia seguía como pendiente) y salía con 0 aunque hallara
  daños. Ahora usa el mismo camino que la tarea programada.

## Pendiente

- [ ] USB real desconectada durante `tecnm backup sync`.
- [ ] Apagón: apagar a la fuerza una máquina virtual o un equipo de prueba durante `tecnm backup run`, y comprobar que la
  tarea programada corre al encender.
- [ ] Aviso de copia atrasada: el plan no admite 0 días, así que no se simuló; lo cubren las pruebas unitarias del panel.

## Observaciones

- Un proceso cortado deja sus temporales en `.tmp/` hasta 24 h (aquí, unos 800 MB).
- `tecnm backup list` solo lee manifiestos: un documento dañado se ve como `ok` hasta correr `verify --full`.
- La segunda corrida manual espera sin mostrar ningún mensaje.
