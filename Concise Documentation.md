# 1. Project at a glance

MEDCARE is a Hospital Management System (HMS) designed for a small hospital or clinic. It brings patient records, appointments, admissions, consultations, laboratory requests, prescriptions, medicine dispensing and financial records into one application. Different staff members sign in and see the functions allowed for their role.

| **Item**            | **Description**                                                                                                |
| ------------------- | -------------------------------------------------------------------------------------------------------------- |
| Application         | Windows desktop application built with C# and Windows Forms (WinForms).                                        |
| Platform            | .NET 11, targeting net11.0-windows; intended for Windows.                                                      |
| Database            | One local SQLite database file; default location: %LOCALAPPDATA%\\HMS\\hms.db.                                 |
| Data access         | Direct SQL through Microsoft.Data.Sqlite; no ORM or dependency-injection container.                            |
| Reports             | Nine management reports with CSV, Excel (XLSX) and PDF export.                                                 |
| Deployment boundary | Single workstation. The project does not provide a network server or simultaneous multi-workstation operation. |

# 2. What the system does

## Main functional areas

| **Area**                   | **What staff can do**                                                                                             |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| Patient management         | Register, search, update and manage patient details.                                                              |
| Hospital setup             | Maintain doctor profiles and departments.                                                                         |
| Appointments               | Schedule appointments, update their status and track completed or cancelled visits.                               |
| Admissions                 | Record admission details, assign a ward and room, and record discharge.                                           |
| Clinical workspace         | Allow doctors to review their appointments, write consultation notes, request tests and issue prescriptions.      |
| Laboratory                 | Receive test orders, move them through testing, enter results and make completed results available to the doctor. |
| Pharmacy                   | Review pending prescriptions, dispense medicines, update stock where inventory exists and create a bill.          |
| Billing                    | Create bills, record partial or full payments, review payment history, issue refunds and void bills or payments.  |
| Administration and reports | Manage user accounts and roles; review operational and financial reports.                                         |

# 3. Users and access

Each staff member signs in with a user account. The role determines which pages appear in the sidebar, but access is also checked in the service and data layers. Hiding a page is not the only security control.

| **Role**              | **Main responsibilities**                                                                                                  |
| --------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| Administrator         | Manages users, doctors and departments; can access all standard modules, dashboards and reports.                           |
| Receptionist          | Registers patients, schedules appointments, manages admissions and handles billing and payments.                           |
| Doctor                | Works with their own linked doctor profile: appointments, consultation notes, laboratory orders/results and prescriptions. |
| Laboratory Technician | Works on the laboratory worklist, starts tests and records results. Administrators have oversight/read access.             |
| Pharmacist            | Reviews prescriptions, dispenses medication and views dispensing history. Dispensing itself requires the Pharmacist role.  |

A Doctor account must be linked to a doctor record. This link is used to restrict the doctor to their own clinical records. The system also checks that the technician entering a result is the signed-in technician.

# 4. How a typical patient visit moves through MEDCARE

**1\.** Registration and booking: the receptionist creates the patient record and schedules an appointment with a doctor.

**2\.** Consultation: the doctor opens their own appointment, records consultation notes and may complete the appointment.

**3\.** Laboratory request: the doctor can order a test. The order appears in the laboratory worklist. If the test has an active catalogue price greater than zero, the system also creates an unpaid bill for it.

**4\.** Laboratory processing: a technician changes the order from Pending to In Progress, enters the result, and completes it. The doctor can then review the result.

**5\.** Prescription: the doctor can create a prescription with one or more medication items. It enters the pharmacy queue as Pending.

**6\.** Dispensing: the pharmacist enters a price for every item and confirms dispensing. The system deducts available inventory, marks the prescription as Dispensed and creates an unpaid pharmacy bill in one transaction.

**7\.** Payment: the receptionist records one or more payments against the bill. The bill becomes Unpaid, Partially Paid or Paid based on the active payment balance.

Admission and discharge can be recorded separately when a patient needs a hospital stay. The system prevents a patient from having more than one active admission and prevents two active patients from being assigned to the same ward/room pair.

