using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var connectionString = BuildConnectionString(Environment.GetEnvironmentVariable("DATABASE_URL"));
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure DATABASE_URL com a string de conexão PostgreSQL.");

builder.Services.AddDbContext<LanchoneteDb>(options => options.UseNpgsql(connectionString));
builder.Services.AddHttpClient("mercadopago", client => client.BaseAddress = new Uri("https://api.mercadopago.com/"));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "lanchonete.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(10);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization(options => options.AddPolicy("Equipe", policy => policy.RequireAuthenticatedUser().RequireRole("funcionario")));
builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter("email-code", limiter =>
{
    limiter.PermitLimit = 5;
    limiter.Window = TimeSpan.FromMinutes(15);
    limiter.QueueLimit = 0;
}));

var app = builder.Build();
app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LanchoneteDb>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Produtos.AnyAsync())
    {
        db.Produtos.AddRange(
            new Produto { Nome = "X-Burger Clássico", Descricao = "Hambúrguer, queijo, alface e molho da casa.", Categoria = "Lanches", Preco = 22.90m, Estoque = 18, Imagem = "🍔", Disponivel = true },
            new Produto { Nome = "Sanduíche Natural", Descricao = "Frango, cenoura, alface e pão integral.", Categoria = "Naturais", Preco = 16.50m, Estoque = 12, Imagem = "🥪", Disponivel = true },
            new Produto { Nome = "Coxinha", Descricao = "Coxinha de frango, preparada diariamente.", Categoria = "Salgados", Preco = 8m, Estoque = 24, Imagem = "🥟", Disponivel = true },
            new Produto { Nome = "Suco de laranja", Descricao = "Suco gelado, 300 ml.", Categoria = "Bebidas", Preco = 7.50m, Estoque = 20, Imagem = "🍊", Disponivel = true },
            new Produto { Nome = "Brownie", Descricao = "Brownie de chocolate.", Categoria = "Doces", Preco = 9m, Estoque = 10, Imagem = "🍫", Disponivel = true },
            new Produto { Nome = "Combo intervalo", Descricao = "X-Burger clássico + suco de laranja.", Categoria = "Combos", Preco = 27.90m, Estoque = 8, Imagem = "🍟", Disponivel = true });
        await db.SaveChangesAsync();
    }
}

app.MapGet("/api/health", () => Results.Ok(new { status = "online", sistema = "Lanchonete SENAI Santa Rosa" }));

app.MapPost("/api/auth/request-code", async (EmailCodeRequest request, LanchoneteDb db, CancellationToken ct) =>
{
    var email = NormalizeEmail(request.Email);
    if (email is null) return Results.BadRequest(new { erro = "Informe um e-mail válido." });
    var now = DateTimeOffset.UtcNow;
    var recent = await db.CodigosEmail.CountAsync(x => x.Email == email && x.CriadoEm > now.AddMinutes(-15), ct);
    if (recent >= 5) return Results.StatusCode(429);

    var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
    var hash = HashCode(email, code);
    db.CodigosEmail.Add(new CodigoEmail { Email = email, Hash = hash, CriadoEm = now, ExpiraEm = now.AddMinutes(10) });
    await db.SaveChangesAsync(ct);
    try { await SendEmailCodeAsync(email, code, ct); }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Falha ao enviar o código de acesso.");
        db.CodigosEmail.RemoveRange(db.CodigosEmail.Where(x => x.Email == email));
        await db.SaveChangesAsync(ct);
        return Results.Problem("Não foi possível enviar o e-mail. Verifique a configuração SMTP.", statusCode: 503);
    }
    return Results.Ok(new { mensagem = "Se o endereço puder receber mensagens, enviaremos um código válido por 10 minutos." });
}).RequireRateLimiting("email-code");

