# Quire

Quire is a full-stack stationery shop built with ASP.NET Core MVC 10, Entity Framework Core and Microsoft SQL Server. It includes a customer storefront and account system, transactional checkout, order tracking, product reviews, inventory management, administration and sales reporting.

![Quire homepage](docs/images/screen-home.png)

## Table of contents

- [Overview](#overview)
- [Key features](#key-features)
- [Technology stack](#technology-stack)
- [Screenshots](#screenshots)
- [Application architecture](#application-architecture)
- [Database design](#database-design)
- [Project structure](#project-structure)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Running with Docker](#running-with-docker)
- [Testing](#testing)
- [CI/CD and Azure deployment](#cicd-and-azure-deployment)
- [Health checks and endpoints](#health-checks-and-endpoints)
- [Security](#security)
- [Troubleshooting](#troubleshooting)
- [Documentation](#documentation)

## Overview

Quire sells notebooks, pens, ink, art supplies, desk tools and paper. The system has three main user types:

| User | Purpose |
|---|---|
| Visitor | Browse the catalogue, search products, read reviews and create an account |
| Customer | Shop, manage a cart and addresses, place orders, track and cancel orders, and write reviews |
| Admin | Manage products, categories, inventory, orders, customers, reviews and sales reports |

Quire uses **cash on delivery** and does not collect card details or process online payments.

## Key features

### Storefront

- Responsive desktop and mobile homepage
- 12-products-per-page catalogue
- Search by name
- Category, price and availability filters
- Sorting by name, price or newest
- Product details with images, stock, SKU, price and reviews
- Active-category and active-product filtering

### Customer account

- ASP.NET Core Identity registration and sign-in
- Profile and password management
- Up to 10 saved delivery addresses
- Default address selection
- Customer-specific cart and order pages
- Account lockout after repeated failed sign-in attempts

### Cart and checkout

- Add products with quantity validation
- Update or remove cart items
- Server-calculated subtotal, delivery fee and total
- Free delivery from a configurable subtotal
- Cash-on-delivery payment
- Optional courier note
- Browser and database stock checks
- Protection against duplicate order submissions

### Orders

- Unique order numbers such as `QR-261216-7F3KM9`
- Status flow: `Pending -> Confirmed -> Processing -> Shipped -> Delivered`
- Cancellation to `Cancelled`
- Dated order status history
- Customer cancellation while an order is pending or confirmed
- Automatic stock return on cancellation
- Delivered orders mark their payment as paid

### Product reviews

- A customer can review a product only after receiving it
- One review per customer per product
- Ratings from 1 to 5 stars
- Edit and delete the customer's own review
- Admin visibility control and review deletion
- Hidden reviews are excluded from the displayed average

### Administration

- Dashboard with sales, open order value, pending and total orders
- Latest-order and low-stock summaries
- Product and product-image management
- Category management
- Stock adjustments with audit history
- Order status management
- Customer search and account activation/deactivation
- Review moderation
- Date-based sales reports
- Sales-by-day and sales-by-product views
- Orders-by-status summary
- CSV export

## Technology stack

| Area | Technology |
|---|---|
| Web framework | ASP.NET Core MVC 10 |
| Language | C# |
| Data access | Entity Framework Core 10, LINQ |
| Database | SQL Server, SQL Server Express LocalDB or Azure SQL |
| Authentication | ASP.NET Core Identity |
| Front end | Razor views, Bootstrap, Bootstrap Icons, jQuery |
| Fonts | Figtree and Bricolage Grotesque |
| Testing | xUnit and ASP.NET Core test infrastructure |
| Containers | Docker and Docker Compose |
| CI/CD | GitHub Actions |
| Cloud deployment | Azure App Service and Azure SQL |

Third-party frontend libraries and fonts are stored locally in `src/Quire.Web/wwwroot`, so the application does not need to load them from a CDN.

## Screenshots

### Customer storefront

![Desktop homepage](docs/images/screen-home.png)

![Product details and reviews](docs/images/screen-product.png)

### Mobile shopping

![Quire mobile screens](docs/images/screen-mobile.png)

### Checkout and order tracking

![Checkout page](docs/images/screen-checkout.png)

![Order details](docs/images/screen-order.png)

### Administration

![Admin dashboard](docs/images/screen-dashboard.png)

![Sales reports](docs/images/screen-reports.png)

## Application architecture

Quire follows a layered MVC architecture:

```text
Browser
  |
  v
ASP.NET Core request pipeline
  |
  v
Controllers + Razor views
  |
  v
Application services
  |
  v
Entity Framework Core / ApplicationDbContext
  |
  v
SQL Server
```

![Application layers](docs/images/layers.png)

| Layer | Responsibility |
|---|---|
| `Controllers` / `Areas/Admin/Controllers` | HTTP requests, model validation and response selection |
| `Views` / admin views | Razor HTML rendering |
| `ViewModels` | Form input and page output without exposing entity models |
| `Services` | Business rules, pricing, stock, orders and reports |
| `Models` | Domain entities and enumerations |
| `Configurations/Entities` | EF Core table, relationship and constraint configuration |
| `Data/Migrations` | Database schema evolution |

Controllers do not query the database directly. They depend on service interfaces registered by the dependency-injection container. Services own the application rules, and `ApplicationDbContext` owns persistence.

### Request pipeline

Every request passes through:

1. Exception handling or the development exception page
2. Security headers
3. Status-code re-execution
4. Health checks
5. Optional HTTPS redirect
6. Static-file handling
7. Fixed `en-US` request localization
8. Routing
9. Rate limiting
10. Authentication and authorization

The main pipeline is implemented in `src/Quire.Web/Configurations/RequestPipeline.cs`.

### Checkout transaction

Checkout is intentionally transactional.

![Checkout sequence](docs/images/checkout.png)

Before creating an order, the application:

1. Locks the customer's cart
2. Verifies the delivery address belongs to the customer
3. Reads current product prices and stock
4. Calculates totals on the server
5. Compares the calculated total with the browser value
6. Atomically reduces stock with SQL `UPDATE ... WHERE stock >= quantity`
7. Creates the order, items, payment and status history
8. Clears the cart
9. Commits or rolls back the complete operation

This prevents duplicate checkouts, overselling the last item and accepting a forged browser total.

### Order state machine

![Order status workflow](docs/images/status.png)

Allowed transitions are defined in `Services/OrderWorkflow.cs`:

| Current status | Allowed next statuses |
|---|---|
| Pending | Confirmed, Cancelled |
| Confirmed | Processing, Cancelled |
| Processing | Shipped, Cancelled |
| Shipped | Delivered, Cancelled |
| Delivered | None |
| Cancelled | None |

Customers may cancel pending and confirmed orders. Packing or later stages require staff action.

## Database design

The database is built from EF Core Code First migrations. SQL Server data types include `decimal(18,2)` for money and `datetime2` for timestamps.

![Quire entity relationship diagram](docs/images/er.png)

Main entities:

- `AspNetUsers` and ASP.NET Identity tables
- `CustomerProfile`
- `Address`
- `Category`
- `Product`
- `ProductImage`
- `Cart` and `CartItem`
- `Order`, `OrderItem` and `OrderStatusHistory`
- `Payment`
- `Review`
- `StockMovement`

Important database and application rules include:

- Unique email, SKU, category slug, product slug and order number
- One cart per customer
- One review per customer and product
- Prices greater than zero
- Stock never below zero
- Cart quantities at least one
- Review ratings between 1 and 5
- Order totals equal to subtotal plus delivery fee
- A sold product is hidden rather than deleted
- An order keeps the product name, SKU, unit price and delivery address from checkout
- Deleting an address, category or sold product is constrained to preserve historical records

A standalone SQL schema is available at [docs/database/schema.sql](docs/database/schema.sql).

## Project structure

```text
Quire/
|-- .github/workflows/ci-cd.yml
|-- docs/
|   |-- 1-Software-Requirements-Specification.md
|   |-- 2-Architecture-Document.md
|   |-- 3-Technical-Report.md
|   |-- 4-How-to-Run.md
|   |-- LEARNING-GUIDE.md
|   |-- database/schema.sql
|   `-- images/
|-- scripts/setup.ps1
|-- src/Quire.Web/
|   |-- Areas/Admin/
|   |   |-- Controllers/
|   |   `-- Views/
|   |-- Configurations/
|   |   |-- Entities/
|   |   |-- Options/
|   |   |-- DatabaseHealthCheck.cs
|   |   |-- RequestPipeline.cs
|   |   |-- SecurityHeadersMiddleware.cs
|   |   `-- ServiceRegistration.cs
|   |-- Controllers/
|   |-- Data/
|   |   |-- Migrations/
|   |   |-- ApplicationDbContext.cs
|   |   |-- DatabaseInitializer.cs
|   |   `-- SampleCatalog.cs
|   |-- Models/
|   |-- Services/
|   |-- TagHelpers/
|   |-- ViewComponents/
|   |-- ViewModels/
|   |-- Views/
|   |-- wwwroot/
|   |-- appsettings.json
|   |-- appsettings.Development.json
|   `-- Program.cs
|-- tests/Quire.Tests/
|   |-- Unit/
|   |-- Integration/
|   `-- Infrastructure/
|-- docker-compose.yml
|-- Dockerfile
```

## Getting started

### Prerequisites

#### Windows with Visual Studio

- Windows
- Visual Studio 2026 with the **ASP.NET and web development** workload
- .NET 10 SDK
- SQL Server Express LocalDB

Verify the tools:

```powershell
dotnet --list-sdks
sqllocaldb info
```

The SDK list should contain a `10.*` version, and LocalDB should contain `MSSQLLocalDB`.

#### Docker

- Docker Desktop
- Docker Compose

### Automatic Windows setup

Run the setup script from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\setup.ps1
```

The script:

1. Checks for the .NET SDK and LocalDB
2. Requests an admin email and password
3. Stores secrets outside the repository
4. Restores the NuGet packages
5. Builds the solution
6. Trusts the local HTTPS certificate

The admin password must have at least 10 characters, a lowercase letter and a digit.

Then start the application:

```powershell
dotnet run --project src\Quire.Web
```

Open:

- **HTTPS:** <https://localhost:7240>
- **HTTP:** <http://localhost:5240>

### Manual setup

From the repository root:

```powershell
dotnet user-secrets set "Seed:AdminEmail" "admin@example.com" --project src\Quire.Web
dotnet user-secrets set "Seed:AdminPassword" "ChooseAStrongPassword123" --project src\Quire.Web
dotnet tool restore
dotnet build Quire.slnx
dotnet run --project src\Quire.Web
```

The development settings use:

```text
Server=(localdb)\MSSQLLocalDB
Database=QuireStore
Trusted_Connection=True
TrustServerCertificate=True
```

The first start applies migrations, creates the sample catalogue and creates the configured admin account.

To use SQL Server Express instead:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\setup.ps1 -ConnectionString "Server=localhost\SQLEXPRESS;Database=QuireStore;Trusted_Connection=True;TrustServerCertificate=True"
```

## Configuration

Configuration can come from `appsettings.json`, development settings, environment variables or .NET user secrets.

| Setting | Meaning | Development default |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string | LocalDB |
| `Database:MigrateOnStartup` | Apply migrations when the app starts | `true` |
| `Seed:AdminEmail` | Initial admin email | User secret |
| `Seed:AdminPassword` | Initial admin password | User secret |
| `Seed:SampleCatalog` | Seed 20 sample products | `true` |
| `Shop:CurrencySymbol` | Currency symbol | `$` |
| `Shop:DeliveryFee` | Flat delivery fee | `4.50` |
| `Shop:FreeDeliveryThreshold` | Subtotal for free delivery | `50.00` |
| `Shop:MaxQuantityPerItem` | Maximum cart quantity | `20` |
| `Uploads:Path` | Product image storage directory | `App_Data/uploads` |
| `Uploads:MaxFileSizeMb` | Maximum image size | `2` |
| `Uploads:MaxImagesPerProduct` | Maximum product images | `5` |
| `Security:RequireHttps` | Redirect and secure cookies | `true` |
| `Security:AuthAttemptsPerMinute` | Login/register request limit | `10` |
| `Security:DataProtectionKeysPath` | Persistent data-protection keys | Empty |

Environment variables use the `__` separator. For example:

```text
ConnectionStrings__DefaultConnection
Seed__AdminEmail
Seed__AdminPassword
Security__RequireHttps
Uploads__Path
```

Do not commit passwords or connection strings. Existing admin accounts are not changed when seed settings change.

## Running with Docker

Create a file named `.env` in the project root. Keep it local; Git ignores it.

Fill in the values required by Docker Compose:

```dotenv
DB_PASSWORD=
ADMIN_EMAIL=
ADMIN_PASSWORD=
```

Use your own local values; do not commit or share this file. Development runs can continue using the existing .NET User Secrets.

Start the containers:

```powershell
docker compose up --build
```

Open <http://localhost:8080>.

Docker Compose provides:

- A SQL Server 2022 container
- A containerized ASP.NET Core application
- Persistent SQL data in the `db-data` volume
- Persistent uploads and keys in the `web-data` volume
- A health check for SQL Server
- HTTP-only local access on port 8080

Useful commands:

```powershell
docker compose ps
docker compose logs web
docker compose down
docker compose down --volumes
```

`docker compose down` keeps the database and uploaded files. `docker compose down --volumes` deletes both volumes and the local demo data.

## Testing

Run the complete test project:

```powershell
dotnet test Quire.slnx
```

The test suite covers:

| Area | Test files |
|---|---|
| Pricing and quantities | `PricingServiceTests`, `ShoppingTests` |
| Order state transitions | `OrderWorkflowTests` |
| Cart and checkout | `ShoppingTests` |
| Accounts and authorization | `AccountTests`, `SecurityTests` |
| Catalogue | `CatalogTests` |
| Administration | `AdminTests` |
| Database constraints and migrations | `DatabaseTests` |

Important tested behaviours include:

- Free delivery threshold and cart totals
- Invalid quantities
- Browser-forged totals
- Transaction rollback after stock failure
- Concurrent purchases of the last item
- Duplicate Place Order submissions
- Stock returned exactly once on cancellation
- Customer cancellation restrictions
- Review eligibility
- Cross-user order and address isolation
- Anti-forgery protection
- Security headers
- Admin role protection
- Account deactivation
- Database health checks

To run integration tests against a real SQL Server instance:

```powershell
$env:QUIRE_TEST_SQLSERVER = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test Quire.slnx
Remove-Item Env:QUIRE_TEST_SQLSERVER
```

In Visual Studio, open **Test > Test Explorer** and choose **Run All**.

## CI/CD and Azure deployment

The workflow in `.github/workflows/ci-cd.yml` runs on pushes and pull requests to `main`, and can be started manually.

### CI pipeline

1. Restore and build the solution
2. Run unit and integration tests
3. Start SQL Server 2022 as a test service
4. Check for pending EF Core model changes
5. Run tests against the real SQL Server
6. Generate an idempotent migration script
7. Build and optionally publish the Docker image

The Docker image is pushed to GitHub Container Registry only for pushes to `main`.

### Azure deployment

The deploy job is enabled when `AZURE_WEBAPP_NAME` is configured. It uses:

- Azure App Service for Linux
- Azure SQL Database
- GitHub Actions OIDC
- An environment named `production`
- A required production reviewer
- A migration artifact
- Container deployment
- A post-deployment health check

The deployment flow is:

```text
Push to main
  -> Build and test
  -> Test migrations on SQL Server
  -> Build Docker image
  -> Person approves production
  -> Apply migration script
  -> Deploy container to Azure App Service
  -> Check /health/ready
```

Required GitHub production variables and secrets are documented in [docs/4-How-to-Run.md](docs/4-How-to-Run.md).

## Health checks and endpoints

| URL | Purpose |
|---|---|
| `/health/live` | Application process is responding |
| `/health/ready` | Application and database are ready |
| `/` | Storefront homepage |
| `/products` | Product catalogue |
| `/products/{slug}` | Product details |
| `/cart` | Shopping cart |
| `/checkout` | Checkout |
| `/orders` | Customer order history |
| `/addresses` | Saved delivery addresses |
| `/account/profile` | Customer profile |
| `/account/login` | Sign-in |
| `/account/register` | Registration |
| `/admin` | Admin dashboard |
| `/admin/products` | Product administration |
| `/admin/categories` | Category administration |
| `/admin/inventory` | Inventory administration |
| `/admin/orders` | Order administration |
| `/admin/customers` | Customer administration |
| `/admin/reviews` | Review moderation |
| `/admin/reports` | Sales reports |

A healthy readiness check returns `Healthy`.

## Security

Quire uses defence in depth:

- ASP.NET Core Identity for salted password hashing
- Account lockout after 5 failed passwords for 15 minutes
- IP-based fixed-window rate limiting for authentication requests
- Role-based authorization with `Admin` and `Customer` roles
- HTTP-only, SameSite and optional secure authentication cookies
- Hidden anti-forgery tokens on every POST
- Parameterized Entity Framework queries
- Razor output encoding
- A strict Content Security Policy
- Security headers including `X-Frame-Options: DENY`
- Per-user cart, address and order isolation
- Server-side totals and stock validation
- Randomized uploaded image names
- 2 MB image and 5-images-per-product limits
- Uploaded files stored outside `wwwroot`
- CSV formula neutralization for spreadsheet exports
- Persistent Data Protection keys when configured
- No stored card or online-payment data

## Troubleshooting

| Problem | Resolution |
|---|---|
| .NET 10 SDK not found | Install the .NET 10 SDK and restart the terminal or Visual Studio |
| LocalDB is missing | Add **SQL Server Express LocalDB** in the Visual Studio Installer |
| LocalDB is stopped | Run `sqllocaldb start MSSQLLocalDB` |
| HTTPS certificate warning | Run `dotnet dev-certs https --trust` |
| Port 7240 or 5240 is busy | Change `applicationUrl` in `src/Quire.Web/Properties/launchSettings.json` |
| Admin account cannot be created | Use a password with at least 10 characters, a lowercase letter and a digit |
| Admin sign-in still fails | Confirm user secrets and, for a new database, delete the local `QuireStore` database |
| Docker database stops | Use a SQL password that satisfies SQL Server complexity requirements |
| Docker reset needed | Run `docker compose down --volumes`, then `docker compose up --build` |
| NuGet cannot connect | Check internet or proxy configuration and NuGet sources |
| Azure application error | Check logs and verify the Azure SQL connection string and migration result |

## Documentation

- [Software Requirements Specification](docs/1-Software-Requirements-Specification.md)
- [Architecture Document](docs/2-Architecture-Document.md)
- [Technical Report](docs/3-Technical-Report.md)
- [How to Run](docs/4-How-to-Run.md)
- [Learning Guide](docs/LEARNING-GUIDE.md)
- [Database Schema](docs/database/schema.sql)
