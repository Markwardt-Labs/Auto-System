// Runs the benchmark of everyday requests (/usr/share/auto-system/bench/tasks.json) with a real model on a throwaway
// copy of the built image (Scripts/Image.cs) in a headless VirtualBox VM, which is deleted afterwards together with
// the copy. The API key is taken from the environment variable AUTOSYS_BENCH_KEY and is only ever written to that
// copy. The results are saved under .build/benchmark/.
//   AUTOSYS_BENCH_KEY=... dotnet run Scripts/Benchmark.cs -- --provider claude [--model <id>] [--only <name>]
//   dotnet run Scripts/Benchmark.cs -- --dry-run      no model: checks that no task passes before anything was done
// Needs passwordless sudo and VirtualBox. Options: --budget MINUTES (default 90).
// File-based app (dotnet run) - run from the repo root.

using System.Diagnostics;
using System.Globalization;
using System.Text;

string repo = Directory.GetCurrentDirectory();
string image = Path.Combine(repo, ".build", "image", "auto-system.raw");
string work = Path.Combine(repo, ".build", "benchmark");
bool dry = args.Contains("--dry-run");
string provider = Option("--provider") ?? "claude";
string? key = Environment.GetEnvironmentVariable("AUTOSYS_BENCH_KEY");
if (!File.Exists(image))
{
    return Stop("There is no image. Run `dotnet run Scripts/Image.cs` first.");
}

if (!dry && provider != "local" && string.IsNullOrEmpty(key))
{
    return Stop("Set AUTOSYS_BENCH_KEY to the API key the benchmark may spend.");
}

Directory.CreateDirectory(work);
string name = "AutoSystem-Bench-" + Guid.NewGuid().ToString("N")[..8];
string raw = Path.Combine(work, name + ".raw");
string vdi = Path.Combine(work, name + ".vdi");
string serial = Path.Combine(work, name + ".log");
string mount = Path.Combine(work, "mnt");
Directory.CreateDirectory(mount);
try
{
    Run("cp", "--sparse=always", image, raw);
    Prepare();
    Run("VBoxManage", "convertfromraw", raw, vdi, "--format", "VDI");
    Run("sudo", "-n", "rm", "-f", raw);
    return Boot();
}
finally
{
    // Both copies may hold the key.
    File.Delete(raw);
    Quiet("VBoxManage", "closemedium", "disk", vdi, "--delete");
    File.Delete(vdi);
}

void Prepare()
{
    string loop = Capture("sudo", "-n", "losetup", "--find", "--show", "--partscan", raw).Trim();
    try
    {
        for (int i = 0; i < 50 && !File.Exists(loop + "p2"); i++)
        {
            Thread.Sleep(200);
        }

        Run("sudo", "-n", "mount", "-o", "subvol=@", loop + "p2", mount);
        try
        {
            string arguments = "";
            if (Option("--only") is string only)
            {
                arguments += $" --only '{only}'";
            }

            string model = Option("--model") is string chosen ? $" --model '{chosen}'" : "";
            string setup = dry ? "" : $"""
                runuser -u agent -- env BENCH_KEY="$BENCH_KEY" AUTOSYS_DATA=/var/lib/auto-system auto-agent agent-add '{provider}'{model}{(provider == "local" ? "" : " --api-key-env BENCH_KEY")}
                """;
            Write("usr/local/sbin/auto-system-bench", $$"""
                #!/bin/bash
                exec > >(tee /dev/ttyS0) 2>&1
                set -x
                for script in /usr/share/auto-system/setup/0[12456]*.sh; do
                    bash "$script" >/dev/null || echo "setup failed: $script"
                done
                echo '{"complete":true}' > /var/lib/auto-system/setup-state.json
                chown agent: /var/lib/auto-system/setup-state.json
                touch /var/lib/auto-system/tour-seen
                # The shell reads these when it starts; until then it shows the first run and locks the window shortcuts.
                systemctl restart auto-system
                sleep 15
                # The trace would write the key to the serial log, which is kept.
                set +x
                . /root/bench.env; rm -f /root/bench.env
                {{setup}}
                unset BENCH_KEY
                runuser -u agent -- env AUTOSYS_DATA=/var/lib/auto-system auto-agent bench /usr/share/auto-system/bench/tasks.json{{arguments}}{{(dry ? " --dry-run" : "")}} --out /tmp/bench.json
                echo BENCH-BEGIN
                base64 /tmp/bench.json
                echo BENCH-END
                sync
                systemctl poweroff
                """, "755");
            Write("root/bench.env", $"BENCH_KEY='{(key ?? "").Replace("'", "'\\''", StringComparison.Ordinal)}'\n", "600");
            Write("etc/systemd/system/auto-system-bench.service", """
                [Unit]
                Description=Auto System benchmark
                After=auto-system.service auto-agent.service network-online.target
                Wants=network-online.target

                [Service]
                Type=oneshot
                ExecStart=/usr/local/sbin/auto-system-bench
                TimeoutStartSec=infinity

                [Install]
                WantedBy=multi-user.target
                """, "644");
            Run("sudo", "-n", "systemctl", $"--root={mount}", "enable", "auto-system-bench.service");
        }
        finally
        {
            Run("sudo", "-n", "umount", mount);
        }
    }
    finally
    {
        Run("sudo", "-n", "losetup", "-d", loop);
    }
}

