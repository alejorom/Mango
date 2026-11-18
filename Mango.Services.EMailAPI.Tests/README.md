# EMailAPI: pruebas aisladas

Incremento autorizado: OpenSpec `establish-api-test-foundations`, tareas 6.1–6.5, decisiones D1–D7 y familia E. Base verificada el 2026-11-18: rama `feature/establish-api-test-foundations`, árbol inicialmente limpio y commit OrderAPI.Tests `feb3f806090eb62c4119f55aa3dedcae356c0c36`.

El proyecto usa net11.0, Test SDK 17.14.1, xUnit 2.9.3, runner 3.1.4 y EF Core InMemory 11.0.0. Referencia exclusivamente a EMailAPI, con ese casing; Newtonsoft.Json 13.0.4 llega transitivamente desde su API. La solución agrega una sola entrada y sus configuraciones Debug/Release Any CPU. No se actualizan paquetes existentes.

## Matriz E → pruebas

Fuente canónica: `openspec/specs/email-api/spec.md`. Los nombres siguientes son métodos del proyecto de pruebas.

| Tarea / requisito o símbolo real | Prueba | Evidencia y límite |
|---|---|---|
| 6.1 / csproj y solución | Restore y revisión de solución | TFM, paquetes D2, referencia exclusiva a EMailAPI y registro único; no se crea un host HTTP |
| 6.2 / Consume cart notification messages; CartDto/CartHeaderDto/CartDetailsDto/ProductDto | NotificationContractTests.CartPayloadDeserializesHeaderDetailsProductsAndNullProduct | JSON sintético UTF-8 deserializado con Newtonsoft; campos de cabecera, detalles y producto, cantidades y Product=null. No ejecuta callback del broker |
| 6.2 / Consume user registration notifications | NotificationContractTests.RegistrationPayloadIsAJsonString | Email deserializado como string JSON, no como objeto. Sin consumir RegisterUserQueue |
| 6.2 / Consume order placement notifications; RewardsMessage | NotificationContractTests.OrderPayloadDeserializesRewardsMessageFields | OrderId, UserId y RewardsActivity desde JSON sintético. Sin recibir desde tópico/suscripción |
| 6.3 / Consume cart notification messages; EmailService.EmailCartAndLog | EmailNotificationTests.CartPersistsRecipientTotalValidItemsAndOmissionNotice | Tres casos con cero/uno/dos productos nulos. Se guardan destinatario del carrito, total recibido, ítems válidos con sus cantidades y aviso con contador; cero filas previas y una posterior, ID y fecha acotada |
| 6.3 / Consume user registration notifications; RegisterUserEmailAndLog | EmailNotificationTests.RegistrationPersistsCurrentFixedRecipientAndEmailInMessage | Contenido con email de registro y destinatario fijo actual, una fila con fecha/ID. No acredita envío al usuario |
| 6.3 / Consume order placement notifications; LogOrderPlaced | EmailNotificationTests.OrderPersistsCurrentFixedRecipientAndOrderId | Contenido con OrderId y destinatario fijo actual, una fila con fecha/ID. Sin SMTP |
| 6.3 / Audit log persistence; LogAndEmail/EmailLogger | EmailNotificationTests.SeparateNotificationsAppendAuditRowsAndFixturesRemainIsolated | Tres eventos secuenciales generan tres filas/IDs distintos, contenido/destinatarios/fechas comprobados. Otra fixture permanece vacía; no es prueba de concurrencia ni idempotencia |
| 6.4 / Audit log persistence: Logging failure; LogAndEmail | EmailPersistenceFailureTests.SaveFailureLogsOriginalExceptionAndRecipientThenPropagatesWithoutRow | Tres casos, cart/registration/order. SaveChangesAsync falla mediante interceptor; cero filas, una tentativa asíncrona, logging Error con excepción original, plantilla y Email estructurado; propagación de la misma excepción. No acredita ack, reintento ni dead-letter |

## Composición y límites

EmailFixture construye EmailService real con opciones DbContextOptions<AppDbContext> InMemory y un ILogger local que captura sus entradas. Comparte exactamente esas opciones y la raíz de base con el contexto de inspección: EmailService crea y libera sus propios contextos en cada LogAndEmail. Cada caso usa nombre/raíz de base únicos y elimina su base al disponer la fixture; no hay persistencia compartida entre casos. La inspección usa contextos separados sin tracking y comprueba filas/campos reales.

Los contratos Newtonsoft se prueban por separado de las llamadas directas al servicio. No se construyen AzureServiceBusConsumer, ServiceBusClient ni processors; no se usa reflection para invocar callbacks privados. Tampoco se arranca Program.cs, UseAzureServiceBusConsumer ni migraciones. No se consumen appsettings, variables de configuración o secretos reales, ni se solicitan cuentas o tenants. No hay llamadas a Azure, Stripe, otras APIs o SMTP.

EMailAPI no contiene controladores ni endpoints de negocio propios. No se agregan endpoints, host, pruebas HTTP ni políticas JWT/roles/propiedad inexistentes. Program.cs registra infraestructura MVC y llama MapControllers, pero este incremento no ejecuta ni certifica su startup/rutas, que también activa migraciones y consumidores. El servicio solo registra notificaciones: la persistencia no prueba envío de email ni entrega al destinatario.

