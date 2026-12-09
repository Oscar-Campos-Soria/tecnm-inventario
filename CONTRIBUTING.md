# Contribuir al inventario TecNM

Flujo de trabajo adoptado del [template institucional TecNM](https://github.com/RubenTecNM/TecNM_Project_Template): ODD
(Organic Driven Development) organiza el trabajo y SDD (specs) define qué debe cumplir el resultado. Las reglas
obligatorias del proyecto están en [AGENTS.md](AGENTS.md); esta guía no las sustituye.

## Camino rápido

1. Revisar `git status` y la rama. Leer [README.md](README.md), [AGENTS.md](AGENTS.md),
   [BACKEND_ARCHITECTURE.md](BACKEND_ARCHITECTURE.md) o [FRONTEND_ARCHITECTURE.md](FRONTEND_ARCHITECTURE.md), y la spec
   del módulo en `backend/Modules/<Modulo>/specs/` (las transversales, en [specs/](specs/)). Para backend y frontend,
   leer también [backend/AGENTS.md](backend/AGENTS.md) y [frontend/AGENTS.md](frontend/AGENTS.md).
2. Definir objetivo, alcance y resultado comprobable. Explorar código y documentación; preguntar lo que cambie
   comportamiento, datos o contratos.
3. Proponer el diseño y esperar aprobación antes de código de negocio nuevo (regla 1 de AGENTS.md).
4. Actualizar la spec y hacer el cambio mínimo: código, contrato, README del módulo y scripts juntos.
5. Verificar con evidencia (abajo) y reportar: qué se hizo, archivos, build/tests, evidencia SQL, Hecho / Pendiente /
   Riesgos.

## Flujo ODD con SDD

- **Autorizar.** Investigar y proponer es de solo lectura. Commits, push, PR, borrados y operaciones sobre bases reales
  requieren autorización explícita.
- **Explorar.** El código actual y sus specs dicen qué existe; un plan en [plans/](plans/) no prueba que algo esté hecho.
  Si código y documentación discrepan, aclararlo antes de cambiar comportamiento.
- **Especificar.** Requisitos, endpoints, permisos y criterios de aceptación en `backend/Modules/<Modulo>/specs/<modulo>.spec.md` (transversales: `specs/`); detalle de
  pantallas en `frontend/src/modules/<modulo>/README.md`. Para aclarar decisiones de producto se recomienda la skill
  `grilling` ([instalación](#skill-grilling)); si no está, preguntar igual.
- **Implementar.** Reutilizar lo existente (`Modules/<Modulo>/<Modulo>Service`, `IValidationRunner`, `ITransactionRunner`, `IAuditLogService`,
  componentes de `frontend/src/shared`). Sin librerías nuevas sin aprobación.
- **Dar seguimiento.** Para trabajo extenso o que necesite continuidad entre sesiones, copiar
  [odd/tasks/TEMPLATE.md](odd/tasks/TEMPLATE.md) a `odd/tasks/<trabajo>.md` ([odd/README.md](odd/README.md)).
- **Cerrar.** Separar lo comprobado de lo supuesto; un build no es una prueba funcional.

## Skill grilling

`grilling` aclara decisiones de producto, reglas de negocio y contratos antes de escribir una spec: se investigan primero
los hechos y se pregunta solo lo pendiente. Se omite si el cambio es simple y claro. Instalación:
`npx skills add https://github.com/mattpocock/skills --skill grilling`. Si no está disponible, informarlo y aclarar las
decisiones igualmente con el responsable.

## Verificación por alcance

Desde la raíz del repositorio:

| Alcance | Comprobaciones |
| --- | --- |
| Solo documentación | Enlaces y rutas, comandos contra la configuración real, `git diff --check` |
| Backend | Borrar `backend/bin` y `backend/obj`, `dotnet restore` y `dotnet build backend/TecnmInventario.slnx`; `dotnet test backend/TecnmInventario.slnx --filter "Category!=Integration&Category!=Eval&Category!=EvalEngine"`; reiniciar la API (puerto 5112) |
| Persistencia | Script idempotente en `scripts/` registrado en [scripts/README.md](scripts/README.md), ejecutado dos veces en la BD de desarrollo; `database.sql` actualizado; integración con `--filter "Category=Integration"` (Docker) |
| Frontend | `npm --prefix frontend run build` y `npm --prefix frontend run lint` |
| API | `curl` a los endpoints tocados con cada rol relevante, estado final en BD y filas de `audit_log` |

Comprobación HTTP básica con la API arriba:

```bash
curl -s http://localhost:5112/api/health            # 200 {"status":"ok","database":"ok"}
curl -s -o /dev/null -w '%{http_code}\n' http://localhost:5112/api/no-existe   # 404
```

## Seguridad y operaciones

- Nunca subir secretos, `.env`, contraseñas, claves de API, certificados ni respaldos (`database/.env*`,
  `database/certs/`, `database/backups/` están fuera de Git).
- Datos de prueba: usuarios y activos `zz_*` / `ZZ-*` / `TEC-PRUEBA-*` en la BD de desarrollo; se desactivan, no se
  borran (los referencia `audit_log`). Registrar en AGENTS.md los que se creen.
- Conservar cambios ajenos a la tarea; no usar operaciones Git que los descarten.

## Contribuciones desde un fork

Rama de trabajo propia, commits enfocados (sin `Co-Authored-By` de herramientas), PR hacia la rama base describiendo
problema, alcance, verificaciones, cambios de contrato o persistencia y scripts a ejecutar.
