# Lanchonete SENAI Santa Rosa

Aplicação web completa em demonstração para pedidos da lanchonete da unidade Santa Rosa, desenvolvida com HTML/CSS/JavaScript e ASP.NET Core Minimal API .NET 8.

## Executar

```bash
dotnet restore
dotnet run
```

Acesse a URL exibida pelo terminal. Quando executado pelo ASP.NET Core, o site estará disponível em `http://localhost:5000` ou na porta configurada pelo ambiente.

## Recursos da interface

- Cardápio responsivo, busca, categorias, carrinho e observações.
- Login demonstrativo para cliente e funcionário.
- Tour interativo do primeiro acesso.
- Checkout com PIX, cartão ou pagamento no balcão.
- Acompanhamento visual do pedido e cancelamento antes do preparo.
- Painel operacional, cadastro de produtos e controle de estoque.
- Central de suporte com mensagens e chamados.
- Indicadores financeiros e exportação CSV.
- Créditos institucionais de Lucas Costa de Maria no rodapé.

## API REST

- `GET /api/health`
- `GET, POST /api/produtos`
- `PUT, DELETE /api/produtos/{id}`
- `PATCH /api/produtos/{id}/estoque`
- `GET, POST /api/pedidos`
- `GET /api/pedidos/{id}`
- `PATCH /api/pedidos/{id}/pagamento`
- `PATCH /api/pedidos/{id}/status`
- `POST /api/pedidos/{id}/cancelar`
- `GET /api/financeiro`
- `GET, POST /api/suporte`
- `POST /api/suporte/{id}/respostas`
- `PATCH /api/suporte/{id}/encerrar`

## Persistência e segurança

A versão atual usa dados em memória no servidor e `localStorage` na interface. Isso torna o projeto funcional para demonstração e testes locais, mas não é persistência adequada para produção.

Antes da implantação real, é necessário adicionar:

- Banco de dados persistente e transações de estoque.
- Autenticação, hash seguro de PIN/senhas e autorização RBAC no servidor.
- Pagamento real, SMTP/EmailJS ou provedor de e-mails.
- HTTPS, validações, rate limiting e auditoria.
- Testes automatizados e sincronização em tempo real.

## Acesso administrativo de demonstração

No login, selecione **Portal administrativo** e use o PIN `1234`. Esse PIN é exclusivo da demonstração pública e não deve ser usado em produção.

## Créditos

Sistema desenvolvido por Lucas Costa de Maria — Lanchonete SENAI Santa Rosa.
