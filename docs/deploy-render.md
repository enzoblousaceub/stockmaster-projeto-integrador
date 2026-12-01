# Deploy no Render (passo a passo para iniciante)

Guia para publicar o Stock Master na **sua própria conta** do Render. O Render lê o `render.yaml` na raiz do repositório e cria o site ("Blueprint"). O banco fica no Supabase, e a publicação é feita pela CI.

> Este guia cobre a instalação do zero: site, segredos, primeiro acesso e checagens pós-deploy. O banco e a publicação automática estão detalhados em [`migracao-supabase.md`](migracao-supabase.md).

## 1. Pré-requisitos
1. Conta no [Render](https://render.com) (pode entrar com o GitHub).
2. Projeto do banco criado no [Supabase](https://supabase.com) (passos 1 e 2 de [`migracao-supabase.md`](migracao-supabase.md)), com a URL do *Session pooler* em mãos.
3. O código no **seu** repositório do GitHub (a branch que você quer publicar). O `git push` é feito por você; nada aqui faz push.
4. Dê ao Render acesso ao repositório (Render → *Account Settings → GitHub*, ou durante o passo 2).
5. Um terminal com PowerShell (Windows) ou bash (Linux/Mac) para gerar as chaves (passo 4).

## 2. Criar o serviço pelo Blueprint
1. No Render: **New + → Blueprint** → escolha o repositório → selecione a branch → **Connect**.
2. O Render mostra o que vai criar: o site `estoque-master` (Docker, free). Ele não cria banco.
3. Ele vai pedir os valores marcados com `sync: false`: a `DATABASE_URL` (passo 3) e as variáveis do passo 4. Preencha e clique **Apply**.
4. **Nome ocupado?** O nome do site vira parte da URL (`https://<nome>.onrender.com`) e é único no Render. Se `estoque-master` já existir, edite no `render.yaml` a linha `name: estoque-master` para outro nome (ex.: `estoque-master-seunome`), faça commit e push, e crie o Blueprint de novo.
5. A primeira publicação demora alguns minutos (build do Docker). Acompanhe em **Logs**. Se ela não começar sozinha, use *Manual Deploy → Deploy latest commit*.
6. As próximas são automáticas: no `render.yaml` o auto-deploy do Render fica **desligado** (`autoDeploy: false`), e quem publica é a CI, pelo Deploy Hook, só com testes verdes. Configure o hook pela seção 5 de [`migracao-supabase.md`](migracao-supabase.md).

## 3. Banco de dados
- **Variável lida pelo backend: `DATABASE_URL`.** Formato: `postgresql://usuario:senha@host:5432/banco` (também aceita `postgres://`). Sem ela o app não sobe ("Banco nao configurado").
  - Alternativa só para desenvolvimento: `ConnectionStrings__Default` em formato Npgsql (`Host=...;Database=...;Username=...;Password=...`). `DATABASE_URL` tem prioridade.
- **Banco usado: Supabase Free.** Preencha `DATABASE_URL` com a URL do **Session pooler** (porta 5432). Não use a conexão direta (só IPv6) nem o *Transaction pooler* (porta 6543). Motivos e passo a passo em [`migracao-supabase.md`](migracao-supabase.md).
- **Outro PostgreSQL** também serve: basta informar a URL dele em `DATABASE_URL`. Fora de localhost o app usa SSL por padrão (no Supabase, conferindo o certificado). O Postgres free do Render foi descartado porque expira 30 dias após a criação e não tem backup.
- **Ao subir:** o app aplica as **migrations automaticamente** (cria/atualiza as tabelas). O **seed (dados de demonstração) fica desligado** em produção (`Seed__Enabled=false`); o banco começa vazio. O primeiro Admin é criado a partir dos segredos abaixo.

## 4. Segredos
Preencha no Blueprint (ou depois em *Site → Environment*). Nunca coloque estes valores no repositório.

| Variável | O que é |
|---|---|
| `DATABASE_URL` | URL do banco (passo 3); contém a senha |
| `Auth__AdminEmail` | e-mail (login) do primeiro Admin. Se já existir um Admin de antes do login por e-mail, ele passa a usar este e-mail com a mesma senha |
| `Email__ResendApiKey` / `Email__From` / `App__PublicBaseUrl` | convite por e-mail (Resend). Sem elas o Admin vê o código na tela. Pendente: domínio verificado |
| `Auth__AdminSenha` | senha do primeiro Admin (mín. 8, não pode ser comum). Só é lida na criação; pode remover depois |
| `Auth__CodeHmacKey` | chave base64 de 32 bytes (protege os códigos de ativação). Sem ela, criar usuário dá `503 service_misconfigured` |
| `Auth__KeyEncryptionKey` | chave base64 de 32 bytes (cifra as chaves de sessão no banco). Em produção o app **não sobe** sem ela (no Render, a versão anterior continua no ar) |

Gerar uma chave base64 de 32 bytes (rode **duas vezes**, uma para cada chave, valores diferentes):

- Windows (PowerShell):
  ```powershell
  $b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
  ```
- Linux/Mac:
  ```bash
  openssl rand -base64 32
  ```

Guarde as chaves em um gerenciador de senhas: girar `Auth__CodeHmacKey` invalida códigos pendentes; girar `Auth__KeyEncryptionKey` desloga todo mundo.

## 5. Primeiro acesso
1. Abra `https://<nome>.onrender.com` (a primeira abertura pode levar ~1 min: o plano free "acorda").
2. Entre com `Auth__AdminEmail` e `Auth__AdminSenha`.
3. Em **Equipe → Adicionar pessoa**, informe o e-mail e o perfil: **Vendedor** (`Operador`), **Consulta** (`Visualizador`) ou **Dono** (`Admin`). Com o Resend configurado, a pessoa recebe o convite por e-mail. Sem ele, a tela mostra **uma única vez** o **código de ativação** (12 caracteres, `XXXX-XXXX-XXXX`, vale **48 h**, uso único): copie e passe à pessoa.
4. A pessoa abre o link do convite (ou a tela `/ativar`), informa e-mail + código + nova senha (mín. 8) e passa a entrar normalmente.
5. Alguém esqueceu a senha? O Dono usa **Redefinir acesso** em Equipe: gera um novo código e invalida a senha atual. O Dono nunca vê senhas.
6. Cadastre os produtos: em produção o banco começa vazio.

## 6. Checagens pós-deploy (exigidas pela revisão de segurança)
Troque `SITE` pelo endereço público. Em PowerShell use `curl.exe` (não o alias `curl`).

**a) IP real (X-Forwarded-For).** O limite de falhas por IP e a auditoria dependem do IP do cliente.
- Como: faça login com o Admin de dois lugares/redes diferentes (ex.: PC e celular em 4G). Depois consulte a auditoria (`GET https://SITE/api/audit?limite=20` logado como Admin) e compare o campo `ip` dos eventos de login.
- Esperado: **IPs diferentes**, e nenhum igual ao do proxy do Render (faixas `10.x`/`172.x`). Se vierem iguais, avise: o limite `RateLimit__LoginFailuresPerMinute` (20) deve ficar alto e o proxy precisa de ajuste.

**b) Tempo por hash (ms).** Cada login faz PBKDF2 com 210 mil iterações; no plano free (CPU fraca) pode ser lento.
- Como:
  ```bash
  curl -s -o /dev/null -w "healthz %{time_total}s\n" https://SITE/healthz
  curl -s -o /dev/null -w "login   %{time_total}s\n" -X POST https://SITE/api/auth/login -H "Content-Type: application/json" -d '{"email":"teste@exemplo.com","senha":"senha-errada-123"}'
  ```
  Repita 3 vezes (a 1ª pode incluir o "acordar"). Não use o e-mail do Admin: com 5 falhas ele fica bloqueado por 15 min. Na conta, a diferença login − healthz ≈ custo do hash.
