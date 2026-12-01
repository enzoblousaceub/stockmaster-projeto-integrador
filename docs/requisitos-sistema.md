# Requisitos — Stock Master

> **Versão:** 1.0 — 01/12/2026
>
> **Escopo:** sistema de controle de estoque Stock Master, incluindo o cadastro de produtos por foto (IA) e a taxonomia de vestuário.
>
> **Como ler o status:** ✅ implementado e coberto por testes · 🟡 implementado, com ressalva descrita · 🔜 planejado (não implementado).

## 1. Visão geral

O Stock Master é uma aplicação web (SPA em Angular + API em ASP.NET Core) para controlar o estoque de uma empresa: cadastrar produtos, acompanhar quantidades, receber alertas de reposição e gerenciar quem tem acesso. Os requisitos abaixo descrevem **o que o sistema faz** (funcionais) e **como ele deve se comportar** (não funcionais).

### 1.1 Contexto técnico

| Item | Situação |
|------|----------|
| Backend | ASP.NET Core (.NET 10), EF Core, PostgreSQL 17 |
| Frontend | Angular 21 (Angular Material), PWA |
| Perfis | `Admin` (leitura e escrita) e `Visualizador` (somente leitura) |
| Implantação | Render (serviço web em Docker + Postgres) |
| IA | Google Gemini (plano gratuito), atrás da interface `IVisionService` |

### 1.2 Perfis de usuário

| Perfil | O que pode fazer |
|--------|------------------|
| **Admin** | Tudo: gerenciar usuários, criar/editar/excluir produtos, ajustar quantidades, usar a foto para cadastrar, consultar a auditoria |
| **Visualizador** | Somente consultar: painel, lista de produtos, busca e filtros |

---

## 2. Requisitos funcionais

### RF01 — Autenticação por e-mail e senha ✅
O sistema deve permitir que o usuário entre com **e-mail e senha**, saia (logout) e troque a própria senha.

- **Critérios de aceite**
  - Credenciais inválidas retornam mensagem genérica, sem revelar se o e-mail existe.
  - A senha deve ter de 8 a 128 caracteres e não pode ser o próprio e-mail nem ter caracteres repetidos.
  - A sessão expirada redireciona o usuário para a tela de login.
  - Toda a API exige login, exceto login, ativação de conta e o healthcheck.
- **Onde:** `POST /api/auth/login`, `/logout`, `/senha`, `GET /api/auth/me`; tela `/login`.

### RF02 — Convite e ativação de conta por e-mail ✅
O Admin cadastra uma pessoa e o sistema envia um **e-mail de convite** com link e código de uso único. A pessoa define a própria senha ao ativar.

- **Critérios de aceite**
  - O código vale por 48 horas e só pode ser usado uma vez; códigos expirados ou já usados são recusados com mensagem específica.
  - Se o e-mail não for enviado (serviço não configurado ou falha), o Admin vê o código na tela e o repassa à pessoa.
  - O código segue no fragmento (`#`) do link, para não aparecer em logs nem no cabeçalho `Referer`.
- **Onde:** `POST /api/users`, `POST /api/auth/ativar`; tela `/ativar`.

### RF03 — Perfis e controle de permissões ✅
O sistema deve restringir as ações conforme o perfil: **Visualizador só consulta; Admin consulta e altera**.

- **Critérios de aceite**
  - Criar, editar, excluir produtos, ajustar quantidade e gerenciar usuários exigem perfil Admin, tanto na API (403) quanto nas rotas da interface.
  - Os botões de escrita não aparecem para o Visualizador.
  - Por padrão, qualquer endpoint exige usuário autenticado (negação por padrão).

### RF04 — Gestão de usuários (Admin) ✅
O Admin deve poder listar, criar e alterar usuários: mudar perfil, corrigir o e-mail (enquanto a pessoa não ativou o acesso), desativar e reativar, gerar novo código de acesso e desbloquear contas.

