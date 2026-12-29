---
paths:
  - "**/appsettings*.json"
  - "**/launchSettings.json"
  - "**/secrets.json"
  - "**/.env*"
  - "**/.gitignore"
  - "**/Program.cs"
---

# Configuration and Secrets Rules

- Keep secrets out of every tracked file, including `appsettings*.json` and `launchSettings.json`. This covers SQL Server connection strings with passwords and token signing keys.
- For local development, store secrets with .NET user secrets. In other environments, use environment variables or the host's secret store.
- Tracked configuration holds only non-secret defaults or obvious placeholders. Document each required setting so a developer knows what to supply.
- List local secret files in `.gitignore`.
- Read settings through the ASP.NET Core configuration system; do not hard-code them.
