# dotnet-webapi-tutorial

A complete, hands-on tutorial for building a CRUD REST API with **ASP.NET Core 10** (.NET 10 LTS). Organized into Git branches that progressively cover most of the key concepts of the ASP.NET Core ecosystem.

The data model follows `categories` → `products` → `customers` ← `orders`, secured by a JWT authentication system built on ASP.NET Core Identity, including email-based account activation and password reset (see [feature/auth](#featureauth)).

This document is the **complete specification** of the project: it is meant to be followed step by step to implement each branch.

## Table of contents

- [Why .NET 10 and these library choices](#why-net-10-and-these-library-choices)
- [Tech stack](#tech-stack)
- [Data model](#data-model)
- [Two API styles: Controllers vs. Minimal APIs](#two-api-styles-controllers-vs-minimal-apis)
- [Branching strategy](#branching-strategy)
- [Project structure](#project-structure)
- [Standard response format](#standard-response-format)
- [Testing strategy](#testing-strategy)
- [Git commit convention](#git-commit-convention)
- [feature/core-architecture](#featurecore-architecture)
- [feature/categories](#featurecategories)
- [feature/products](#featureproducts)
- [feature/customers](#featurecustomers)
- [feature/orders](#featureorders)
- [feature/auth](#featureauth)
- [Order of work](#order-of-work)
- [Code conventions](#code-conventions)
- [Concepts covered](#concepts-covered)
- [How to follow this tutorial](#how-to-follow-this-tutorial)

## Why .NET 10 and these library choices

- **.NET 10 is an LTS release** (November 2025, supported until November 2028). .NET 9 is only Standard Term Support (ends November 2026), not a sound base for a tutorial meant to stay relevant.
- **Mapster instead of AutoMapper**: AutoMapper (and MediatR) moved to a commercial dual-license model in April 2025. A free community tier exists, but this tutorial deliberately avoids any licensing ambiguity by using **Mapster**, which stays fully MIT-licensed and is also faster (compile-time code generation, no runtime reflection).
- **No MediatR / MassTransit**: for the same reason, this tutorial does not introduce a mediator or messaging abstraction library that has gone commercial. If a mediator pattern or messaging is ever needed, a free alternative (a hand-written mediator, or a library such as Wolverine) is used instead.

## Tech stack

| Component | Choice |
|---|---|
| Framework | ASP.NET Core 10 (.NET 10 LTS) |
| Language | C# 13 |
| Database | PostgreSQL 16 (via Docker Compose) |
| ORM | Entity Framework Core 10 |
| Migrations | EF Core Migrations |
| DTO mapping | Mapster (MIT, compile-time code generation) |
| Validation | FluentValidation |
| API documentation | Swashbuckle (Swagger UI) |
| Monitoring | ASP.NET Core Health Checks |
| Email sending | MailKit (SMTP), backed in dev by [Mailtrap](https://mailtrap.io)/[Mailpit](https://github.com/axllent/mailpit) |
| Tests | xUnit, Moq, Testcontainers for .NET, `WebApplicationFactory` |
| CI/CD | GitHub Actions |
| Containerization | Docker, docker-compose |

## Data model

![Core data model](EER.png)

```
categories (id, category_name)
    │ 1
    │
    │ N
products (id, category_id, product_name, unit_price)
    │ 1
    │
    │ N
orders (id, customer_id, product_id, quantity, total)
    │ N
    │
    │ 1
customers (id, first_name, last_name, telephone, email, address)
```

### Column details

**categories**
| Column | Type | Constraints |
|---|---|---|
| id | BIGINT | PK, auto-increment |
| category_name | VARCHAR(255) | NOT NULL |

**products**
| Column | Type | Constraints |
|---|---|---|
| id | BIGINT | PK, auto-increment |
| category_id | BIGINT | FK → categories.id, NOT NULL |
| product_name | VARCHAR(255) | NOT NULL |
| unit_price | FLOAT | NOT NULL, > 0 |

**customers**
| Column | Type | Constraints |
|---|---|---|
| id | BIGINT | PK, auto-increment |
| first_name | VARCHAR(255) | NOT NULL |
| last_name | VARCHAR(255) | NOT NULL |
| telephone | VARCHAR(50) | NOT NULL |
| email | VARCHAR(255) | NOT NULL, UNIQUE |
| address | VARCHAR(255) | NOT NULL |

**orders**
| Column | Type | Constraints |
|---|---|---|
| id | BIGINT | PK, auto-increment |
| customer_id | BIGINT | FK → customers.id, NOT NULL |
| product_id | BIGINT | FK → products.id, NOT NULL |
| quantity | INT | NOT NULL, > 0 |
| total | DOUBLE | NOT NULL, computed = quantity × unit_price |

## Two API styles: Controllers vs. Minimal APIs

ASP.NET Core supports two equally mature ways of exposing HTTP endpoints, and this tutorial deliberately uses both:

- **Controllers** (`[ApiController]`, action methods) for `categories` and `products`: the traditional, attribute-routed MVC style
- **Minimal APIs** (`app.MapGet(...)`, `app.MapPost(...)`, grouped via `MapGroup`) for `customers`: a lighter, more functional style, declared directly against the `WebApplication`/`IEndpointRouteBuilder`

Both styles share the exact same service layer underneath; only the way an HTTP request reaches a use case changes.

## Branching strategy

| Branch | Role |
|---|---|
| `master` | Stable, production-ready code. No direct commits, only merges from `develop`. |
| `develop` | Integration branch. All `feature/*` branches are merged here before `master`. |
| `feature/core-architecture` | Technical foundation: project structure, EF Core/PostgreSQL configuration, Docker, CI. |
| `feature/categories` | `Category` CRUD, Controllers style. |
| `feature/products` | `Product` CRUD, Controllers style (depends on `categories`). |
| `feature/customers` | `Customer` CRUD, Minimal APIs style. |
| `feature/orders` | `Order` CRUD, Controllers style, computes `total`. |
| `feature/auth` | Authentication and authorization (ASP.NET Core Identity + JWT), including account activation and password reset by email. |

## Project structure

```
DotnetWebApiTutorial/
├── .github/
│   ├── workflows/
│   │   ├── ci.yml                           # dotnet build + dotnet test
│   │   └── pr-checks.yml                    # commit message lint on the PR range
│   └── PULL_REQUEST_TEMPLATE.md
├── DotnetWebApiTutorial.sln
├── src/
│   └── DotnetWebApiTutorial/
│       ├── Program.cs
│       ├── appsettings.json
│       ├── appsettings.Development.json
│       ├── Controllers/
│       │   ├── CategoryController.cs
│       │   ├── ProductController.cs
│       │   └── OrderController.cs
│       ├── Endpoints/
│       │   └── CustomerEndpoints.cs         (Minimal API, MapCustomerEndpoints extension method)
│       ├── Models/
│       │   ├── Category.cs
│       │   ├── Product.cs
│       │   ├── Customer.cs
│       │   ├── Order.cs
│       │   └── Identity/
│       │       ├── AppUser.cs
│       │       └── AppRole.cs
│       ├── Dtos/
│       │   ├── Common/
│       │   │   ├── ApiResponse.cs
│       │   │   └── PageResponse.cs
│       │   ├── Category/ (CategoryRequest, CategoryResponse)
│       │   ├── Product/ (ProductRequest, ProductResponse)
│       │   ├── Customer/ (CustomerRequest, CustomerResponse)
│       │   ├── Order/ (OrderRequest, OrderResponse)
│       │   └── Auth/
│       │       ├── RegisterRequest.cs
│       │       ├── LoginRequest.cs
│       │       ├── AuthResponse.cs
│       │       ├── ConfirmEmailRequest.cs
│       │       ├── ResendConfirmationRequest.cs
│       │       ├── ForgotPasswordRequest.cs
│       │       └── ResetPasswordRequest.cs
│       ├── Mapping/
│       │   └── MapsterConfig.cs             (TypeAdapterConfig registrations)
│       ├── Validators/
│       │   ├── CategoryRequestValidator.cs
│       │   ├── ProductRequestValidator.cs
│       │   ├── CustomerRequestValidator.cs
│       │   └── OrderRequestValidator.cs
│       ├── Services/
│       │   ├── Interfaces/
│       │   │   ├── ICategoryService.cs
│       │   │   ├── IProductService.cs
│       │   │   ├── ICustomerService.cs
│       │   │   ├── IOrderService.cs
│       │   │   ├── IAuthService.cs
│       │   │   └── IEmailSender.cs
│       │   └── Implementations/
│       │       ├── CategoryService.cs
│       │       ├── ProductService.cs
│       │       ├── CustomerService.cs
│       │       ├── OrderService.cs
│       │       ├── AuthService.cs
│       │       └── SmtpEmailSender.cs        (MailKit-based IEmailSender implementation)
│       ├── Repositories/
│       │   ├── Interfaces/
│       │   │   ├── ICategoryRepository.cs
│       │   │   ├── IProductRepository.cs
│       │   │   ├── ICustomerRepository.cs
│       │   │   └── IOrderRepository.cs
│       │   └── Implementations/
│       │       ├── CategoryRepository.cs
│       │       ├── ProductRepository.cs
│       │       ├── CustomerRepository.cs
│       │       └── OrderRepository.cs
│       ├── Data/
│       │   ├── AppDbContext.cs
│       │   └── Configurations/               (IEntityTypeConfiguration<T> per entity, Fluent API)
│       ├── Middleware/
│       │   └── ExceptionHandlingMiddleware.cs
│       ├── Exceptions/
│       │   ├── ResourceNotFoundException.cs
│       │   └── BusinessRuleException.cs
│       └── Migrations/                       (generated by EF Core)
├── tests/
│   └── DotnetWebApiTutorial.Tests/
│       ├── Controllers/                      (WebApplicationFactory + HttpClient)
│       ├── Endpoints/                        (Minimal API integration tests)
│       ├── Services/                         (Moq)
│       └── Repositories/                     (Testcontainers PostgreSQL)
├── docker-compose.yml
└── Dockerfile
```

## Standard response format

Every response (success and error alike) is wrapped in a generic `ApiResponse<T>` record.

```csharp
public record ApiResponse<T>(bool Success, string Message, T? Data, DateTime Timestamp)
{
    public static ApiResponse<T> Ok(T data, string message) =>
        new(true, message, data, DateTime.UtcNow);

    public static ApiResponse<T> Fail(string message) =>
        new(false, message, default, DateTime.UtcNow);
}
```

- List endpoints wrap their content in `ApiResponse<PageResponse<T>>` (`PageResponse` carries `Items`, `Page`, `PageSize`, `TotalCount`, `TotalPages`).
- `ExceptionHandlingMiddleware` catches `ResourceNotFoundException` (404), FluentValidation failures (400, with a field-level error list), `BusinessRuleException` (422), and any other exception (500), always returning an `ApiResponse<object?>` with `Success = false`.

## Testing strategy

Every branch from `feature/products` onward is expected to ship all three test layers before its Pull Request is opened: no branch is "done" with only unit tests.

| Layer | Tool | What it verifies | Lives in |
|---|---|---|---|
| Unit | xUnit + Moq | Service logic in isolation (mocked repositories/`UserManager`/`IEmailSender`, no database, no HTTP) | `tests/DotnetWebApiTutorial.Tests/Services/` |
| Integration | xUnit + Testcontainers for .NET (real PostgreSQL container) | Repository/EF Core queries, migrations, Fluent API constraints against a real database | `tests/DotnetWebApiTutorial.Tests/Repositories/` |
| E2E | xUnit + `WebApplicationFactory<Program>` + `HttpClient` (backed by the same Testcontainers PostgreSQL instance) | The full request pipeline (routing, model binding/validation, middleware, `ApiResponse<T>` envelope, real HTTP status codes) for both Controllers and Minimal API endpoints | `tests/DotnetWebApiTutorial.Tests/Controllers/` and `.../Endpoints/` |

`.github/workflows/ci.yml` runs `dotnet test` against the whole solution, so all three layers execute on every push/PR; a branch's checklist is not complete until `dotnet test` passes locally with all three test projects included.

## Git commit convention

All commits follow **Conventional Commits**, checked in CI on every Pull Request (`.github/workflows/pr-checks.yml`).

### Format

```
<type>(<scope>): <short summary>

<body — what was done and why, one sentence per file touched>

<footer — refs, breaking changes>
```

### Types

| Type | When to use |
|---|---|
| `feat` | New feature or file |
| `fix` | Bug fix |
| `refactor` | Code change that is neither a bug fix nor a feature |
| `test` | Adding or updating tests |
| `docs` | Documentation only |
| `chore` | Tooling, config, CI, deps |
| `style` | Formatting (`dotnet format`), no logic change |
| `perf` | Performance improvement |

### Atomic commit rule

> **One commit per file added or modified.** Never group unrelated files in a single commit.

**Good:**
```
feat(categories): add Category model

- Defines the Category domain model with Id and CategoryName properties.
- No persistence annotations, per the domain model convention.
```

**Bad:**
```
feat: add categories feature with model, dto, service, repository and controller
```

### Tooling

- **CI** (`.github/workflows/pr-checks.yml`): validates every commit message on the PR range (`git log <base>..<head>`) against the Conventional Commits pattern (a small regex check, no extra dependency)
- `.github/PULL_REQUEST_TEMPLATE.md`: branch name, task checklist, commit summary, test checklist (unit/integration/E2E pass, `dotnet test` green), code review checklist (no business logic in controllers, DTOs validated, endpoints return `ApiResponse<T>`, atomic commits)

## feature/core-architecture

Technical foundation: project scaffolding, EF Core/PostgreSQL setup, Docker, CI. No business logic yet.

### Tasks

- [x] Create the solution (`dotnet new sln`) and the Web API project (`dotnet new webapi` targeting .NET 10)
- [x] NuGet packages: `Microsoft.EntityFrameworkCore.Design`, `Npgsql.EntityFrameworkCore.PostgreSQL`, `FluentValidation.AspNetCore`, `Mapster`, `Mapster.DependencyInjection`, `Swashbuckle.AspNetCore`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `MailKit`
- [x] Test packages: `xunit`, `Moq`, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`
- [x] Package layout above (`Controllers`, `Endpoints`, `Models`, `Dtos`, `Services`, `Repositories`, `Data`, `Middleware`, `Exceptions`)
- [x] `AppDbContext` with `DbSet<T>` for each entity, `Configurations/` folder with Fluent API mapping (no data annotations on the models themselves, to keep persistence concerns out of the domain classes)
- [x] `appsettings.json`/`appsettings.Development.json`: PostgreSQL connection string, JWT settings placeholders, SMTP settings placeholders (`Smtp:Host`, `Smtp:Port`, `Smtp:User`, `Smtp:Password`, `Smtp:From`), and app base URL used to build activation/reset links (`AppUrl:Frontend`)
- [x] Initial EF Core migration (`dotnet ef migrations add InitialCreate`)
- [x] `ExceptionHandlingMiddleware`, `ApiResponse<T>`, `PageResponse<T>`
- [x] `Program.cs`: `app.MapFallback(...)` returning a 404 `ApiResponse<object?>.Fail("Resource not found")` for any unmatched route, so an unknown URL stays consistent with the rest of the API's response envelope instead of falling back to the framework's plain 404
- [x] `MapsterConfig`: explicit `TypeAdapterConfig` registrations where property names diverge, registered in DI (`services.AddMapster()`)
- [x] Swagger UI configuration, including the "Authorize" button (Bearer JWT) for later use in `feature/auth`
- [x] ASP.NET Core Health Checks (`/health`)
- [x] `docker-compose.yml` (API + PostgreSQL), `Dockerfile` (multi-stage)
- [x] `.github/workflows/ci.yml`: `dotnet build` + `dotnet test`
- [x] `.github/workflows/pr-checks.yml`: validates every commit message on the PR range against the Conventional Commits pattern
- [x] `.github/PULL_REQUEST_TEMPLATE.md`: branch, task checklist, commit summary, test checklist, code review checklist
- [x] Test project scaffolding: `tests/DotnetWebApiTutorial.Tests` with `Controllers/`, `Endpoints/`, `Services/`, `Repositories/` folders wired into the solution
- [x] Unit tests: `ExceptionHandlingMiddleware` maps `ResourceNotFoundException` to 404, a FluentValidation failure to 400 with a field-level error list, `BusinessRuleException` to 422, and any other exception to 500, always inside an `ApiResponse<object?>` with `Success = false`
- [x] E2E test: `GET /health` returns 200
- [x] E2E test: an unmatched route returns 404 with the `ApiResponse<object?>` shape (`Success = false`), via the `MapFallback` handler

## feature/categories

Controllers style (`[ApiController]`).

### Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/v1/categories` | Paginated list |
| GET | `/api/v1/categories/{id}` | Detail |
| POST | `/api/v1/categories` | Create |
| PUT | `/api/v1/categories/{id}` | Update |
| DELETE | `/api/v1/categories/{id}` | Delete |

### Tasks

- [x] `Category` model and EF Core configuration
- [x] `ICategoryRepository` + EF Core-based implementation
- [x] DTOs, Mapster mapping configuration, FluentValidation validator
- [x] `ICategoryService` interface + implementation (contract/implementation pattern, injected via the built-in DI container)
- [x] `CategoryController`
- [x] Unit tests (Moq): `CategoryService`: `GetAll` returns paginated results; `GetById` returns the item for a valid id and throws `ResourceNotFoundException` for an unknown one; `Create`/`Update` map and persist correctly; `Delete` removes the item
- [x] Integration tests (Testcontainers PostgreSQL): `CategoryRepository`: pagination query, constraints are enforced by the database
- [x] E2E tests (`WebApplicationFactory` + `HttpClient`): full CRUD lifecycle on `/api/v1/categories`; 404 `ApiResponse` for an unknown id

## feature/products

Controllers style (`[ApiController]`). Depends on `feature/categories` (a product belongs to a category).

### Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/v1/products` | Paginated list, filterable by `categoryId` |
| GET | `/api/v1/products/{id}` | Detail |
| POST | `/api/v1/products` | Create |
| PUT | `/api/v1/products/{id}` | Update |
| DELETE | `/api/v1/products/{id}` | Delete |

### Tasks

- [x] `Product` model and EF Core configuration (one-to-many relationship with `Category`)
- [x] `IProductRepository` + EF Core-based implementation
- [x] DTOs, Mapster mapping configuration, FluentValidation validator
- [x] `IProductService` interface + implementation (contract/implementation pattern, injected via the built-in DI container)
- [x] Business rule: deleting a category that still has products is forbidden (`BusinessRuleException`) — extends `CategoryService.Delete` now that `Product` exists
- [x] `ProductController`
- [x] Unit tests (Moq): `ProductService`: `GetAll` returns paginated results (including `categoryId` filter); `GetById` returns the item for a valid id and throws `ResourceNotFoundException` for an unknown one; `Create`/`Update` map and persist correctly; `CategoryService.Delete` on a category with products throws `BusinessRuleException`
- [x] Integration tests (Testcontainers PostgreSQL): `ProductRepository`: pagination query, category→product relationship loads correctly, unique/FK constraints are enforced by the database
- [x] E2E tests (`WebApplicationFactory` + `HttpClient`): full CRUD lifecycle on `/api/v1/products`; `categoryId` filter on the products list; 404 `ApiResponse` for an unknown id; 422 `ApiResponse` when deleting a category that still has products

## feature/customers

Minimal APIs style.

### Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/v1/customers` | Paginated list, search by name (`?search=`) |
| GET | `/api/v1/customers/{id}` | Detail |
| POST | `/api/v1/customers` | Create |
| PUT | `/api/v1/customers/{id}` | Update |
| DELETE | `/api/v1/customers/{id}` | Delete |

### Tasks

- [x] `Customer` model and EF Core configuration
- [x] `ICustomerRepository` + implementation
- [x] DTOs, Mapster mapping, FluentValidation validator (email uniqueness enforced in the service)
- [x] `ICustomerService` interface + implementation
- [x] `CustomerEndpoints.cs`: static `MapCustomerEndpoints(this IEndpointRouteBuilder app)` extension method, grouped under `/api/v1/customers` via `MapGroup`, one lambda per route, manual validation call (`IValidator<T>.ValidateAsync`) since Minimal APIs do not run FluentValidation automatically the way `[ApiController]` model binding does
- [x] Registered in `Program.cs` via `app.MapCustomerEndpoints()`
- [x] Unit tests (Moq): `CustomerService`: `Create`/`Update` throw a `BusinessRuleException` on a duplicate email (except when the email belongs to the same customer being updated); `GetAll` applies the `search` filter
- [x] Integration tests (Testcontainers PostgreSQL): `CustomerRepository`: name/email search query, unique email constraint enforced by the database
- [x] E2E tests (`WebApplicationFactory` + `HttpClient` against the Minimal API routes): full CRUD lifecycle on `/api/v1/customers`; `search` query parameter; 400 `ApiResponse` with field-level errors on manual validation failure (proves the Minimal API validation call actually runs); 409/422 on duplicate email

## feature/orders

Controllers style.

### Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/v1/orders` | Paginated list, filterable by `customerId`/`productId` |
| GET | `/api/v1/orders/{id}` | Detail |
| POST | `/api/v1/orders` | Create (computes `total`) |
| PUT | `/api/v1/orders/{id}` | Update |
| DELETE | `/api/v1/orders/{id}` | Delete |

### Tasks

- [x] `Order` model and EF Core configuration (foreign keys to `Customer` and `Product`)
- [x] `IOrderRepository` + implementation, with an EF Core query including related `Customer`/`Product` data (`Include`)
- [x] DTOs, Mapster mapping, FluentValidation validator
- [x] `IOrderService` interface + implementation: computes `Total = Quantity * Product.UnitPrice`, checks that the customer and product exist
- [x] `OrderController`
- [x] Unit tests (Moq): `OrderService`: `Total` is computed as `Quantity * Product.UnitPrice`; throws `ResourceNotFoundException` when the customer or product does not exist; recomputes `Total` on update when `Quantity` changes
- [x] Integration tests (Testcontainers PostgreSQL): `OrderRepository`: `Include`-based query returns the related `Customer`/`Product` data; `customerId`/`productId` filters
- [x] E2E tests (`WebApplicationFactory` + `HttpClient`): full CRUD lifecycle on `/api/v1/orders`; `POST` stores the correct computed `total`; `customerId`/`productId` filters on the list endpoint; 404 `ApiResponse` when creating an order for an unknown customer or product

## feature/auth

Full authentication and authorization: ASP.NET Core Identity + JWT, plus **email account activation** and **password reset**, both driven by tokens sent by email.

![Auth data model](EER-AUTH.png)

This tutorial builds `AppUser`/`AppRole` on top of ASP.NET Core Identity rather than hand-rolling the user/role/token schema, since `UserManager`/`RoleManager` already own and manage that data:

| Concern | How it's implemented |
|---|---|
| Users | `AspNetUsers` (`AppUser : IdentityUser`); account enabled/disabled → `EmailConfirmed`, account lock → `LockoutEnd`/`LockoutEnabled` |
| Roles | `AspNetRoles` (`AppRole : IdentityRole`), assigned via `UserManager.AddToRoleAsync` |
| Authorization | Role-based policies (`[Authorize(Roles = "Admin")]`); fine-grained resource/action permissions are a possible future extension (Identity claims + a policy per claim), out of scope here |
| Account activation token | No persisted table: `UserManager.GenerateEmailConfirmationTokenAsync` returns a self-contained, signed token (Identity's `DataProtectorTokenProvider`), validated statelessly by `ConfirmEmailAsync` |
| Password reset token | Same mechanism, via `GeneratePasswordResetTokenAsync`/`ResetPasswordAsync` |
| Token revocation | Not implemented: there is no `logout`/`refresh` endpoint in this tutorial's scope (JWTs simply expire); revoking a JWT before expiry would require a persisted blacklist or a short-lived JWT + refresh-token pattern, left as a possible follow-up |

### Endpoints

| Method | URL | Description | Access |
|---|---|---|---|
| POST | `/api/v1/auth/register` | Sign up, sends an account-confirmation email | Public |
| POST | `/api/v1/auth/confirm-email` | Confirm the account from the emailed token | Public |
| POST | `/api/v1/auth/resend-confirmation` | Re-send the confirmation email | Public |
| POST | `/api/v1/auth/login` | Sign in, returns a JWT (rejected while the email is unconfirmed) | Public |
| GET | `/api/v1/auth/me` | Current user profile | Authenticated |
| POST | `/api/v1/auth/forgot-password` | Send a password reset email | Public |
| POST | `/api/v1/auth/reset-password` | Consume the reset token, set a new password | Public |

### Authorization rules

| Resource | GET | POST/PUT/DELETE |
|---|---|---|
| categories, products | Public | Admin |
| customers, orders | Authenticated | Admin |

### Tasks

- [x] `AppUser : IdentityUser`, `AppRole : IdentityRole`, EF Core Identity configuration on `AppDbContext`
- [x] `Program.cs`: `AddIdentityCore<AppUser>()` (or `AddIdentity<AppUser, AppRole>()`) with `options.SignIn.RequireConfirmedEmail = true`, `AddEntityFrameworkStores<AppDbContext>()`, `AddDefaultTokenProviders()`
- [x] JWT issuance service (`IAuthService`/`AuthService`): generates a token with claims (`sub`, roles), signed with a symmetric key from configuration
- [x] `Program.cs`: `AddAuthentication().AddJwtBearer(...)`, `AddAuthorization` with role-based policies
- [x] `[Authorize]`/`[Authorize(Roles = "Admin")]` on controllers, equivalent authorization filter applied to the Minimal API customer endpoints (`RequireAuthorization("Admin")`)
- [x] `IEmailSender`/`SmtpEmailSender` (MailKit): reads `Smtp:*` settings from configuration, exposes `SendAsync(string to, string subject, string htmlBody)`
- [x] `IAuthService`/`AuthService` additions on top of `register`/`login`/`me`:
  - `RegisterAsync`: creates the `AppUser` (unconfirmed), calls `UserManager.GenerateEmailConfirmationTokenAsync`, builds a confirmation link (`AppUrl:Frontend` + token, URL-encoded), sends it via `IEmailSender`
  - `ConfirmEmailAsync`: calls `UserManager.ConfirmEmailAsync(user, token)`
  - `ResendConfirmationAsync`: re-issues a fresh confirmation token if the account exists and is not yet confirmed (no-op response either way, to avoid leaking account existence)
  - `LoginAsync`: rejects with a clear error if `EmailConfirmed` is `false`, before checking the password
  - `ForgotPasswordAsync`: calls `UserManager.GeneratePasswordResetTokenAsync`, builds a reset link, sends it via `IEmailSender` (always returns a generic success message, whether or not the email exists, to avoid user enumeration)
  - `ResetPasswordAsync`: calls `UserManager.ResetPasswordAsync(user, token, newPassword)`
- [x] `ConfirmEmailRequest` (`email`, `token`), `ResendConfirmationRequest` (`email`), `ForgotPasswordRequest` (`email`), `ResetPasswordRequest` (`email`, `token`, `newPassword`) DTOs + FluentValidation validators
- [x] `AuthController` (`register`, `confirm-email`, `resend-confirmation`, `login`, `me`, `forgot-password`, `reset-password`)
- [x] Swagger UI: JWT Bearer security scheme wired to the "Authorize" button
- [x] Dev setup: point `Smtp:*` at a local catcher (e.g. [Mailpit](https://github.com/axllent/mailpit) via `docker-compose`, or [Mailtrap](https://mailtrap.io)) so confirmation/reset emails can be inspected without a real mailbox
- [x] Fake `IEmailSender` (captures sent messages instead of hitting SMTP) registered in the test `WebApplicationFactory`, used by both the integration and E2E tests below
- [x] Unit tests (Moq): `AuthService`: `RegisterAsync` creates the user disabled and calls `IEmailSender` with a confirmation link; `LoginAsync` throws when `EmailConfirmed` is `false`, before checking the password; `ForgotPasswordAsync` always returns the same generic message whether or not the account exists; `ResetPasswordAsync` calls `UserManager.ResetPasswordAsync` with the supplied token
- [x] Integration tests (Testcontainers PostgreSQL + Identity): role assignment persists in `AspNetUserRoles`; a test JWT issued directly against a known signing key is accepted by protected routes and rejected when the role claim doesn't match the required policy (no real login flow needed for these)
- [x] E2E tests (`WebApplicationFactory` + the fake `IEmailSender`): register → confirmation email captured → `confirm-email` with the captured token succeeds → `login` succeeds; `login` fails while the account is unconfirmed; `forgot-password` → `reset-password` with the captured token → `login` with the new password succeeds; `reset-password` with a stale/reused token fails; role-based access: `USER` gets 403 on `POST /categories`, `ADMIN` succeeds, unauthenticated gets 401 on `GET /customers`

## Order of work

1. `feature/core-architecture` → Pull Request to `develop`
2. `feature/categories` (depends on `core-architecture`) → Pull Request to `develop`
3. `feature/products` (depends on `categories`) → Pull Request to `develop`
4. `feature/customers` (depends on `core-architecture`) → Pull Request to `develop`
5. `feature/orders` (depends on `products` and `customers`) → Pull Request to `develop`
6. `feature/auth` (secures everything) → Pull Request to `develop`
7. `develop` → `master` once everything is tested and validated

## Code conventions

- Namespace root: `DotnetWebApiTutorial`, one sub-namespace per folder (`.Controllers`, `.Endpoints`, `.Services`, `.Repositories`, ...)
- DTOs: C# `record` types
- **Contract/implementation services**: interfaces in `Services/Interfaces`, implementations in `Services/Implementations`; same pattern for `Repositories`
- Every controller/endpoint returns an `ApiResponse<T>` (or `ApiResponse<PageResponse<T>>` for lists)
- Any service method that writes to the database wraps its EF Core calls so failures roll back cleanly (EF Core's `DbContext` change tracking + `SaveChangesAsync` inside a single unit of work per request)
- Domain models (`Models/`) carry no persistence annotations; EF Core mapping lives entirely in `Data/Configurations` (Fluent API)

## Concepts covered

- ASP.NET Core Web API fundamentals (routing, model binding, dependency injection)
- Two API styles side by side: Controllers and Minimal APIs
- Entity Framework Core: DbContext, Fluent API configuration, migrations, relationships
- DTOs and mapping (Mapster)
- Validation (FluentValidation), both automatic (Controllers) and manual (Minimal APIs)
- Centralized exception handling (middleware)
- Generic `ApiResponse<T>` response contract
- Contract/implementation pattern for services and repositories
- Authentication and authorization (ASP.NET Core Identity, JWT, role-based policies)
- Account activation and password reset via emailed tokens (Identity token providers + MailKit)
- API documentation (Swashbuckle / Swagger UI) with JWT security scheme
- Health Checks
- Testing: xUnit, Moq, Testcontainers for .NET, `WebApplicationFactory`
- Containerization (Docker, docker-compose)
- Continuous integration (GitHub Actions)

## How to follow this tutorial

1. Clone the repository and check out `develop`
2. Create/checkout the `feature/core-architecture` branch and follow its task checklist
3. Continue with `feature/categories`, `feature/products`, `feature/customers`, `feature/orders`, `feature/auth` in that order
4. Open a Pull Request to `develop` at the end of each branch
5. Run the project with `docker-compose up`, then open Swagger UI at `http://localhost:8080/swagger`
