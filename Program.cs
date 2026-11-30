using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var produtos = new ConcurrentDictionary<int, Produto>();
var pedidos = new ConcurrentDictionary<Guid, Pedido>();
var movimentacoes = new ConcurrentDictionary<Guid, Movimentacao>();
var tickets = new ConcurrentDictionary<Guid, Ticket>();
var proximoCodigo = 1001;

var iniciais = new[]
{
    new Produto(1, "X-Burger Clássico", "Hambúrguer, queijo, alface e molho da casa.", "Lanches", 22.90m, 18, "🍔", true),
    new Produto(2, "Sanduíche Natural", "Frango, cenoura, alface e pão integral.", "Naturais", 16.50m, 12, "🥪", true),
    new Produto(3, "Coxinha", "Coxinha de frango, preparada diariamente.", "Salgados", 8.00m, 24, "🥟", true),
    new Produto(4, "Suco de laranja", "Suco gelado, 300 ml.", "Bebidas", 7.50m, 20, "🍊", true),
    new Produto(5, "Brownie", "Brownie de chocolate.", "Doces", 9.00m, 10, "🍫", true),
    new Produto(6, "Combo intervalo", "X-Burger clássico + suco de laranja.", "Combos", 27.90m, 8, "🍟", true)
};
foreach (var produto in iniciais) produtos[produto.Id] = produto;

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "online",
    sistema = "Lanchonete SENAI Santa Rosa",
    desenvolvedor = "Lucas Costa de Maria"
}));

app.MapGet("/api/produtos", () => Results.Ok(produtos.Values.OrderBy(p => p.Id).ToList()));

app.MapPost("/api/produtos", (NovoProdutoDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.Nome) || dto.Preco <= 0 || dto.Estoque < 0)
        return Results.BadBadRequest(new { erro = "Dados do produto inválidos." });

    var id = produtos.Keys.DefaultIfEmpty(0).Max() + 1;
    var produto = new Produto(id, dto.Nome.Trim(), dto.Descricao?.Trim() ?? "", dto.Categoria?.Trim() ?? "Outros", dto.Preco, dto.Estoque, dto.Imagem?.Trim() ?? "🍽️", true);
    produtos[id] = produto;
    return Results.Created($"/api/produtos/{id}", produto);
});

app.MapPut("/api/produtos/{id:int}", (int id, AtualizarProdutoDto dto) =>
{
    if (!produtos.TryGetValue(id, out var atual)) return Results.NotFound(new { erro = "Produto não encontrado." });
    if (dto.Preco <= 0 || dto.Estoque < 0) return Results.BadBadRequest(new { erro = "Preço ou estoque inválido." });

    var atualizado = atual with
    {
        Nome = dto.Nome?.Trim() ?? atual.Nome,
        Descricao = dto.Descricao?.Trim() ?? atual.Descricao,
        Categoria = dto.Categoria?.Trim() ?? atual.Categoria,
        Preco = dto.Preco,
        Estoque = dto.Estoque,
        Imagem = dto.Imagem?.Trim() ?? atual.Imagem,
        Disponivel = dto.Disponivel ?? atual.Disponivel
    };
    produtos[id] = atualizado;
    return Results.Ok(atualizado);
});

app.MapPatch("/api/produtos/{id:int}/estoque", (int id, EstoqueDto dto) =>
{
    if (!produtos.TryGetValue(id, out var atual)) return Results.NotFound(new { erro = "Produto não encontrado." });
    if (dto.Estoque < 0) return Results.BadBadRequest(new { erro = "Estoque inválido." });
    produtos[id] = atual with { Estoque = dto.Estoque };
    return Results.Ok(produtos[id]);
});

app.MapDelete("/api/produtos/{id:int}", (int id) =>
{
    if (!produtos.TryRemove(id, out _)) return Results.NotFound(new { erro = "Produto não encontrado." });
    return Results.NoContent();
});

