CondoCare - Facility Booking and Complaint Management System
BMIT2023 Web and Mobile Systems Assignment
==============================================================

FIRST-TIME SETUP
----------------
1. Install Visual Studio 2026 (Community is fine) with the "ASP.NET and web development" workload.
   That workload includes the .NET 10 SDK and SQL Server Express LocalDB.
   Visual Studio 2022 cannot run this project (it does not support .NET 10).

2. Open the solution in Visual Studio 2026: File > Open > Project/Solution > CondoCare.slnx.
   If double-clicking CondoCare.slnx opens Visual Studio 2022 instead, right-click the file >
   Open with > Choose another app > Visual Studio 2026 (tick "Always").

3. Wait until Solution Explorer shows "Solution 'CondoCare' (1 of 1 project)".
   - If the project shows "(unloaded)": right-click it > Reload Project.
     If it is still unloaded, close Visual Studio, delete the hidden ".vs" folder in the
     project folder, and open CondoCare.slnx again.
   - A yellow bar saying "you might need to install extra components" can be closed.
     Nothing else needs to be installed.

4. Create the database with the demo data. Open View > Terminal and run, one at a time:
     dotnet tool restore
     sqllocaldb stop MSSQLLocalDB
     dotnet ef database drop -f
     dotnet run -- --seed
   Wait until the last command finishes and returns to the prompt.
   (Step 4 also resets the database later, whenever you want fresh demo data.)

5. Run the app.
   - The green Run button in the toolbar must show "https". If it shows "Attach...",
     right-click the CondoCare project in Solution Explorer > Set as Startup Project.
     If it shows "http", use the small arrow beside it to choose "https".
   - Press F5 (or Ctrl+F5 to start faster without the debugger).
   - The first time, Visual Studio asks to trust the ASP.NET Core development certificate.
     Click Yes on both prompts.
   - The browser opens https://localhost:7090. Log in with admin@condocare.test / Password123
     (other accounts are listed under TEST ACCOUNTS below).

Problems:
- "Attach to Process" window opens: click Cancel and do the "Set as Startup Project" step above.
- Login page just reloads with no error: you are on http. The login cookie works only over https.
- "Cannot open database" or "file is in use": stop any other running copy of the app and close any
  Server Explorer connection to CondoCare.mdf, run "sqllocaldb stop MSSQLLocalDB", then try again.
- "dotnet ef" is not recognised: run "dotnet tool restore" in the project folder first.

DATABASE
--------
SQL Server Express LocalDB, file-based: CondoCare.mdf (and CondoCare_log.ldf) in the project folder.
Built with EF Core code-first. All tables are defined with data annotations on the classes in Models/,
and the schema comes from the migrations in Migrations/.

Connection string (appsettings.json, key "DB"):
  Data Source=(LocalDB)\MSSQLLocalDB;Initial Catalog=CondoCare;AttachDbFilename=|DataDirectory|\CondoCare.mdf;Integrated Security=True
Program.cs replaces |DataDirectory| with the project folder at startup.

To rebuild the database with the full demo data, see FIRST-TIME SETUP step 4. What each command does:
  sqllocaldb stop MSSQLLocalDB       releases the .mdf file
  dotnet ef database drop -f         deletes the database (or delete CondoCare.mdf and CondoCare_log.ldf)
  dotnet run -- --seed               applies migrations, adds the sample data, then exits
The seed uses dates relative to the day it runs, so there are always upcoming and past records.
It also copies the sample photos in SeedPhotos/ (free Pexels stock photos, credits in
SeedPhotos/credits.csv) into wwwroot/uploads/ for the facilities, community posts and complaints.
To change a photo, see the notes at the top of SeedPhotos/fetch-photos.ps1.

After changing an entity class:
  dotnet ef migrations add <ChangeName>
  dotnet ef database update

dotnet-ef is a local tool (dotnet-tools.json), installed by "dotnet tool restore" in setup step 4.

TEST ACCOUNTS (all passwords: Password123)
------------------------------------------
Role        Email                     Notes
Admin       admin@condocare.test      Management office (property manager)
Resident    owner.a@condocare.test    Owner of unit A-01-01 (has lot P1-001 and P1-010)
Resident    tenant.a@condocare.test   Tenant of unit A-01-01
Resident    owner.b@condocare.test    Owner of unit B-02-03 (rents out lot P1-002)
Resident    kumar@condocare.test      Owner of unit A-01-02 (currently renting P1-002)
Resident    chong@condocare.test      Owner of unit B-02-04
Resident    farah@condocare.test      Tenant of unit B-02-04
Resident    david@condocare.test      Owner of unit A-02-01
Resident    nurul@condocare.test      Owner of unit C-01-01
Technician  tech@condocare.test       Raj Kumar, assigned complaints and service jobs
Technician  tech2@condocare.test      Lee Chun Hao
Guard       guard@condocare.test      Gate guard

Other sample accounts: wong@condocare.test (pending, email verified, ready to approve),
aisyah@condocare.test (pending, email not verified), former@condocare.test (inactive).

