# Plan de ejecución — Sistema de facturación electrónica (v2)

## 1. Resumen de lo que buscamos

Construir un sistema de facturación electrónica peruano, preparado desde el día uno para operar en modo multiempresa (SaaS o múltiples razones sociales), con:

- **Una aplicación de interfaz única** para web, Android e iOS, compartiendo la mayor cantidad práctica de código.
- **Una API central** para la lógica de negocio, seguridad, cálculo tributario, aislamiento por empresa y gestión de comprobantes.
- **Una base de datos centralizada** para empresas, usuarios, series, clientes, productos, comprobantes, sus estados y la cola persistente de emisión.
- **Un motor desacoplado de emisión y seguimiento** para generar XML UBL 2.1, firmarlos digitalmente, enviarlos mediante adaptadores intercambiables (SUNAT SOAP, OSE o SUNAT REST), interpretar respuestas CDR y generar representaciones impresas (PDF A4 y/o ticket térmico).
- **Un inicio controlado en SUNAT Beta**; no emitir en producción hasta validar reglas vigentes, certificados, credenciales y pruebas de concurrencia y recuperación.

**Alcance del MVP extensible:** emisión, consulta, descarga y **anulación normativa de los comprobantes emitidos** (facturas, boletas y **Resumen Diario `RC` de anulación con estado de ítem `3`** para poder corregir errores de boletas desde el primer día del piloto). En entregas posteriores se incorporan notas de crédito/débito, bajas adicionales, guías de remisión electrónicas (GRE), reportes avanzados e integraciones externas.

---

## 2. Tecnologías y decisiones arquitectónicas

- **Interfaz:** Expo + React Native + TypeScript, con React Native Web y Expo Router. Una sola base de código adaptable a móvil y navegador, ajustando vistas solo cuando la interacción lo exija. No se añade Next.js al inicio.
- **API:** C# con ASP.NET Core Web API (.NET 10 LTS, confirmando SDK instalado al iniciar), estructurada como **monolito modular**.
- **Base de datos y multiempresa:** SQL Server con Entity Framework Core y migraciones. **Soporte multiempresa nativo desde el diseño inicial** mediante `EmpresaId` en todas las tablas operativas, índices compuestos por tenant y *Global Query Filters* en EF Core. Aunque el piloto inicie con una sola empresa, la arquitectura queda lista para múltiples emisores sin refactorizaciones posteriores.
- **Control concurrente de correlativos:** tabla dedicada de `Series` con incremento atómico en SQL Server mediante transacciones cortas y bloqueo pesimista (`UPDLOCK, HOLDLOCK`). El correlativo se asigna una única vez al persistir el comprobante, nunca durante reintentos de envío.
- **Comunicación:** API REST documentada con OpenAPI consumida por web y móvil. La app cliente nunca accede directamente a SQL Server ni contiene credenciales de SUNAT.
- **Tareas de emisión y patrón Outbox:** worker .NET que procesa una tabla persistente de trabajos pendientes en SQL Server utilizando `UPDLOCK, READPAST`, garantizando idempotencia, reintentos controlados y ejecución segura incluso con múltiples instancias del worker.
- **Abstracción de transporte (SOAP / OSE / REST):** el motor de emisión se desacopla del canal de envío mediante contratos de transporte (`IProveedorEnvioCpe` y adaptadores dedicados):
  - **Adaptador SUNAT SOAP:** WS-Security y envío de ZIP Base64 para facturas, boletas, notas, resúmenes y bajas.
  - **Adaptador OSE:** canal SOAP/HTTPS intercambiable por configuración de empresa cuando se opere mediante un Operador de Servicios Electrónicos.
  - **Adaptador SUNAT REST (OAuth2):** preparado en la arquitectura para Guías de Remisión Electrónica (GRE) con `client_id`, `client_secret`, token JWT y consulta asíncrona por ticket.
