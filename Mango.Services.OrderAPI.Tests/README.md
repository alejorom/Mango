# OrderAPI: pruebas aisladas

Incremento autorizado: `establish-api-test-foundations`, tareas 5.1–5.7, decisiones D1–D7 y familia O. Base verificada: rama `feature/establish-api-test-foundations`, árbol inicialmente limpio y HEAD CouponAPI `01406a2ad2d22d3d537672c38e457b9fadbf7c05`.

OrderAPI carece de baseline canónico. La fuente de estas pruebas es su código vigente y la matriz O del diseño aprobado. `GetOrders` prueba la rama ADMIN y el filtro explícito `userId` con datos del usuario sintético; no demuestra propiedad vinculada a claims. `GetOrder` y las escrituras no verifican dueño; sus atributos solo exigen autenticación. Estas brechas no son garantías deseables ni se corrigen aquí.

El host registra controladores reales, AutoMapper real, la extensión JWT productiva con claves sintéticas planas en `ApiSettings`, autorización, DbContext InMemory único, spy IMessageBus y un IProductService que rechaza uso inesperado. Configuración exclusivamente en memoria. Loopback dinámico, tiempos HTTP/startup/shutdown de 30 segundos, sin ejecutar Program.cs, migraciones, SQL, Swagger ni HTTPS. Las pruebas de ProductService ejercitan ese cliente y el handler reales por separado con transporte local; el controlador actual no invoca ProductService.

La persistencia InMemory no acredita relaciones, transacciones, collation, traducción SQL ni concurrencia. El host compuesto no verifica el arranque/cableado completo productivo. Stripe.net 52.4.0 permanece sin cambios; las solicitudes se interceptan en Stripe.IHttpClient, con restauración del cliente global mediante Dispose/finally y colección serial. Pagos/reembolsos reales, aceptación de peticiones por Stripe y entrega/ack/reintento de Azure quedan fuera de la evidencia. No se necesitan cuentas, credenciales ni AuthAPI activo.

## Matriz O → pruebas

