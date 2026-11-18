# RewardAPI: pruebas aisladas

Incremento autorizado: OpenSpec `establish-api-test-foundations`, tareas 7.1–7.5, decisiones D1–D7 y familia R. Base verificada el 2026-11-18: rama `feature/establish-api-test-foundations`, árbol inicialmente limpio y HEAD `c77981d791915f2f61263423b24a4c9bdb115711`, con mensaje `test(email): establish EMailAPI automated test coverage`, obtenido directamente de Git.

No existe baseline canónico Reward en openspec/specs. Las fuentes de estas pruebas son el código vigente de RewardAPI y la familia R del diseño aprobado. No se importa la política de errores de EMailAPI ni se afirma cumplimiento de una spec Reward inexistente.

El proyecto usa net11.0, Test SDK 17.14.1, xUnit 2.9.3, runner 3.1.4 y EF Core InMemory 11.0.0. Referencia exclusivamente a RewardAPI; Newtonsoft.Json 13.0.4 es transitivo desde esa API. Se agrega una sola entrada a Mango.sln con configuraciones Debug/Release Any CPU, sin cambiar paquetes existentes.

## Matriz R → pruebas

| Tarea / símbolo de código | Método de prueba | Evidencia y límite |
|---|---|---|
| 7.1 / csproj y registro en solución | Restore y revisión de solución | TFM, paquetes D2, referencia exclusiva a RewardAPI y registro único Debug/Release; sin endpoints nuevos |
| 7.2 / Message/RewardsMessage.cs | RewardsMessageContractTests.NewtonsoftPayloadDeserializesOrderUserAndActivity | JSON UTF-8 sintético deserializado con Newtonsoft a OrderId, UserId y RewardsActivity; no ejecuta el callback privado del consumidor |
| 7.3 / Services/RewardService.cs: UpdateRewards; Models/Rewards.cs | RewardPersistenceTests.UpdateRewardsPersistsMessageFieldsAndBoundedLocalDate | Dos casos aislados con mensajes distintos: fila única, Id positivo, OrderId/UserId/RewardsActivity preservados y RewardsDate entre instantes capturados antes/después |
| 7.3 / UpdateRewards y Data/AppDbContext.Rewards | RewardPersistenceTests.DistinctEventsAppendRowsAndFixturesRemainIsolated | Dos eventos distintos se guardan secuencialmente en dos filas con IDs distintos, campos y fechas propios; otra fixture permanece vacía. No se prueba reentrega, deduplicación ni idempotencia |
| 7.4 / catch de UpdateRewards y SaveChangesAsync | RewardPersistenceFailureTests.SaveFailureIsAbsorbedAndLeavesNoRewardRow | Interceptor local arroja excepción antes de guardar, se observa una tentativa asíncrona y cero síncronas; el método no propaga y no hay filas. No se atribuyen logging, ack seguro ni reintentos |

## Composición y límites

RewardFixture construye RewardService real con DbContextOptions<AppDbContext> InMemory. Comparte exactamente esas opciones y raíz de base con los contextos de inspección, porque el servicio crea y libera su propio AppDbContext por llamada. Cada fixture tiene nombre/raíz únicos; las consultas de inspección usan contexto separado sin tracking y verifican campos/cantidades persistidas. La base se elimina al disponer la fixture. Ningún caso depende de estado de otros casos.

Se prueba la deserialización Newtonsoft por separado de las llamadas directas a UpdateRewards. No se construyen AzureServiceBusConsumer, ServiceBusClient ni processors, ni se invocan callbacks privados mediante reflection. Tampoco se arranca Program.cs, UseAzureServiceBusConsumer o migraciones. No se consultan appsettings ni secretos/configuración reales; no se solicitan cuentas, credenciales o tenants. No hay llamadas a Azure, Stripe, HTTP ni otras APIs.

RewardAPI no tiene controladores/endpoints de negocio propios. No se introducen host, endpoints, pruebas HTTP ni políticas JWT/roles/propiedad. Program.cs registra infraestructura MVC, MapControllers, migraciones y consumidores; esta suite no ejecuta ni certifica su startup/cableado. Las pruebas son independientes de AuthAPI y no referencian otras suites.

InMemory no acredita esquema, migraciones, constraints, índices, traducción SQL, transacciones, durabilidad ni concurrencia de SQL Server. El interceptor induce un fallo antes de persistir; no reproduce todos los fallos posibles de SQL. No se acredita recepción desde tópico/suscripción, deserialización dentro del callback, CompleteMessageAsync, abandono, reintentos, dead-letter ni ciclo de vida del broker. Esos escenarios externos quedan fuera de la evidencia conforme a D4.

## Comportamiento caracterizado y riesgos