- **Archivos:** XML, CDR y PDF almacenados en repositorio privado de archivos; SQL Server conserva únicamente metadatos, hashes y rutas/referencias.
- **Calidad:** pruebas .NET con xUnit (dominio, cálculo, firma XML, concurrencia e integración); validación de tipos y empaquetado cliente (`tsc --noEmit`, `expo export`); pruebas E2E web con Playwright.

---

## 3. Estructura inicial del repositorio

```text
facturacion-sunat/
├── apps/
│   └── client/                 # Expo: Android, iOS y web
├── backend/
│   ├── Api/                    # ASP.NET Core REST (monolito modular)
│   ├── Application/            # Casos de uso, validadores y contratos
│   ├── Domain/                 # Entidades, reglas tributarias y estados
│   ├── Infrastructure/         # EF Core, SQL Server, firma XML, adaptadores SOAP/OSE/REST
│   ├── Worker/                 # Procesador Outbox, reintentos y consultas de estado
│   └── Tests/                  # Pruebas unitarias, integración y concurrencia
├── database/                   # Scripts de referencia, catálogos SUNAT y datos semilla
├── docs/                       # Requisitos, ADRs, contratos OpenAPI y operación
├── spikes/
│   └── sunat-beta-ubl/         # Prueba técnica temprana de XML + firma + envío Beta
├── tests/
│   └── e2e/                    # Flujos web de extremo a extremo (Playwright)
└── README.md
```

---

## 4. Fases detalladas y criterios de salida

### Fase 0 — Definir alcance y reglas del producto

1. Confirmar el modelo operativo inicial (piloto con una empresa o varias desde el día uno), manteniendo la base multiempresa en el diseño técnico.
2. Identificar roles iniciales por empresa: administrador de sistema, administrador de empresa, emisor y consulta.
3. Cerrar el alcance exacto del MVP:
   - Emisión y consulta de **Factura** y **Boleta**.
   - **Anulación de boletas vía Resumen Diario (`RC`, estado de ítem `3`)** y definir si la **Comunicación de Baja (`RA`)** para facturas entra en el MVP o en la primera entrega de Fase 7.
   - Descarga de XML, CDR y representación impresa.
4. Definir decisiones operativas clave para Perú antes de diseñar pantallas:
   - Canal de envío inicial: **directo a SUNAT** o **mediante OSE**.
   - Formatos de representación impresa en el MVP: **solo PDF A4** o **PDF A4 + ticket térmico (80 mm / 58 mm)**.
   - Inclusión de **consulta de RUC/DNI** en el MVP para minimizar errores de digitación.
5. Separar funciones de etapas posteriores: notas de crédito/débito, resúmenes diarios de declaración masiva (si aplican), guías de remisión (GRE), reportes avanzados e integraciones externas.
6. Documentar reglas de numeración, series, moneda, impuestos (IGV, exonerado, inafecto, gratuito, ICBPER si aplica), descuentos, redondeos, clientes y productos, validándolas con la normativa SUNAT vigente y asesoría tributaria.
7. Convertir cada necesidad en requisitos verificables y criterios de aceptación.

**Salida:** alcance del MVP aprobado, decisiones de canal (SUNAT/OSE), formatos de impresión, consulta RUC/DNI y reglas tributarias documentadas. No se codifican reglas fiscales basadas únicamente en supuestos.

---

### Fase 1 — Reconciliar y aprovechar el material existente

1. Utilizar el proyecto previo y documentación revisada exclusivamente como **referencia funcional**; no trasladar código Laravel directamente a C#.
2. Inventariar rutas, tipos de comprobantes, catálogos, campos, estados y códigos de respuesta presentes en el material y colecciones Postman.
3. Contrastar documentación y ejemplos con especificaciones UBL 2.1 y validaciones vigentes de SUNAT antes de fijar contratos XML o reglas de negocio.
4. Revisar informes internos frente al código real para descartar hallazgos obsoletos.
5. Detectar secretos, credenciales SOL, certificados o datos personales en archivos de referencia; nunca copiarlos a la nueva solución y rotar los reales si siguen activos.
6. Registrar cada requisito con su evidencia funcional y caso de prueba futuro.