# 5. How the application is structured

The code follows a layered design. A screen should not contain the main business rules or issue database SQL directly. Instead, each layer has a defined job:

| **Layer / folder**    | **Responsibility**                                                                                             |
| --------------------- | -------------------------------------------------------------------------------------------------------------- |
| Forms / Forms.Dialogs | Windows, pages, grids and dialogs. Collects input, performs basic checks and displays results or errors.       |
| Services              | Applies business rules, checks roles, coordinates workflows and prepares data for the UI.                      |
| Data                  | Repositories that execute SQL, validate important rules again, manage transactions and write audit records.    |
| Database              | Creates the SQLite database, opens connections, seeds initial data and applies schema migrations.              |
| Models                | Simple classes and constants shared across the other layers, such as Patient, Bill, AppUser and status values. |
| Tests                 | A separate console test runner; its source is excluded from the application build.                             |

## Typical request flow

**1\.** A user selects an action in a form, such as recording a payment.

**2\.** The form checks obvious input errors and calls the relevant service.

**3\.** The service verifies the user role and applies business-level validation.

**4\.** The repository checks permissions and data rules again, then performs parameterized SQL.

**5\.** For multi-step changes, the repository uses a transaction and writes the audit record with the change.

**6\.** The form displays a success notification or a clear error message.

Models are shared data objects. Forms call services; services call repositories; repositories access SQLite. This dependency direction should be preserved when adding features.

# 6. Data and important business rules

## Database overview

All persistent application data is stored in one SQLite file. The final database contains 17 application tables. They cover user accounts, departments, doctors, patients, appointments, admissions, bills, payments, clinical notes, laboratory orders and results, prescriptions and prescription items, medication inventory, laboratory tests, audit records and schema-version history.

Patients are linked to their appointments, admissions, bills and clinical records. Doctors are linked to appointments, notes, laboratory orders and prescriptions. Bills can have multiple payment entries. A laboratory order can have one result, and a prescription can contain multiple medication items.

## Rules worth understanding

- Validation is repeated: forms help users enter valid information, but services, repositories and SQLite constraints also protect the data. UI validation alone is not treated as a guarantee.
- Billing is ledger-based: active payments increase the amount paid; refunds reduce it; voided entries are ignored. Overpayment is rejected, and the bill status is recalculated after each financial change.
- Voiding preserves history: a voided bill or payment remains in the database with its reason, timestamp and responsible user. It is not physically deleted from the financial record.
- Pharmacy dispensing is all-or-nothing: stock deductions, prescription updates and bill creation commit together. If one step fails, the transaction rolls back. Items without a matching inventory record can still be billed, but no stock is deducted for them.

Storage conventions: money is stored as integer cents even though the interface uses decimal currency values. Timestamps use yyyy-MM-dd HH:mm:ss; dates of birth use yyyy-MM-dd.

# 7. Security and audit trail

- Passwords are not stored as plain text. MEDCARE uses PBKDF2 with HMAC-SHA256, a random salt and a fixed-time hash comparison.
- New passwords must be at least eight characters and include uppercase, lowercase, a number and a symbol. Leading or trailing spaces are not allowed.
- Authorization is checked by both services and repositories. Doctors are restricted to their linked profile; dispensing is restricted to a signed-in Pharmacist.
- Important actions such as creating or changing records, recording payments, refunds, voids, dispensing and password changes are recorded in AuditLog. Audit records are written in the same transaction as the relevant change where applicable.
- The SQLite database is not encrypted by the application. Anyone with access to the local database file may be able to read its contents, so protect it using Windows account permissions and disk encryption where required.

# 8. Dashboards and reports

After login, each role receives a dashboard with information relevant to its work. The administrator sees hospital-wide totals and upcoming appointments; the receptionist sees patient, appointment, admission and payment summaries; the doctor sees their appointments, outstanding tests and prescriptions; laboratory staff see test counts and work in progress; and pharmacists see prescription queue totals.