| Tarea / símbolo productivo | Método de prueba | Evidencia y límite |
|---|---|---|
| 5.1 / csproj y solución | Restore y revisión de solución | net11.0, paquetes D2, referencia exclusiva a OrderAPI; una entrada con Debug/Release Any CPU; Stripe transitivo 52.4.0 |
| 5.2 / MappingConfig.RegisterMaps | OrderMappingTests.CartMappingUsesTotalAndProductNameAndPrice; EntityMappingPreservesHeaderAndDetailsInBothDirections | Total, campos de contacto/descuento, precio/nombre desde Product y roundtrip de entidades con detalles; no certifica todos los mapas posibles |
| 5.2 / StripeConfiguration y SessionService | StripeTransportTests.SdkUsesLocalTransportAndDeserializesSession; UnexpectedRequestFailsLocallyAndFinallyRestoresGlobalClient | Petición y respuesta local del SDK, petición inesperada rechazada y restauración global incluso al fallar |
| 5.3 / OrderAPIController.CreateOrder | OrderHttpContractTests.CreateOrderRoundsTotalAndPersistsPendingHeaderAndDetails | Redondeo a dos decimales y midpoint to even, Pending, fecha acotada, cabecera/detalles persistidos, sin dependencias externas |
| 5.3 / OrderAPIController.Get(string) y SD.RoleAdmin | OrderHttpContractTests.GetOrdersUsesAdminBranchOrExplicitUserFilter | ADMIN lista global descendente; CUSTOMER filtra userId explícito propio. No acredita control de propiedad por claims |
| 5.3 / OrderAPIController.Get(int) | OrderHttpContractTests.GetExistingOrderReturnsPersistedHeaderAndDetails | Consulta existente con campos y detalles, sin guardados; no inventa 404 |
| 5.4 / ProductService.GetProducts y BackendApiAuthenticationHttpClientHandler.SendAsync | ProductServiceTests.ProductServiceAndHandlerUseNamedClientBearerAndNewtonsoftEnvelope | Cliente Product, GET /api/product, bearer almacenado o ausente, campos JSON Newtonsoft. Se caracteriza que el cliente procesa el sobre incluso con HTTP 502; no verifica status HTTP |
| 5.4 / ProductService.GetProducts | ProductServiceTests.UnsuccessfulEnvelopeReturnsEmptyProducts; TransportFailurePropagates; InvalidJsonPropagatesNewtonsoftReaderError | IsSuccess=false produce lista vacía; transporte y JSON inválido propagan sus excepciones actuales. Sin iniciar ProductAPI |
| 5.5 / Authorize en las seis acciones y extensión AddAppAuthetication | OrderHttpAuthorizationTests.EveryActionRejectsMissingOrInvalidJwtWithoutEffects | 6 × 5: ausencia/firma/issuer/audience/expiración; 401 y challenge Bearer; snapshot DB intacto, cero guardados, Stripe, bus y ProductService |
| 5.5 / ApiController y binding MVC | OrderHttpAuthorizationTests.InvalidBindingReturns400WithoutEffects | JSON con tipos inválidos para las cuatro acciones POST: 400 y errores de validación, cero efectos. No introduce validadores de negocio inexistentes |
| 5.5 / acciones autenticadas | OrderHttpContractTests y OrderPaymentTests | Peticiones válidas con JWT sintético CUSTOMER/ADMIN alcanzan acciones reales. Ninguna respuesta 500 se acepta como éxito; sin política ADMIN artificial para escrituras |
| 5.6 / CreateStripeSession | OrderPaymentTests.CreateSessionSendsCheckoutDataAndPersistsSessionId | URL success/cancel, mode, moneda, cantidad, nombre, centavos, descuento condicional; URL devuelta e ID persistido. No acredita checkout real |
| 5.6 / ValidateStripeSession y RewardsDto | OrderPaymentTests.ValidateSessionPublishesRewardsOnlyForSucceededPayment | GET sesión/payment intent locales. Succeeded guarda Approved/pi y publica OrderId/UserId/actividad en destino local; otro estado no cambia DB ni publica. No acredita entrega Azure ni idempotencia |
| 5.6 / UpdateOrderStatus | OrderPaymentTests.CancellationSendsRefundAndPersistsCancelledWithoutRewards | Refund local requested_by_customer y payment_intent; estado Cancelled e IDs preservados, sin rewards. No acredita reembolso real ni máquina de estados |

## Brechas y límites del comportamiento actual

Los catch de CreateOrder, GetOrders, GetOrder, CreateStripeSession y ValidateStripeSession devuelven un sobre IsSuccess=false con ex.Message, sin códigos HTTP 404/500 explícitos. UpdateOrderStatus absorbe la excepción y cambia IsSuccess sin exponer su mensaje. No se normalizan ni se añaden assertions que prometan errores genéricos o códigos inexistentes.

GetOrders usa el parámetro userId recibido; GetOrder y las escrituras carecen de comprobación de dueño contra claims. No hay restricciones ADMIN en atributos de escritura ni validación explícita de transiciones de estado. La cancelación usa el PaymentIntentId almacenado. El seed es sintético y no acredita que ese pago haya sucedido. El DTO de checkout devuelve StripeSessionUrl, mientras el ID de sesión se observa en DB; no se exige que también rellene StripeRequestDto.StripeSessionId.

ValidateStripeSession guarda antes de publicar: no garantiza atomicidad DB/bus, entrega, deduplicación ni publicación única ante repetición. Convert.ToInt32(OrderTotal) es el comportamiento actual de rewards, incluido 24.5 → 24. No se certifican importes, aceptación de moneda ni seguridad de pagos reales con datos simulados. Estos límites reconocidos en D4/D5 no equivalen a cumplimiento de un baseline Order inexistente.