app.MapPost("/api/auth/verify-code", async (VerifyEmailCodeRequest request, HttpContext http, LanchoneteDb db, CancellationToken ct) =>
{
    var email = NormalizeEmail(request.Email);
    if (email is null || request.Code is null || request.Code.Length != 6 || !request.Code.All(char.IsDigit))
        return Results.BadRequest(new { erro = "E-mail ou código inválido." });
    var now = DateTimeOffset.UtcNow;
    var entry = await db.CodigosEmail.Where(x => x.Email == email && x.ExpiraEm > now && !x.Usado).OrderByDescending(x => x.CriadoEm).FirstOrDefaultAsync(ct);
    if (entry is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(entry.Hash), Encoding.UTF8.GetBytes(HashCode(email, request.Code))))
        return Results.BadRequest(new { erro = "Código inválido ou expirado. Solicite outro." });

    entry.Usado = true;
    var user = await db.Usuarios.SingleOrDefaultAsync(x => x.Email == email, ct);
    var allowedStaff = (Environment.GetEnvironmentVariable("STAFF_EMAILS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(NormalizeEmail).Where(x => x is not null).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var role = allowedStaff.Contains(email) ? "funcionario" : "cliente";
    if (user is null)
    {
        user = new Usuario { Email = email, Nome = string.IsNullOrWhiteSpace(request.Nome) ? email.Split('@')[0] : request.Nome.Trim(), Perfil = role, CriadoEm = now };
        db.Usuarios.Add(user);
    }
    else if (role == "funcionario") user.Perfil = role;
    await db.SaveChangesAsync(ct);
    var claims = new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id.ToString()), new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, user.Nome), new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Email, user.Email), new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, user.Perfil) };
    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
    return Results.Ok(new { id = user.Id, nome = user.Nome, email = user.Email, perfil = user.Perfil });
});

app.MapGet("/api/auth/me", (System.Security.Claims.ClaimsPrincipal principal) => principal.Identity?.IsAuthenticated == true
    ? Results.Ok(new { id = principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, nome = principal.Identity.Name, email = principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value, perfil = principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value })
    : Results.Unauthorized());
app.MapPost("/api/auth/logout", async (HttpContext http) => { await http.SignOutAsync(); return Results.NoContent(); });

app.MapGet("/api/produtos", async (LanchoneteDb db, CancellationToken ct) => Results.Ok(await db.Produtos.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct)));
app.MapPost("/api/produtos", async (ProdutoRequest request, LanchoneteDb db, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Nome) || request.Preco <= 0 || request.Estoque < 0) return Results.BadRequest(new { erro = "Dados inválidos." });
    var product = new Produto { Nome = request.Nome.Trim(), Descricao = request.Descricao?.Trim() ?? "", Categoria = request.Categoria?.Trim() ?? "Outros", Preco = request.Preco, Estoque = request.Estoque, Imagem = request.Imagem?.Trim() ?? "🍽️", Disponivel = true };
    db.Produtos.Add(product); await db.SaveChangesAsync(ct); return Results.Created($"/api/produtos/{product.Id}", product);
}).RequireAuthorization("Equipe");
app.MapPut("/api/produtos/{id:int}", async (int id, ProdutoRequest request, LanchoneteDb db, CancellationToken ct) =>
{
    var product = await db.Produtos.FindAsync([id], ct); if (product is null) return Results.NotFound();
    if (request.Preco <= 0 || request.Estoque < 0) return Results.BadRequest(new { erro = "Preço ou estoque inválido." });
    product.Nome = request.Nome.Trim(); product.Descricao = request.Descricao ?? ""; product.Categoria = request.Categoria ?? "Outros"; product.Preco = request.Preco; product.Estoque = request.Estoque; product.Imagem = request.Imagem ?? "🍽️"; product.Disponivel = request.Disponivel;
    await db.SaveChangesAsync(ct); return Results.Ok(product);
}).RequireAuthorization("Equipe");
app.MapDelete("/api/produtos/{id:int}", async (int id, LanchoneteDb db, CancellationToken ct) => { var p = await db.Produtos.FindAsync([id], ct); if (p is null) return Results.NotFound(); db.Remove(p); await db.SaveChangesAsync(ct); return Results.NoContent(); }).RequireAuthorization("Equipe");

