# Project Name

An AI-powered stock management platform that helps businesses monitor, organize, and optimize inventory operations intelligently. The application uses artificial intelligence to analyze stock movement, predict shortages, automate inventory insights, and improve decision-making in real time. Its main goal is to reduce operational costs, prevent stock issues, and increase efficiency for companies of all sizes. The target audience includes small businesses, warehouses, e-commerce stores, and enterprises that need smarter inventory control and data-driven stock management.

---

# Tech Stack

- Frontend: Angular 21 (PWA, Angular Material)
- Backend: ASP.NET Core (.NET 10), Entity Framework Core
- Database: PostgreSQL 17 (Docker locally, Supabase in production)
- Hosting: Render (Docker), deployed by GitHub Actions

---

# Architecture

A single ASP.NET Core application organized in layers: controllers receive the requests, services hold the stock and report rules, and EF Core accesses PostgreSQL. The Angular app is built into `backend/wwwroot` and served by the same host.

Project structure:

```txt
/backend
  ├── Controllers    HTTP endpoints
  ├── DTOs           API contracts and validation
  ├── Services       business rules (stock, sales, forecast)
  ├── Models         entities (database tables)
  ├── Data           DbContext, connection and demo data
  ├── Migrations     EF Core migrations
  └── Security       session, CSRF, passwords, invites, audit
/backend.Tests       integration tests (real PostgreSQL)
/frontend/src/app
  ├── pages          screens
  ├── components     dialogs and shared visuals
  ├── core           session, guards, interceptor, API errors
  ├── models         TypeScript types
  └── services       HTTP calls
/docs                guides and planning
```

---

# Coding Standards

## General Rules

- Write clean, readable, and maintainable code
- Follow SOLID principles
- Use meaningful variable and method names
- Avoid duplicated code
- Keep methods small and focused
- Prefer composition over inheritance
- Use dependency injection when possible

---

# Naming Conventions

## Variables

```txt
camelCase
```

## Classes

```txt
PascalCase
```

## Interfaces

```txt
IInterfaceName
```

## Constants

```txt
UPPER_CASE
```

---
---

## When Generating Code

- Follow project folder structure
- Respect naming conventions
- Use existing patterns before creating new ones
- Avoid unnecessary dependencies
- Keep consistency across the codebase

---
