# Quire: Architecture Document

Version 1.0, 16 December 2026

Prepared by: [your name and student number]

## 1. Overview

Quire is one ASP.NET Core MVC application with one SQL Server database. Inside the application, code is split into layers, and each layer only talks to the one below it.

A single application was chosen over microservices because one shop, one team and one database do not need them. It is easier to run, test and explain.

![Layers of the application](images/layers.png)

## 2. Layers

| Layer | Folder | Job | Must not do |
|---|---|---|---|
| Controllers | `Controllers`, `Areas/Admin/Controllers` | Read the request, check `ModelState`, call a service, choose a view | Query the database or apply business rules |
| Views | `Views`, `Areas/Admin/Views` | Turn a view model into HTML | Make decisions about money or stock |
| View models | `ViewModels` | Hold exactly what one page shows or one form sends, with validation rules | Contain password hashes or other hidden fields |
| Services | `Services` | Business rules, totals, stock, transactions | Know about HTML or HTTP |
| Data | `Data`, `Configurations/Entities` | `ApplicationDbContext`, table rules, migrations | Contain business rules |
| Models | `Models` | The entities stored in the database | Be posted directly from a form |

View models also protect against over-posting. A form can only set the properties its view model has, so a customer cannot add `IsAdmin` or `Price` to a request and have it saved.

## 3. One request from start to end

`Configurations/RequestPipeline.cs` puts these steps in order:

1. Catch errors, so customers see a friendly page and never a stack trace.
2. Add the security headers.
3. Answer health checks.
4. Redirect to HTTPS.
5. Serve files such as CSS and images.
6. Match the address to a controller action.
7. Apply the rate limit to login and registration.
8. Read the login cookie to find out who the user is.
9. Check whether that user may open the page.
10. Run the controller action.

Order matters. Authorization (step 9) needs the user from step 8, and error handling must come first to catch failures in all later steps.

## 4. Dependency injection

Classes ask for an interface in their constructor, and ASP.NET Core supplies the object:

```csharp
public class OrdersController(IOrderService orders) : StoreController
```

The list of which class is supplied for which interface is in `Configurations/ServiceRegistration.cs`. Most services are *scoped*: one object per web request, the same lifetime as the database context. `PricingService` holds no data of its own, so one object serves everybody (*singleton*).

The services read the time from `TimeProvider` instead of `DateTime.UtcNow`, so a test could supply a fixed clock.

## 5. Database design

![Entity relationship diagram](images/er.png)

A bar marks the "one" side of a relationship and a crow's foot marks the "many" side. Three standard Identity tables that the shop does not use directly are left out. So are the two links that record which user changed an order status or a stock level.

### 5.1 Relationships

| Relationship | Type | When the parent is deleted |
|---|---|---|
| User to profile, user to cart | One to one | Deleted too |
| User to addresses, user to reviews | One to many | Deleted too |
| User to orders | One to many | Refused, so sales history is never lost |
| Category to products | One to many | Refused |
| Product to images, reviews, cart items, stock movements | One to many | Deleted too |
| Product to order items | One to many | Refused; the product is hidden instead |
| Order to items, history | One to many | Deleted too |
| Order to payment | One to one | Deleted too |

### 5.2 Rules inside the database

- **Unique indexes:** email, order number, SKU, product and category address, one cart per user, one review per customer and product.
- **Check constraints:** price above 0, stock never below 0, quantity above 0, rating 1 to 5, and order total equal to subtotal plus delivery.
- **Data types:** `decimal(18,2)` for money, UTC `datetime2` for times, readable text for statuses.

The application checks all of this first and gives a friendly message. The database checks are the last line of defence if the code has a bug.

### 5.3 Copied data

`OrderItems` keeps the product name, SKU and price. `Orders` keeps the delivery address. These are facts about a past event, not duplicates: a later price change must not change what someone paid.

### 5.4 Migrations

A migration is a C# file that describes a change to the tables. The first one, `InitialCreate`, builds the whole schema and adds the two roles. The same schema as SQL is in `docs/database/schema.sql`.

