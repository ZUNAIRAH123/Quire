# Quire: Software Requirements Specification

Version 1.0, 16 December 2026

Prepared by: [your name and student number]

## 1. Introduction

### 1.1 Purpose

This document states what the Quire online shop must do and how each requirement is checked. It is written for the course instructor, the developer and anyone testing the system.

### 1.2 Business idea

Quire is an online stationery shop. It sells notebooks, pens, ink, art supplies, desk tools and paper to home customers. A quire is an old word for 24 sheets of paper.

The shop owner has three needs. Customers must be able to order without calling. Two people must never be sold the same last item. The owner must be able to see, at any moment, what has been sold, what is on its way and what is running out.

### 1.3 Scope

The system covers browsing, ordering with cash on delivery, order tracking, reviews, and full administration of products, stock, orders and customers.

It does not cover online card payment, email messages, returns after delivery, discount codes or more than one currency.

### 1.4 Terms

| Term | Meaning |
|---|---|
| Customer | A registered person who can order |
| Admin | A member of shop staff with access to the admin pages |
| Visitor | Anyone who is not signed in |
| SKU | The shop's own code for a product, such as QR-PN-201 |
| COD | Cash on delivery: the courier collects the money |
| Stock movement | A recorded change to the quantity of a product |

## 2. Overall description

### 2.1 Users

| User | Goal | What they may do |
|---|---|---|
| Visitor | Look around | Browse, search, read reviews, register |
| Customer | Buy stationery | Everything a visitor can, plus cart, checkout, orders, addresses, reviews |
| Admin | Run the shop | Manage products, categories, stock, orders, customers, reviews and reports |

Admins do not shop with their admin account. This keeps staff activity out of the sales figures.

### 2.2 Operating environment

- Server: .NET 10 on Windows or Linux, or a Linux container.
- Database: Microsoft SQL Server 2022, SQL Server LocalDB or Azure SQL Database.
- Client: a current version of Chrome, Edge, Firefox or Safari, on desktop, tablet or phone.

### 2.3 Constraints

- The technology is fixed by the assignment: ASP.NET Core MVC 10, C#, SQL Server, Entity Framework Core Code First, Bootstrap, Docker, GitHub Actions and Azure.
- The system must never collect or store card details.
- Passwords, connection strings and keys must never be stored in the source code.

### 2.4 Assumptions

- The courier reports a delivery to the shop, and an admin then marks the order as delivered.
- One price list and one currency are enough. The currency symbol is a setting.

## 3. Functional requirements

Each requirement has a number so that tests and code can refer to it. "Module" is the module number in the assignment.

### 3.1 Accounts (Modules 1 and 2)

| ID | Requirement |
|---|---|
| FR-01 | A visitor can register with first name, last name, email and password. New accounts always get the Customer role. |
| FR-02 | Passwords need at least 10 characters, with a letter and a number. Each email can be used once. |
| FR-03 | A user can sign in and sign out. Five wrong passwords lock the account for 15 minutes. |
| FR-04 | A user can view and change their name and phone number, and change their password. |
| FR-05 | A customer can add, edit and delete up to 10 delivery addresses and choose a default. |

### 3.2 Catalogue (Modules 3, 4 and 5)

| ID | Requirement |
|---|---|
| FR-06 | Anyone can browse active products, 12 to a page. |
| FR-07 | Anyone can search by name, filter by category, price range and availability, and sort by price, name or date. |
| FR-08 | A product page shows images, price, description, availability and reviews. |
| FR-09 | An admin can add, change and delete products and upload up to five images each. |
| FR-10 | Deleting a product that was sold before hides it instead, so old orders stay complete. |
| FR-11 | An admin can add, change, hide and delete categories. A category with products cannot be deleted. |

### 3.3 Cart and checkout (Modules 6 and 8)

| ID | Requirement |
|---|---|
| FR-12 | A customer can add products to the cart, change quantities and remove items. |
| FR-13 | The cart shows line totals, subtotal, delivery fee and total. The server calculates all of them. |
| FR-14 | A quantity must be between 1 and 20 and not more than the stock. |
| FR-15 | At checkout the customer chooses a saved address, sees the order summary and can add a note. |
| FR-16 | Payment is cash on delivery. Delivery is free from a set subtotal. |
| FR-17 | If a price or the cart changed during checkout, the order is not placed and the new total is shown. |

### 3.4 Orders and stock (Modules 7 and 10)

| ID | Requirement |
|---|---|
| FR-18 | Each order gets a unique number, such as QR-261216-7F3KM9. |
| FR-19 | Placing an order reduces the stock. If any item is short, nothing is saved. |
| FR-20 | Orders move through Pending, Confirmed, Processing, Shipped and Delivered, or to Cancelled. Steps cannot be skipped. |
| FR-21 | A customer can see their order history, details and a dated status timeline. |
| FR-22 | A customer can cancel while an order is Pending or Confirmed. An admin can cancel until it is delivered. |
| FR-23 | Cancelling puts the items back in stock once. |
| FR-24 | Marking an order as delivered marks its payment as paid. |
| FR-25 | An admin can add or remove stock with a reason. Every change is kept in a stock history. Stock cannot go below zero. |