Unit registration codes: A-01-01 = A0101-K7Q2, A-01-02 = A0102-M3X8,
                         B-02-03 = B0203-P9D4, B-02-04 = B0204-T5H6,
                         A-02-01 = A0201-W4N7, A-02-02 = A0202-R8C3, B-03-01 = B0301-H2Y6,
                         C-01-01 = C0101-J5V9, C-01-02 = C0102-L7G2 (no active resident, good for the registration demo)

EXTERNAL SERVICES (test keys only)
----------------------------------
All keys are in appsettings.json, except the SMTP password (see below). The submitted project uses test keys only.
- Email (MailKit): Smtp:Host in appsettings.json is empty, so every email (activation, reset, approval,
  invoices, receipts, e-passes, reminders) is saved as an .eml file in App_Data/Emails instead of
  being sent. Open it in Outlook or a browser to click the links.
  To send real emails through a Gmail account:
    1. Turn on 2-Step Verification: https://myaccount.google.com/security
    2. Create an app password: https://myaccount.google.com/apppasswords
       (copy the 16 letters without spaces; the normal Gmail password does not work).
    3. In View > Terminal, run with your own Gmail address and app password:
         dotnet user-secrets init
         dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
         dotnet user-secrets set "Smtp:User" "coffeeshopadminacc@gmail.com"
         dotnet user-secrets set "Smtp:Password" "fmturtsagowvztqo"
dotnet user-secrets set "Smtp:From" "no-reply@condocare.test"
       User secrets are stored outside the project folder, so the password is never in the zip or Git.
    4. Restart the app. If sending fails, the error is logged and the email is saved in App_Data/Emails.
  The seeded @condocare.test accounts cannot receive mail. To see a real email, register with your
  own address (unit C-01-02, code C0102-L7G2), then try Forgot password with it.
- reCAPTCHA (AF-1): appsettings.json holds Google's public test keys, which always pass.
  The checkbox appears after the first failed login. Replace with real v2 keys for production.

MOCK PAYMENT (AF-14)
--------------------
Residents pay invoices on the Pay page by credit card, debit card or Touch 'n Go eWallet.
The payment is a mock (Services/PaymentService.cs): no real money is charged and no payment gateway
is called. Card numbers, CVVs and PINs are checked but never saved; only the method is stored.
Test card numbers (any name, any future expiry date, any 3-digit CVV):
  4111 1111 1111 1111   approved (Visa)
  5555 5555 5555 4444   approved (Mastercard)
  4000 0000 0000 0002   declined by the bank
  4000 0000 0000 9995   insufficient funds
  Any other valid 16-digit Visa or Mastercard number is approved.
Touch 'n Go eWallet: any mobile number (for example 012-3456789) with PIN 123456. Other PINs are rejected.
The admin records counter payments with "Record offline payment" on the invoice page.

WHERE THINGS ARE
----------------
Controllers/  one per module: Account, User, Unit, Announcement, Message, Facility, Booking, Community,
              Complaint, Service, Work (technician), Parking, Visitor, Gate (guard), Billing, Report
Models/       entity classes, CondoCareContext, Lists.cs (fixed lists and status names), SeedData
ViewModels/   one sub-folder per module, with validation attributes
Validation/   custom validation attributes with client-side adapters (wwwroot/js/validation.js)
Services/     business rules and helpers (BookingService, InvoiceService, StatusFlow, EmailService,
              PdfService, QrService, PaymentService, ImportService, ReportService, ...)
Hubs/         ChatHub (AF-4) and NotificationHub (AF-10)
Jobs/         BookingReminderJob (AF-8), RentalExpiryJob (AF-12), OverdueFlagJob (FR-11.6)

Batch import (AF-3): Admin > Residents & Staff > Batch import. Download the template there.
Parking map (AF-11): Admin > Parking > Parking map.
Gate scanner (AF-13): log in as the guard, allow camera access, and scan a visitor pass QR
(Resident > Visitors > Pass shows the QR code).

ENTITY CLASS DIAGRAM (report section 4.2)
-----------------------------------------
1. Visual Studio Installer > Modify > Individual components > tick "Class Designer".
2. In Solution Explorer, right-click the Models folder > View > View Class Diagram.
3. Remove CondoCareContext, SeedData, Lists and the status classes from the diagram (they are not entities).
4. To draw the relationships as lines: select the navigation properties (for example User.Unit),
   right-click > "Show as Association". For list properties (for example Unit.Users),
   right-click > "Show as Collection Association".
5. Right-click the diagram background > Export Diagram as Image.

To browse the tables in Visual Studio: View > Server Explorer > Connect to Database >
Microsoft SQL Server Database File > choose CondoCare.mdf.

BEFORE SUBMITTING
-----------------
Delete bin/, obj/, the hidden .vs/ folder, App_Data/Emails/ and any test photos in wwwroot/uploads/,
then zip the project folder. Keep SeedPhotos/: the seed copies the sample photos from there.