**Salida:** inventario funcional trazable y lista de material reutilizable u obsoleto, libre de credenciales, certificados o datos reales.

---

### Fase 2 — Arquitectura, UX y contratos

1. Diseñar módulos de dominio: empresas (tenants), usuarios y permisos, series y correlativos, clientes, productos, comprobantes, resúmenes/anulaciones, motor de emisión, documentos adjuntos y auditoría.
2. Definir el modelo relacional multiempresa desde el inicio:
   - Columna `EmpresaId` e índices compuestos en todas las entidades operativas.
   - Tabla `Series` con clave única `(EmpresaId, TipoComprobante, Serie)` y contador de correlativo para control concurrente.
   - Tabla `OutboxEmision` para encolamiento persistente de comprobantes y resúmenes diarios.
3. Diseñar la **abstracción de transporte** (`IProveedorEnvioCpe` y contratos de respuesta normalizados) separando:
   - Implementación SOAP (SUNAT directo y OSE por configuración de tenant).
   - Extensión futura REST/OAuth2 para GRE, sin alterar la máquina de estados del worker.
4. Definir la máquina de estados consistente para comprobantes y resúmenes: `Borrador`, `PendienteEnvio`, `EnProceso`, `Aceptado`, `AceptadoConObservaciones`, `Rechazado`, `ErrorComunicacion` y `Anulado` (con trazabilidad de ticket en envíos asíncronos).
5. Diseñar navegación, flujos UX y pantallas adaptables a móvil, tablet y escritorio: inicio de sesión, selección/configuración de empresa, series, clientes, productos, emisión, anulación de boleta (resumen diario) y descargas.
6. Definir especificación OpenAPI inicial, contratos de error, permisos por rol/tenant, límites de carga y auditoría.

**Salida:** arquitectura aprobada (incluyendo multiempresa, bloqueo de correlativos y adaptadores de transporte), flujo UX aprobado y contrato OpenAPI inicial.

---

### Fase 3 — Monorepo, entorno de desarrollo y spike temprano en SUNAT Beta

1. Crear la estructura del monorepo separando cliente, API, capas de backend, worker, pruebas, documentación y carpeta de spike.
2. Configurar repositorio, estilo de código, análisis estático, variables por entorno y gestión de secretos fuera del repositorio.
3. Crear la app Expo y comprobar su arranque en navegador y dispositivo/emulador móvil.
4. Crear la API ASP.NET Core con OpenAPI, ruta de salud y conexión local a SQL Server con migraciones de EF Core.
5. **Spike técnico temprano en SUNAT Beta (1 a 2 días, compuerta obligatoria antes de Fase 4):**
   - Construir un proyecto mínimo aislado (`spikes/sunat-beta-ubl`) en .NET que genere un XML UBL 2.1 mínimo válido de Factura y Boleta.
   - Firmar el XML con `SignedXml` validando los puntos críticos en .NET: inserción exacta de `ds:Signature` dentro de `ext:ExtensionContent`, `PreserveWhitespace = true`, codificación UTF-8 sin BOM y digest/algoritmos admitidos por SUNAT.
   - Empaquetar el XML en ZIP, enviarlo al endpoint SOAP de **SUNAT Beta** con credenciales de prueba (`MODDATOS`) y recibir/descomprimir un **CDR real aceptado**.
   - Probar además el envío de un **Resumen Diario (`RC`) de anulación de boleta** en Beta y la consulta de ticket (`getStatus`).
   - Documentar hallazgos, namespaces exactos y restricciones técnicas como insumo directo para la Fase 5.
