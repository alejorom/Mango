# CouponAPI: pruebas aisladas

Incremento autorizado: OpenSpec `establish-api-test-foundations`, tareas 4.1–4.5, decisiones D1–D7 y familia C. Base verificada el 2026-11-18: rama `feature/establish-api-test-foundations`, árbol limpio y HEAD `4171987c245e4f7d97e76f280699d64e7cbb95d3`. AuthAPI y ProductAPI se conservan sin cambios.

El proyecto usa net11.0, xUnit 2.9.3, runner 3.1.4, Test SDK 17.14.1 y EF InMemory 11.0.0. Referencia únicamente CouponAPI; Stripe.net 52.4.2 se obtiene transitivamente de esa API. No se actualizan paquetes productivos ni se depende de AuthAPI.

## Ejecución

Desde la raíz del repositorio con SDK 11.0.100:

```powershell
dotnet --version
dotnet sln Mango.sln list
dotnet restore Mango.Services.CouponAPI.Tests/Mango.Services.CouponAPI.Tests.csproj
dotnet test Mango.Services.CouponAPI.Tests/Mango.Services.CouponAPI.Tests.csproj --no-restore -c Release --filter Category=Unit --logger 'trx;LogFileName=coupon-unit.trx' --results-directory TestResults/CouponAPI
dotnet test Mango.Services.CouponAPI.Tests/Mango.Services.CouponAPI.Tests.csproj --no-restore -c Release --filter Category=Integration --logger 'trx;LogFileName=coupon-integration.trx' --results-directory TestResults/CouponAPI
dotnet test Mango.Services.CouponAPI.Tests/Mango.Services.CouponAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=coupon-all.trx' --results-directory TestResults/CouponAPI
dotnet test Mango.Services.CouponAPI.Tests/Mango.Services.CouponAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=coupon-repeat.trx' --results-directory TestResults/CouponAPI
openspec.cmd validate establish-api-test-foundations --strict
git diff --check
```

Los TRX quedan locales e ignorados por Git. Cada caso tiene exactamente una categoría Unit o Integration; no hay casos Infrastructure, skips ni pruebas dependientes de SQL, Azure o Stripe externos. La suite completa se puede ejecutar individualmente sin AuthAPI activo. No se ejecuta `dotnet test Mango.sln` ni ninguna suite del hardening.

Resultados del 2026-11-18 en Release, exit code 0; contadores comprobados directamente en los TRX:

| Ejecución | Descubiertos / ejecutados | Aprobados | Fallidos | Omitidos | TRX local |
|---|---:|---:|---:|---:|---|
| Unit | 12 / 12 | 12 | 0 | 0 | `coupon-unit.trx` |
| Integration inicial de 4.3 | 11 / 11 | 11 | 0 | 0 | `coupon-contract.trx` |
| Integration completa | 60 / 60 | 60 | 0 | 0 | `coupon-integration.trx` |
| Suite sin filtro | 72 / 72 | 72 | 0 | 0 | `coupon-all.trx` |
| Repetición sin filtro | 72 / 72 | 72 | 0 | 0 | `coupon-repeat.trx` |

Restore y compilación Release correctos. Se verificaron por inspección del csproj y solución la referencia única, net11.0, IsTestProject y las cuatro entradas ActiveCfg/Build.0 para Debug/Release. La solución añade únicamente seis líneas para el nuevo proyecto. La validación estricta OpenSpec y las revisiones de whitespace del diff y de archivos nuevos pasan. `git diff --exit-code 4171987` sobre las suites Auth/Product, sus APIs, CouponAPI y `openspec/specs` confirma ausencia de cambios en esas rutas.

## Matriz C: requisito → evidencia