- **Critérios de aceite**
  - Não é possível desativar, rebaixar ou redefinir o **último Admin ativo**.
  - Um usuário desativado perde o acesso imediatamente.
  - Redefinir o acesso invalida a senha anterior e gera um novo convite.
- **Onde:** `GET/POST /api/users`, `PATCH /api/users/{id}`, `/reset`, `/desbloquear`; tela `/users`.

### RF05 — Cadastro e edição de produtos ✅
O Admin deve poder criar e editar produtos com: nome, descrição, categoria, **gênero**, **cor**, preço, quantidade e estoque mínimo.

- **Critérios de aceite**
  - Nome (até 200) e categoria (até 100) são obrigatórios; descrição aceita até 500 caracteres; cor, até 50.
  - Preço de 0 a 1.000.000 com no máximo 2 casas decimais; quantidade e estoque mínimo inteiros de 0 a 1.000.000.
  - Gênero só aceita Masculino, Feminino, Unissex ou Infantil; vazio significa "não informado".
  - Os campos de gênero e cor são opcionais, e as categorias já usadas aparecem como sugestão.
  - A tela mostra uma pré-visualização do produto enquanto o usuário digita.
- **Onde:** `POST /api/products`, `PUT /api/products/{id}`; telas `/products/new` e `/products/{id}/edit`.

### RF06 — Consulta de produtos: busca, filtro, ordenação e status ✅
Qualquer usuário autenticado deve poder consultar os produtos com busca, filtro por categoria, ordenação, paginação e indicador de situação do estoque.

- **Critérios de aceite**
  - A busca por texto considera nome e descrição, sem diferenciar maiúsculas de minúsculas e tratando `%` e `_` como texto literal.
  - O status é calculado assim: **Esgotado** (quantidade 0), **Baixo** (quantidade menor ou igual ao estoque mínimo) ou **Em estoque**.
  - A lista exibe gênero e cor quando informados.
  - A lista se adapta ao celular, trocando a tabela por cartões.
- **Onde:** `GET /api/products`, `/categories`, `/taxonomy`; tela `/products`.

### RF07 — Ajuste rápido de quantidade ✅
O Admin deve poder aumentar ou diminuir a quantidade de um produto diretamente na lista (botões + e −).

- **Critérios de aceite**
  - O ajuste é **atômico no banco** (a quantidade é somada ao valor atual), de modo que cliques simultâneos não se sobrescrevem.
  - A quantidade nunca fica abaixo de 0 nem acima de 1.000.000; fora dessa faixa a API responde 409.
  - Produto inexistente responde 404.
- **Onde:** `PATCH /api/products/{id}/quantity`.

### RF08 — Exclusão de produto com confirmação ✅
O Admin deve poder excluir um produto, mediante confirmação.

- **Critérios de aceite**
  - Um diálogo de confirmação aparece antes da exclusão e pode ser cancelado.
  - Produto inexistente responde 404.
- **Onde:** `DELETE /api/products/{id}`.

### RF09 — Painel de controle (dashboard) ✅
A tela inicial deve resumir a situação do estoque.

- **Critérios de aceite**
  - Exibe o total de produtos, o total de itens em estoque e o **valor total em estoque** (quantidade × preço).
  - Destaca a quantidade de produtos com estoque baixo e esgotados.
  - Lista os itens que precisam de reposição, com atalho para editar cada um.
  - Mostra a distribuição por categoria.
- **Onde:** `GET /api/products/stats`; tela `/`.

### RF10 — Cadastro assistido por foto (IA) 🟡
Ao criar um produto, o Admin deve poder **tirar ou escolher uma foto** da peça e receber uma sugestão de nome, descrição, categoria, gênero e cor.

