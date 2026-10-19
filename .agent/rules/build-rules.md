# Build & Publish Rules

- **Do NOT run `dotnet publish` or `deploy/build-release.ps1` automatically after code changes.**
- Publishing bundles and single-file extraction consumes significant battery and system resources.
- Validate code changes using `dotnet build` or `dotnet test` only.
- The user will run the publish command manually when preparing for manual testing.
