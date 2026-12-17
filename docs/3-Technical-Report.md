# Quire: Technical Report

ASP.NET Core MVC e-commerce application with Docker, Azure and DevOps

Student: [your name and student number]

Course and instructor: [fill in]

GitHub repository: [add your URL]

Live site: [add your Azure URL]

## 1. Summary

Quire is an online stationery shop built with ASP.NET Core MVC 10, Entity Framework Core and SQL Server. Customers browse, order with cash on delivery, track their orders and review what they received. Admins manage products, categories, stock, orders, customers and reviews, and read sales reports.

All twelve modules in the assignment are implemented. The solution has 54 automated test methods that run 97 checks, and all of them passed on 16 December 2026. Those runs used SQLite. The run on SQL Server, the Docker run and the Azure deployment are listed in section 7 and must be completed on your own accounts.

![Homepage](images/screen-home.png)

## 2. Technology

| Part | Choice | Version |
|---|---|---|
| Language and framework | C#, ASP.NET Core MVC | .NET 10 |
| Database | SQL Server, LocalDB or Azure SQL | 2022 |
| Data access | Entity Framework Core, Code First | 10.0.16 |
| Accounts | ASP.NET Core Identity | 10.0.16 |
| Pages | Razor, Bootstrap, jQuery Validation | Bootstrap 5.3.9 |
| Tests | xUnit, `WebApplicationFactory` | xUnit 2.9.3 |
| Containers | Docker, Docker Compose | |
| Pipeline | GitHub Actions, GitHub Container Registry | |

## 3. How each module is built

| Module | Main code | Notes |
|---|---|---|
| 1. Registration and login | `AccountController`, `AccountService` | The role is set on the server, never from the form |
| 2. Profile | `AccountController`, `AddressesController` | Up to 10 addresses, one default |
| 3. Products | `Admin/ProductsController`, `ProductService` | Several images; two admins cannot overwrite each other |
| 4. Categories | `Admin/CategoriesController`, `CategoryService` | Cannot be deleted while in use |
| 5. Browsing and search | `ProductsController`, `CatalogService` | Filters combine into one database query |
| 6. Cart | `CartController`, `CartService` | Stored in the database, so it follows the customer between devices |
| 7. Orders | `OrdersController`, `OrderService`, `OrderWorkflow` | Status changes follow fixed rules |
| 8. Checkout | `CheckoutController`, `PricingService` | Cash on delivery |
| 9. Dashboard | `Admin/DashboardController`, `ReportService` | |
| 10. Inventory | `Admin/InventoryController`, `InventoryService` | Every change is logged with a reason |
| 11. Reviews | `ProductsController`, `ReviewService` | Only after delivery; admins can hide |
| 12. Reports | `Admin/ReportsController`, `ReportService` | Daily, by product and by status; CSV export |

## 4. Important parts explained

### 4.1 Stock that cannot be oversold

A simple version would read the stock, compare it and write it back. Two requests can both read "1 left" before either writes, and then both sell it. Quire lets the database do both steps in one statement:

```csharp
var updated = await db.Products
    .Where(p => p.Id == line.ProductId && p.StockQuantity >= line.Quantity)
    .ExecuteUpdateAsync(s => s.SetProperty(
        p => p.StockQuantity, p => p.StockQuantity - line.Quantity));
```

SQL Server locks the row while it runs this. The second request sees the new value, changes 0 rows, and its order is refused. The test `The_last_unit_is_sold_only_once_when_customers_check_out_together` sends four orders at once for one item and expects exactly one to succeed.

### 4.2 Totals the customer cannot change

Everything a browser sends can be edited. The checkout form does include the total that the customer saw, but the server only compares it with its own calculation. If they differ, no order is placed and the new total is shown. This also catches an honest case: the admin changed a price while the customer was typing.

### 4.3 Who may see what

Roles protect whole areas. Ownership protects single records: every query for an order, address or cart also filters by the id of the signed-in user, which comes from the encrypted cookie. Asking for another customer's order returns "not found", the same answer as for an order that does not exist.

### 4.4 Safe image uploads

A file name and its content type are chosen by the sender, so neither is trusted. The code reads the first bytes of the file, accepts only JPG, PNG and WebP, and saves under a random name outside `wwwroot`. SVG files are refused because they can contain scripts.

### 4.5 Async code

Database calls use `await`. While SQL Server works, the thread is free to serve other customers, so the same server can handle more visitors.

## 5. User interface

The design takes its colours from a school notebook: blue ink, a red margin line and a yellow highlighter. The product drawings were made for this project.

![Product page with reviews](images/screen-product.png)

![Checkout](images/screen-checkout.png)

![Order page](images/screen-order.png)

