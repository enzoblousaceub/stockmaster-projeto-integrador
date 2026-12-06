# 📦 Stock Master — Estoque e vendas para loja de roupas

O **Stock Master** controla o estoque e registra as vendas de balcão de uma loja de roupas. Foi pensado para o celular e é feito em **.NET** e **Angular**, com **PostgreSQL**.

Este documento explica como rodar, o que o sistema faz, como o código está organizado e como ele é publicado.

---

## 🚀 Como Começar

### Pré-requisitos

*   **[.NET SDK 10](https://dotnet.microsoft.com/download)** (backend)
*   **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (PostgreSQL local e testes)
*   **[Node.js 22](https://nodejs.org/)** (frontend; é a versão usada na CI e no Dockerfile. O Angular 21 aceita 20.19+, 22.12+ ou 24+)

---

## 🛠️ Instalação e Execução

### 1. Clonar o repositório
```bash
git clone <url-do-repositorio>
cd <pasta-do-repositorio>
```

### 2. Subir o banco
Com o Docker Desktop aberto, na raiz do projeto:
```bash
cp .env.example .env          # edite as senhas; o .env nunca vai para o git
docker compose up -d          # postgres:17, exposto só em localhost:5432
```
Ao trocar `POSTGRES_PASSWORD`, use a mesma senha dentro de `DATABASE_URL`.

### 3. Executar o backend
O `dotnet run` **não lê o `.env` sozinho**: carregue as variáveis no terminal antes. Sem `DATABASE_URL` o app não sobe; sem `Auth__AdminEmail` e `Auth__AdminSenha` ele sobe, mas nenhum Admin é criado.

PowerShell:
```powershell
cd backend
Get-Content ..\.env | Where-Object { $_ -match '^[^#\s].*=' } | ForEach-Object { $k, $v = $_ -split '=', 2; Set-Item "env:$k" $v }
dotnet run
```
Bash:
```bash
cd backend
while IFS= read -r l; do l="${l%$'\r'}"; case "$l" in ''|\#*) ;; *) export "${l%%=*}=${l#*=}";; esac; done < ../.env
dotnet run
```
> [!IMPORTANT]
> O backend roda em **http://localhost:8080** e aplica as migrations ao subir. Em desenvolvimento, se não houver nenhum produto, ele cria os dados de demonstração (uma loja de roupas com 24 meses de histórico, com as datas fortes do varejo e peças de estação; `Seed:Enabled=true` em `appsettings.Development.json`). Para incluir fotos, aponte `Seed__ImagesPath` para uma pasta em que o nome de cada arquivo seja o nome do produto (ex.: `Calça Jeans Slim.jpg`; JPEG, PNG ou WebP até 2 MB). Em produção o seed fica **desligado** (`Seed__Enabled=false`).

Para testar como vendedor em desenvolvimento, defina `Seed__TestEmail`, `Seed__TestSenha` e `Seed__TestPerfil=Operador` antes de subir o backend.

### 4. Executar o frontend
Em outro terminal, na raiz do projeto:
```bash
cd frontend
npm ci --legacy-peer-deps
npm start
```
> [!NOTE]
> A aplicação fica em **http://localhost:4200**, e as chamadas para `/api` são repassadas a `http://localhost:8080` pelo `proxy.conf.json`.

---

## 👥 Perfis de acesso

| Perfil (código) | Nome na tela | O que pode fazer |
|---|---|---|
| **Admin** | Dono | Tudo: cadastrar, editar e excluir produtos, dar entrada de mercadoria, vender, ver relatórios e gerenciar a equipe |
| **Operador** | Vendedor | Ver produtos, registrar vendas e desfazer as próprias vendas |
| **Visualizador** | Consulta | Ver produtos, histórico e relatórios, sem alterar nada |

As telas escondem o que a pessoa não pode usar, mas quem garante a permissão é o backend.

---

## 📖 Funcionalidades

### 1. Vender (Dono e Vendedor)
*   O vendedor toca na peça, escolhe material e tamanho e põe na **sacola**, que aceita várias peças.
*   Formas de pagamento: **Dinheiro, Pix, Débito ou Crédito**. A venda não registra preço nem total.
*   A venda é gravada de uma vez: **ou todos os itens saem do estoque, ou nenhum**. Se faltar peça, a tela mostra quanto há de cada item.
*   A sacola sobrevive a uma falha de internet ou a recarregar a página (fica guardada na aba do navegador).
*   **Desfazer:** até 5 minutos depois, por quem vendeu ou por um Dono. As peças voltam ao estoque e nada é apagado do histórico. É tudo ou nada: se um tamanho da venda (ou o produto) foi excluído do cadastro nesse meio tempo, o desfazer é recusado e nada muda.
*   O Vendedor vê só as próprias vendas; o Dono vê todas.

### 2. Início (Dono e Consulta)
*   **Hoje** (Dono): vendas e peças vendidas no dia, ontem e a média por dia dos últimos 7 dias completos.
*   **Pagamentos de hoje** (Dono): quanto entrou em Pix, dinheiro, débito e crédito, com o preço do dia da venda.
*   **Últimos 7 dias:** peças vendidas (comparadas com os 7 dias anteriores), número de vendas e um gráfico de peças por dia. Tocar num dia mostra o número dele.
*   **Precisa repor:** tamanhos esgotados ou no mínimo.
*   **Vai acabar logo:** tamanhos ainda acima do mínimo que, pelo ritmo de vendas dos últimos 30 dias, acabam em até 14 dias.
*   **Mais vendidos:** os 5 produtos com mais peças vendidas nos últimos 7 dias.
*   **Peças paradas:** produtos com estoque e sem venda há 30 dias ou mais (os cadastrados há menos de 30 dias não entram). O valor a preço de venda aparece só para o Dono.
*   Tudo isso vem de uma chamada só, `GET /api/reports/home`. Vendas desfeitas, perdas e uso interno não contam como venda.
*   Atalhos do Dono: registrar venda, chegou mercadoria e cadastrar produto.
*   O Vendedor não tem essa tela: ao entrar, vai direto para **Vender**.

### 3. Produtos
*   Busca por nome ou marca e filtro por tipo de peça.
*   **Grade:** cada produto tem variações de **tamanho × material** (ex.: `40 · Jeans`), cada uma com saldo e estoque mínimo próprios. Peça sem grade usa a variação única **"Único"**.
*   **Ficha:** foto, preço e saldo por tamanho e, para Dono e Consulta, ritmo de venda, sugestão de compra e histórico. O custo e a margem aparecem só para o Dono.
*   **Chegou mercadoria** (Dono): informa quantas peças chegaram de cada tamanho.
*   **Saída sem venda** (Dono): retira peças por perda, defeito, uso interno, devolução ao fornecedor ou outro motivo.

### 4. Cadastro e edição (Dono)
*   Nome, marca, tipo de peça, preço de venda, custo, observações, grade, quantidades e o "avisar com" (estoque mínimo) de cada tamanho.
*   **Foto:** tirada na hora ou da galeria. O navegador reduz e converte para JPEG antes de enviar e mostra a prévia como `data:`, porque a CSP do site não aceita imagens `blob:`. A API aceita JPEG, PNG ou WebP até 2 MB, confere o tipo pelo conteúdo e guarda no PostgreSQL (o disco do Render é temporário).
*   A quantidade pode ser corrigida na edição: a diferença entra no histórico como **Ajuste**. Se uma venda mudar o saldo enquanto a tela está aberta, **a edição não apaga a venda**: o sistema mantém o saldo atual ou avisa do conflito.
*   Tirar um tamanho que ainda tem peças faz essas peças saírem do estoque como Ajuste.

### 5. Histórico de movimentações
*   Tipos: **Entrada**, **Saída** e **Ajuste**. O saldo de cada variação **bate com a soma do histórico** e o sistema não deixa ficar negativo.
*   Registros simultâneos são seguros: as linhas são travadas na transação, e duas vendas não levam a mesma última peça.
*   Excluir um produto mantém o histórico dele: as peças que estavam no estoque saem como Ajuste ("Produto excluido").
*   A **conferência** (informar o saldo contado) e o **ajuste rápido** existem na API, só para Admin, mas **ainda não têm tela**.

### 6. Relatórios (Dono e Consulta)
*   Período de 7, 30 ou 90 dias: entradas, saídas e vendas estimadas. Custo e margem só para o Dono. O valor do estoque (a custo e a preço de venda) não aparece na tela por enquanto, mas a API continua calculando.
*   **Vendas por mês** (não depende do período escolhido): os últimos 12 meses, cada um ao lado do mesmo mês do ano anterior, em R$ ou em peças, com tabela. No topo, o ano até hoje comparado ao mesmo período do ano anterior (comparação justa, já que o mês atual ainda não acabou). Vem de `GET /api/reports/monthly` (24 meses; margem só para o Dono).
*   Os totais e o gráfico usam o mesmo critério: contam também os produtos já excluídos e ignoram ajustes e vendas desfeitas.
*   Perda e uso interno contam como saída, mas não como venda: ficam fora da receita, da margem e dos mais vendidos.
*   Gráfico diário, **reposição sugerida**, **mais vendidos**, **parados**, previsão dos demais produtos e últimas movimentações.
*   A previsão é estatística simples: média diária de **vendas** no período. Perdas, uso interno, devoluções ao fornecedor, ajustes e vendas desfeitas não contam como consumo.
*   Reposição **por tamanho**: entra o que está esgotado, no mínimo ou acaba em até 14 dias; sugestão = vendas de 30 dias + estoque mínimo − saldo (ao menos 1 peça). Todo tamanho alertado no Início aparece aqui.
*   Receita e margem usam o preço e o custo **do dia da venda**, que ficam guardados nela. Vendas anteriores a essa mudança usam os valores atuais do cadastro; se o produto foi excluído, o relatório informa quantas peças ficaram de fora.

### 7. Equipe e conta
*   **Equipe** (Dono): convidar pessoas, mudar o perfil, redefinir o acesso, desbloquear, desativar e reativar. O sistema não permite ficar sem nenhum Dono ativo.
*   **Minha conta** (todos): tema claro ou escuro, trocar a senha e sair de todos os dispositivos.
*   **Auditoria:** login, equipe e cadastro, edição, exclusão e imagem de produtos. A consulta é pela API (`GET /api/audit`); ainda não há tela.

---

## 🔐 Autenticação e segurança

*   Toda a API exige login, exceto `POST /api/auth/login` e `POST /api/auth/ativar`. O `/healthz` também é público e, no Render, informa o commit que está no ar.
*   **Custo:** a API só envia custo e margem ao Dono (Admin); para os outros perfis os campos não existem na resposta.
*   **Primeiro Admin:** criado na inicialização a partir de `Auth__AdminEmail` e `Auth__AdminSenha`, quando não há nenhum Admin ativo. Nunca há senha padrão no código.
*   **Convite:** o Admin cadastra a pessoa, que recebe por e-mail um link (`/ativar#email=…&codigo=…`) com um **código de uso único, válido por 48 h**, e define a própria senha. O envio usa o Resend; sem ele, ou se o envio falhar, o Admin vê o código na tela e o repassa. Ver [`docs/pendencias-resender.MD`](docs/pendencias-resender.MD).
*   **Sessão:** cookie HttpOnly e SameSite=Strict, com limite de 8 h de inatividade e 24 h no total, conferido no banco a cada chamada à API.
*   **Proteções:** CSRF (origem + token), CSP, senhas com PBKDF2, bloqueio de 15 min após 5 falhas, limite de requisições por IP e auditoria guardada por 90 dias.

### Variáveis de ambiente

| Variável | Para que serve |
|---|---|
| `DATABASE_URL` | Conexão com o PostgreSQL (`postgresql://usuario:senha@host:5432/banco`). Sem `sslmode` na URL, o padrão é `verify-full` no Supabase (com a CA em `backend/certs`), sem TLS em localhost e `require` nos demais. Alternativa: `ConnectionStrings__Default` |
| `Auth__AdminEmail`, `Auth__AdminSenha` | Primeiro Admin. **Troque a senha do exemplo** |
| `Auth__CodeHmacKey` | Protege os códigos de convite (base64, ≥ 32 bytes). Girar invalida códigos pendentes |
| `Auth__KeyEncryptionKey` | Cifra as chaves de sessão no banco (base64, ≥ 32 bytes; em produção o sistema **não sobe** sem ela). Girar **desloga todo mundo** |
| `Auth__SecureCookies` | `true` por padrão. Use `false` só em `http://localhost` (em Development já vem assim) |
| `Auth__HashConcurrency` | Verificações de senha simultâneas (padrão: 3). Saturado, a API responde `503 server_busy` |
| `Email__ResendApiKey`, `Email__From`, `App__PublicBaseUrl` | Convite por e-mail |
| `RateLimit__ReadPerMinute`, `RateLimit__WritePerMinute` | Limite por IP na API (padrão: 300 e 120) |
| `RateLimit__LoginFailuresPerMinute` | Falhas de login por IP por minuto (padrão: 20) |
| `Seed__Enabled` | Dados de demonstração. Nunca ligue em produção |
| `Seed__ImagesPath` | Pasta com as fotos da demonstração (opcional; nome do arquivo = nome do produto) |

Gerar uma chave: `openssl rand -base64 32`.

*   Se o banco já teve chaves de sessão gravadas em texto (antes de definir `Auth__KeyEncryptionKey`), limpe uma vez a tabela `DataProtectionKeys` ao ativá-la; senão as chaves antigas valem até expirar (90 dias). Todos precisarão entrar de novo.
*   Em produção o proxy precisa enviar `X-Forwarded-Proto: https`; senão a API responde `400 https_required`.
*   Contas antigas, de quando o login era por nome de usuário: o Admin recebe `Auth__AdminEmail` na inicialização, com a mesma senha. As outras não conseguem entrar e são listadas no log (desative e recrie).

---

## 🔌 API (resumo)

| Método e rota | Perfil |
|---|---|
| `POST /api/auth/login`, `POST /api/auth/ativar` | público |
| `GET /api/auth/me`, `POST /api/auth/logout`, `POST /api/auth/senha` | qualquer pessoa logada |
| `GET /api/products`, `/stats`, `/alerts`, `/categories`, `/{id}`, `/{id}/image` | qualquer pessoa logada |
| `POST /api/products`, `PUT` e `DELETE /api/products/{id}` | Admin |
| `PUT` e `DELETE /api/products/{id}/image` | Admin |
| `POST /api/products/{id}/movements` `{type, variantId, quantity, reason, occurredAt}` | Admin |
| `PATCH /api/products/{id}/quantity` `{delta, variantId}` | Admin |
| `GET /api/products/{id}/movements`, `GET /api/movements?type=&from=&to=&limit=` | Admin, Visualizador |
| `GET /api/reports/summary?days=30` (7 a 365) | Admin, Visualizador |
| `GET /api/reports/home` (resumo do Início; pagamentos e valor parado só para Admin) | Admin, Visualizador |
| `GET /api/reports/monthly` (vendas por mês em 24 meses e ano até hoje x ano anterior; margem só para Admin) | Admin, Visualizador |
| `POST /api/sales` `{paymentMethod, items: [{variantId, quantity}]}` | Admin, Operador |
| `GET /api/sales`, `GET /api/sales/today`, `GET /api/sales/{id}`, `POST /api/sales/{id}/undo` | Admin (todas), Operador (só as próprias) |
| `GET` e `POST /api/users`, `PATCH /api/users/{id}`, `POST /api/users/{id}/reset`, `POST /api/users/{id}/desbloquear` | Admin |
| `GET /api/audit?limite=100` | Admin |

`variantId` é obrigatório quando o produto tem mais de uma variação. Os erros seguem o padrão ProblemDetails (RFC 7807).

---

## 🏗️ Estrutura do Projeto

Em produção, frontend e API são **uma aplicação só**: o Angular é compilado para `backend/wwwroot` e servido pelo mesmo host da API.

```txt
.
├── backend/                  # ASP.NET Core Web API (.NET 10)
│   ├── Controllers/          # Auth, Users (e Audit), Products, Movements, Sales, Reports
│   ├── Services/             # StockService (saldo, vendas e histórico), ForecastService (relatórios), ImageSniffer
│   ├── Data/                 # AppDbContext, conexão, dados de demonstração
│   ├── Migrations/           # EF Core (aplicadas na inicialização)
│   ├── Models/ e DTOs/       # entidades (tabelas) e contratos da API
│   └── Security/             # sessão, CSRF, senhas, convites, bloqueios, auditoria, e-mail
├── backend.Tests/            # testes de integração (PostgreSQL real)
├── frontend/                 # Angular 21 (PWA)
│   └── src/app/
│       ├── pages/            # auth, dashboard, sale, product-list, product-detail, product-form, reports, users
│       ├── components/       # diálogos (equipe, configurações, confirmação) e silhuetas de roupa
│       ├── core/             # sessão, guards, interceptor, erros da API
│       ├── models/           # tipos TypeScript
│       └── services/         # chamadas HTTP
├── docs/                     # deploy, Supabase, e-mail, documento do PI e planejamento de IA
├── docker-compose.yml        # PostgreSQL local
├── Dockerfile                # frontend + backend em uma imagem
├── render.yaml               # serviço web no Render
└── .github/workflows/ci.yml  # build, testes e deploy
```

### Dados
```txt
Product
 ├─ ProductImage       foto (0 ou 1)
 ├─ ProductVariant     tamanho × material, com saldo e mínimo próprios
 └─ StockMovement      Entrada, Saida ou Ajuste de uma variação
        └─ Sale        venda (forma de pagamento, quem vendeu, se foi desfeita)

AppUser · AuditLog · AuthThrottle · DataProtectionKeys
```
O saldo do produto é a soma dos saldos das variações e é mantido pelo backend.

### Testes
```bash
dotnet test backend.Tests            # sobe um PostgreSQL via Testcontainers (Docker aberto)
# sem Docker: aponte para um PostgreSQL já rodando
TEST_POSTGRES="Host=127.0.0.1;Port=5432;Username=postgres;Password=..." dotnet test backend.Tests
cd frontend && npm test -- --watch=false
```

---

## 🧪 Resolução de Problemas

*   **Conflito de porta:** se a 8080, a 4200 ou a 5432 estiver em uso, encerre o processo anterior.
*   **"Banco nao configurado":** `DATABASE_URL` não está definida neste terminal (passo 3).
*   **Não consigo entrar em desenvolvimento:** confira no log se o Admin foi criado. `Auth__AdminEmail` e `Auth__AdminSenha` só valem quando não há nenhum Admin ativo.
*   **Zerar os dados locais:** `docker compose down -v` **apaga todo o banco local**; depois suba de novo.

## ☁️ Deploy

*   **Site:** Render (Docker, plano Free), em https://estoque-master-w4xl.onrender.com.
*   **Banco:** PostgreSQL no **Supabase (plano Free)**, informado em `DATABASE_URL` (URL do *Session pooler*).
*   **Publicação automática:** a cada push na `main`, se build e testes passarem, a CI chama o Deploy Hook do Render. Pull requests rodam os testes, mas não publicam.
*   **Guias:** [`docs/migracao-supabase.md`](docs/migracao-supabase.md) (banco e CI/CD) e [`docs/deploy-render.md`](docs/deploy-render.md) (instalação do zero, segredos e checagens pós-deploy).

> [!WARNING]
> No Supabase Free o projeto **pausa após 7 dias sem uso** (reative no painel; os dados ficam) e **não há backup automático**: faça `pg_dump` periódico (comando no guia).

> [!NOTE]
> **Atualização de bancos antigos:** a migration `StockMovementsCostImages` registra o saldo existente como ajuste "Saldo anterior ao historico" e deixa o custo em R$ 0,00 (preencha na edição). A `ProductVariantsAndSales` cria a variação "Único" para cada produto existente, com o saldo e o mínimo que ele tinha.

---
*Stock Master — Gestão inteligente e simplificada de inventário.*