InMemory no acredita esquema SQL Server, migraciones, constraints, traducción SQL, transacciones, durabilidad ni concurrencia. El interceptor induce el fallo antes de guardar; demuestra el catch/log/rethrow de EmailService y ausencia de filas, no todos los modos de fallo de SQL. La suite no acredita recepción desde colas/tópicos, deserialización en callbacks reales, CompleteMessageAsync, abandono, reintentos, dead-letter, configuración del broker ni su ciclo de vida. Esas partes de la especificación quedan expresamente fuera de esta evidencia, conforme a D4.

## Discrepancias y comportamiento caracterizado

- El escenario canónico de productos nulos exige el literal `[Some products could not be included]`. El código genera `[N product(s) could not be included]`, con contador. D5 ya aprueba verificar omisión, contenido parcial y aviso real, dejando registrado que el literal exacto de la spec no está cubierto. No se modifica la spec ni producción y no se afirma cumplimiento completo del escenario.
- El título del escenario de fallo dice `Logging failure (silently swallowed)`, pero su requisito y pasos exigen logging y propagación. El código hace LogError y throw; las pruebas siguen ese requisito y esos pasos. No prueban la consecuencia posterior sobre el ack del consumidor.
- RegisterUserEmailAndLog incluye el email recibido en el mensaje, pero persiste como destinatario el placeholder fijo `<<uncorreo>>@<<dominio>>.com`. LogOrderPlaced usa el destinatario fijo `dotnetmastery@gmail.com`. Se comprueban como comportamiento actual, no como garantías de entrega ni destinos propuestos; no se envía nada a esas direcciones. El texto actual conserva `User Registeration Successful`.
- EmailSent se asigna con DateTime.Now, hora local. Las assertions usan instantes antes/después de la operación, sin igualdad exacta de reloj ni promesa UTC. El contenido del carrito usa el total recibido, sin recalcular importes.

## Ejecución

Desde la raíz, con SDK 11.0.100. Restore exclusivamente desde caché local para evitar red; NuGetAudit=false afecta solo esta invocación y no cambia NuGet.Config, instalaciones ni configuración personal. La auditoría de vulnerabilidades queda fuera de esa restauración.

```powershell
dotnet --version
dotnet sln Mango.sln list
dotnet restore Mango.Services.EMailAPI.Tests/Mango.Services.EMailAPI.Tests.csproj --source 'C:/Users/rromeror/.nuget/packages' -p:NuGetAudit=false
dotnet test Mango.Services.EMailAPI.Tests/Mango.Services.EMailAPI.Tests.csproj --no-restore -c Release --filter Category=Unit --logger 'trx;LogFileName=email-unit.trx' --results-directory TestResults/EMailAPI
dotnet test Mango.Services.EMailAPI.Tests/Mango.Services.EMailAPI.Tests.csproj --no-restore -c Release --filter Category=Integration --logger 'trx;LogFileName=email-integration.trx' --results-directory TestResults/EMailAPI
dotnet test Mango.Services.EMailAPI.Tests/Mango.Services.EMailAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=email-all.trx' --results-directory TestResults/EMailAPI
dotnet test Mango.Services.EMailAPI.Tests/Mango.Services.EMailAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=email-repeat.trx' --results-directory TestResults/EMailAPI
openspec.cmd validate establish-api-test-foundations --strict
git diff --check
```

Todos los casos tienen exactamente una categoría Unit o Integration; no hay Infrastructure, skips, sleeps ni pruebas de concurrencia. Ejecución individual sin AuthAPI ni referencias a otras suites; no se ejecutan otras APIs, la solución completa ni el hardening.

## Resultados verificados (2026-11-18)

Restore desde caché y compilación Release correctos. Contadores comprobados directamente en los TRX finales:

| Ejecución Release | TRX en TestResults/EMailAPI | Total / aprobadas | Fallidas / omitidas |
|---|---|---|---|
| Unit | email-unit.trx | 3 / 3 | 0 / 0 |
| Integration | email-integration.trx | 9 / 9 | 0 / 0 |
| Proyecto sin filtro | email-all.trx | 12 / 12 | 0 / 0 |
| Repetición sin filtro | email-repeat.trx | 12 / 12 | 0 / 0 |

Todos los comandos finalizaron con exit code 0. Ejecuciones previas conservadas: `email-contract-unit.trx` 3/3, `email-notifications.trx` 6/6 y `email-persistence-failure.trx` 3/3; también con exit code 0 y cero fallos/omisiones. Filtros respectivos: Category=Unit, FullyQualifiedName~EmailNotificationTests y FullyQualifiedName~EmailPersistenceFailureTests, con el resto de argumentos del proyecto/configuración/logger/directorio de los comandos anteriores. Los TRX se conservan localmente en TestResults/EMailAPI, ignorados por Git; no se versionan binarios.

OpenSpec estricto y whitespace correctos, incluidos los archivos nuevos revisados contra NUL con `git diff --no-index --check`. Diff limitado a los ocho archivos de EMailAPI.Tests, seis líneas de registro/configuración en Mango.sln y seguimiento en tasks.md. Únicamente 6.1–6.5 se completan en este incremento; tareas posteriores pendientes. Producción, otras APIs/suites, paquetes existentes, especificaciones canónicas y hardening intactos. Sin commits, push, merge, sync ni archive.

Se observaron avisos heredados del compilador de nulabilidad/variables sin uso y el aviso del runner sobre VSTEST_ARTIFACTS_DIRECTORY ausente. No se cambian paquetes ni código productivo para resolverlos.