## 6. Placing an order

This is the most important operation in the system. It is in `OrderService.PlaceAsync`.

![Steps of placing an order](images/checkout.png)

Four problems are solved here:

| Problem | Solution |
|---|---|
| Something fails halfway | Everything is in one transaction. If a step fails, all steps are undone. |
| Two customers want the last item | The check and the subtraction are one SQL statement: `UPDATE ... WHERE StockQuantity >= @quantity`. The second customer's statement changes 0 rows, and their order is refused. |
| Place order is pressed twice | The first step locks the customer's cart row. The second request waits, then finds an empty cart. |
| Someone edits the total in the browser | The server works out the total from database prices. The posted total is only compared, never used. |

## 7. Order statuses

![Order status changes](images/status.png)

The allowed moves are in one small class, `OrderWorkflow`. When a status changes, the update says "only if the status is still what I read". If a customer cancels while an admin ships, one of them wins and the other gets a message.

## 8. Security design

| Threat | Protection | Where |
|---|---|---|
| Stolen password database | Salted, slow password hashes from Identity | `ServiceRegistration` |
| Password guessing | Lockout after 5 failures, and a limit per IP address | `ServiceRegistration`, `AccountController` |
| Customer opens admin pages | `[Authorize(Roles = "Admin")]` on a base class that every admin controller inherits | `AdminController` |
| Customer opens another customer's order | Every query includes the signed-in user's id; the answer is "not found" | `OrderService`, `AddressService`, `CartService` |
| SQL injection | Entity Framework sends values as parameters | All services |
| Script in a review or name (XSS) | Razor encodes output; the Content Security Policy blocks inline and foreign scripts | Views, `SecurityHeadersMiddleware` |
| Forged form from another site (CSRF) | Anti-forgery token on every POST; `SameSite` cookies | `ServiceRegistration` |
| Redirect to a fake site after login | Only local return addresses are followed | `StoreController` |
| Harmful file upload | Content check, random name, size limit, stored outside `wwwroot` | `ProductImageStorage` |
| Formula in the CSV export | Cells starting with `=`, `+`, `-` or `@` are neutralised | `ReportService` |
| Leaked secrets | User secrets on the PC, `.env` for Docker, settings in Azure; none in Git | Configuration |
| Card theft | No card data is collected at all | By design |

## 9. Deployment

![From a push to the live site](images/deploy.png)

| Environment | Database | Migrations | Secrets |
|---|---|---|---|
| Visual Studio | LocalDB | Applied at start | .NET user secrets |
| Docker Compose | SQL Server container | Applied at start | `.env` file |
| Azure | Azure SQL Database | SQL script, after approval | App Service settings |

In production the app never changes the schema by itself. The pipeline writes a SQL script, a person reviews it and approves the deployment, and only then does the script run.

## 10. Design decisions

| Decision | Alternative | Reason |
|---|---|---|
| Services use `DbContext` directly | A repository class per table | `DbContext` already is a repository and unit of work. Another layer would only repeat its methods. |
| Return a `ServiceResult` for expected failures | Throw exceptions | "Out of stock" is normal. The caller must handle it, and the code reads better. |
| Add or subtract stock | Type the new quantity | Typing 10 could overwrite a sale that happened a second ago. Adding 10 cannot. |
| Own login pages with Identity underneath | Identity's ready-made pages | The pages match the shop and are easy to explain. All security work is still done by Identity. |
| Statuses stored as text | Stored as numbers | Tables can be read in SQL Server Management Studio. |
| CSS and JavaScript libraries in the project | Loaded from a CDN | Works offline and allows a strict Content Security Policy. |

## 11. Known limits

- There is no email, so there is no password reset by link and no email confirmation. Adding an email provider is the natural next step.
- Uploaded images are files on one server. With several servers they should move to Azure Blob Storage. Only `ProductImageStorage` would change.
- The rate limit counts per server.
