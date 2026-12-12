# Contributing to AMiracle.RestFlow

Thanks for taking the time to contribute! This document covers how to set up the repo, the expectations for changes, and how to land a pull request cleanly.

## Code of Conduct

This project follows the [Contributor Covenant Code of Conduct](CODE_OF_CONDUCT.md). By participating you agree to uphold it.

## Development setup

Requirements:

- **.NET SDK 9.0.200 or later** — the solution is a `.slnx`, which older SDKs cannot read (`global.json` records the minimum). Shipping libraries target `net8.0`; the source generator targets `netstandard2.0`.
- **Git**.
- Optional but recommended: Visual Studio 2022 17.11+, JetBrains Rider 2024.2+, or VS Code with the C# Dev Kit.

```bash
git clone https://github.com/Annnnaaaa/AMiracle.RestFlow.git
cd AMiracle.RestFlow
dotnet restore AMiracle.RestFlow.slnx
dotnet build   AMiracle.RestFlow.slnx -c Release
dotnet test    AMiracle.RestFlow.slnx -c Release
```

## Project layout

```
src/
  AMiracle.RestFlow/               Core client library.
  AMiracle.RestFlow.Testing/       FakeHttpMessageHandler + recorders.
  AMiracle.RestFlow.Auth.*/        Pluggable auth handlers.
  AMiracle.RestFlow.Resilience/    Microsoft.Extensions.Http.Resilience integration.
  AMiracle.RestFlow.Gen.Core/      OpenAPI parser + C# emitter.
  AMiracle.RestFlow.Gen.Cli/       `restflow-gen` dotnet tool.
  AMiracle.RestFlow.Gen.FieldMask/ Incremental source generator for FieldsOf.*.
tests/                             xUnit test projects, plus the Native AOT smoke test.
samples/                           Runnable console apps.
benchmarks/                        BenchmarkDotNet harness.
```

## Making changes

- Keep diffs focused. One conceptual change per pull request.
- Run `dotnet test AMiracle.RestFlow.slnx -c Release` locally before opening a PR.
- If you touch `AMiracle.RestFlow.Gen.Core` (the generator), run golden tests with `GOLDEN_UPDATE=1` and commit the regenerated files under `tests/AMiracle.RestFlow.Gen.Tests/Fixtures/Goldens`:

  ```bash
  GOLDEN_UPDATE=1 dotnet test tests/AMiracle.RestFlow.Gen.Tests -c Release
  ```

  CI verifies goldens have no drift; a mismatch fails the `generator-clean` job.

- If you touch any shipping assembly, keep it **AOT-compatible**. Trimming/AOT warnings are errors in the `AMiracle.RestFlow.AotSmokeTest` project.

## Code style

- `TreatWarningsAsErrors=true` is on for every shipping project. Fix warnings; don't suppress them casually.
- `Nullable` is enabled everywhere. Avoid `!` outside tests.
- Every public member of a shipping project needs an XML doc comment — a missing one (`CS1591`) fails the build.
- Follow existing patterns — small, composable methods over large ceremony.

## Commit messages

Present tense, imperative mood:

```
Add OAuth token caching
Fix path-template encoding for braces
Emit header parameters in generated clients
```

If the change is user-visible, update `CHANGELOG.md` under the `[Unreleased]` section.

## Pull requests

- Target `master`.
- Explain *why* as much as *what*. If it changes a plan, update `ROADMAP.md` too.
- Link the issue you're closing: `Closes #123`.
- Keep the diff reviewable. Large refactors should land separately from behavior changes.

## Reporting bugs / suggesting features

Open a GitHub issue. For bugs, include:

- RestFlow version + .NET version.
- A minimal repro (small `Program.cs` is ideal).
- What you expected vs. what you got.

## Security

If you find a security issue, **please do not open a public issue** — follow [SECURITY.md](SECURITY.md) to report it privately.

## License

By contributing you agree that your contributions will be licensed under the [MIT License](LICENSE).