The administrator-only Reports & Analytics module provides nine reports: Appointments, Admissions, Billing, Payments, Aging Receivables, Revenue by Department, Revenue by Doctor, Daily Cash Reconciliation and Lab Turnaround Time. The report period is selected by start and end dates. Results can be exported as CSV, XLSX or PDF.

# 9. Running and configuring the project

Development prerequisites: Windows and the .NET 11 SDK with Windows desktop support. The project restores Microsoft.Data.Sqlite 11.0.0 through NuGet.

| **Task**          | **Command (from the project root)**          |
| ----------------- | -------------------------------------------- |
| Restore packages  | dotnet restore HMS.csproj                    |
| Build application | dotnet build HMS.csproj -c Release           |
| Run application   | dotnet run --project HMS.csproj              |
| Run tests         | dotnet run --project Tests\\HMS.Tests.csproj |

## First launch

At startup, MEDCARE opens or creates the database, seeds the seven standard departments, applies migrations and checks whether an administrator exists. The recommended setup is to create the first administrator in the first-run dialog. For unattended setup, configure Security.InitialAdminPassword or HMS_INITIAL_ADMIN_PASSWORD; a seeded administrator must change that password at first sign-in. Remove the configured secret after account creation.

## Configuration locations

| **Setting**            | **Default / override**                                                                       |
| ---------------------- | -------------------------------------------------------------------------------------------- |
| Database               | %LOCALAPPDATA%\\HMS\\hms.db; override with Database.Path or HMS_DB_PATH.                     |
| Logs                   | %LOCALAPPDATA%\\HMS\\logs; override with Logging.Directory or HMS_LOG_DIR.                   |
| Initial admin password | No production default. Optional Security.InitialAdminPassword or HMS_INITIAL_ADMIN_PASSWORD. |

Configuration values are read from built-in defaults, optional appsettings.json files and then environment variables. Environment variables take precedence. Logs are written as daily JSON Lines files named hms-yyyyMMdd.log.

# 10. Backup, maintenance and testing

## Backing up and restoring

**1\.** Close MEDCARE before making a normal backup.

**2\.** Copy the configured SQLite database file to a safe location. This single file contains the users, patient and clinical data, inventory, financial records, audit history and schema version history.

**3\.** To restore, close the application and replace the current database file with the backup copy. Start MEDCARE; any outstanding migrations are applied during startup.

Do not copy the database file while the application is writing to it. Use SQLite backup tooling for a live backup. Before deploying an upgrade, take a backup. Database migrations are forward-only; there is no automatic down-migration, so rollback means restoring the pre-upgrade backup.

## Automated tests

The project uses a self-contained console test runner rather than an external test framework. The technical documentation records that all 14 test groups passed on 18 December 2026. The groups cover migrations, password handling, date and money conversion, authorization, billing and refunds, dispensing rollback, audit records, reports and exports, and configuration loading.

The test suite does not cover every part of the application. The source documentation specifically identifies UI rendering and accessibility, several admission and appointment rules, some doctor and laboratory workflows, user-administration protections, catalogue operations and dashboard queries as areas not covered by automated groups. These still need manual review or additional tests when changed.

# 11. Current limitations to keep in mind

- Single-workstation design: no network server or multi-workstation concurrent use.
- No application-level database encryption, automated backups or automatic log cleanup.
- There is no dedicated sidebar page for managing medication inventory or the laboratory test catalogue, even though repository/service operations exist.
- A prescription cannot currently be cancelled through a workflow, and dispensing is all-or-nothing rather than partial.
- Completed laboratory results cannot currently be corrected or retracted through the application.
- Appointment time-slot overlap is not checked, so double-booking is possible.
- Management pages load their result sets without pagination or virtualization.

# 12. Key terms

**AppUser:** the signed-in user information, including role and optional DoctorId. | **Repository:** the data-access class that reads or changes SQLite records. | **Service:** the business-logic layer between the UI and repositories. | **Transaction:** a set of database changes that all succeed or all roll back. | **Soft void:** voiding a bill or payment while keeping its record and audit history. | **Net paid:** active payments minus active refunds; voided entries do not count. | **Migration:** a numbered database change used to upgrade the schema safely.
