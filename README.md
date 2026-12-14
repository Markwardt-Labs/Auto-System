# Auto System

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Coverage](.github/badges/badge_linecoverage.svg)

Auto System is a Linux distribution that boots straight into one graphical shell and is run by an AI agent. There is no desktop, no launcher and no panel: a custom compositor (C, on wlroots) shows the focused application, an overview of every window on every monitor (the Super key), or the control screen, a Control Script application (the `.ctrl` scripts under `System/`, run by the `ctrl` runtime) with an Agent tab (chat with the agent that administers the machine), a Terminal tab (a root terminal) and a Configuration tab (the agents of the machine and what each one runs on). Requests can be typed or spoken, pointed at what is on the screen, left standing for later, watched and stopped, also from a phone. The system is saved before large work so that it can be undone, and can be installed to another disk and updated. When the shell is broken, Super+Escape or Ctrl+Alt+F3 opens a rescue program that gets an agent to repair it. On first boot the shell lets the user pick a provider for the first agent (Claude, Codex, or models that run on the computer itself), installs it, signs in with the user's subscription or API key (a local model needs no account), and names the agent and picks its model, which the provider offers, and the agent then sets the computer up from a list of instructions: graphics drivers for the hardware it finds, Steam, a browser and more.

The base image is Debian 13 `main` only and contains nothing proprietary, so it can be redistributed; the agent installs proprietary software on the user's own machine at runtime. See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) for what is built on. Built on .NET 10, [SDL3](https://libsdl.org/) and [SkiaSharp](https://github.com/mono/SkiaSharp) through the Control Script runtime, [wlroots](https://gitlab.freedesktop.org/wlroots/wlroots) and the [Live AI](https://github.com/Markwardt-Labs/Live-Ai) library, which drives the agent.

## Requirements

Building needs a Linux machine with the .NET 10 SDK, passwordless `sudo`, `mmdebstrap`, `rsync`, `sgdisk` and, to boot-test the image, VirtualBox. The compositor and the image are built from a Debian trixie build root that `Scripts/Compositor.cs` creates. The Live AI library is the published `Markwardt.LiveAi` package from nuget.org.

## Building and testing

```sh
dotnet run Scripts/Compositor.cs                     # creates the build root and builds the compositor
dotnet test Tests/Tests.csproj                       # core, rescue app, agent service and compositor tests
dotnet test Ctrl.Tests/Ctrl.Tests.csproj             # the Control Script language, runtime and system scripts
dotnet run Scripts/Check.cs                          # fast loop: format, build, tests not tagged Slow or Display
dotnet run Scripts/Image.cs -- --test                # builds the disk image and boots it in VirtualBox
```

## Documentation

| File | Covers |
| --- | --- |
| [Docs/Api.md](Docs/Api.md) | The compositor's control protocol and the core library's shape |
| [Docs/Usage.md](Docs/Usage.md) | Using the system, the `auto-*` commands and the first-run flow |
| [Docs/Guide.md](Docs/Guide.md), [Docs/Language.md](Docs/Language.md), [Docs/Library.md](Docs/Library.md) | The Control Script language and library the whole shell is written in |
| [Docs/Architecture.md](Docs/Architecture.md) | High-level design decisions |
| [Docs/CtrlApi.md](Docs/CtrlApi.md), [Docs/CtrlArchitecture.md](Docs/CtrlArchitecture.md), [Docs/CtrlUsage.md](Docs/CtrlUsage.md) | The `ctrl` command line and protocol, the design of its runtime, and examples of the language |
| [Docs/Project.md](Docs/Project.md) | Repository tooling: scripts, tests, the image build |
| [Docs/Components/](Docs/Components) | One file per complex component |