6. Configurar integración continua mínima (`dotnet build`, `dotnet test`, `tsc --noEmit`).

**Salida:** plantilla ejecutable (web, móvil, API, SQL Server), CI básico en verde y **prueba de concepto verificada con CDR real en SUNAT Beta** para emisión y anulación de boleta.

---

### Fase 4 — Base de datos, identidad multiempresa y configuración de emisor

1. Implementar migraciones iniciales de EF Core para: `Empresas`, `Usuarios`, `UsuarioEmpresas` (roles por empresa), `Series`, `Clientes`, `Productos`, `ConfiguracionTributaria` y tablas de auditoría.
2. Implementar aislamiento multiempresa en servidor mediante contexto de tenant resuelto desde el token autenticado y *Global Query Filters* de EF Core, garantizando imposibilidad de lectura o escritura cruzada entre empresas.
3. Implementar restricciones de integridad: índices únicos compuestos por `EmpresaId` (RUC, series, documentos de clientes, códigos de productos) y campos de auditoría.
4. Implementar autenticación y autorización (contraseñas con hash estándar, tokens protegidos, refresco controlado y límite de intentos).
5. Implementar mantenimiento de empresas, series (prefijos `Fxxx`, `Bxxx` y correlativo inicial), clientes y productos con validación estricta en servidor.
6. Implementar almacenamiento cifrado de certificados digitales (`.pfx`/`.p12`), clave privada, credenciales SOL/OSE y configuración del proveedor de transporte por empresa, sin texto plano en base de datos ni exposición en logs.

**Salida:** gestión multiempresa operativa, aislamiento verificado por pruebas automatizadas y administración completa de series, clientes, productos y configuración tributaria.

---

### Fase 5 — Motor de comprobantes, concurrencia y emisión (MVP)

1. Implementar reglas de dominio y motor de cálculo en servidor para facturas y boletas (cantidades, valores unitarios, IGV, descuentos, moneda, redondeos y totales) validado contra casos aprobados.
2. Implementar **asignación concurrente de correlativos** en SQL Server:
   - Transacción corta que bloquea la fila de la serie activa con `UPDLOCK, HOLDLOCK`, incrementa el correlativo, persiste el comprobante con clave única `(EmpresaId, TipoComprobante, Serie, Correlativo)` e inserta el registro en `OutboxEmision` de forma atómica.
   - Si ocurre un fallo posterior al enviar a SUNAT, el correlativo nunca se recalcula ni se duplica.
3. Implementar generación de XML UBL 2.1 y firma digital reutilizando las convenciones verificadas en el spike de Fase 3, con validación estructural previa al envío.
4. Implementar los **adaptadores de transporte** bajo `IProveedorEnvioCpe`:
   - Adaptador **SUNAT SOAP** (emisión síncrona `sendBill`, envío de resúmenes `sendSummary`, consulta de ticket `getStatus` y consulta de estado `getStatusCdr`).
   - Adaptador **OSE** configurable por empresa (si el alcance definido en Fase 0 lo requiere).
   - Dejar registrada la interfaz y contrato base para el futuro adaptador **REST/OAuth2** de GRE.
5. Implementar el **Worker Outbox**:
   - Lectura de trabajos pendientes en SQL Server usando `UPDLOCK, READPAST` para evitar doble procesamiento en escenarios multi-instancia.
   - Reintentos con *backoff* exponencial solo ante errores técnicos o indisponibilidad, distinguiéndolos estrictamente de rechazos tributarios (que no se reintentan ciegamente).
   - Recuperación ante cortes de red mediante consulta de estado (`getStatusCdr` o `getStatus`) antes de decidir cualquier reenvío.
6. Implementar **anulación de boletas en el MVP mediante Resumen Diario (`RC`)**:
   - Generación y firma de Resumen Diario con estado de ítem `3` (Anulado) para boletas previamente emitidas.
   - Envío asíncrono, persistencia del número de ticket, sondeo controlado en el worker hasta obtener el CDR y actualización del estado de la boleta a `Anulado`.
