# Smart Inventory Management System (SIMS)
Portfolio demonstration - v0.6.0-inventory-operations

Windows desktop application using C#, WPF, .NET 10 and SQLite.
This framework-dependent portable package requires the Microsoft .NET 10 Desktop Runtime (x64).
Extract the entire folder and double-click Launch_SIMS.cmd. Keep the folder structure intact.
A separate synthetic demo database is included; no real business data is included.
The application can run without a database server or network connection after the runtime is installed.

Features: dashboard, categories, products, suppliers, single-product purchase and sale transactions,
stock balance protection, movement history, low-stock alerts, reports, CSV export and database backup.
Demo data: 6 products, 3 suppliers, 372 stock units, 2 alerts, 18 purchases, 18 sales, 36 movements.
Automated regression: 165/165 passed on the development PC.
Limitations: single-product transactions; no authentication/user-role UI, invoicing, multi-warehouse,
or enterprise deployment. This is a portfolio/demo application, not a production ERP.
