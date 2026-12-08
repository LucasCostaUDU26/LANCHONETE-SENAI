# Lanchonete SENAI Santa Rosa

Aplicação web demonstrativa com API ASP.NET Core .NET 8, autenticação por código de e-mail, PostgreSQL e checkout Mercado Pago.

## Desenvolvimento local

1. Configure PostgreSQL e SMTP.
2. Defina as variáveis de ambiente documentadas abaixo.
3. Execute `dotnet restore && dotnet run` e abra a URL local apresentada pelo servidor.

## Implantação no Render

O `render.yaml` declara o serviço Docker, PostgreSQL e variáveis de configuração. Crie um Blueprint no Render conectado a este repositório, revise o nome público em `APP_PUBLIC_URL` e configure as credenciais de pagamento antes de receber pedidos reais.

## Configuração por ambiente

- `DATABASE_URL`: conexão PostgreSQL; o app aceita URL `postgres://...` ou connection string Npgsql.
- `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM`: envio dos códigos de acesso por e-mail. Porta TLS 587 como padrão.
- `AUTH_CODE_PEPPER`: segredo aleatório para proteger hashes dos códigos.
- `STAFF_EMAILS`: lista separada por vírgula dos e-mails autorizados como funcionários. Não existe seleção de perfil administrativo livre na API.
- `APP_PUBLIC_URL`: endereço público HTTPS, usado no retorno/webhook do checkout.
- `MERCADOPAGO_ACCESS_TOKEN`, `MERCADOPAGO_WEBHOOK_SECRET`: credenciais de produção/sandbox e segredo de assinatura do webhook do Mercado Pago.

## Funcionalidades da vitrine

- A equipe pode enviar fotos de produtos, plano de fundo e logo (PNG, JPG, WEBP ou GIF de até 2 MB). Imagens também podem ser informadas por URL HTTPS; a busca abre o Google Imagens para escolha manual. Verifique licença e direitos de uso.
- O plano de fundo e a logo ficam configurados na aba **Loja e conteúdo**. Imagens enviadas ficam no armazenamento local do navegador nesta versão demonstrativa; não são sincronizadas entre dispositivos. Para produção, use armazenamento de objetos persistente.
- Clientes podem montar um carrinho e agendar a retirada sem criar conta: nome e celular são obrigatórios; e-mail é opcional. PIX e cartão devem ser concluídos em um link de pagamento HTTPS configurado pela equipe. O formulário nunca solicita número de cartão ou senha.
- A experiência web atual é um protótipo local que salva cardápio e pedidos no `localStorage` do navegador. Isso não substitui a API PostgreSQL nem oferece registro de pedidos entre dispositivos. O checkout/API de produção permanece separado e autenticado; configure e integre um provedor antes de usar para cobrança real.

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

O Mercado Pago Checkout Pro apresenta os meios habilitados no checkout hospedado; a experiência final de QR PIX depende da conta e da configuração do provedor. Cartões são digitados/tokenizados no ambiente do provedor; o app não armazena dados de cartão.

O banco inicial usa `EnsureCreated` para facilitar a primeira execução. Para evolução de schema, substitua por migrations EF Core e defina processo de backup/restore. Ainda é necessário conectar a vitrine frontend à API para que pedidos anônimos sejam registrados no banco e sincronizados com a equipe.

## Créditos

Sistema desenvolvido por Lucas Costa de Maria — Lanchonete SENAI Santa Rosa.