app.MapPost("/api/pedidos", async (NovoPedido request, HttpContext http, LanchoneteDb db, CancellationToken ct) =>
{
    var userId = http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    var email = http.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
    if (userId is null || email is null) return Results.Unauthorized();
    if (request.Itens is null || request.Itens.Count == 0 || !new[] { "pix", "cartao", "dinheiro" }.Contains(request.MetodoPagamento)) return Results.BadRequest(new { erro = "Itens ou forma de pagamento inválidos." });

    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
    var aggregated = request.Itens.GroupBy(i => i.ProdutoId).Select(g => new { Id = g.Key, Quantity = g.Sum(i => i.Quantidade) }).ToList();
    if (aggregated.Any(i => i.Quantity < 1)) return Results.BadRequest(new { erro = "Quantidade inválida." });
    var items = new List<ItemPedido>(); decimal total = 0;
    foreach (var item in aggregated)
    {
        var product = await db.Produtos.SingleOrDefaultAsync(p => p.Id == item.Id && p.Disponivel, ct);
        if (product is null) return Results.BadRequest(new { erro = "Produto indisponível." });
        if (product.Estoque < item.Quantity) return Results.Conflict(new { erro = $"Estoque insuficiente: {product.Nome}." });
        product.Estoque -= item.Quantity;
        items.Add(new ItemPedido(product.Id, product.Nome, product.Preco, item.Quantity)); total += product.Preco * item.Quantity;
    }
    var order = new Pedido { Codigo = await db.Pedidos.CountAsync(ct) + 1001, UsuarioId = int.Parse(userId), ClienteEmail = email, ItensJson = JsonSerializer.Serialize(items), ValorTotal = total, MetodoPagamento = request.MetodoPagamento, StatusPagamento = request.MetodoPagamento == "dinheiro" ? "Pendente no balcão" : "Aguardando pagamento", StatusPreparo = "Recebido", Observacoes = request.Observacoes?.Trim() ?? "", CriadoEm = DateTimeOffset.UtcNow };
    db.Pedidos.Add(order); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    return Results.Created($"/api/pedidos/{order.Id}", new { order.Id, order.Codigo, order.ValorTotal, order.StatusPagamento, order.StatusPreparo, order.MetodoPagamento });
}).RequireAuthorization();

app.MapGet("/api/pedidos", async (HttpContext http, LanchoneteDb db, CancellationToken ct) =>
{
    var query = db.Pedidos.AsNoTracking();
    if (!http.User.IsInRole("funcionario")) query = query.Where(p => p.UsuarioId.ToString() == http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var orders = await query.OrderByDescending(p => p.CriadoEm).ToListAsync(ct);
    return Results.Ok(orders.Select(p => new { p.Id, p.Codigo, p.ClienteEmail, itens = JsonSerializer.Deserialize<List<ItemPedido>>(p.ItensJson), p.ValorTotal, p.MetodoPagamento, p.StatusPagamento, p.StatusPreparo, p.Observacoes, p.CriadoEm }));
}).RequireAuthorization();

app.MapPost("/api/pedidos/{id:guid}/checkout", async (Guid id, HttpContext http, LanchoneteDb db, IHttpClientFactory clients, CancellationToken ct) =>
{
    var token = Environment.GetEnvironmentVariable("MERCADOPAGO_ACCESS_TOKEN");
    if (string.IsNullOrWhiteSpace(token)) return Results.Problem("O checkout ainda não foi configurado pelo administrador.", statusCode: 503);
    var order = await db.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct);
    if (order is null) return Results.NotFound();
    if (!http.User.IsInRole("funcionario") && order.UsuarioId.ToString() != http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value) return Results.Forbid();
    if (order.MetodoPagamento == "dinheiro") return Results.BadRequest(new { erro = "Este pedido será pago no balcão." });
    var baseUrl = Environment.GetEnvironmentVariable("APP_PUBLIC_URL")?.TrimEnd('/');
    if (string.IsNullOrWhiteSpace(baseUrl)) return Results.Problem("Configure APP_PUBLIC_URL para habilitar o checkout.", statusCode: 503);
    var mp = clients.CreateClient("mercadopago");
    using var message = new HttpRequestMessage(HttpMethod.Post, "checkout/preferences");
    message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    message.Headers.Add("X-Idempotency-Key", $"order-{order.Id}");
    var paymentTypes = order.MetodoPagamento == "pix" ? new[] { "ticket" } : new[] { "credit_card", "debit_card" };
    message.Content = JsonContent.Create(new { external_reference = order.Id.ToString(), items = new[] { new { title = $"Pedido #{order.Codigo} - Lanchonete SENAI", quantity = 1, unit_price = order.ValorTotal, currency_id = "BRL" } }, payer = new { email = order.ClienteEmail }, payment_methods = new { excluded_payment_types = order.MetodoPagamento == "pix" ? new[] { new { id = "credit_card" }, new { id = "debit_card" } } : new[] { new { id = "ticket" } }, installments = 1 }, notification_url = $"{baseUrl}/api/payments/mercadopago/webhook", back_urls = new { success = $"{baseUrl}/?payment=success", failure = $"{baseUrl}/?payment=failure", pending = $"{baseUrl}/?payment=pending" }, auto_return = "approved" });
    using var response = await mp.SendAsync(message, ct);
    var body = await response.Content.ReadAsStringAsync(ct);
    if (!response.IsSuccessStatusCode) { app.Logger.LogError("Mercado Pago checkout falhou: {Status}", response.StatusCode); return Results.Problem("Não foi possível iniciar o checkout.", statusCode: 502); }
    using var json = JsonDocument.Parse(body);
    var url = json.RootElement.GetProperty("init_point").GetString();
    order.PaymentPreferenceId = json.RootElement.GetProperty("id").GetString(); await db.SaveChangesAsync(ct);
    return Results.Ok(new { checkoutUrl = url, provider = "Mercado Pago", metodo = order.MetodoPagamento });
}).RequireAuthorization();

