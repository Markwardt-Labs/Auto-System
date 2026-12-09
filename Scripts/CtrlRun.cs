#:package Markwardt.ScriptUtilities@0.2.0
#:property TreatWarningsAsErrors=true

// Runs the app locally via `dotnet run`. File-based app (dotnet run) - run from the repo root,
// e.g. `dotnet run Scripts/CtrlRun.cs`.

using Markwardt.ScriptUtilities;

(await Script.Run("dotnet", "run", "--project", "Ctrl/Ctrl.csproj")).Verify();