![Admin dashboard](images/screen-dashboard.png)

![Sales report](images/screen-reports.png)

![Phone layout: homepage, cart and order](images/screen-mobile.png)

## 6. Testing report

### 6.1 Method

Unit tests check single classes. Integration tests start the real application, open its pages, read the anti-forgery token and post forms like a browser does. Each test class gets its own empty database.

The tests use SQLite by default, so they need no setup. With the variable `QUIRE_TEST_SQLSERVER` set, the same tests run on SQL Server through the real migration. The CI pipeline does both.

### 6.2 Results on 16 December 2026, SQLite

| Test class | Methods | Covers |
|---|---|---|
| `AccountTests` | 10 | Registration, login, lockout, password change, addresses |
| `CatalogTests` | 4 | Search, filters, sorting, hidden products |
| `ShoppingTests` | 10 | Cart, checkout, stock, cancelling, reviews |
| `AdminTests` | 9 | Products, uploads, categories, inventory, delivery, reports |
| `SecurityTests` | 9 | Roles, ownership, CSRF, XSS, SQL injection, headers |
| `DatabaseTests` | 7 | Constraints, foreign keys, cascade rules |
| Three unit test classes | 5 | Prices, order workflow, web addresses |
| **Total** | **54 methods, 97 checks** | **97 passed, 0 failed** |

### 6.3 Required tests

| Assignment test | Automated test |
|---|---|
| Registration and login | `A_new_customer_can_register_and_sign_in_again` |
| Product creation and updates | `An_admin_can_create_edit_and_delete_a_product` |
| Product searching | `Products_can_be_searched_filtered_and_sorted` |
| Cart operations | `The_cart_adds_updates_totals_and_removes` |
| Checkout and order placement | `Placing_an_order_saves_it_takes_stock_and_empties_the_cart` |
| Empty forms | `An_empty_registration_form_is_rejected` |
| Invalid email addresses | `Invalid_emails_and_weak_passwords_are_rejected` |
| Invalid quantities | `Invalid_quantities_are_refused` |
| Negative prices | `Invalid_product_details_are_refused` |
| Invalid login | `Five_wrong_passwords_lock_the_account` |
| Unauthorized access, roles | `Admin_pages_are_closed_to_visitors_and_customers` |
| Password protection | `Passwords_are_stored_only_as_a_hash` |
| Foreign keys and relationships | `Foreign_keys_must_point_at_existing_rows` and five others |
| Database connectivity | `Health_checks_report_that_the_database_is_reachable` |
| Migration execution | CI job "Test migrations on SQL Server" |

### 6.4 Browser test

The complete customer and admin flow was clicked through in Chrome at 1280 and 390 pixels wide. Five customers registered and ordered. An admin moved the orders on, and a customer wrote a review. There were no script errors.

Problems found and fixed this way:

- The Content Security Policy blocked an inline style in the filter form.
- The product table in the admin pages was wider than a phone screen.
- Order links are in lower case, while the test database compares order numbers exactly. The service now converts them.

## 7. Evidence to add

These steps need your own computer and accounts. Add a screenshot for each one, as the assignment asks.

| Step | Result | Screenshot |
|---|---|---|
| App running from Visual Studio with SQL Server | [fill in] | [add] |
| Docker containers running (`docker compose ps`) | [fill in] | [add] |
| Successful GitHub Actions run, including the SQL Server job | [fill in] | [add] |
| Image in GitHub Container Registry | [fill in] | [add] |
| Live Azure site | [fill in] | [add] |
| Main flow tested on the live site | [fill in] | [add] |

## 8. DevOps

Each push to `main` starts four jobs:

1. **Build and test** compiles the solution and runs all tests.
2. **SQL Server** runs the same tests on a real SQL Server, checks that no migration is missing and writes the migration script.
3. **Docker** builds the image and publishes it to GitHub Container Registry.
4. **Deploy** waits for a person to approve, runs the migration script, deploys the image and checks the health page.

Pull requests run the first three jobs without publishing. Azure is accessed through OpenID Connect, so no Azure password is stored in GitHub. The deploy job writes down a restore point, because Azure SQL's automatic backups can return the database to that time.

## 9. Limits and future work

- No email provider, so no password reset by link. An admin account can only change its own password.
- Cash on delivery only. A payment provider's hosted page could be added without storing card data.
- Product images are kept on the server's disk. Azure Blob Storage would allow several servers.
- Returns after delivery are not modelled.

## 10. Use of AI

AI (Claude) was used as a development assistant and produced the first version of the code and these documents. [Describe here what you changed, what you wrote yourself and how you checked that you understand it. Follow your instructor's rules on AI use.]