app.MapPost("/api/payments/mercadopago/webhook", async (HttpRequest request, LanchoneteDb db, IHttpClientFactory clients, CancellationToken ct) =>
{
    var token = Environment.GetEnvironmentVariable("MERCADOPAGO_ACCESS_TOKEN");
    var secret = Environment.GetEnvironmentVariable("MERCADOPAGO_WEBHOOK_SECRET");
    if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(secret)) return Results.StatusCode(503);
    var paymentId = request.Query["data.id"].FirstOrDefault();
    var signature = request.Headers["x-signature"].FirstOrDefault();
    var requestId = request.Headers["x-request-id"].FirstOrDefault();
    var ts = signature?.Split(',').Select(part => part.Split('=', 2)).FirstOrDefault(pair => pair.Length == 2 && pair[0] == "ts")?[1];
    var v1 = signature?.Split(',').Select(part => part.Split('=', 2)).FirstOrDefault(pair => pair.Length == 2 && pair[0] == "v1")?[1];
    if (string.IsNullOrWhiteSpace(paymentId) || string.IsNullOrWhiteSpace(requestId) || string.IsNullOrWhiteSpace(ts) || string.IsNullOrWhiteSpace(v1)) return Results.Unauthorized();
    var manifest = $"id:{paymentId};request-id:{requestId};ts:{ts};";
    var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest)));
    if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(v1.ToLowerInvariant()))) return Results.Unauthorized();

    var mp = clients.CreateClient("mercadopago"); using var get = new HttpRequestMessage(HttpMethod.Get, $"v1/payments/{Uri.EscapeDataString(paymentId)}"); get.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    using var response = await mp.SendAsync(get, ct); if (!response.IsSuccessStatusCode) return Results.StatusCode(502);
    using var payment = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    var root = payment.RootElement; var external = root.GetProperty("external_reference").GetString(); var status = root.GetProperty("status").GetString();
    if (!Guid.TryParse(external, out var orderId)) return Results.BadRequest();
    var order = await db.Pedidos.SingleOrDefaultAsync(p => p.Id == orderId, ct); if (order is null) return Results.NotFound();
    if (status == "approved" && order.StatusPagamento != "Confirmado")
    {
        order.StatusPagamento = "Confirmado";
        db.Movimentacoes.Add(new Movimentacao { PedidoId = order.Id, Tipo = "Entrada", Origem = $"Pedido #{order.Codigo}", Valor = order.ValorTotal, Metodo = order.MetodoPagamento, DataHora = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
    }
    return Results.Ok();
});

