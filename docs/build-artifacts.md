# Build artifacts

**Evict Build & Release** is the single active workflow for Windows and macOS. Its definition is [`windows.yml`](../.github/workflows/windows.yml); it runs native Windows and Mac jobs from the same release source.

Each successful run keeps one Actions download named **`Evict_<fullversion>`**. GitHub downloads it as **`Evict_<fullversion>.zip`**. The ZIP has one enclosing folder and exactly these three payload files:

| Path inside the ZIP | Native build |
| --- | --- |
| `Evict_<fullversion>/portable/Evict_<fullversion>.exe` | Windows portable application |
| `Evict_<fullversion>/windows-x64/Evict_<fullversion>.exe` | Windows x64 installer |
| `Evict_<fullversion>/macOS/Evict_<fullversion>.dmg` | Universal macOS disk image |

The full version includes the beta suffix for a PR build. The macOS app inside the disk image retains its independently managed numeric component version. The run summary shows both versions and links to the final download.

The release installation ZIP uses the same name and layout. SHA-256 checksums are separate release assets; no sidecars or nested archives are added to the installation ZIP. Raw `Evict.exe` and `Evict-Setup-<fullversion>.exe` updater assets remain available with their checksums.

## Temporary build transfers

Jobs temporarily upload version metadata, Windows binaries, the native Mac build and publication inputs. These can appear while a run is active.

After packaging and, when required, publication plus live update verification succeed, the cleanup job removes internal transfers and previous-attempt final downloads owned by that run. The current `Evict_<fullversion>` download remains. Temporary transfers expire after one day if the run fails. Fork and bot PRs do not receive cleanup write permissions.

Final downloads follow the repository's normal artifact retention. Historical workflow runs and their surviving final downloads keep their original names; removing the separate macOS workflow does not erase its history.

## One pipeline

Since 13 Dec 2026 a push or pull request starts one run of **Evict Build & Release** (`.github/workflows/windows.yml`). The separate macOS workflow (`macos.yml`, 7 Nov – 13 Dec 2026) is folded into it.

| SrNo. | Part | What it does |
|---|---|---|
| 1 | `changes` | Reads the list of changed files (no checkout) and decides which platform's jobs run: Windows for `windows/**`, `scripts/**`; macOS for `macos/**`, `scripts/versioning.py`, `scripts/github_repository.py`, `scripts/release_notes_check.py`; both for `.github/release-policy.json` and the workflow itself. A release tag `win-v…` runs Windows only. A run started by hand, or a list that cannot be read, runs both. |
| 2 | Windows jobs | Unchanged: `build` (main and tags), the beta jobs for pull requests, `mac-package`, `package`, `publish`, the two checks of the published files and the clean-up jobs. |
| 3 | `macos-plan` → `macos-freeze` → `macos-build` → `macos-publish` | The native Mac release with its own `mac-v` version line, as before. `macos-cleanup-artifacts` then removes the two transfer copies of the run, because the release holds the Mac files. |
| 4 | Order on `main` | The Windows `build` job starts after the Mac jobs of the same run have ended, whatever their result. Both write their version commit to `main`, and a Mac version released by the run can be packed into the Windows download of the same run. |
| 5 | Version numbers | A change to the workflow is delivery code for both platforms, so it gives each platform its next patch version. |

**How a native Mac release is proven.** The Windows download reuses the bytes of a published `mac-v` release only after checking the run that made it (`scripts/fetch_macos_bundle.py`, and again in the `publish` job).

| SrNo. | Release made by | Proof |
|---|---|---|
| 1 | The one pipeline (`windows.yml`) | The jobs `macos-plan`, `macos-freeze`, `macos-build` (with its build-and-verify step) and `macos-publish` of the run named in the release all succeeded, and the release and its files are not newer than the end of `macos-publish`. The result of the whole run is not asked for: a Windows job that fails later in the same run does not take the proof of a correctly built Mac release away. |
| 2 | The separate macOS workflow (`mac-v1.2.1` and older) | Unchanged: the whole run succeeded, with its `build` and `publish` jobs. |

All pull-request runs still queue behind each other (`evict-beta`), and all runs on `main` behind each other (`evict-stable`). The separate macOS workflow had one queue of its own for both; a Mac test version and a Mac release can now be worked on at the same time, as was already the case for Windows.

