# Learning guide

Your instructor can ask you to explain any part of this project or to change it during the demonstration. This guide gives you an order to study it in.

For each step: read the files, run the app with a breakpoint in them, change something small, run the tests, and commit your own work with a message that says what you did. Commit as you really work. A history that shows real progress is also the easiest one to explain.

| Step | Read | Be able to explain | Change to try |
|---|---|---|---|
| 1. Start-up | `Program.cs`, `ServiceRegistration.cs` | What dependency injection is; scoped or singleton | Change the delivery fee in `appsettings.json` |
| 2. Entities | `Models/` | Why an order copies the price and address | Add `Brand` to `Product` |
| 3. Database | `ApplicationDbContext.cs`, `Configurations/Entities/` | Primary and foreign keys; cascade or restrict | Create a migration for `Brand` |
| 4. Accounts | `AccountController.cs`, `AccountService.cs` | Hashing; authentication or authorization | Raise the password length to 12 |
| 5. Catalogue | `CatalogService.cs`, `Views/Products/` | How filters build one query; why it is paged | Show `Brand` on the product page and filter by it |
| 6. Cart | `CartController.cs`, `CartService.cs` | Why the price is not stored in the cart | Change the limit per item |
| 7. Checkout | `CheckoutController.cs`, `OrderService.cs` | Transactions; the stock UPDATE; double clicks | Add a small fee for cash handling |
| 8. Order status | `OrderWorkflow.cs` | Why the rules are in one class | Add a status `OutForDelivery` |
| 9. Admin | `Areas/Admin/` | Areas and role checks; optimistic concurrency | Show the stock value on the dashboard |
| 10. Reviews and reports | `ReviewService.cs`, `ReportService.cs` | Why sales count on delivery | Add a report of sales by category |
| 11. Security | `SecurityHeadersMiddleware.cs`, `ProductImageStorage.cs` | CSRF, XSS, SQL injection | Try to open another customer's order |
| 12. Tests | `tests/Quire.Tests/` | Unit or integration test | Write a test for your `Brand` filter |
| 13. Docker | `Dockerfile`, `docker-compose.yml` | Two-stage build; volumes; why not root | Change the port |
| 14. CI/CD | `.github/workflows/ci-cd.yml` | Each job; why a person approves | Break a test on a branch and open a pull request |

For larger changes work on a branch: `git switch -c feature/product-brand`, then open a pull request. The assignment asks for this too.

## Questions you may be asked

**Why MVC?** It separates data (model), page (view) and request handling (controller), so each can change without breaking the others.

**What happens when I press Place order?** Follow section 6 of the Architecture Document with the code of `OrderService.PlaceAsync` open.

**Where are the passwords?** In `AspNetUsers.PasswordHash`, as a salted hash. The password itself is never stored.

**Why are there view models when you have models?** A form should only be able to change the fields it shows.

**What is a migration?** A C# file describing a change to the tables. EF keeps the list of applied migrations in `__EFMigrationsHistory`.

**How does the app find its database in Azure?** The environment variable `ConnectionStrings__DefaultConnection` replaces the value from `appsettings.json`. The double underscore stands for a level in the JSON.