7. Interpretar códigos CDR/SUNAT para mostrar mensajes claros al usuario, guardando el detalle técnico sanitizado para soporte.
8. Generar representaciones impresas (PDF A4 y ticket térmico si se aprobó en Fase 0), almacenar XML/CDR/PDF en repositorio privado y habilitar descargas autorizadas por tenant.

**Salida:** flujo completo probado en SUNAT Beta para emisión de factura, emisión de boleta, **anulación de boleta por Resumen Diario**, consulta de estado y descarga de XML/PDF/CDR, sin duplicados ante reintentos ni colisiones concurrentes.

---

### Fase 6 — Interfaz web y móvil

1. Construir autenticación, selector de empresa activa (para usuarios con acceso a más de un tenant) y pantallas de configuración de emisor, certificados y series.
2. Implementar mantenimiento de clientes (con consulta RUC/DNI si entró en el MVP) y productos con validación compartida.
3. Construir el formulario de emisión de factura y boleta optimizado para escritorio y móvil, mostrando cálculos verificados y selección de serie permitida.
4. Construir historial de comprobantes con búsqueda, filtros por estado/fecha/serie y paginación adecuada por plataforma.
5. Construir vista de detalle del comprobante con línea de estados, mensajes comprensibles de SUNAT/CDR, descarga/impresión de XML/PDF/CDR y acción guiada de **anulación de boleta** (con seguimiento del estado del Resumen Diario).
6. Adaptar tablas, navegación, teclado y gestos por plataforma cuando el diseño compartido no sea óptimo.
7. Manejar red lenta, estados de carga, expiración de sesión y respuestas parciales sin simular éxito ante errores de la API.

**Salida:** todos los flujos del MVP (emisión, consulta, descarga y anulación de boleta) funcionan en web y móvil contra la misma API, sin credenciales SUNAT en el cliente y sin desbordamientos visuales.

---

### Fase 7 — Extensión funcional por etapas

Una vez aprobado el MVP en piloto, incorporar cada capacidad como entrega independiente con sus propios requisitos, endpoints, vistas y pruebas:

1. **Notas de crédito y débito** vinculadas a facturas y boletas (validando tipos de motivo SUNAT).
2. **Comunicación de Baja (`RA`)** para facturas y notas relacionadas (si no se incluyó en el MVP) y resúmenes diarios adicionales según régimen operativo.
3. **Guías de Remisión Electrónica (GRE — Remitente/Transportista):** implementación del **adaptador REST con OAuth2** sobre la abstracción de transporte creada en Fase 2/5, gestión de tokens JWT y consulta de tickets.
4. **Reportes contables y exportaciones** (registro de ventas, exportaciones estructuradas para contabilidad/SIRE e integraciones externas).

Cada funcionalidad pasa por SUNAT Beta y pruebas automatizadas antes de habilitarse en producción.

---

### Fase 8 — Seguridad, concurrencia, calidad y validación

1. Pruebas unitarias de cálculo tributario, generación UBL 2.1, firma XMLDSig, máquina de estados e interpretación de CDR.
2. Pruebas de integración contra SQL Server real verificando aislamiento multiempresa (*Global Query Filters* y autorización cruzada entre tenants).
3. **Pruebas específicas de concurrencia y resiliencia:**
   - Emisión concurrente (al menos 10 solicitudes simultáneas sobre la misma serie) verificando correlativos estrictamente consecutivos, sin huecos inesperados ni colisiones.
   - Ejecución simultánea de dos instancias del worker validando que `UPDLOCK, READPAST` impide envíos duplicados.
   - Simulación de corte de red inmediatamente después del envío SOAP, verificando que el worker recupera el resultado mediante consulta de estado (`getStatusCdr` / `getStatus`) sin duplicar el comprobante.
