# Security Policy

## Supported Versions

| Version | Supported |
| :--- | :--- |
| `main` (latest) | Yes |

## Security Practices

- **Secrets Management**: Never commit `appsettings.json`, `.env`, connection strings, SMTP credentials, or publish profiles (`Properties/PublishProfiles/`). Use `appsettings.Example.json` as a template and supply secrets via environment variables or .NET User Secrets.
- **Authentication & Authorization**: Role-based access control (`[Authorize]`) with `BCrypt` password hashing and `HttpOnly` / `SameSite=Lax` authentication cookies.
- **Database Safety**: Parameterized queries via Dapper to prevent SQL injection.
- **HTTP Hardening**: Enforces `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy: strict-origin-when-cross-origin`, and HSTS in production.

## Reporting a Vulnerability

If you discover a security vulnerability in this repository:

1. **Do not** open a public GitHub issue containing exploit details.
2. Contact the repository maintainer directly via GitHub with a clear description and reproduction steps.
3. Expect an acknowledgment and remediation plan as promptly as possible.