- **Critérios de aceite**
  - A IA só **sugere**; o formulário é preenchido, mas nada é gravado até o Admin revisar e salvar.
  - Os campos preenchidos pela IA ficam marcados como "Sugerido por IA" até serem editados.
  - Categoria, gênero e cor vêm de **listas fechadas** (taxonomia de vestuário com cerca de 60 tipos: roupas, calçados e acessórios; "Outros" para o que não for vestuário). Um valor fora da lista é descartado.
  - Quantidade, preço e estoque mínimo **não** são preenchidos pela foto.
  - A foto é aceita em JPEG, PNG ou WebP, com até 4 MB; o tipo é verificado pelo conteúdo do arquivo.
  - Se a foto não mostrar um produto identificável, o usuário vê uma mensagem orientando a tentar outra foto ou preencher manualmente.
  - Se o serviço de IA estiver indisponível, o cadastro manual continua funcionando.
  - Cada análise é registrada na auditoria.
- **Onde:** `POST /api/products/analyze-image`; botão "Preencher por foto" em `/products/new`.
- **Ressalva:** o gênero é o campo menos preciso, pois o modelo costuma responder "Unissex" quando a peça não define o público. A taxa de acerto ainda **não foi medida** com um conjunto de avaliação (ver seção 4).

---

## 3. Requisitos não funcionais

### 3.1 Segurança

| ID | Requisito | Status |
|----|-----------|--------|
| RNF01 | As senhas devem ser armazenadas com hash **PBKDF2** de pelo menos 210.000 iterações, com a concorrência de cálculo limitada para não saturar o servidor. | ✅ |
| RNF02 | A sessão deve usar cookie `HttpOnly` e `SameSite=Strict` (e `Secure` em produção), ser validada no banco a cada requisição e durar no máximo 24 horas. Requisições que alteram dados exigem **proteção contra CSRF** (token e verificação de origem). | ✅ |
| RNF03 | Após **5 falhas** de login, a conta deve ser bloqueada por **15 minutos**; deve existir também limite de falhas por IP. O Admin pode desbloquear. | ✅ |
| RNF04 | A API deve aplicar **limite de requisições por IP**: 300 leituras e 120 escritas por minuto (configuráveis). A análise de foto tem limite próprio de **30 por usuário por hora**. | ✅ |
| RNF05 | As respostas devem levar cabeçalhos de segurança: CSP, `X-Content-Type-Options`, `Referrer-Policy`, `frame-ancestors 'none'` e HSTS em produção. | ✅ |
| RNF06 | Segredos (chaves de API, de cifragem e senhas) devem ficar **somente em variáveis de ambiente**, nunca no repositório. As chaves de sessão gravadas no banco devem ser cifradas em produção. | ✅ |
| RNF07 | Erros devem seguir o formato padronizado (RFC 7807), sem expor detalhes internos ou stack trace ao cliente. | ✅ |

### 3.2 Auditoria e privacidade

| ID | Requisito | Status |
|----|-----------|--------|
| RNF08 | Eventos relevantes (login, gestão de usuários, convites, análises de foto) devem ser registrados em log de auditoria **sem** senhas, códigos ou corpo das requisições, e consultáveis só por Admin. | ✅ |
| RNF09 | O log de auditoria (que inclui IP) deve ser mantido por **90 dias** e então apagado automaticamente. | ✅ |
| RNF10 | A **foto enviada para análise não deve ser armazenada**: ela só trafega em memória até o provedor de IA. | ✅ |
| RNF11 | O uso do plano **gratuito** do Gemini implica que o Google pode utilizar os dados enviados para melhorar seus produtos. Por isso, as fotos devem se limitar a peças de estoque e não conter pessoas ou informações sensíveis. Para dados sensíveis, migrar para plano pago ou outro provedor. | 🟡 |

### 3.3 Desempenho e custo