app.MapPost("/api/pedidos/{id:guid}/pagar-balcao", async (Guid id, LanchoneteDb db, CancellationToken ct) =>
{
    var order = await db.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct); if (order is null) return Results.NotFound();
    if (order.MetodoPagamento != "dinheiro") return Results.BadRequest(new { erro = "Este pedido não é pagamento em dinheiro." });
    if (order.StatusPagamento != "Confirmado") { order.StatusPagamento = "Confirmado"; db.Movimentacoes.Add(new Movimentacao { PedidoId = order.Id, Tipo = "Entrada", Origem = $"Pedido #{order.Codigo}", Valor = order.ValorTotal, Metodo = "Dinheiro", DataHora = DateTimeOffset.UtcNow }); await db.SaveChangesAsync(ct); }
    return Results.Ok(new { order.Id, order.StatusPagamento });
}).RequireAuthorization("Equipe");

app.MapPost("/api/pedidos/{id:guid}/cancelar", async (Guid id, HttpContext http, LanchoneteDb db, CancellationToken ct) =>
{
    var order = await db.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct); if (order is null) return Results.NotFound();
    if (!http.User.IsInRole("funcionario") && order.UsuarioId.ToString() != http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value) return Results.Forbid();
    if (order.StatusPreparo != "Recebido") return Results.Conflict(new { erro = "O pedido não pode ser cancelado após o início do preparo." });
    foreach (var item in JsonSerializer.Deserialize<List<ItemPedido>>(order.ItensJson) ?? []) { var p = await db.Produtos.FindAsync([item.ProdutoId], ct); if (p is not null) p.Estoque += item.Quantidade; }
    order.StatusPreparo = "Cancelado";
    if (order.StatusPagamento == "Confirmado") db.Movimentacoes.Add(new Movimentacao { PedidoId = order.Id, Tipo = "Reembolso pendente", Origem = $"Pedido #{order.Codigo}", Valor = order.ValorTotal, Metodo = order.MetodoPagamento, DataHora = DateTimeOffset.UtcNow });
    await db.SaveChangesAsync(ct); return Results.Ok(new { order.Id, order.StatusPreparo, mensagem = "Estoque estornado. Reembolso financeiro, se aplicável, deve ser processado pelo provedor." });
}).RequireAuthorization();

app.MapGet("/api/financeiro", async (LanchoneteDb db, CancellationToken ct) =>
{
    var transactions = await db.Movimentacoes.AsNoTracking().OrderByDescending(x => x.DataHora).ToListAsync(ct);
    var income = transactions.Where(x => x.Tipo == "Entrada").Sum(x => x.Valor);
    var refunds = transactions.Where(x => x.Tipo.StartsWith("Reembolso", StringComparison.Ordinal)).Sum(x => x.Valor);
    return Results.Ok(new { faturamentoBruto = income, reembolsos = refunds, receitaLiquida = income - refunds, transacoes = transactions });
}).RequireAuthorization("Equipe");

app.Run();

static string? NormalizeEmail(string? value)
{
    if (string.IsNullOrWhiteSpace(value)) return null;
    var email = value.Trim().ToLowerInvariant();
    try { return new System.Net.Mail.MailAddress(email).Address == email ? email : null; } catch { return null; }
}
static string HashCode(string email, string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{email}:{code}:{Environment.GetEnvironmentVariable("AUTH_CODE_PEPPER") ?? ""}")));
static string BuildConnectionString(string? value)
{
    if (string.IsNullOrWhiteSpace(value)) return "";
    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return value;
    var builder = new NpgsqlConnectionStringBuilder { Host = uri.Host, Port = uri.Port > 0 ? uri.Port : 5432, Database = uri.AbsolutePath.Trim('/'), Username = Uri.UnescapeDataString(uri.UserInfo.Split(':')[0]), Password = Uri.UnescapeDataString(uri.UserInfo.Contains(':') ? uri.UserInfo[(uri.UserInfo.IndexOf(':') + 1)..] : ""), SslMode = SslMode.Require };
    return builder.ConnectionString;
}
static async Task SendEmailCodeAsync(string email, string code, CancellationToken ct)
{
    var host = Environment.GetEnvironmentVariable("SMTP_HOST"); var username = Environment.GetEnvironmentVariable("SMTP_USERNAME"); var password = Environment.GetEnvironmentVariable("SMTP_PASSWORD"); var from = Environment.GetEnvironmentVariable("SMTP_FROM");
    if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from)) throw new InvalidOperationException("SMTP_HOST e SMTP_FROM são obrigatórios.");
    using var client = new SmtpClient(host, int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var port) ? port : 587) { EnableSsl = true, Credentials = string.IsNullOrWhiteSpace(username) ? CredentialCache.DefaultNetworkCredentials : new NetworkCredential(username, password) };
    using var message = new MailMessage(from, email) { Subject = "Seu código de acesso - Lanchonete SENAI", Body = $"Seu código de acesso é {code}. Ele expira em 10 minutos. Se você não solicitou, ignore este e-mail.", IsBodyHtml = false };
    await client.SendMailAsync(message, ct);
}

