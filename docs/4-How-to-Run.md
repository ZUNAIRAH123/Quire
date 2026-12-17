# Quire: How to Run the Software on Your PC

There are two ways to run the shop. Start with Visual Studio. Use Docker afterwards, because the assignment asks you to show both.

## 1. Run it with Visual Studio 2026

### 1.1 Install the tools

1. Install Visual Studio 2026. In the Visual Studio Installer, tick **ASP.NET and web development**.
2. Open the **Individual components** tab and make sure **.NET 10.0 Runtime** and **SQL Server Express LocalDB** are ticked. LocalDB is a small SQL Server for developers.
3. Check the installation. Open PowerShell and run:

```powershell
dotnet --list-sdks
sqllocaldb info
```

The first command must show a line that starts with `10.`. The second must show `MSSQLLocalDB`.

### 1.2 Prepare the project

Extract the zip to a short path, such as `C:\Projects\Quire`. Open PowerShell in that folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\setup.ps1
```

The script checks the tools, asks you to choose the admin email and password, downloads the NuGet packages and builds the project. The first run needs the internet. Your password is saved in .NET *user secrets*, outside the project folder, so it can never end up on GitHub.

If you prefer to do it by hand, run these commands instead. Use your own values:

```powershell
dotnet user-secrets set "Seed:AdminEmail" "you@example.com" --project src\Quire.Web
dotnet user-secrets set "Seed:AdminPassword" "choose-your-own-1" --project src\Quire.Web
dotnet tool restore
dotnet build Quire.slnx
```

### 1.3 Start the shop

1. Open `Quire.slnx` in Visual Studio.
2. Press **F5**. Accept the local HTTPS certificate if Windows asks.
3. The browser opens `https://localhost:7240`.

Without Visual Studio, run `dotnet run --project src\Quire.Web` and open the same address.

The first start takes a little longer. It creates the database `QuireStore`, all tables, 20 sample products and your admin account.

### 1.4 Try it

1. Choose **Create account** and register as a customer.
2. Add a product to the cart, check out and add an address.
3. Sign out, then sign in with your admin email. The admin pages open.
4. Open **Orders** and move the order to Confirmed, Processing, Shipped and Delivered.
5. Sign in as the customer again and write a review of the product.

### 1.5 Look at the database

In Visual Studio open **View**, **SQL Server Object Explorer**, then `(localdb)\MSSQLLocalDB`, **Databases**, **QuireStore**. You can also connect to `(localdb)\MSSQLLocalDB` from SQL Server Management Studio.

### 1.6 Use SQL Server Express instead of LocalDB

Give the setup script your connection string:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\setup.ps1 -ConnectionString "Server=localhost\SQLEXPRESS;Database=QuireStore;Trusted_Connection=True;TrustServerCertificate=True"
```

## 2. Run the tests

In Visual Studio open **Test**, **Test Explorer** and choose **Run All**. Or in PowerShell:

```powershell
dotnet test Quire.slnx
```

To run the same tests on LocalDB through the real migration:

```powershell
$env:QUIRE_TEST_SQLSERVER = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test Quire.slnx
Remove-Item Env:QUIRE_TEST_SQLSERVER
```

## 3. Change the database

The app applies migrations when it starts on your PC. When you change a class in `Models`, create a new migration. Either use the Package Manager Console in Visual Studio:

```powershell
Add-Migration AddProductBrand -OutputDir Data/Migrations
Update-Database
```

or PowerShell in the project folder:

```powershell
dotnet ef migrations add AddProductBrand --project src\Quire.Web --output-dir Data/Migrations
dotnet ef database update --project src\Quire.Web
```

Read the new file in `Data/Migrations` before you run it. To start again with an empty database, run `dotnet ef database drop --project src\Quire.Web` and then start the app. This deletes all local data.

## 4. Run it with Docker

1. Install Docker Desktop and start it.
2. Create a file named `.env` in the project folder. Add `DB_PASSWORD`, `ADMIN_EMAIL` and `ADMIN_PASSWORD`, and fill them with your own local values. Git ignores `.env`; never commit or share it.
3. In the project folder run:

```powershell
docker compose up --build
```

4. Open `http://localhost:8080`. The first start can take a few minutes, because it downloads SQL Server.
5. In a second window run `docker compose ps`. Take your screenshot when both containers are running.

Stop with Ctrl+C. `docker compose down` removes the containers and keeps the data. `docker compose down --volumes` also deletes the data.

## 5. Put it on GitHub

1. Create an empty repository on GitHub.
2. In the project folder run `git init -b main`.
3. Add the project in meaningful steps rather than one commit. `docs/LEARNING-GUIDE.md` suggests an order in which you can study, change and commit each part.
4. Connect and push:

```powershell
git remote add origin https://github.com/YOUR-NAME/quire.git
git push -u origin main
```

Before the first push, run `git status` and check that `.env` is not listed. Open the **Actions** tab on GitHub to watch the pipeline. The deploy job is skipped until you finish section 6.

## 6. Deploy to Azure

You need an Azure subscription, such as Azure for Students, and the Azure CLI. Azure resources can cost money, so check the price in the portal first and delete the resource group when the course is over.

### 6.1 Create the resources

Choose your own names. `APP` and `SQL` must be unique in Azure. Run this in PowerShell:

```powershell
az login
$RG = "quire-rg"; $LOC = "westeurope"; $APP = "quire-yourname"; $SQL = "quire-sql-yourname"
$SQLPASS = Read-Host "Choose a SQL admin password"

az group create -n $RG -l $LOC
az sql server create -g $RG -n $SQL -l $LOC --admin-user quireadmin --admin-password $SQLPASS
az sql server firewall-rule create -g $RG -s $SQL -n AllowAzure --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
az sql db create -g $RG -s $SQL -n QuireStore --service-objective Basic
az appservice plan create -g $RG -n quire-plan --is-linux --sku B1
az webapp create -g $RG -p quire-plan -n $APP --container-image-name mcr.microsoft.com/appsvc/staticsite:latest
az webapp update -g $RG -n $APP --https-only true
```

Some student subscriptions allow only certain regions. If a command is refused for that reason, choose another value for `$LOC`.

### 6.2 Create a database login for the app

The app should not use the SQL admin account. In the Azure portal open the `QuireStore` database, choose **Query editor**, sign in as `quireadmin` and run this with your own password:

```sql
CREATE USER quireapp WITH PASSWORD = 'choose-a-strong-password';
ALTER ROLE db_datareader ADD MEMBER quireapp;
ALTER ROLE db_datawriter ADD MEMBER quireapp;
```

This user can read and write rows but cannot change or delete tables.

### 6.3 Configure the app

In the portal open the App Service, then **Settings**, **Environment variables**, and add:

| Name | Value |
|---|---|
| `ConnectionStrings__DefaultConnection` | `Server=tcp:YOUR-SQL.database.windows.net;Database=QuireStore;User Id=quireapp;Password=YOUR-PASSWORD;Encrypt=True` |
| `WEBSITES_PORT` | `8080` |
| `WEBSITES_ENABLE_APP_SERVICE_STORAGE` | `true` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |
| `Uploads__Path` | `/home/data/uploads` |
| `Security__DataProtectionKeysPath` | `/home/data/keys` |
| `Seed__AdminEmail` | Your admin email |
| `Seed__AdminPassword` | Your admin password. Delete this setting after your first sign-in. |
| `Seed__SampleCatalog` | `true` for the demo products |

The `/home` folder is the only one that App Service keeps after a restart. The forwarded headers setting tells the app that the visitor used HTTPS.

### 6.4 Let GitHub deploy

1. Create an identity for GitHub. Replace `YOUR-NAME/quire` with your repository:

```powershell
$APPID = az ad app create --display-name quire-github --query appId -o tsv
az ad sp create --id $APPID
$RGID = az group show -n $RG --query id -o tsv
az role assignment create --assignee $APPID --role "Website Contributor" --scope $RGID
'{"name":"quire","issuer":"https://token.actions.githubusercontent.com","subject":"repo:YOUR-NAME/quire:environment:production","audiences":["api://AzureADTokenExchange"]}' | Out-File cred.json -Encoding ascii
az ad app federated-credential create --id $APPID --parameters cred.json
Remove-Item cred.json
```

2. On GitHub open **Settings**, **Environments**, create `production` and add yourself as a required reviewer.
3. In **Settings**, **Secrets and variables**, **Actions**, add these secrets:

| Secret | Value |
|---|---|
| `AZURE_CLIENT_ID` | The value of `$APPID` |
| `AZURE_TENANT_ID` | `az account show --query tenantId -o tsv` |
| `AZURE_SUBSCRIPTION_ID` | `az account show --query id -o tsv` |
| `AZURE_SQL_MIGRATION_CONNECTION_STRING` | The connection string from 6.3, but with `quireadmin` and its password |

4. On the **Variables** tab add `AZURE_WEBAPP_NAME` (the value of `$APP`) and `AZURE_WEBAPP_HOST` (the **Default domain** shown on the App Service overview page, without `https://`).
5. Push to `main`. When the Docker job is done, open your GitHub profile, **Packages**, `quire`, **Package settings**, and make the package public so Azure can download it.
6. Open the workflow run, read the `migration` artifact and approve the deployment.

### 6.5 Check the live site

1. Open `https://YOUR-HOST/health/ready`. It must answer `Healthy`.
2. Register, place an order and update it as admin.
3. Read the logs with `az webapp log tail -g $RG -n $APP`.

## 7. When something goes wrong

| Message | Cause and fix |
|---|---|
| `NU1301` or "Unable to load the service index" | NuGet cannot be reached. Check the internet connection or proxy. |
| "The .NET SDK does not support targeting .NET 10.0" | Install the .NET 10 SDK and restart Visual Studio. |
| "error: 50 - Local Database Runtime error" | Run `sqllocaldb start MSSQLLocalDB`. If it is missing, add LocalDB in the Visual Studio Installer. |
| "The admin account could not be created" | The password is too weak. Use 10 characters or more, with a letter and a number. |
| Admin sign-in fails | Check `dotnet user-secrets list --project src\Quire.Web`. An existing admin is not changed by a new setting; drop the local database and start again. |
| "Address already in use" | Another program uses the port. Change it in `Properties/launchSettings.json`. |
| The browser warns about the certificate | Run `dotnet dev-certs https --trust` and restart the browser. |
| Docker: the `db` container stops | The password in `.env` is too simple. After changing it, run `docker compose down --volumes` and start again. |
| "Too many attempts" at login | Wait a minute. This is the protection against password guessing. |
| Azure shows "Application Error" | Read the log stream. The usual causes are a wrong connection string or a migration that has not run. |