| ID | Requisito | Status |
|----|-----------|--------|
| RNF12 | A análise de foto deve responder em **até 5 segundos na maioria dos casos** e nunca prender o usuário por mais de 60 segundos. A foto é reduzida no navegador (máximo de 1024 px) antes do envio. Nas medições locais, o tempo ficou entre 1,5 e 3 segundos. | 🟡 |
| RNF13 | O recurso de foto deve operar **sem custo**, dentro da cota gratuita do provedor, com limite de uso por usuário para protegê-la. | ✅ |
| RNF14 | O ajuste de quantidade deve ser uma operação única e atômica no banco, mantendo a consistência com vários usuários simultâneos. | ✅ |

### 3.4 Confiabilidade e disponibilidade

| ID | Requisito | Status |
|----|-----------|--------|
| RNF15 | Se o modelo de IA principal estiver sobrecarregado, indisponível ou lento, o sistema deve **tentar automaticamente um modelo de reserva** antes de desistir. | ✅ |
| RNF16 | A falha do serviço de IA **não deve afetar** o restante do sistema: o cadastro manual segue disponível e o usuário recebe uma mensagem clara. | ✅ |
| RNF17 | O sistema deve expor um **healthcheck** público (`/healthz`) que verifica a conexão com o banco, para uso pela plataforma de hospedagem. | ✅ |
| RNF18 | As migrações de banco devem ser aplicadas **automaticamente** na inicialização, de forma segura com mais de uma instância. As migrações novas devem ser aditivas, para não quebrar dados existentes. | ✅ |
| RNF19 | O banco gratuito do Render **expira em 30 dias e não tem backup**. Antes de usar dados reais, é necessário migrar para um plano pago com backup. | 🔜 |

### 3.5 Usabilidade, acessibilidade e compatibilidade

| ID | Requisito | Status |
|----|-----------|--------|
| RNF20 | A interface deve ser **responsiva** (computador, tablet e celular) e instalável como **PWA**. | ✅ |
| RNF21 | Deve haver tema **claro e escuro**, respeitando a preferência do sistema. | ✅ |
| RNF22 | Os controles devem ter área de toque adequada para celular, rótulos de acessibilidade (`aria`) e mensagens de erro em **português do Brasil**. | ✅ |
| RNF23 | No celular, o botão de foto deve abrir diretamente a **câmera traseira**; no computador, o seletor de arquivos. | 🟡 |

### 3.6 Manutenibilidade e qualidade

| ID | Requisito | Status |
|----|-----------|--------|
| RNF24 | O provedor de IA deve ficar atrás de uma **interface** (`IVisionService`), de modo que trocá-lo não afete o restante do código. | ✅ |
| RNF25 | As listas de gênero, tipo e cor devem ter **uma única fonte** (`ClothingTaxonomy`), compartilhada por IA, API e formulário. | ✅ |
| RNF26 | O backend deve ter testes automatizados de integração contra **PostgreSQL real**, sem chamar serviços externos (o provedor de IA e o e-mail são simulados nos testes). Situação atual: **138 testes passando**. | ✅ |

---

## 4. Pendências e itens fora do escopo atual

| Item | Observação |
|------|------------|
| Medir a qualidade da IA | Montar conjunto de avaliação (dataset público de moda + fotos reais do estoque) para medir acerto de tipo, gênero e cor. |
| Variações de produto | Hoje cada combinação (por exemplo, camiseta preta M e camiseta preta G) é um **produto separado**; não há grade de tamanhos nem campo de tamanho. |
| Histórico de movimentações | O sistema guarda só a quantidade atual, sem registrar entradas e saídas. É pré-requisito para previsão de reposição e para o assistente descrito em `docs/requisitos-chatbot.md`. |
| Leitura de código de barras | Complemento gratuito e mais preciso que a foto, para itens com etiqueta. |
| Domínio de e-mail próprio | O envio de convites em produção depende de domínio verificado no Resend (ver `docs/pendencias-resender.MD`). |
| Foto de produto armazenada | Fora do escopo: as fotos foram removidas do sistema de propósito. |
