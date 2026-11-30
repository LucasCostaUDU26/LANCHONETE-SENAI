# Lanchonete SENAI Santa Rosa

Aplicação web demonstrativa para pedidos e operação da lanchonete, com HTML, CSS, JavaScript e API ASP.NET Core Minimal API (.NET 8).

## Executar

```bash
dotnet restore
dotnet run
```

Abra a URL indicada pelo ASP.NET Core (normalmente `http://localhost:5000` ou `https://localhost:5001`). A interface também pode ser aberta diretamente em `index.html`; nessa modalidade os dados são salvos no `localStorage` do navegador.

## Funcionalidades demonstrativas

- Cardápio responsivo com busca, categorias, estoque e carrinho.
- Checkout simulado, acompanhamento de pedidos, etapas operacionais, cancelamento antes do preparo e estorno de estoque.
- Login demonstrativo por perfil, tour de onboarding, central de suporte com respostas da equipe.
- Painel administrativo com fila de pedidos, cadastro/pausa de produtos e ajuste de estoque.
- Livro-caixa de pagamentos confirmados e reembolsos registrados, KPIs e exportação CSV.
- API existente: `GET /api/produtos` e `POST /api/vendas`.

## Acesso de demonstração e limitações

Escolha o perfil **Portal administrativo** e use o PIN `1234` para testar o painel. O portal do cliente cria um perfil local com o nome, e-mail e PIN informados. PIX e cartão são simulações: não há cobrança real, integração com provedor de pagamentos, e-mails, banco de dados compartilhado ou sincronização entre dispositivos. A demonstração guarda os dados no `localStorage` do navegador. O PIN administrativo está no código público e não oferece controle de acesso; não use dados reais nem publique este protótipo como sistema de produção. Para produção, implemente autenticação e autorização no servidor, armazenamento persistente, validações transacionais de estoque e provedores seguros de pagamento/e-mail.

## Créditos

Sistema desenvolvido por Lucas Costa de Maria — Lanchonete SENAI Santa Rosa.