void Write(string path, string content, string mode)
{
    string staged = Path.Combine(work, "staged");
    // The staged copy may hold the key.
    File.Delete(staged);
    try
    {
        using (StreamWriter writer = new(staged, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite }))
        {
            writer.Write(content.ReplaceLineEndings("\n") + "\n");
        }

        Run("sudo", "-n", "install", "-D", "-m", mode, staged, Path.Combine(mount, path));
    }
    finally
    {
        File.Delete(staged);
    }
}

int Boot()
{
    int minutes = int.Parse(Option("--budget") ?? "90", CultureInfo.InvariantCulture);
    Run("VBoxManage", "createvm", "--name", name, "--ostype", "Debian_64", "--register", "--basefolder", Path.Combine(work, "vbox"));
    try
    {
        Run("VBoxManage", "modifyvm", name, "--memory", "8192", "--cpus", "4", "--firmware", "efi", "--graphicscontroller", "vmsvga", "--vram", "128",
            "--nic1", "nat", "--mouse", "usbtablet", "--usbohci", "on", "--audio-driver", "none", "--uart1", "0x3F8", "4", "--uartmode1", "file", serial);
        Run("VBoxManage", "storagectl", name, "--name", "SATA", "--add", "sata", "--controller", "IntelAhci");
        Run("VBoxManage", "storageattach", name, "--storagectl", "SATA", "--port", "0", "--device", "0", "--type", "hdd", "--medium", vdi);
        Run("VBoxManage", "startvm", name, "--type", "headless");
        DateTime deadline = DateTime.UtcNow.AddMinutes(minutes);
        while (DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10000);
            string log = File.Exists(serial) ? File.ReadAllText(serial) : "";
            int end = log.LastIndexOf("\nBENCH-END", StringComparison.Ordinal);
            if (end < 0)
            {
                continue;
            }

            int begin = log.LastIndexOf("BENCH-BEGIN", end, StringComparison.Ordinal);
            string encoded = string.Concat(log[begin..end].Split('\n').Skip(1).Select(line => line.Trim()).Where(line => line.Length > 0 && line.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '=')));
            string results = Path.Combine(work, $"results-{DateTime.Now:yyyyMMdd-HHmm}{(dry ? "-dry" : "")}.json");
            File.WriteAllText(results, Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
            foreach (string line in log.Split('\n').Where(line => line.StartsWith("pass ", StringComparison.Ordinal) || line.StartsWith("fail ", StringComparison.Ordinal) || line.StartsWith("asked ", StringComparison.Ordinal) || line.StartsWith("error ", StringComparison.Ordinal) || line.StartsWith("timeout ", StringComparison.Ordinal) || line.StartsWith("vacuous ", StringComparison.Ordinal) || line.Contains(" passed", StringComparison.Ordinal) || line.StartsWith("setup failed", StringComparison.Ordinal)))
            {
                Console.WriteLine(line.TrimEnd());
            }

            Console.WriteLine($"Results: {results}");
            return 0;
        }

        return Stop($"The benchmark did not finish within {minutes} minutes; see {serial}.");
    }
    finally
    {
        Quiet("VBoxManage", "controlvm", name, "poweroff");
        Thread.Sleep(3000);
        Quiet("VBoxManage", "storageattach", name, "--storagectl", "SATA", "--port", "0", "--device", "0", "--medium", "none");
        Quiet("VBoxManage", "unregistervm", name, "--delete");
    }
}

string? Option(string option)
{
    int index = Array.IndexOf(args, option);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

int Stop(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

void Run(string file, params string[] arguments)
    => Start(file, arguments, false);

void Quiet(string file, params string[] arguments)
{
    ProcessStartInfo info = new(file) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (string argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(info)!;
    process.StandardOutput.ReadToEnd();
    process.StandardError.ReadToEnd();
    process.WaitForExit();
}

string Capture(string file, params string[] arguments)
    => Start(file, arguments, true);

string Start(string file, string[] arguments, bool capture)
{
    ProcessStartInfo info = new(file) { RedirectStandardOutput = capture };
    foreach (string argument in arguments)
    {
        info.ArgumentList.Add(argument);
    }

    using Process process = Process.Start(info)!;
    string output = capture ? process.StandardOutput.ReadToEnd() : "";
    process.WaitForExit();
    return process.ExitCode == 0 ? output : throw new InvalidOperationException($"{file} {string.Join(' ', arguments.Take(3))} failed with exit code {process.ExitCode}.");
}
