# Legacy WinForms implementation

This folder is a **read-only reference copy** of the original WinForms application.
It is intentionally **not** part of `Triangulation.slnx` and is not built by
`dotnet build` / `dotnet test` at the repository root.

Reasons to keep it:

- comparing migrated behaviour (subdivision, vertex collection, triangulation heuristic);
- tracing intentional bug fixes documented in the root `README.md`;
- having a historical record of the original UI layout.

Do not add new features here. New work belongs in:

- `src/Triangulation.Core` — UI-independent image/triangulation pipeline;
- `src/Triangulation.Desktop` — Avalonia MVVM desktop application.

The old project targets `net8.0-windows` and can only be built on Windows with the
Windows Desktop workload. Building or running it is not required for the modern app.