- Esperado: **abaixo de ~500 ms**. Se passar de ~1 s, ou aparecer `503 server_busy` com poucos usuários, reduza `Auth__HashConcurrency` (padrão 3) ou suba de plano. Não reduza as iterações.

**c) X-Forwarded-Proto = https.**
- Como: `curl -i -X POST https://SITE/api/auth/login -H "Content-Type: application/json" -d '{"email":"teste@exemplo.com","senha":"x"}'`; depois faça login válido no navegador e, nas ferramentas do navegador (*Application → Cookies*), confira os cookies.
- Esperado: o login errado responde **`401` com `code: invalid_credentials`** (nunca `400 https_required`); após login válido existe o cookie **`__Host-sm.auth`** (HttpOnly, Secure, SameSite=Strict). Se vier `400 https_required`, o proxy não está enviando `X-Forwarded-Proto: https`.

**d) Fluxo CSRF: 403 → GET /me → repetir 1 vez.**
- Como (no navegador, logado, com o Console aberto): apague o cookie `XSRF-TOKEN` (*Application → Cookies*) e execute alguma ação que grave (ex.: criar/editar produto). Observe a aba *Network*.
- Esperado: a escrita falha com **`403` `code: csrf_invalid`**; o front chama **`GET /api/auth/me`** (que reemite o cookie `XSRF-TOKEN`) e **repete a requisição uma única vez**, que passa com `2xx`. Se falhar de novo, a tela deve mostrar o erro (sem laço infinito).

**e) CSP servida no domínio público.**
- Como: `curl -sI https://SITE/ | grep -i content-security-policy` (PowerShell: `curl.exe -sI https://SITE/ | Select-String -Pattern content-security-policy`). Teste também `https://SITE/healthz`.
- Esperado: o cabeçalho existe e começa com `default-src 'self'; script-src 'self' 'sha256-...'`, com `frame-ancestors 'none'`. Com o Console do navegador aberto, o app carrega **sem erros de "Refused to ..."**. Também devem existir `X-Content-Type-Options: nosniff` e `Strict-Transport-Security`.

## 7. Limites do plano free e uso real
- O site **dorme após 15 minutos sem acessos**; o primeiro acesso depois disso leva cerca de 1 minuto para acordar.
- O Supabase Free **pausa o projeto após 7 dias sem uso** (reative no painel; os dados ficam), tem limite de 500 MB e **não tem backup automático**. Faça o `pg_dump` descrito em [`migracao-supabase.md`](migracao-supabase.md).
- Para uso real: (1) use um plano de banco com backup automático; (2) suba o site para um plano que não durma (*Starter* ou superior); (3) guarde as chaves do passo 4; (4) refaça as checagens do passo 6 após qualquer mudança de plano/domínio.