- UpdateRewards copia OrderId, UserId y RewardsActivity y asigna RewardsDate con DateTime.Now. Las assertions acotan la hora local entre instantes de la operación, sin igualdad exacta del reloj ni garantía UTC.
- El catch actual absorbe excepciones sin logging ni rethrow. La prueba de fallo conserva esa observación: el método termina sin error visible aunque no haya fila. Esto es un límite del comportamiento actual, no una garantía deseable ni un arreglo del defecto.
- La absorción del error no permite afirmar que el consumidor detecte el fallo de persistencia. No se declara confirmación segura, reintento o integridad del flujo Order → Azure → Reward; el consumidor real no se ejecuta.
- Los eventos separados usan mensajes distintos. No se prueba ni se promete idempotencia, deduplicación, control de reentrega o acumulación de saldo. Las filas verificadas son actividades individuales tal como las guarda el código actual.
- No se descubrieron divergencias adicionales que bloqueen los casos seleccionados frente a D5. La ausencia de baseline y los límites anteriores impiden atribuir cobertura contractual completa.

## Ejecución

Desde la raíz con SDK 11.0.100. Restore exclusivamente desde caché local para evitar red; NuGetAudit=false solo afecta esa invocación. No se modifican NuGet.Config, instalaciones, configuración personal o paquetes existentes. No se ejecuta auditoría de vulnerabilidades en esa restauración.

```powershell
dotnet --version
dotnet sln Mango.sln list
dotnet restore Mango.Services.RewardAPI.Tests/Mango.Services.RewardAPI.Tests.csproj --source 'C:/Users/rromeror/.nuget/packages' -p:NuGetAudit=false
dotnet test Mango.Services.RewardAPI.Tests/Mango.Services.RewardAPI.Tests.csproj --no-restore -c Release --filter Category=Unit --logger 'trx;LogFileName=reward-unit.trx' --results-directory TestResults/RewardAPI
dotnet test Mango.Services.RewardAPI.Tests/Mango.Services.RewardAPI.Tests.csproj --no-restore -c Release --filter Category=Integration --logger 'trx;LogFileName=reward-integration.trx' --results-directory TestResults/RewardAPI
dotnet test Mango.Services.RewardAPI.Tests/Mango.Services.RewardAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=reward-all.trx' --results-directory TestResults/RewardAPI
dotnet test Mango.Services.RewardAPI.Tests/Mango.Services.RewardAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=reward-repeat.trx' --results-directory TestResults/RewardAPI
openspec.cmd validate establish-api-test-foundations --strict
git diff --check
```

Cada caso tiene exactamente una categoría Unit o Integration. Sin Infrastructure, skips, sleeps ni pruebas de concurrencia. Las ejecuciones son secuenciales; no se ejecutan la solución completa, otras suites o el hardening. La verificación conjunta de tareas 8.x no está incluida en este incremento.

## Resultados verificados (2026-11-18)

Restore desde caché y compilación Release correctos durante la implementación anterior. Ejecuciones previas conservadas: reward-contract-unit.trx 1/1, reward-persistence.trx 3/3 y reward-persistence-failure.trx 1/1, todas con exit code 0 y cero fallos/omisiones. Filtros respectivos: Category=Unit, FullyQualifiedName~RewardPersistenceTests y FullyQualifiedName~RewardPersistenceFailureTests; el resto de argumentos coincide con proyecto/configuración/logger/directorio de los comandos anteriores.

Los cuatro comandos finales también se ejecutaron antes de esta continuación. Se inspeccionaron sus contadores y cada resultado individual en los TRX existentes:

| Ejecución Release | TRX en TestResults/RewardAPI | Total / aprobadas | Fallidas / omitidas |
|---|---|---|---|
| Unit | reward-unit.trx | 1 / 1 | 0 / 0 |
| Integration | reward-integration.trx | 4 / 4 | 0 / 0 |
| Proyecto sin filtro | reward-all.trx | 5 / 5 | 0 / 0 |
| Repetición sin filtro | reward-repeat.trx | 5 / 5 | 0 / 0 |

Esta continuación de 7.5 revisa la evidencia ya obtenida y completa la documentación; no se ejecutan de nuevo dotnet test ni restore, ni se atribuyen nuevas ejecuciones a estos resultados. Se conservan las pruebas, assertions, proyecto, fixtures y registro de solución de 7.1–7.4. Los TRX se mantienen localmente en TestResults/RewardAPI, ignorados por Git; no se versionan binarios.

La matriz R y los límites anteriores describen exactamente lo observado: el fallo de guardado es absorbido, no queda fila y no hay error visible al llamador. Esto no acredita idempotencia, deduplicación, reentrega, reintentos o confirmación segura de mensajes. Ningún consumidor real ni infraestructura externa se ejecutó. Las tareas 8.1–8.4 permanecen fuera de este cierre.

Validaciones de esta continuación: OpenSpec estricto, git diff --check y revisión de whitespace de los siete archivos nuevos contra NUL correctos. En esta última comprobación, el código 1 de git diff --no-index indica diferencias, no un error de whitespace. Se verificaron hashes SHA256 antes/después: los seis archivos de código/proyecto de RewardAPI.Tests y Mango.sln permanecen intactos. Esta continuación modifica únicamente README.md y el seguimiento en tasks.md; conserva todos los cambios previos. Sin commits, push, merge, sync ni archive.

Se observaron avisos heredados de nulabilidad/variables sin uso del compilador y el aviso del runner sobre VSTEST_ARTIFACTS_DIRECTORY ausente. No se cambian producción ni paquetes para resolverlos.