4. Pruebas E2E en web (Playwright) y pruebas funcionales en móvil cubriendo emisión, anulación de boleta y descargas.
5. Revisión de seguridad: cifrado de certificados y claves SOL, ausencia de secretos en logs, control de permisos por rol/empresa, límites de tasa, auditoría y copias de seguridad.
6. Verificación de tiempos de respuesta e índices SQL Server para el volumen proyectado inicial.

**Salida:** suite de pruebas (unitarias, integración, concurrencia y E2E) en verde, riesgos residuales documentados y procedimientos de recuperación validados. Estos controles refuerzan la calidad técnica, pero **no equivalen a una certificación ISO**.

---

### Fase 9 — Despliegue y operación

1. Definir infraestructura, dominio, TLS/HTTPS, almacenamiento privado de XML/CDR/PDF y políticas de retención normativa de comprobantes.
2. Separar completamente bases de datos, almacenamiento, certificados y variables por entorno (desarrollo, pruebas/Beta y producción) aplicando mínimo privilegio.
3. Preparar despliegue versionado y reproducible de API, worker, app web y migraciones EF Core, con plan probado de reversión.
4. Configurar observabilidad: errores estructurados, métricas de cola Outbox, latencia de SUNAT/OSE, tasa de rechazos y alertas operativas (filtrando secretos y datos personales innecesarios).
5. Establecer backups automatizados de SQL Server y del almacenamiento de archivos, pruebas periódicas de restauración y protocolo de incidentes ante caídas de SUNAT.
6. Publicar versiones controladas de la app web y móvil, validando compatibilidad de contratos API.
7. Ejecutar un piloto limitado y monitoreado; auditar resultados contables y operativos antes de habilitar producción general.

**Salida:** entorno productivo auditable, monitoreado y recuperable, con autorización explícita previa al uso de credenciales reales de SUNAT.

---

## 5. Hitos y puertas de aprobación

1. **Alcance y reglas aprobados (fin Fase 0–1):** MVP cerrado (incluyendo anulación de boletas, canal SUNAT/OSE, impresión y consulta RUC/DNI) y normativa contrastada.
2. **Arquitectura y contratos aprobados (fin Fase 2):** diseño multiempresa, bloqueo de correlativos, abstracción SOAP/OSE/REST y OpenAPI validados.
3. **Riesgo SUNAT mitigado (fin Fase 3):** monorepo operativo y **spike exitoso en SUNAT Beta** con CDR real de factura, boleta y resumen de anulación.
4. **Motor y concurrencia aprobados (fin Fase 5):** emisión, anulación de boletas, Outbox y correlativos concurrentes comprobados en Beta.
5. **Interfaz aprobada (fin Fase 6):** flujos completos validados en web y móvil.
6. **Seguridad y resiliencia aprobadas (fin Fase 8):** pruebas de aislamiento multiempresa, concurrencia, cortes de red y auditoría de secretos en verde.
7. **Producción autorizada (fin Fase 9):** piloto cerrado sin bloqueantes y autorización formal para emitir con certificados reales.

---

## 6. Supuestos y límites del plan

- El MVP apunta a normativa SUNAT de Perú con emisión de factura/boleta y anulación de boleta por Resumen Diario (`RC`); las notas, bajas adicionales y GRE ingresan por etapas en Fase 7.
- El diseño multiempresa se adopta desde el inicio por su bajo costo temprano y alto retorno; el número de empresas activas en el piloto se decide en Fase 0.
- El proveedor cloud, servicio de consulta RUC/DNI y formato de impresión térmica se confirman al cerrar la Fase 0 según presupuesto y tipo de cliente piloto.
- Las validaciones XML, catálogos y obligaciones tributarias vigentes deben confirmarse contra documentación oficial de SUNAT al momento de ejecutar cada fase.
- Este documento define el plan técnico y de control; la implementación inicia únicamente cuando se confirme el arranque.