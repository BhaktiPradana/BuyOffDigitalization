# BuyOff Digitalization

[![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/aspnet/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-Dapper-CC2927?logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

Enterprise-grade digital buy-off management platform for manufacturing **Stencil** and **Fixture** qualification workflows. Replaces paper-based inspection forms with structured multi-stage approvals, automated PDF report generation, FTP media storage, and background SLA email reminders.

---

## Key Features

- **Unified Tooling & Fixture Buy-Off Workflows**
  - End-to-end digital inspection checklists for **SMT Stencils** (artwork, aperture opening, tension measurements, thickness, visual checks) and **Production Fixtures** (workmanship, ESD/RoHS special criteria, test results, conditional buy-off, documentation checklists).
- **Role-Based Multi-Stage Approval Pipeline**
  - Distinct approval stages for **Originator / User**, **Engineer**, **Manager**, **QA**, **EHS**, and **Admin** with full audit trails and pending approval dashboards.
- **Automated PDF Report Generation**
  - Generates standardized, print-ready buy-off certificates with embedded inspection photos using `iTextSharp`.
- **FTP Evidence & Attachment Management**
  - Structured per-model photo uploads and lifecycle cleanup via `FtpService`.
- **Automated Approval Reminder Worker**
  - Hosted background service (`ApprovalReminderService`) that periodically monitors pending buy-offs and dispatches HTML email notifications via SMTP.
- **Structured Observability**
  - Request logging and rolling JSON log files powered by `Serilog`.

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Framework** | ASP.NET Core MVC (.NET 9.0) |
| **Data Access** | Dapper + Microsoft.Data.SqlClient (Parameterized SQL) |
| **Authentication** | ASP.NET Core Cookie Authentication + `BCrypt.Net-Next` |
| **Reporting** | iTextSharp (PDF generation) |
| **Background Jobs** | `BackgroundService` (`IHostedService`) |
| **Logging** | Serilog (Console + Rolling JSON File Sink) |
| **Storage / Comms** | FTP Client (`FtpService`), SMTP (`EmailService`) |

---

## Architecture Overview

```text
BuyOffDigitalization/
├── Controllers/
│   ├── AccountController.cs      # Authentication & BCrypt credential verification
│   ├── BuyOffController.cs       # Stencil buy-off CRUD, approvals & PDF export
│   ├── FixtureController.cs      # Fixture buy-off CRUD, approvals & PDF export
│   └── HomeController.cs         # Unified status tracking & approval dashboards
├── Models/
│   ├── BuyOffForm.cs             # Stencil buy-off domain model
│   ├── FixtureBuyOffForm.cs      # Fixture buy-off domain model
│   ├── SmtpSettings.cs           # Typed SMTP configuration
│   └── User.cs                   # User identity model
├── Services/
│   ├── ApprovalReminderService.cs # Periodic SLA reminder worker
│   ├── EmailService.cs           # Async SMTP notification dispatcher
│   ├── FixturePdfService.cs      # Fixture buy-off PDF generator
│   ├── FtpService.cs             # FTP media upload & cleanup
│   └── PdfService.cs             # Stencil buy-off PDF generator
├── Views/                        # Razor MVC UI templates
├── wwwroot/                      # Static assets (CSS, JS, fonts, images)
├── appsettings.Example.json      # Safe configuration template
├── Program.cs                    # App bootstrap, DI, security middleware
└── SECURITY.md                   # Security policy & hardening notes
```

---

## Security Highlights

- **Zero Committed Secrets**: Real `appsettings.json`, environment files, publish profiles, and logs are excluded via `.gitignore`.
- **Password Security**: Passwords are salted and hashed using `BCrypt`.
- **SQL Injection Prevention**: All database queries use parameterized `Dapper` commands.
- **Hardened Cookies & HTTP Headers**: `HttpOnly` + `SameSite=Lax` cookies, CSRF anti-forgery tokens, HSTS in production, and security response headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`).

For vulnerability reporting, see [SECURITY.md](SECURITY.md).

---

## Getting Started

### Prerequisites

- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Microsoft SQL Server instance
- FTP server (for inspection photo storage)
- SMTP relay (for approval notifications)

### Setup

1. **Clone the repository**
   ```bash
   git clone https://github.com/BhaktiPradana/BuyOffDigitalization.git
   cd BuyOffDigitalization
   ```

2. **Configure local settings**
   ```bash
   cp appsettings.Example.json appsettings.json
   ```
   Update `appsettings.json` (or use `dotnet user-secrets` / environment variables) with your SQL Server connection string, FTP credentials, and SMTP settings.

3. **Restore dependencies and run**
   ```bash
   dotnet restore
   dotnet run
   ```

4. **Build for release**
   ```bash
   dotnet build -c Release
   ```

---

## License

This project is licensed under the [MIT License](LICENSE).
