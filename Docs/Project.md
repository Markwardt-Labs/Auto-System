# Project

Documentation for this repository's own tooling and workflow.

## Scripts

`Scripts/` holds file-based C# apps (`dotnet run Scripts/<Name>.cs`, from the root). `Support/` holds what they and the tests are built from.

- `Scripts/Compositor.cs` creates the Debian trixie build root `.build/trixie` when missing and builds the compositor in it with meson and ninja.
- `Scripts/Package.cs` builds the `auto-system` Debian package under `.build/package/`: the programs, the scripts and `Image/rootfs`. `Scripts/Package/` holds its `preinst` and `postinst`.
- `Scripts/Benchmark.cs` boots a throwaway copy of the built image in a VM, gives its agent the API key in `AUTOSYS_BENCH_KEY` and runs the benchmark tasks there (`--provider`, `--model`, `--only`, `--dry-run`, `--budget`). It spends the key's credit.
- `Scripts/Image.cs` builds the bootable disk image under `.build/image/` (or `--out DIR`) in resumable steps (each records itself and the script stops with code 75 after `--budget` seconds, so a long build can be driven in short runs), and with `--test` boots it headlessly in a throwaway VirtualBox VM, drives it with keys and saves screenshots to `.build/image/test/`.
- `Scripts/Check.cs` verifies the repository: `fast` (the default: whitespace format of the changed files, build, and the tests not tagged `Slow` or `Display`), `slow` (only those) and `full` (the complete verification before reporting a change done). Tests always run under `xvfb-run`, and where `systemd` allows it in a scope of their own with a memory cap (`CTRL_CHECK_MEMORY`, 6G by default; the `Ctrl.Tests` suite peaks at about 3 GB) and no swap, so a runaway test is killed alone.
- `Scripts/CtrlRun.cs` runs the `ctrl` runtime from source via `dotnet run`.
- `Scripts/Logo.cs` draws the logo that the boot splash of the compositor and the Plymouth theme use.
- `Scripts/Support/chroot-run.sh` runs a command in the build root with the repository at `/work` and a shared folder at `/run/autosys`; the compositor tests use it.

## The Live AI package

Live AI is a `PackageReference` (`Markwardt.LiveAi`, the published package on nuget.org). To take an update, change the version in `Core/Core.csproj`, run `dotnet restore` to update the lock file, and rebuild. A session needs a model: the session factory asks the provider which models the chosen tool offers and runs the model of the agent, else the provider's default (`IAgentProvider.DefaultModel`), else the first one offered.

## Tests

`Tests/src/Unit/` has the unit tests with mocks (Moq) and Live AI's fakes. `Tests/src/Integration/` runs the real compositor headless in the build root, as the test user's own uid so the test process can reach its socket, with the pixman renderer, and drives it through the control socket: modes, window operations, pointer drags, thumbnails, screenshots, X11 applications under XWayland, the window protocol of the `Terminal` and `Compositor` scripts of `Ctrl.Tests` run against the same compositor by hand. Those tests skip themselves when their prerequisites are missing.

`Ctrl.Tests/` tests the `ctrl` language and runtime with the same unit and integration layout. Its display tests run under `xvfb-run`, the `Serial` collection holds tests that disturb the others and `Slow` marks the ones that take over a second.

## Verification

The steps in `AGENTS.md` (`dotnet format`, build, both test projects with coverage, badge) are the checks. `.github/workflows/build.yml` repeats them without fixing anything (a locked-mode build, `dotnet format --verify-no-changes` and both test projects) and `codeql.yml` runs CodeQL on push, pull request and weekly. `release.yml` runs on a pushed `x.x.x` tag: it runs `build.yml`, builds the compositor and the package and publishes them as a GitHub release, which installed machines update themselves to.

## Licensing

`THIRD-PARTY-NOTICES.txt` lists every redistributed dependency with its license, generated from the resolved package set; add to it whenever a dependency changes. The image build refuses nothing automatically yet, so check that new packages come from Debian `main` and new NuGet packages are MIT, BSD or Apache-2.0.

## Build knobs of ctrl

Measured on the published single-file `linux-x64` binary (median of 10 runs); each setting stays only while it measurably helps.

- `PublishReadyToRun` precompiles the code, which cuts `ctrl check` from about 170 ms to 70 ms and a headless run from 350 ms to 150 ms at the cost of 23 MB of binary size; startup in this tool is dominated by JIT time.
- `ConcurrentGarbageCollection=false` removes the 6 MB cap that the background collector puts on the gen0 budget. Deep recursion, whose stack roots keep every young object alive, is then about 2.5 times faster, because each collection scans the whole stack (call depth 9,990: 2.2 s to 0.8 s together with the other settings), and the process has no background GC thread. Peak memory stays modest (a depth 9,990 run uses about 175 MB of resident memory).
- The `DropDuplicateNativeLibraries` target leaves `libSDL3.so.0` and `libSDL3.so.0.4.20` out of the single file, because the package ships the same 4.6 MB library under three names and SDL loads the plain name. This saves 9 MB of binary size and of first-run extraction.
- `Ctrl.Tests/runtimeconfig.template.json` turns the concurrent collector off for the test process, which takes the whole suite from about 30 s to 20 s.
- Rejected: `InvariantGlobalization` (saves about 5 ms but breaks the locale-aware `Format` functions the library promises), `TieredPGO=false`, `TieredCompilation=false` and composite ReadyToRun (no measurable change), and a larger `Gen0MaxBudget` (no gain over the non-concurrent collector).
- `System.GC.HeapHardLimitPercent` (`Ctrl/runtimeconfig.template.json`) keeps the managed heap of `ctrl` within a quarter of physical memory. Without it .NET sets no limit outside a container, so one runaway script could exhaust the machine. `Ctrl.Tests/runtimeconfig.template.json` caps the test process at 6 GB for the same reason.
- `ctrl fmt` builds no registry of built-ins, which saves 10 ms of its 70.
