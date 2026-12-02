# Frontend do Stock Master

Aplicação em **Angular 21** (componentes standalone, sem Zone.js), com Angular Material e instalável como app (PWA). Para a visão geral do projeto, veja o [README da raiz](../README.md).

## Rodar em desenvolvimento

Requer Node.js 22 e o backend em `http://localhost:8080`.

```bash
npm ci --legacy-peer-deps
npm start
```

Abra `http://localhost:4200/`. As chamadas para `/api` são repassadas ao backend pelo `proxy.conf.json`.

O `--legacy-peer-deps` ainda é necessário por um conflito de versões entre `@angular/core` e `@angular/service-worker`.

## Build

```bash
npm run build -- --configuration production
```

O resultado vai para `../backend/wwwroot`, de onde o ASP.NET Core serve as páginas em produção.

## Testes

```bash
npm test -- --watch=false
```

Os testes unitários usam Vitest. Não há testes de ponta a ponta (e2e) configurados.

## Organização (`src/app`)

| Pasta | Conteúdo |
|---|---|
| `pages/` | Telas: `auth` (login e ativação), `dashboard` (Início), `sale` (Vender), `product-list`, `product-detail`, `product-form`, `reports` e `users` (Equipe) |
| `components/` | Diálogos e silhuetas de roupa (usadas quando a peça não tem foto) |
| `core/` | Sessão, guards de rota, interceptor HTTP e erros da API |
| `services/` | Chamadas à API |
| `models/` | Tipos TypeScript |

- **Rotas e permissões:** `app.routes.ts` e `core/guards.ts`. Os guards só melhoram a navegação; quem garante a permissão é o backend.
- **Menu por perfil:** `app.ts`.
- **Estilos globais e temas:** `src/styles.scss` e `theme.service.ts`.
- **Nomes dos perfis na tela:** Admin = Dono, Operador = Vendedor, Visualizador = Consulta.