### 3.5 Reviews (Module 11)

| ID | Requirement |
|---|---|
| FR-26 | A customer can review a product only after an order with it was delivered, once per product, with 1 to 5 stars. |
| FR-27 | A customer can change or delete their own review. |
| FR-28 | An admin can hide, show again or delete any review. Hidden reviews do not count in the average. |

### 3.6 Administration (Modules 9 and 12)

| ID | Requirement |
|---|---|
| FR-29 | The dashboard shows customers, products, orders, pending orders, total sales, open order value, latest orders and low stock. |
| FR-30 | An admin can search customers, see their orders and deactivate or reactivate an account. |
| FR-31 | The sales report covers a chosen period and shows sales by day, sales by product and orders by status. |
| FR-32 | Product sales can be downloaded as a CSV file. |

"Sales" means delivered orders, because with cash on delivery that is when the shop receives the money.

## 4. Non-functional requirements

| ID | Quality | Requirement |
|---|---|---|
| NFR-01 | Security | Admin pages are open to the Admin role only. Customers reach only their own orders, addresses and cart. |
| NFR-02 | Security | Passwords are stored as salted hashes by ASP.NET Core Identity. |
| NFR-03 | Security | Every form is protected against cross-site request forgery. Output is encoded and a Content Security Policy blocks foreign scripts. |
| NFR-04 | Security | Login and registration are limited to 10 attempts a minute per IP address. |
| NFR-05 | Security | Uploaded files are checked by content, renamed at random and limited to 2 MB. |
| NFR-06 | Correctness | Money uses decimal(18,2). An order is saved completely or not at all. |
| NFR-07 | Correctness | Two customers ordering the last item at the same moment cannot both succeed. |
| NFR-08 | Usability | Pages work from 390 pixels wide upwards, and form errors say what to correct. |
| NFR-09 | Accessibility | Fields have labels, pages can be used by keyboard and stars have a text alternative. |
| NFR-10 | Performance | Lists are paged in the database. Database calls are asynchronous. |
| NFR-11 | Maintainability | Controllers hold no business rules. Services are used through interfaces. |
| NFR-12 | Operability | The app reports its health at `/health/live` and `/health/ready`. |
| NFR-13 | Portability | The app runs from Visual Studio, in Docker and on Azure without code changes. |

## 5. Data requirements

The system stores users, roles, profiles, addresses, categories, products, product images, carts, orders, order items, order status history, payments, reviews and stock movements. The Architecture Document describes the tables and includes the ER diagram.

Two kinds of data are copied on purpose. An order keeps the product name, price and delivery address as they were on the day of purchase. Without the copies, editing a product or address would change history.

## 6. Main use case: place an order

**Actor:** customer. **Before:** signed in, with at least one item in the cart.

1. The customer opens checkout.
2. The system shows the saved addresses, the items and the total.
3. The customer chooses an address and presses Place order.
4. The system checks the address, the products, the total and the stock.
5. The system saves the order, reduces the stock and empties the cart.
6. The customer sees the order page with its number and the status Pending.

**When something is wrong**

- No saved address: the customer adds one and returns to checkout.
- A price changed: the system shows the new total and asks the customer to confirm again.
- Not enough stock: nothing is saved and the cart marks the item.
- Place order pressed twice: one order is created.

## 7. How the requirements are checked

| Requirements | Check |
|---|---|
| FR-01 to FR-05 | Automated: `AccountTests` |
| FR-06 to FR-08 | Automated: `CatalogTests` |
| FR-09 to FR-11 | Automated: `AdminTests` |
| FR-12 to FR-19 | Automated: `ShoppingTests`, `PricingServiceTests` |
| FR-20 to FR-25 | Automated: `OrderWorkflowTests`, `ShoppingTests`, `AdminTests` |
| FR-26 and FR-28 | Automated: `ShoppingTests` |
| FR-27 | Editing automated; deleting by manual test |
| FR-29, FR-31, FR-32 | Automated: `AdminTests` |
| FR-30 | Automated: `SecurityTests` |
| NFR-01 to NFR-03, NFR-05, NFR-12 | Automated: `SecurityTests`, `AccountTests`, `AdminTests` |
| NFR-04 | Manual: send 11 sign-ins within a minute |
| NFR-06, NFR-07 | Automated: `ShoppingTests`, `DatabaseTests` |
| NFR-08, NFR-09 | Manual: browser check at phone and desktop width |
| NFR-10, NFR-11 | Code review |
| NFR-13 | Manual: run locally, in Docker and on Azure |