## Ejecución

Desde la raíz, SDK 11.0.100. La restauración selecciona únicamente la caché local y desactiva la auditoría de red para esta invocación; no cambia NuGet.Config ni paquetes/configuración personal.

```powershell
dotnet --version
dotnet sln Mango.sln list
dotnet restore Mango.Services.OrderAPI.Tests/Mango.Services.OrderAPI.Tests.csproj --source 'C:/Users/rromeror/.nuget/packages' -p:NuGetAudit=false
dotnet test Mango.Services.OrderAPI.Tests/Mango.Services.OrderAPI.Tests.csproj --no-restore -c Release --filter Category=Unit --logger 'trx;LogFileName=order-unit.trx' --results-directory TestResults/OrderAPI
dotnet test Mango.Services.OrderAPI.Tests/Mango.Services.OrderAPI.Tests.csproj --no-restore -c Release --filter Category=Integration --logger 'trx;LogFileName=order-integration.trx' --results-directory TestResults/OrderAPI
dotnet test Mango.Services.OrderAPI.Tests/Mango.Services.OrderAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=order-all.trx' --results-directory TestResults/OrderAPI
dotnet test Mango.Services.OrderAPI.Tests/Mango.Services.OrderAPI.Tests.csproj --no-restore -c Release --logger 'trx;LogFileName=order-repeat.trx' --results-directory TestResults/OrderAPI
openspec.cmd validate establish-api-test-foundations --strict
git diff --check
```

Cada caso tiene exactamente una categoría Unit o Integration. No hay Infrastructure, skips ni pruebas de concurrencia. Las ejecuciones fueron secuenciales y no se ejecutó Mango.sln, otras suites ni el hardening.

## Resultados verificados (2026-11-18)

SDK 11.0.100, restore desde caché local y compilación Release correctos. Contadores inspeccionados directamente en los TRX:

| Ejecución Release | TRX en TestResults/OrderAPI | Total / aprobadas | Fallidas / omitidas |
|---|---|---|---|
| Unit | order-unit.trx | 4 / 4 | 0 / 0 |
| Integration | order-integration.trx | 50 / 50 | 0 / 0 |
| Proyecto sin filtro | order-all.trx | 54 / 54 | 0 / 0 |
| Repetición sin filtro | order-repeat.trx | 54 / 54 | 0 / 0 |

Comprobaciones previas conservadas: `order-foundation-unit.trx` 4/4 (mappings/transporte Stripe, ejecutado antes de acciones de pago); `order-contract.trx` 5/5 (5.3); `order-product-service.trx` 6/6 (5.4); `order-access-payment.trx` 39/39 (5.5–5.6). Todas terminaron con exit code 0 y cero fallos/omisiones. Los filtros previos fueron `Category=Unit`, `FullyQualifiedName~OrderHttpContractTests`, `FullyQualifiedName~ProductServiceTests` y `FullyQualifiedName~OrderHttpAuthorizationTests|FullyQualifiedName~OrderPaymentTests`, respectivamente, con los mismos argumentos de proyecto/configuración/logger/directorio de los comandos finales.

OpenSpec estricto y whitespace correctos, incluidos archivos nuevos revisados contra NUL con `git diff --no-index --check`. La solución agrega exclusivamente una entrada de proyecto y sus cuatro líneas Debug/Release. No se modifican producción, otras APIs/suites, paquetes existentes, especificaciones canónicas ni hardening. Las tareas 5.1–5.7 son el único incremento completado; no se realizaron commits, push, merge, sync ni archive.

Evidencia TRX local en `TestResults/OrderAPI`, ignorada por Git; sin binarios versionados. El compilador emite avisos heredados de nulabilidad/variable sin uso y el runner advierte ausencia de VSTEST_ARTIFACTS_DIRECTORY; no se cambian paquetes para resolverlos. La auditoría NuGet de vulnerabilidades no se ejecutó en esta restauración sin red.