sealed class LanchoneteDb(DbContextOptions<LanchoneteDb> options) : DbContext(options)
{
    public DbSet<Produto> Produtos => Set<Produto>(); public DbSet<Usuario> Usuarios => Set<Usuario>(); public DbSet<CodigoEmail> CodigosEmail => Set<CodigoEmail>(); public DbSet<Pedido> Pedidos => Set<Pedido>(); public DbSet<Movimentacao> Movimentacoes => Set<Movimentacao>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Usuario>().HasIndex(x => x.Email).IsUnique(); model.Entity<CodigoEmail>().HasIndex(x => new { x.Email, x.CriadoEm }); model.Entity<Pedido>().HasIndex(x => x.UsuarioId); model.Entity<Pedido>().HasIndex(x => x.PaymentPreferenceId); model.Entity<Movimentacao>().HasIndex(x => x.PedidoId);
        model.Entity<Produto>().Property(x => x.Preco).HasPrecision(10, 2); model.Entity<Pedido>().Property(x => x.ValorTotal).HasPrecision(10, 2); model.Entity<Movimentacao>().Property(x => x.Valor).HasPrecision(10, 2);
    }
}
sealed class Produto { public int Id { get; set; } public string Nome { get; set; } = ""; public string Descricao { get; set; } = ""; public string Categoria { get; set; } = ""; public decimal Preco { get; set; } public int Estoque { get; set; } public string Imagem { get; set; } = "🍽️"; public bool Disponivel { get; set; } }
sealed class Usuario { public int Id { get; set; } public string Email { get; set; } = ""; public string Nome { get; set; } = ""; public string Perfil { get; set; } = "cliente"; public DateTimeOffset CriadoEm { get; set; } }
sealed class CodigoEmail { public int Id { get; set; } public string Email { get; set; } = ""; public string Hash { get; set; } = ""; public DateTimeOffset CriadoEm { get; set; } public DateTimeOffset ExpiraEm { get; set; } public bool Usado { get; set; } }
sealed class Pedido { public Guid Id { get; set; } = Guid.NewGuid(); public int Codigo { get; set; } public int UsuarioId { get; set; } public string ClienteEmail { get; set; } = ""; public string ItensJson { get; set; } = "[]"; public decimal ValorTotal { get; set; } public string MetodoPagamento { get; set; } = ""; public string StatusPagamento { get; set; } = ""; public string StatusPreparo { get; set; } = ""; public string Observacoes { get; set; } = ""; public DateTimeOffset CriadoEm { get; set; } public string? PaymentPreferenceId { get; set; } }
sealed class Movimentacao { public Guid Id { get; set; } = Guid.NewGuid(); public Guid PedidoId { get; set; } public string Tipo { get; set; } = ""; public string Origem { get; set; } = ""; public decimal Valor { get; set; } public string Metodo { get; set; } = ""; public DateTimeOffset DataHora { get; set; } }
record EmailCodeRequest(string Email, string? Nome); record VerifyEmailCodeRequest(string Email, string Code, string? Nome); record ProdutoRequest(string Nome, string? Descricao, string? Categoria, decimal Preco, int Estoque, string? Imagem, bool Disponivel = true); record ItemPedidoRequest(int ProdutoId, int Quantidade); record NovoPedido(List<ItemPedidoRequest>? Itens, string MetodoPagamento, string? Observacoes);
