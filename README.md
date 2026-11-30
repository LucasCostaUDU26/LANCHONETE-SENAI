# Lanchonete SENAI Santa Rosa

Aplicação web demonstrativa para pedidos da lanchonete, desenvolvida com HTML/CSS/JavaScript e ASP.NET Core Minimal API (.NET 8).

## Executar localmente

```bash
dotnet restore
dotnet run
```

Acesse a URL apresentada pelo terminal. Em execução local, o servidor serve a interface e a API na mesma origem.

## Publicar no Render

O repositório inclui `Dockerfile` e `render.yaml` para implantação do site e da API como um único serviço:

1. Crie um serviço **Blueprint** no Render e conecte `LucasCostaUDU26/LANCHONETE-SENAI`.
2. O Render identifica `render.yaml`, constrói a imagem e publica o aplicativo.
3. Verifique `/api/health` e depois abra a URL `.onrender.com` fornecida pelo Render.
4. Configure domínio próprio e HTTPS no painel do Render, se necessário.

O plano gratuito pode suspender serviços sem tráfego e não é recomendado para operação comercial. Os dados atuais ficam em memória no servidor e são perdidos ao reiniciar/reimplantar; antes de uso real, conecte um banco PostgreSQL persistente e faça backups. O GitHub Pages não hospeda a API ASP.NET Core, por isso o deploy está preparado para Render/Docker.

## Funcionalidades da demonstração

- Cardápio responsivo com categorias, busca, estoque, carrinho e observações.
- Login demonstrativo por perfil, tour de onboarding, pedidos e suporte.
- Painel administrativo com gestão local de produtos/pedidos.
- Livro-caixa demonstrativo e exportação CSV.
- API REST para produtos, pedidos, financeiro e chamados.

## Preferências para a integração de produção

- **Autenticação:** verificação de e-mail por código de uso único. Configure um provedor SMTP (recomendação inicial: Brevo) por variáveis de ambiente/Secrets do Render. A implementação atual de login ainda é demonstrativa; não use os PINs ou perfis locais como controle de acesso de produção.
- **Pagamentos:** PIX por QR Code dinâmico e cartão via checkout de um provedor de pagamentos (recomendação: Mercado Pago); dinheiro pago presencialmente no balcão. Não há cobrança real nesta versão. Para ativar transações, crie a conta do estabelecimento e cadastre os tokens/chaves como secrets no Render — nunca no código, no navegador ou em mensagens públicas. PIX precisa de confirmação de pagamento por webhook assinado antes de registrar receita/liberar produção; cartão deve ser processado pelo checkout/tokenização do provedor, sem armazenar dados do cartão.
- **Hospedagem:** Render com Docker, conforme arquivos deste repositório.

A seleção de provedor não substitui a configuração das credenciais, webhooks, URLs de retorno, regras de privacidade e validação em ambiente sandbox. Não envie senhas, tokens ou chaves de API no chat ou em commits.

## Próximos requisitos antes de operar com clientes

- Banco persistente com transações atômicas de estoque e autorização por registro.
- Autenticação por e-mail implementada no servidor, códigos com expiração/limite de tentativas e papéis administrativos concedidos apenas por funcionário autorizado.
- Integrações de pagamento e envio de e-mail configuradas com secrets e testadas em sandbox.
- Autorização RBAC em cada endpoint; validação de origem, rate limiting, auditoria e política de privacidade.
- Testes automatizados, monitoramento e backups.

## Créditos

Sistema desenvolvido por Lucas Costa de Maria — Lanchonete SENAI Santa Rosa.