app.MapPost("/api/pedidos", (NovoPedidoDto dto) =>
{
    if (dto.Itens is null || dto.Itens.Count == 0)
        return Results.BadBadRequest(new { erro = "Nenhum item informado." });

    var itensAgrupados = dto.Itens
        .GroupBy(i => i.ProdutoId)
        .Select(g => new { ProdutoId = g.Key, Quantidade = g.Sum(i => i.Quantidade) })
        .ToList();

    if (itensAgrupados.Any(i => i.Quantidade <= 0))
        return Results.BadBadRequest(new { erro = "Quantidade inválida." });

    var itensValidados = new List<ItemPedido>();
    decimal total = 0;

    foreach (var item in itensAgrupados)
    {
        if (!produtos.TryGetValue(item.ProdutoId, out var produto) || !produto.Disponivel)
            return Results.BadBadRequest(new { erro = $"Produto {item.ProdutoId} indisponível." });
        if (produto.Estoque < item.Quantidade)
            return Results.BadBadRequest(new { erro = "Estoque insuficiente.", produto = produto.Nome });

        itensValidados.Add(new ItemPedido(produto.Id, produto.Nome, produto.Preco, item.Quantidade));
        total += produto.Preco * item.Quantidade;
    }

    foreach (var item in itensAgrupados)
    {
        var produto = produtos[item.ProdutoId];
        produtos[item.ProdutoId] = produto with { Estoque = produto.Estoque - item.Quantidade };
    }

    var pedido = new Pedido(
        Guid.NewGuid(),
        Interlocked.Increment(ref proximoCodigo),
        dto.ClienteNome?.Trim() ?? "Cliente",
        dto.ClienteEmail?.Trim() ?? "",
        itensValidados,
        total,
        dto.MetodoPagamento?.Trim() ?? "Pagamento no balcão",
        "Pendente",
        "Recebido",
        dto.Observacoes?.Trim() ?? "",
        DateTimeOffset.UtcNow);

    pedidos[pedido.Id] = pedido;

    return Results.Created($"/api/pedidos/{pedido.Id}", pedido);
});

app.MapGet("/api/pedidos", () => Results.Ok(pedidos.Values.OrderByDescending(p => p.CriadoEm).ToList()));

app.MapGet("/api/pedidos/{id:guid}", (Guid id) =>
    pedidos.TryGetValue(id, out var pedido)
        ? Results.Ok(pedido)
        : Results.NotFound(new { erro = "Pedido não encontrado." }));

app.MapPatch("/api/pedidos/{id:guid}/pagamento", (Guid id) =>
{
    if (!pedidos.TryGetValue(id, out var pedido)) return Results.NotFound(new { erro = "Pedido não encontrado." });
    if (pedido.StatusPagamento == "Confirmado") return Results.Ok(pedido);

    pedido = pedido with { StatusPagamento = "Confirmado" };
    pedidos[id] = pedido;
    movimentacoes[Guid.NewGuid()] = new Movimentacao(Guid.NewGuid(), "Entrada", $"Pedido #{pedido.Codigo}", pedido.Id, pedido.ValorTotal, pedido.MetodoPagamento, DateTimeOffset.UtcNow);
    return Results.Ok(pedido);
});

app.MapPatch("/api/pedidos/{id:guid}/status", (Guid id, StatusPedidoDto dto) =>
{
    if (!pedidos.TryGetValue(id, out var pedido)) return Results.NotFound(new { erro = "Pedido não encontrado." });

    var permitidos = new[] { "Recebido", "Em preparação", "Pronto para retirada", "Entregue", "Cancelado" };
    if (!permitidos.Contains(dto.Status, StringComparer.OrdinalIgnoreCase))
        return Results.BadBadRequest(new { erro = "Status inválido." });

    pedido = pedido with { StatusPreparo = dto.Status };
    pedidos[id] = pedido;
    return Results.Ok(pedido);
});

app.MapPost("/api/pedidos/{id:guid}/cancelar", (Guid id) =>
{
    if (!pedidos.TryGetValue(id, out var pedido)) return Results.NotFound(new { erro = "Pedido não encontrado." });
    if (pedido.StatusPreparo == "Cancelado") return Results.Ok(pedido);

    if (!pedido.StatusPreparo.Equals("Recebido", StringComparison.OrdinalIgnoreCase))
        return Results.Conflict(new { erro = "O pedido não pode ser cancelado automaticamente após o início do preparo." });

    foreach (var item in pedido.Itens)
    {
        if (produtos.TryGetValue(item.ProdutoId, out var produto))
            produtos[item.ProdutoId] = produto with { Estoque = produto.Estoque + item.Quantidade };
    }

    pedido = pedido with { StatusPreparo = "Cancelado" };
    pedidos[id] = pedido;

    if (pedido.StatusPagamento == "Confirmado")
        movimentacoes[Guid.NewGuid()] = new Movimentacao(Guid.NewGuid(), "Saída - reembolso", $"Pedido #{pedido.Codigo}", pedido.Id, pedido.ValorTotal, pedido.MetodoPagamento, DateTimeOffset.UtcNow);

    return Results.Ok(pedido);
});

