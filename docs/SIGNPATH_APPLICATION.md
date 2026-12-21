# Free Windows code signing through the SignPath Foundation — eligibility check and application pack

Prepared 2026-12-21. **Nothing has been submitted. Unravel is not approved and not signed.**

Sources read: the Foundation's terms (https://signpath.org/terms), its home page (https://signpath.org), the GitHub integration guide (https://docs.signpath.io/trusted-build-systems/github) and the artifact-configuration examples (https://docs.signpath.io/artifact-configuration/examples). The application form itself (https://signpath.org/apply) could not be read here; it must be filled in by the maintainer.

## 1. Checked against the conditions

| Condition (signpath.org/terms) | Unravel today | Result |
|---|---|---|
| No malware or unwanted programs | Dictionary app; no ads, no bundled offers | meets |
| OSI-approved licence for all components, no commercial dual licence | Code MIT. Bundled: Piper (MIT), eSpeak NG (GPL-3.0, source published with every release), ONNX Runtime (MIT), .NET (MIT), SQLite (public domain). Data: dictionary CC BY-SA 4.0, voices CC0 / CC BY 4.0 / public domain | code meets; **ask SignPath** whether Creative Commons *data* files inside the installer are acceptable (they are content, not code) |
| No proprietary code | none | meets |
| Actively maintained | 1.0.0 on 2026-12-11, 1.0.1 published, 1.0.2 in preparation | meets |
| Already released in the form to be signed | v1.0.1 installer and portable zip on GitHub Releases | meets |
| Functionality documented on the download page | README and release notes | meets |
| Same team builds and signs; only own binaries | one maintainer; only `Unravel.exe`, `Unravel.dll`, `Unravel.Core.dll` and the installer would be signed (see `.signpath/`) | meets |
| Verifiable automated build from source | GitHub Actions on GitHub-hosted Windows runners (`.github/workflows/ci.yml`) | meets |
| Manual approval of every release | signing steps wait for approval in SignPath | meets (prepared, inactive) |
| MFA for GitHub and SignPath for all members | **not verified here** | maintainer must turn on GitHub two-factor authentication |
| "Code signing policy" on the project home page, crediting SignPath.io and SignPath Foundation, listing roles | drafted in `docs/CODE_SIGNING_POLICY.md`; README links it with the status "not signed" | ready to publish after approval (the credit line must not go live before) |
| Privacy policy if data goes to systems the user did not choose | `PRIVACY.md`: "will not transfer any information to other networked systems unless specifically requested by the user" (update checks only on request or by the opt-in weekly setting) | meets |
| No hacking features; no hidden system changes; uninstaller | uninstaller present; the floating lookup reads the selected text only when the user presses its shortcut (or turns on the optional clipboard / Ctrl+hover lookup) | meets; mention the lookup openly in the application |
| Metadata set and consistent (product name/version) | `Directory.Build.props`: Product "Unravel Advanced English Dictionary", Version 1.0.2 on all assemblies | meets |
| "A certain verifiable reputation" for executable programs | repository created 2026-12-11, **0 stars, 0 forks, no outside contributors, no outside mentions found** | **main risk**: projects in this position have reported being declined and told to reapply after gaining users (for example https://github.com/ravi-bhu/network-speed-monitor/issues/32) |

**Solo developer in Egypt.** The terms list no country restrictions and do not require a team larger than one; the Foundation says it does not ask for personal identification (it checks that the binary comes from the public repository). Many accepted projects have a single maintainer holding every role. So nothing in the published rules excludes Moaz as a solo developer in Egypt. Acceptance is at the Foundation's discretion, so this is the honest summary: **eligible on paper, approval uncertain mainly because the project is new and has little public reputation.**

## 2. What the maintainer has to do (only he can)

1. Turn on two-factor authentication on GitHub (Settings → Password and authentication).
2. Fill in https://signpath.org/apply with the answers in section 3. Applying is free; no paid SignPath plan, certificate or subscription is needed or should be bought.
3. If accepted: set up the SignPath organisation as SignPath instructs, link the GitHub.com trusted build system, install the SignPath GitHub App on this repository, create the project with signing policy `release-signing` and artifact configurations `app-binaries` and `installer` (drafts in `.signpath/artifact-configurations/`, to be checked against what SignPath generates from a sample), then add to the repository: variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG` and the secret `SIGNPATH_API_TOKEN`. The signing steps in `ci.yml` stay inactive until those exist.
4. Only then: change the status line in `docs/CODE_SIGNING_POLICY.md`, keep the SignPath credit line, and publish.

If declined: nothing changes for users (downloads stay unsigned with SHA-256 checksums); reapply later when the project has users (for example a winget listing, stars, mentions).

## 3. Draft answers for the form

- **Project name:** Unravel — Advanced English Dictionary
- **Repository:** https://github.com/mezonegm-create/unravel-dictionary
- **Homepage / download page:** the repository README and its Releases page
- **Licence:** MIT (code); data licences in DATA_LICENSES.md
- **Description:** Free, open-source, fully offline English–English dictionary for Windows (171,639 headwords from Wiktionary and Open English WordNet), with offline British and American pronunciation (Piper neural voices), floating lookup, vocabulary lists, flashcards and quizzes. No telemetry; network use only for user-requested update checks.
- **What will be signed:** Unravel.exe, Unravel.dll, Unravel.Core.dll and the Inno Setup installer, all built by GitHub Actions on GitHub-hosted runners. Third-party binaries (Piper, eSpeak NG, ONNX Runtime) are shipped unchanged and not signed by the project.
- **Build system:** GitHub Actions (`.github/workflows/ci.yml`), public logs.
- **Team:** one maintainer, Moaz Negm (GitHub @mezonegm-create), author, reviewer and approver; MFA on GitHub and SignPath.
- **Code signing policy:** docs/CODE_SIGNING_POLICY.md (linked from the README)
- **Privacy policy:** PRIVACY.md

## 4. What stays separate

The update manifest signature (offline ECDSA P-256 key, public key in `ManifestKey.cs`) is unchanged and independent of Authenticode. No Windows security feature is turned off or bypassed by Unravel, its installer or its build.
