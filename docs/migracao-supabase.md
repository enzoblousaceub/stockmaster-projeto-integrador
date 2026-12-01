# Migração do banco: Render Postgres → Supabase (plano Free)

O Postgres free do Render expira 30 dias após a criação (o nosso foi criado por volta de 07/11/2026) e não tem backup.
O banco passa a ficar no **Supabase Free**; o site continua no **Render Free**. Tudo sem custo.

## Por que Supabase e o que muda

| | Render Postgres Free | Supabase Free |
|---|---|---|
| Validade | expira em 30 dias | não expira |
| Espaço | 1 GB | 500 MB por projeto |
| Inatividade | — | **projeto pausa após 7 dias sem uso** (reativa no painel, dados mantidos) |
| Backup | não | não (no Free; faça `pg_dump` de tempos em tempos) |

O backend lê `DATABASE_URL` no formato `postgresql://…`, exige TLS fora de localhost e, no Supabase, confere o certificado do banco (`verify-full`) com a CA em `backend/certs/supabase-root-2021.crt` (vale até 26/04/2031).

## 1. Criar o projeto no Supabase
1. https://supabase.com/dashboard → **New project** (organização no plano Free).
2. Nome `stockmaster`, região **West US (North California)** (`us-west-1`, a mais próxima do Render Oregon: menos latência por consulta).
3. Gere uma **senha forte** do banco e guarde no gerenciador de senhas.
4. **Desligue a Data API** (Project Settings → Data API → desativar). O app fala direto com o Postgres;
   a API REST do Supabase só abriria as tabelas para a internet. (Conferido em 26/11: o papel `anon` não tem permissão nas tabelas do app.)

## 2. Pegar a URL de conexão certa
Botão **Connect** no topo do projeto → **Session pooler** (porta **5432**):

```
postgresql://postgres.<ref-do-projeto>:<SENHA>@aws-0-<regiao>.pooler.supabase.com:5432/postgres
```

- **Não use** a "Direct connection" (`db.<ref>.supabase.co`): é só IPv6 e o Render não conecta por IPv6.
- **Não use** o "Transaction pooler" (porta 6543): quebra o lock das migrations do EF e os prepared statements.
- **Não acrescente `?sslmode=require`**: ele desliga a conferência do certificado (o log avisa na subida). Sem `sslmode`, o padrão já é `verify-full`.
- Se a senha tiver caracteres como `@ : / ? #`, codifique-os na URL (ex.: `@` → `%40`).

## 3. Apontar o Render para o Supabase
1. Render → serviço `estoque-master` → **Environment** → `DATABASE_URL` = URL do Session pooler → **Save**.
   (Se ela estava ligada ao banco do Render, remova o vínculo e crie como valor comum.)
2. Aguarde o restart e confira em **Logs** que não há erro de conexão; abra `https://<site>/healthz` → `{"status":"ok"}`.
3. As migrations criam as tabelas no Supabase ao subir (banco ainda vazio, só com o Admin do bootstrap).

## 4. Dados antigos
Decisão de 26/11/2026: os dados do Postgres do Render **não foram copiados**; o Supabase começou do zero
(migrations + Admin do bootstrap). O banco `stockmaster-db` do Render pode ser apagado; ele expiraria em ~09/12 de qualquer forma.

## 5. Deploy automático (CI/CD)
O workflow `.github/workflows/ci.yml` roda build e testes em todo push/PR. Na **main**, se tudo passar,
ele chama o **Deploy Hook** do Render para aquele commit (`ref`) e espera o `/healthz` responder com o número dele.

Configuração (uma vez):
1. Render → `estoque-master` → **Settings → Build & Deploy**:
   - **Auto-Deploy: Off** (quem publica é o CI, só com testes verdes; evita deploy em dobro).
   - **Deploy Hook**: copie a URL (é um segredo: quem tiver ela dispara deploys).
2. GitHub → repositório → **Settings → Environments → New environment** `production`.
   - **Environment secret** `RENDER_DEPLOY_HOOK_URL` = URL do Deploy Hook.
   - **Environment variable** `APP_URL` = `https://estoque-master-w4xl.onrender.com` (sem barra final).
3. Teste: aba **Actions → CI → Run workflow** na `main`.

Observação: se o build falhar ou a versão nova não subir, o Render mantém a anterior no ar e o passo do `/healthz`
**reprova**, porque o commit informado não é o do deploy. O motivo aparece em Render → **Events/Deploys** e **Logs**.

## 6. Manutenção no plano Free
- **Pausa por inatividade (7 dias):** se o sistema ficar uma semana sem uso, o Supabase pausa o projeto e o site responde `503`
  no `/healthz`. Reative em Supabase → projeto → **Restore**. Para apresentações, abra o sistema na véspera.
- **Backup manual** (recomendado antes de mudanças grandes):
  ```bash
  read -rs DESTINO_URL
  docker run --rm -i postgres:17 pg_dump "$DESTINO_URL?sslmode=require" --schema=public --no-owner > backup-$(date +%F).sql
  ```
  (não commite o arquivo de backup: ele tem os dados e hashes de senha.)