app.MapGet("/api/financeiro", () =>
{
    var entradas = movimentacoes.Values.Where(m => m.Tipo == "Entrada").Sum(m => m.Valor);
    var reembolsos = movimentacoes.Values.Where(m => m.Tipo.StartsWith("Saída", StringComparison.Ordinal)).Sum(m => m.Valor);
    var pedidosEntregues = pedidos.Values.Where(p => p.StatusPreparo == "Entregue").ToList();
    var ticketMedio = pedidosEntregues.Count == 0 ? 0m : pedidosEntregues.Average(p => p.ValorTotal);

    return Results.Ok(new
    {
        faturamentoBruto = entradas,
        reembolsos,
        receitaLiquida = entradas - reembolsos,
        ticketMedio,
        transacoes = movimentacoes.Values.OrderByDescending(m => m.DataHora).ToList()
    });
});

app.MapPost("/api/suporte", (NovoTicketDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.Assunto) || string.IsNullOrWhiteSpace(dto.Mensagem))
        return Results.BadBadRequest(new { erro = "Assunto e mensagem são obrigatórios." });

    var ticket = new Ticket(Guid.NewGuid(), dto.ClienteNome?.Trim() ?? "Cliente", dto.ClienteEmail?.Trim() ?? "", dto.PedidoId, dto.Assunto.Trim(), "Aberto", new List<MensagemTicket>
    {
        new(dto.ClienteNome?.Trim() ?? "Cliente", dto.Mensagem.Trim(), DateTimeOffset.UtcNow)
    });

    tickets[ticket.Id] = ticket;
    return Results.Created($"/api/suporte/{ticket.Id}", ticket);
});

app.MapGet("/api/suporte", () => Results.Ok(tickets.Values.OrderByDescending(t => t.Mensagens.Max(m => m.DataHora)).ToList()));

app.MapPost("/api/suporte/{id:guid}/respostas", (Guid id, RespostaTicketDto dto) =>
{
    if (!tickets.TryGetValue(id, out var ticket)) return Results.NotFound(new { erro = "Chamado não encontrado." });
    if (string.IsNullOrWhiteSpace(dto.Mensagem)) return Results.BadBadRequest(new { erro = "Mensagem obrigatória." });

    ticket.Mensagens.Add(new(dto.Autor?.Trim() ?? "Equipe", dto.Mensagem.Trim(), DateTimeOffset.UtcNow));
    ticket = ticket with { Status = dto.Autor == "Equipe" ? "Respondido" : ticket.Status };
    tickets[id] = ticket;
    return Results.Ok(ticket);
});

app.MapPatch("/api/suporte/{id:guid}/encerrar", (Guid id) =>
{
    if (!tickets.TryGetValue(id, out var ticket)) return Results.NotFound(new { erro = "Chamado não encontrado." });
    ticket = ticket with { Status = "Encerrado" };
    tickets[id] = ticket;
    return Results.Ok(ticket);
});

app.Run();

record Produto(int Id, string Nome, string Descricao, string Categoria, decimal Preco, int Estoque, string Imagem, bool Disponivel);
record ItemPedido(int ProdutoId, string Nome, decimal Preco, int Quantidade);
record Pedido(Guid Id, int Codigo, string ClienteNome, string ClienteEmail, List<ItemPedido> Itens, decimal ValorTotal, string MetodoPagamento, string StatusPagamento, string StatusPreparo, string Observacoes, DateTimeOffset CriadoEm);
record Movimentacao(Guid Id, string Tipo, string Origem, Guid PedidoId, decimal Valor, string Metodo, DateTimeOffset DataHora);
record MensagemTicket(string Autor, string Texto, DateTimeOffset DataHora);
record Ticket(Guid Id, string ClienteNome, string ClienteEmail, Guid? PedidoId, string Assunto, string Status, List<MensagemTicket> Mensagens);

record NovoProdutoDto(string Nome, string? Descricao, string? Categoria, decimal Preco, int Estoque, string? Imagem);
record AtualizarProdutoDto(string? Nome, string? Descricao, string? Categoria, decimal Preco, int Estoque, string? Imagem, bool? Disponivel);
record EstoqueDto(int Estoque);
record NovoPedidoDto(string? ClienteNome, string? ClienteEmail, List<ItemPedidoDto>? Itens, string? MetodoPagamento, string? Observacoes);
record ItemPedidoDto(int ProdutoId, int Quantidade);
record StatusPedidoDto(string Status);
record NovoTicketDto(string? ClienteNome, string? ClienteEmail, Guid? PedidoId, string Assunto, string Mensagem);
record RespostaTicketDto(string? Autor, string Mensagem);
