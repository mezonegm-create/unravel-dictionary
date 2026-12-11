# Contributing to Unravel

Thank you for helping. Unravel is a free, offline English–English dictionary for Windows created by Moaz Negm.

## Ground rules

- **Never** add content from Oxford, Cambridge, Longman, Collins, Merriam-Webster or any other proprietary dictionary — not even a single definition or example.
- Dictionary content must come from openly licensed sources and be added through the import pipeline in `tools/dbbuild/`, never by hand-editing the database. Record every new source and its licence in `DATA_LICENSES.md`.
- Do not invent linguistic data (definitions, IPA, CEFR levels, usage notes). If a source does not have it, the app hides the section.
- Keep the classic glossy blue look. Accessibility improvements are welcome as options.
- Keep Unravel offline: no telemetry, no mandatory accounts, no paid services.

## Development setup

See [docs/BUILD.md](docs/BUILD.md). In short:

```
dotnet build Unravel.sln -c Release
dotnet test tests/Unravel.Core.Tests
```

The Windows app needs Windows 10/11 and the .NET 10 SDK. The core library and its tests also build on Linux and macOS.

## Pull requests

1. Open an issue first for larger changes.
2. Add or update tests in `tests/Unravel.Core.Tests` for logic changes.
3. CI (`.github/workflows/ci.yml`) must pass, including the application self-test.
4. Contributions to application code are accepted under the MIT License. Contributions to dictionary data must be compatible with CC BY-SA 4.0.

## Reporting dictionary errors

Most entries come from Wiktionary. The best fix is to correct the entry on [en.wiktionary.org](https://en.wiktionary.org); the next database build picks it up. You can also open an issue with the *Dictionary content problem* template.
