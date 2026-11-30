# Lanchonete SENAI Santa Rosa

Aplicação web demonstrativa com API ASP.NET Core .NET 8, autenticação por código de e-mail, PostgreSQL e checkout Mercado Pago.

## Desenvolvimento local

1. Configure PostgreSQL e SMTP.
2. Defina as variáveis de ambiente documentadas abaixo.
3. Execute `dotnet restore && dotnet run` e abra a URL local apresentada pelo servidor.

## Implantação no Render

O `render.yaml` declara o serviço Docker, PostgreSQL e variáveis de configuração. Crie um Blueprint no Render conectado a este repositório, revise o nome público em `APP_PUBLIC_URL` e configure todos os valores marcados `sync: false` no painel antes de testar. Não compartilhe credenciais nem as grave no Git. Revise plano, cobrança, backups, retenção e limites do provedor antes de colocar em produção.

## Configuração por ambiente

- `DATABASE_URL`: conexão PostgreSQL; o app aceita URL `postgres://...` ou connection string Npgsql.
- `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM`: envio dos códigos de acesso por e-mail. Porta TLS 587 como padrão.
- `AUTH_CODE_PEPPER`: segredo aleatório para proteger hashes dos códigos.
- `STAFF_EMAILS`: lista separada por vírgula dos e-mails autorizados como funcionários. Não existe seleção de perfil administrativo livre.
- `APP_PUBLIC_URL`: endereço público HTTPS, usado no retorno/webhook do checkout.
- `MERCADOPAGO_ACCESS_TOKEN`, `MERCADOPAGO_WEBHOOK_SECRET`: credenciais de produção/sandbox e segredo de assinatura do webhook do Mercado Pago.

## API integrada

- `POST /api/auth/request-code` envia código de uso único de seis dígitos, com expiração de 10 minutos e limite de solicitações.
- `POST /api/auth/verify-code` valida o código e estabelece cookie HttpOnly/Secure.
- `GET /api/auth/me`, `POST /api/auth/logout`.
- `GET /api/produtos`; operações de escrita exigem conta de funcionário autorizada.
- `POST /api/pedidos` exige login, recalcula valores no servidor e baixa estoque dentro de transação PostgreSQL.
- `GET /api/pedidos` limita pedidos ao cliente autenticado, exceto equipe.
- `POST /api/pedidos/{id}/checkout` cria checkout hospedado Mercado Pago; PIX/cartão passam pelo provedor, não pelo app.
- `POST /api/payments/mercadopago/webhook` verifica assinatura e consulta o pagamento ao provedor antes de registrar confirmação.
- Dinheiro fica pendente até confirmação da equipe no balcão via `POST /api/pedidos/{id}/pagar-balcao`.
- `POST /api/pedidos/{id}/cancelar` só permite cancelar antes do preparo e registra reembolso pendente para revisão.
- `GET /api/financeiro` exige perfil funcionário.

## Importante antes do uso real

O Mercado Pago Checkout Pro apresenta os meios habilitados no checkout hospedado; a experiência final de QR PIX depende da conta e da configuração do provedor. Cartões são digitados/tokenizados no ambiente do provedor; o sistema não coleta nem armazena números de cartão. Cancelamento não executa automaticamente reembolso no Mercado Pago: o lançamento fica pendente e precisa de integração/ação de estorno confirmada pelo provedor. Valide assinatura e eventos do webhook com as credenciais oficiais de cada ambiente antes de operar.

O banco inicial usa `EnsureCreated` para facilitar a primeira execução. Para evolução de schema, substitua por migrations EF Core e defina processo de backup/restore. Ainda é necessário conectar a interface web às rotas autenticadas e de checkout antes de o fluxo completo estar disponível aos clientes; a UI existente ainda contém telas de demonstração em `localStorage`. Teste em ambiente sandbox antes de produção.

## Créditos

Sistema desenvolvido por Lucas Costa de Maria — Lanchonete SENAI Santa Rosa.
