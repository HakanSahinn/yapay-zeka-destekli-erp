using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ERP.Business;
using ERP.Entities;
using ERP.WebAPI;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

internal static class Phase10Checks
{
    public static async Task Run(string connection)
    {
        int passed = 0;
        void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception("FAIL Phase10: " + label);
            passed++;
            Console.WriteLine("PASS Phase10: " + label);
        }
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "contract" };
        WebApplication Build(bool enabled) =>
            ErpApplication.Build(new[] { "--Jwt:Authority", "https://contract.example", "--Jwt:Audience", "contract",
            "--ConnectionStrings:ERP", connection, "--ApiDocs:Enabled", enabled.ToString() }, b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            if (enabled)
            {
                b.Configuration["Assistant:LocalModel"] = "erp-local-test";
                b.Services.AddHttpClient<LocalAssistant>().ConfigurePrimaryHttpMessageHandler(() => new AssistantStub());
            }
            b.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = "https://contract.example" };
                o.Configuration.SigningKeys.Add(key);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
        });
        HttpClient Client(WebApplication app) =>
            new() { BaseAddress = new Uri(app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single()) };
        var disabled = Build(false);
        await disabled.StartAsync();
        try
        {
            using var client = Client(disabled);
            using var response = await client.GetAsync("/openapi/v1.json");
            Check((int)response.StatusCode == 404, "documentation opt-in disabled returns 404");
        }
        finally { await disabled.StopAsync(); await disabled.DisposeAsync(); }
        var app = Build(true);
        await app.StartAsync();
        try
        {
            using var http = Client(app);
            using var response = await http.GetAsync("/openapi/v1.json");
            Check(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json"
                && response.Headers.CacheControl?.NoStore == true, "public contract served with JSON MIME and no-store");
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            var schemas = root.GetProperty("components").GetProperty("schemas");
            Check(root.GetProperty("openapi").GetString() == "3.0.3" && root.GetProperty("servers")[0].GetProperty("url")
                .GetString() == "/", "contract version and same-origin server");
            JsonElement Resolve(JsonElement node) => node.TryGetProperty("$ref", out var reference)
                ? schemas.GetProperty(reference.GetString()!.Split('/').Last()) : node;
            void References(JsonElement node)
            {
                if (node.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in node.EnumerateObject())
                    {
                        if (property.Name == "$ref")
                        {
                            if (!property.Value.GetString()!.StartsWith("#/components/schemas/"))
                                throw new Exception("Unsupported ref");
                            _ = Resolve(node);
                        }
                        else
                            References(property.Value);
                    }
                }
                else if (node.ValueKind == JsonValueKind.Array)
                    foreach (var value in node.EnumerateArray())
                        References(value);
            }
            References(root);
            Check(true, "all schema references resolve");
            var operations = root.GetProperty("paths").EnumerateObject()
                .SelectMany(path => path.Value.EnumerateObject().Select(method => (Key: method.Name + " " + path.Name, Spec: method.Value)))
                .ToDictionary(x => x.Key, x => x.Spec);
            Check(operations.Count == 57 && operations.Values.Select(x => x.GetProperty("operationId").GetString()).Distinct()
                .Count() == operations.Count, "57 unique operation IDs");
            var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(x => x.Endpoints).OfType<RouteEndpoint>()
                .Where(x => x.RoutePattern.RawText != "/openapi/v1.json")
                    .SelectMany(endpoint =>
                    endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(method =>
                    (Key: method.ToLowerInvariant() + " " + Regex.Replace(endpoint.RoutePattern.RawText!, @"\{(\w+):[^}]+\}", "{$1}"),
                    Endpoint: endpoint))).ToDictionary(x => x.Key, x => x.Endpoint);
            Check(routes.Keys.Order().SequenceEqual(operations.Keys.Order()),
                "documented routes and HTTP methods equal actual endpoint metadata");
            foreach (var (route, endpoint) in routes)
            {
                var policy = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().LastOrDefault()?.Policy;
                var expected = policy == "Admin" ? new[] { "Admin" } : policy == "Write" ? new[] { "Admin", "Operator" } : policy == "Read"
                    ? new[] { "Admin", "Operator", "Viewer" } : Array.Empty<string>();
                if (!operations[route].GetProperty("x-required-roles").EnumerateArray().Select(x => x.GetString()).SequenceEqual(expected))
                    throw new Exception("Role mismatch: " + route);
                if ((operations[route].GetProperty("security").GetArrayLength() == 0) != (expected.Length == 0))
                    throw new Exception("Bearer mismatch");
            }
            Check(true, "per-operation Bearer and role requirements match Read/Write policies");
            var queryTypes = new Dictionary<string,
                Type> { { "listProducts", typeof(ProductQuery) }, { "listAccounts", typeof(AccountQuery) },
                { "listInvoices", typeof(InvoiceQuery) }, { "listCashTransactions", typeof(CashTransactionQuery) },
                { "getAccountStatementV2", typeof(StatementQuery) }, { "getStockStatement", typeof(StatementQuery) },
                { "getAccountStatement", typeof(StatementQuery) } };
            queryTypes["getDashboard"] = typeof(DashboardQuery);
            queryTypes["listStockAlerts"] = typeof(StockAlertQuery);
            queryTypes["listPurchaseOrders"] = typeof(OrderQuery);
            queryTypes["listGoodsReceipts"] = typeof(ReceiptQuery);
            queryTypes["getStockStatementV2"] = typeof(StatementQuery);
            queryTypes["listInvoiceAllocations"] = typeof(PageQuery);
            queryTypes["listOpenInvoices"] = typeof(OpenInvoiceQuery);
            queryTypes["listAuditEvents"] = typeof(AuditQuery);
            foreach (var operation in operations.Values)
            {
                var id = operation.GetProperty("operationId").GetString()!;
                if (!queryTypes.TryGetValue(id, out var queryType))
                    continue;
                var names = operation.GetProperty("parameters").EnumerateArray().Where(x => x.GetProperty("in").GetString() == "query")
                    .Select(x => x.GetProperty("name").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (!names.SetEquals(queryType.GetProperties().Select(x => x.Name)))
                    throw new Exception("Query fields mismatch: " + id);
            }
            Check(true, "all typed query fields documented");
            foreach (var (route, endpoint) in routes)
            {
                if (!operations[route].TryGetProperty("requestBody", out var request))
                    continue;
                var schema = request.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref")
                    .GetString()!.Split('/').Last();
                var info = endpoint.Metadata.GetMetadata<MethodInfo>() ?? throw new Exception("Handler metadata missing");
                if (!info.GetParameters().Any(x => x.ParameterType.Name == schema))
                    throw new Exception("Body type mismatch: " + route);
            }
            Check(true, "request body schemas match actual handler DTOs");
            var types = new Dictionary<string, Type>();
            foreach (var type in new[] { typeof(ProductWrite), typeof(ProductView), typeof(AccountWrite), typeof(AccountView),
                typeof(ProductEdit), typeof(AccountEdit), typeof(LineWrite), typeof(LineView), typeof(InvoiceWrite), typeof(InvoiceEdit),
                typeof(VersionWrite), typeof(InvoiceView), typeof(InvoiceSummary), typeof(MovementView), typeof(StatementView),
                typeof(OverviewView), typeof(MrpInput), typeof(MrpRequest), typeof(MrpSuggestion), typeof(MrpResult) })
                types.Add(type.Name, type);
            types.Add("PageProductView", typeof(PageResult<ProductView>));
            types.Add("PageAccountView", typeof(PageResult<AccountView>));
            types.Add("PageInvoiceSummary", typeof(PageResult<InvoiceSummary>));
            types.Add("PageMovementView", typeof(PageResult<MovementView>));
            foreach (var type in new[] { typeof(CashTransactionWrite), typeof(CashTransactionEdit), typeof(CashTransactionView),
                typeof(AccountMovementV2), typeof(AccountStatementV2) })
                types.Add(type.Name, type);
            types.Add("PageCashTransactionView", typeof(PageResult<CashTransactionView>));
            types.Add("PageAccountMovementV2", typeof(PageResult<AccountMovementV2>));
            foreach (var type in new[] { typeof(PurchaseOrderWrite), typeof(OrderLineView), typeof(OrderView), typeof(ReceiptLineWrite),
                typeof(ReceiptWrite), typeof(ReceiptLineView), typeof(ReceiptView), typeof(ReceiptInvoiceWrite), typeof(OrderMrpInput),
                typeof(OrderMrpRequest), typeof(StockMovementV2), typeof(StockStatementV2), typeof(AllocationWrite), typeof(AllocationView),
                typeof(DueDateWrite), typeof(OpenInvoiceView), typeof(PeriodWrite), typeof(PeriodView), typeof(AuditView),
                typeof(ERP.WebAPI.ReadinessView) })
                types.Add(type.Name, type);
            types.Add("PageOrderView", typeof(PageResult<OrderView>));
            types.Add("PageReceiptView", typeof(PageResult<ReceiptView>));
            types.Add("PageStockMovementV2", typeof(PageResult<StockMovementV2>));
            types.Add("PageAllocationView", typeof(PageResult<AllocationView>));
            types.Add("PageOpenInvoiceView", typeof(PageResult<OpenInvoiceView>));
            types.Add("PageAuditView", typeof(PageResult<AuditView>));
            foreach (var type in new[] { typeof(MrpSkipped), typeof(StockAlertView), typeof(DashboardView), typeof(DashboardOrderView),
                typeof(DashboardOrderCounts), typeof(MonthlySale), typeof(OverdueTotal), typeof(DailyQuantity) })
                types.Add(type.Name, type);
            types.Add("PageStockAlertView", typeof(PageResult<StockAlertView>));
            types.Add("PageDashboardOrderView", typeof(PageResult<DashboardOrderView>));
            void MatchType(Type type, JsonElement schema)
            {
                var nullable = Nullable.GetUnderlyingType(type);
                if (nullable != null)
                {
                    if (!Resolve(schema).GetProperty("nullable").GetBoolean())
                        throw new Exception("Missing nullable");
                    type = nullable;
                }
                var value = Resolve(schema);
                if (type == typeof(byte[]))
                {
                    if (value.GetProperty("format").GetString() != "byte")
                        throw new Exception("rowversion not byte");
                    return;
                }
                if (type == typeof(string) || type == typeof(Guid) || type == typeof(DateTimeOffset) || type == typeof(DateOnly))
                {
                    if (value.GetProperty("type").GetString() != "string")
                        throw new Exception("String mismatch");
                    return;
                }
                if (type == typeof(bool))
                {
                    if (value.GetProperty("type").GetString() != "boolean")
                        throw new Exception("Bool mismatch");
                    return;
                }
                if (type == typeof(int) || type.IsEnum)
                {
                    if (value.GetProperty("type").GetString() != "integer")
                        throw new Exception("Integer mismatch");
                    return;
                }
                if (type == typeof(decimal) || type == typeof(double))
                {
                    if (value.GetProperty("type").GetString() != "number")
                        throw new Exception("Number mismatch");
                    return;
                }
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                {
                    if (value.GetProperty("type").GetString() != "array")
                        throw new Exception("Array mismatch");
                    MatchType(type.GetGenericArguments()[0], value.GetProperty("items"));
                    return;
                }
                var expected = types.Single(x => x.Value == type).Key;
                if (!schema.TryGetProperty("$ref", out var reference) || reference.GetString() != "#/components/schemas/" + expected)
                    throw new Exception("DTO reference mismatch: " + expected);
            }
            foreach (var (name, type) in types)
            {
                var properties = schemas.GetProperty(name).GetProperty("properties");
                if (!properties.EnumerateObject().Select(x => x.Name).Order()
                    .SequenceEqual(type.GetProperties().Select(x => JsonNamingPolicy.CamelCase.ConvertName(x.Name)).Order()))
                    throw new Exception("DTO properties mismatch: " + name);
                foreach (var property in type.GetProperties())
                    MatchType(property.PropertyType, properties.GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name)));
            }
            Check(true, "all business DTO and generic page schemas match CLR property names and types");
            Check(schemas.GetProperty("InvoiceType").GetProperty("enum").EnumerateArray().Select(x => x.GetInt32())
                .SequenceEqual(Enum.GetValues<InvoiceType>().Select(x => (int)x)) && schemas.GetProperty("AccountType").GetProperty("enum")
                .EnumerateArray().Select(x => x.GetInt32()).SequenceEqual(Enum.GetValues<AccountType>().Select(x => (int)x))
                && schemas.GetProperty("InvoiceStatus").GetProperty("enum").EnumerateArray().Select(x => x.GetInt32())
                .SequenceEqual(Enum.GetValues<InvoiceStatus>().Select(x => (int)x)) && schemas.GetProperty("VersionWrite")
                .GetProperty("properties").GetProperty("rowVersion").GetProperty("format").GetString() == "byte",
                "numeric enums and base64 concurrency token documented");
            void Validate(JsonElement value, JsonElement schema)
            {
                schema = Resolve(schema);
                if (value.ValueKind == JsonValueKind.Null)
                {
                    if (!schema.TryGetProperty("nullable", out var n) || !n.GetBoolean())
                        throw new Exception("Unexpected null");
                    return;
                }
                var kind = schema.GetProperty("type").GetString();
                if (kind == "object")
                {
                    if (value.ValueKind != JsonValueKind.Object)
                        throw new Exception("Expected object");
                    if (schema.TryGetProperty("required", out var required))
                        foreach (var item in required.EnumerateArray())
                            if (!value.TryGetProperty(item.GetString()!, out _))
                                throw new Exception("Missing property");
                    foreach (var property in value.EnumerateObject())
                        if (schema.GetProperty("properties").TryGetProperty(property.Name, out var child))
                            Validate(property.Value, child);
                }
                else if (kind == "array")
                {
                    if (value.ValueKind != JsonValueKind.Array)
                        throw new Exception("Expected array");
                    foreach (var item in value.EnumerateArray())
                        Validate(item, schema.GetProperty("items"));
                }
                else if (kind == "string")
                {
                    if (value.ValueKind != JsonValueKind.String)
                        throw new Exception("Expected string");
                    if (schema.TryGetProperty("format", out var f) && f.GetString() == "byte"
                        && Convert.FromBase64String(value.GetString()!).Length != 8)
                        throw new Exception("Invalid rowversion");
                }
                else if (kind == "number" || kind == "integer")
                {
                    if (value.ValueKind != JsonValueKind.Number)
                        throw new Exception("Expected number");
                }
                else if (kind == "boolean" && value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new Exception("Expected bool");
            }
            async Task<JsonElement> Get(string path, string schema)
            {
                using var r = await http.GetAsync(path);
                r.EnsureSuccessStatusCode();
                var value = await r.Content.ReadFromJsonAsync<JsonElement>();
                Validate(value, schemas.GetProperty(schema));
                return value;
            }
            async Task<JsonElement> Post(string path, object payload, string schema)
            {
                using var r = await http.PostAsJsonAsync(path, payload);
                r.EnsureSuccessStatusCode();
                var value = await r.Content.ReadFromJsonAsync<JsonElement>();
                Validate(value, schemas.GetProperty(schema));
                return value;
            }
            using (var anonymous = await http.GetAsync("/api/session"))
                Check((int)anonymous.StatusCode == 401, "documented anonymous API rejection");
            var tenant = Guid.NewGuid().ToString();
            string Token(string role) => new JwtSecurityTokenHandler()
                .WriteToken(new JwtSecurityToken("https://contract.example", "contract",
                new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("tenant_id", tenant), new Claim("role", role) },
                DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5), new SigningCredentials(key, SecurityAlgorithms.RsaSha256)));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("Operator"));
            await Get("/api/session", "Session");
            await Get("/api/overview", "OverviewView");
            await Get("/api/products?outlook=true&sort=coverage", "PageProductView");
            Check(true, "real session overview and page JSON match response schemas");
            var product = await Post("/api/products", new ProductWrite("CONTRACT-P", "Contract product", "ADET", 5), "ProductView");
            Check(true, "real product creation returns documented 200 ProductView");
            var account = await Post("/api/accounts", new AccountWrite("CONTRACT-A", "Contract account"), "AccountView");
            Check(true, "real account creation returns documented 200 AccountView");
            var input = new InvoiceWrite("CONTRACT-I", "CONTRACT-I", account.GetProperty("id").GetGuid(), InvoiceType.Purchase,
                DateTimeOffset.UtcNow, new() { new(product.GetProperty("id").GetGuid(), 2, 100, 20) });
            var invoice = await Post("/api/invoices", input, "InvoiceView");
            Check(invoice.GetProperty("grandTotal").GetDecimal() == 240, "real invoice JSON and decimal total match contract");
            await Get("/api/invoices/" + invoice.GetProperty("id").GetString(), "InvoiceView");
            await Get("/api/invoices", "PageInvoiceSummary");
            await Get("/api/accounts", "PageAccountView");
            await Get("/api/products/" + product.GetProperty("id").GetString() + "/movements", "StatementView");
            await Get("/api/accounts/" + account.GetProperty("id").GetString() + "/statement", "StatementView");
            Check(true, "real detail invoice pages and nullable statement JSON match contract");
            using (var invalid = await http.PostAsJsonAsync("/api/products", new ProductWrite("", "", "", -1)))
            {
                var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>();
                Validate(problem, schemas.GetProperty("ProblemDetails"));
                Check((int)invalid.StatusCode == 400 && invalid.Content.Headers.ContentType?.MediaType == "application/problem+json"
                    && problem.TryGetProperty("traceId", out _), "real validation ProblemDetails includes traceId");
            }
            async Task<JsonElement> Put(string path, object payload, string schema)
            {
                using var r = await http.PutAsJsonAsync(path, payload);
                if (!r.IsSuccessStatusCode)
                    throw new Exception(path + " returned " + r.StatusCode + ": " + await r.Content.ReadAsStringAsync());
                var value = await r.Content.ReadFromJsonAsync<JsonElement>();
                Validate(value, schemas.GetProperty(schema));
                return value;
            }
            var free = await Post("/api/products", new ProductWrite("CONTRACT-FREE", "Free product", "ADET", 0), "ProductView");
            var freePath = "/api/products/" + free.GetProperty("id").GetGuid();
            var archived = await Put(freePath + "/archive",
                new { archived = true, rowVersion = free.GetProperty("rowVersion").GetString() }, "ProductView");
            using (var hidden = await http.GetAsync(freePath))
            {
                var list = await Get("/api/products?archived=true&search=CONTRACT-FREE", "PageProductView");
                Check((int)hidden.StatusCode == 404 && list.GetProperty("totalCount").GetInt32() == 1,
                    "archived product is hidden from normal selection and found in tenant archive");
            }
            await Put(freePath + "/archive", new { archived = false, rowVersion = archived.GetProperty("rowVersion").GetString() },
                "ProductView");
            Check((await Get(freePath, "ProductView")).GetProperty("code").GetString() == "CONTRACT-FREE",
                "restore returns product to active reads");
            using (var blocked = await http.PutAsJsonAsync("/api/accounts/" + account.GetProperty("id").GetGuid() + "/archive",
                new { archived = true, rowVersion = account.GetProperty("rowVersion").GetString() }))
                Check((int)blocked.StatusCode == 409, "account used by a draft cannot be archived");

            var removable = await Post("/api/products", new ProductWrite("CONTRACT-DEL", "Removable", "ADET", 0), "ProductView");
            var removePath = "/api/products/" + removable.GetProperty("id").GetGuid();
            var freeVersion = "?rowVersion=" + Uri.EscapeDataString(removable.GetProperty("rowVersion").GetString()!);
            using (var malformed = await http.DeleteAsync(removePath + "?rowVersion=abc"))
            using (var deleted = await http.DeleteAsync(removePath + freeVersion))
            using (var gone = await http.GetAsync(removePath))
            {
                Validate(await deleted.Content.ReadFromJsonAsync<JsonElement>(), schemas.GetProperty("ProductView"));
                Check((int)malformed.StatusCode == 400 && deleted.IsSuccessStatusCode && (int)gone.StatusCode == 404,
                    "DELETE removes an unused card with its current version");
            }
            using (var blocked = await http.DeleteAsync("/api/accounts/" + input.AccountId + "?rowVersion=" + Uri.EscapeDataString(account.GetProperty("rowVersion").GetString()!)))
                Check((int)blocked.StatusCode == 409, "DELETE keeps an account that documents use");
            await Post("/api/accounts",
                new AccountWrite("CONTRACT-SUP", "Supplier", AccountType.Supplier, "1234567890", "02120000000", "a@example.test", "Adres"),
                "AccountView");
            Check((await Get("/api/accounts?type=2", "PageAccountView")).GetProperty("items")[0].GetProperty("taxNumber")
                .GetString() == "1234567890", "account details and type filter over HTTP");
            var alarmed = await Post("/api/products", new ProductWrite("CONTRACT-ALERT", "Alert", "ADET", 2), "ProductView");
            Check((await Get("/api/stock-alerts?open=true&search=CONTRACT-ALERT", "PageStockAlertView")).GetProperty("items")[0]
                .GetProperty("productId").GetGuid() == alarmed.GetProperty("id").GetGuid(), "open stock alert over HTTP");
            var orderInput = new PurchaseOrderWrite("CONTRACT-PO", "CONTRACT-PO", input.AccountId, DateTimeOffset.UtcNow.AddDays(-1),
                new() { new(input.Items[0].ProductId, 3, 10, 0), new(free.GetProperty("id").GetGuid(), 4, 8, 0) });
            var order = await Post("/api/purchase-orders", orderInput, "OrderView");
            var orderPath = "/api/purchase-orders/" + order.GetProperty("id").GetGuid();
            var version = order.GetProperty("rowVersion").GetBytesFromBase64();
            var edit = new PurchaseOrderEdit("CONTRACT-PO-EDIT", orderInput.ExpectedAt, new() { new(input.Items[0].ProductId, 5, 20, 20) },
                version);
            var updated = await Put(orderPath, edit, "OrderView");
            Check(updated.GetProperty("items").GetArrayLength() == 1 && updated.GetProperty("items")[0].GetProperty("quantity")
                .GetDecimal() == 5
                && !updated.GetProperty("rowVersion").GetBytesFromBase64().SequenceEqual(version),
                    "order draft updates and removes only draft lines");
            using (var stale = await http.PutAsJsonAsync(orderPath, edit))
                Check((int)stale.StatusCode == 409, "stale order edit rejected");
            var posted = await Post(orderPath + "/post", new VersionWrite(updated.GetProperty("rowVersion").GetBytesFromBase64()),
                "OrderView");
            using (var postedEdit = await http.PutAsJsonAsync(orderPath,
                edit with { RowVersion = posted.GetProperty("rowVersion").GetBytesFromBase64() }))
                Check((int)postedEdit.StatusCode == 409, "posted order is immutable");
            await Post("/api/purchase-orders", orderInput with { Number = "CONTRACT-PO-DRAFT", IdempotencyKey = "CONTRACT-PO-DRAFT" },
                "OrderView");
            var overview = await Get("/api/dashboard?status=critical&sort=amount&search=Contract%20account&page=1&pageSize=1",
                "DashboardView");
            var orderPage = overview.GetProperty("orders");
            Check(overview.GetProperty("activeOrders").GetInt32() == 1 && overview.GetProperty("overdueOrders").GetInt32() == 1
                && overview.GetProperty("orderCounts").GetProperty("pending").GetInt32() == 1
                && overview.GetProperty("orderCounts").GetProperty("critical").GetInt32() == 1
                && orderPage.GetProperty("totalCount").GetInt32() == 1 && orderPage.GetProperty("items")[0].GetProperty("amount")
                    .GetDecimal() == 120,
                "dashboard totals, account-name search, status, and amount computed by SQL");
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("Viewer"));
            using (var denied = await http.PostAsJsonAsync("/api/accounts", new AccountWrite("NO", "No")))
                Check((int)denied.StatusCode == 403, "documented Viewer write rejection");
            var availability = await Get("/api/assistant/status", "AssistantAvailability");
            var chat = await Post("/api/assistant/chat", new { question = "Kaç aktif sipariş var?" }, "AssistantAnswer");
            Check(availability.GetProperty("enabled").GetBoolean() && chat.GetProperty("answer").GetString() == "Mock local answer",
                "assistant forwards only an aggregate snapshot and bounded user question to the registered local transport");
            using (var invalidChat = await http.PostAsJsonAsync("/api/assistant/chat", new { question = new string('a', 1001) }))
                Check((int)invalidChat.StatusCode == 400, "assistant rejects oversize questions");
            var sample = new MrpResult(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow), "planner_input",
                new() { new(Guid.NewGuid(), "P", 7, 100, 50, 0, 100, 50, "seasonal_naive", 1, 1, false, new byte[8]) },
                new() { new(Guid.NewGuid(), "NEW", "Geçmiş yok") });
            Validate(JsonSerializer.SerializeToElement(sample, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                schemas.GetProperty("MrpResult"));
            Check(true, "typed MRP sample matches date decimal enum and base64 response schema");
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
        if (passed != 33)
            throw new Exception("Update regression count for contract checks: " + passed);
        Console.WriteLine($"SUCCESS: {passed} Phase10 API contract checks");
    }

    private sealed class AssistantStub : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var body = json.RootElement;
            var messages = body.GetProperty("messages");
            if (request.RequestUri!.PathAndQuery != "/api/chat" || !request.RequestUri.IsLoopback ||
                body.GetProperty("model").GetString() != "erp-local-test" || body.GetProperty("stream").GetBoolean() ||
                body.TryGetProperty("tools", out _) || messages.GetArrayLength() != 2 ||
                !(messages[0].GetProperty("content").GetString() is { } system &&
                  new[] { "AktifSiparis", "TamamlananSiparis", "BekleyenSiparis", "GecikmisSiparis",
                      "IptalEdilenSiparis" }.All(system.Contains)) ||
                messages[1].GetProperty("content").GetString() != "Kaç aktif sipariş var?")
                throw new Exception("Assistant request did not match the restricted provider contract.");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            { Content = JsonContent.Create(new { message = new { content = "Mock local answer" } }) };
        }
    }
}
