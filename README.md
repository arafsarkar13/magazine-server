# Digital Magazine Store: server (CSE 4340)
ASP.NET Core MVC controllers (JSON), C#, Entity Framework Core, SQL Server. Pages are in `magazine-client`.

## Run on your computer
Keep both folders side by side. In this folder:
```
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=MagazineStore;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "AdminEmail" "you@example.com"
dotnet user-secrets set "AdminPassword" "choose-a-password"
dotnet run
```
Open http://localhost:5000. With SQL Server Express use `Server=localhost\SQLEXPRESS`.
Tables and the admin account are created on first start. If you change a model later, drop the database and run again.

## Notes
Payment is simulated. Uploads must be under 4 MB. A subscription lasts one year.