| Requisito/spec `coupon-api` o decisión | Prueba | Evidencia y límite |
|---|---|---|
| Payload validation; D5 mínimo anotado | `CouponContractTests.AnnotationsEnforceImplementedBounds` | 9 casos: code null/vacío/blancos, descuento 0/negativo/0.009, mínimo negativo, 0.01/0 y valores interiores |
| Modelo y mapping vigente | `RealMappingPreservesEveryFieldInBothDirections` | Configuración real y los cuatro campos en ambas direcciones; sin esquema SQL |
| D4 seam Stripe antes de acciones persistentes | `SdkUsesLocalTransportAndDeserializesSyntheticCoupon` | SDK real, POST `/v1/coupons`, formulario con id/name/amount_off/currency y objeto sintético deserializado |
| D4 fail closed/restauración | `UnexpectedRequestFailsLocallyAndFinallyRestoresGlobalClient` | GET inesperado lanza localmente y restaura el cliente incluso al fallar |
| Retrieve all/by id/by code/casing | `ReaderRetrievesMappedCoupons` | 4 casos HTTP 200 con token CUSTOMER, DTO y DB intacta; sin llamadas Stripe |
| GET id/code y DELETE ausentes | `MissingCouponReturns404WithoutEffects` | 3 casos HTTP 404, sobre genérico, cero guardados y cero solicitudes Stripe |
| ADMIN CRUD | `AdminCreatesUpdatesDeletesWithExactLocalStripeRequests` | POST/PUT/DELETE 200; filas y campos persistidos, preservación de filas de control, 3 guardados, solo POST/DELETE llaman Stripe |
| Unhandled errors | `PersistenceFailureReturnsGeneric500WithoutEffects` | 3 escrituras con interceptor: HTTP 500, mensaje genérico sin detalle privado/tipo/stack, filas intactas y Stripe sin llamadas |
| JWT en cada endpoint | `EveryEndpointRejectsMissingOrInvalidJwtWithoutEffects` | 30 combinaciones: seis endpoints × ausente/firma/issuer/audience/expiración; HTTP 401 y challenge Bearer, DB intacta, cero intentos de guardar/Stripe |
| Rol ADMIN en escrituras | `ReaderCannotWriteAndCausesNoEffects` | POST/PUT/DELETE con CUSTOMER: HTTP 403 y ausencia de efectos |
| Validación automática POST/PUT | `InvalidAdminPayloadReturnsValidation400WithoutEffects` | 14 casos, HTTP 400 `application/problem+json`, error asociado al campo y ausencia de efectos |
| Bordes implementados 0.01 y 0 | `AnnotatedLowerBoundsAreAcceptedAndPersisted` | POST/PUT 200, DTO y DB; POST envía amount_off=1 en el transporte sintético |

## Aislamiento y límites

`CouponHttpHost` compone WebApplication en `127.0.0.1:0`, sin ejecutar Program.cs: controladores reales, AddControllers con serializador MVC predeterminado, mapping real, extensión productiva `AddAppAuthetication`, autorización y DbContext real sobre InMemory único por caso. Se limpian las fuentes de configuración y se usan únicamente claves JWT, issuer y audience sintéticos locales. No se leen secretos para configurar las pruebas. Se liberan host, HttpClient y contextos; los tiempos de inicio, parada y petición están acotados a 30 segundos. Cada raíz InMemory solo pertenece al caso y se libera con la fixture.

Los JWT se firman localmente, con claims sub/role, y se validan mediante el middleware real. El token expirado queda 15 minutos atrás para superar el clock skew productivo predeterminado. Las lecturas requieren autenticación sin rol ADMIN; no hay propiedad individual de cupones.

`StripeScope` guarda el cliente global, lo sustituye por StripeClient con `LocalStripeTransport` y lo restaura mediante Dispose ejecutado por el finally de `using`; también se prueba un finally explícito ante error. Todas las clases que usan Stripe pertenecen a la colección `Stripe serial`, con `DisableParallelization=true`. El transporte no construye ningún cliente de red: solo acepta método/ruta previamente encolados hacia `stripe.invalid`, devuelve JSON sintético y lanza ante solicitudes inesperadas o streaming. Se inspeccionan los formularios emitidos por el SDK. Esto demuestra serialización y deserialización local; no aceptación por Stripe, creación/eliminación de cupones reales ni atomicidad DB/Stripe. Producción guarda antes de llamar Stripe; PUT solo actualiza DB. No se refactoriza ni promete rollback distribuido.

Discrepancia ya aprobada en D5: la spec expresa descuento > 0, mientras CouponDto anota mínimo 0.01. Se caracteriza 0.009 como rechazado y 0.01 como aceptado; no se declara cumplimiento del intervalo abierto (0, 0.01). No se modifica la spec canónica ni producción. No se inventa un contrato 404 para PUT ausente, que no está seleccionado en este incremento.

InMemory no acredita SQL Server, collation, traducción relacional, migraciones, índices, transacciones ni concurrencia. El casing solo ejercita la expresión ToLower del controlador con InMemory. El host no verifica startup productivo, configuración real, Swagger, HTTPS ni migraciones. El fallo controlado cubre persistencia en escrituras, no todos los modos de fallo de consultas, Stripe o infraestructura. No se construye Azure Service Bus ni se solicitan cuentas, tenants o credenciales.

## Incidencias de herramientas

PowerShell bloquea el shim openspec.ps1 por ExecutionPolicy; se usa el ejecutable instalado openspec.cmd, sin cambiar políticas. El primer restore falló con NU1301 por restricción de sockets del sandbox; el restore autorizado fuera del sandbox pasó, sin cambiar fuentes NuGet ni configuración personal. La primera compilación del doble detectó el miembro adicional MakeStreamingRequestAsync del SDK; se implementó como rechazo local. Las ejecuciones posteriores verifican el doble completo.

Persisten avisos heredados NU1903 de AutoMapper 16.1.1 (GHSA-6vhm-j9h7-f9gh y GHSA-gpwp-5797-mjff), nulabilidad CS8600/CS8604/CS8618 y ApplyMigration sin uso CS8321 en producción. El runner también informa fallback a temporal privado por VSTEST_ARTIFACTS_DIRECTORY ausente. No se cambian versiones ni código productivo dentro de este incremento.
