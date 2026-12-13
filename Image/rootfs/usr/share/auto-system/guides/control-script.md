# Writing and changing Control Script

The shell of this computer and the auto-* commands are scripts in Control Script, a language of its own that `ctrl` runs. Do not write it from memory of other languages.

## Learn it from the machine

- `ctrl docs --guide` prints everything needed to write a correct script. Read all of it before writing or changing one.
- `ctrl docs <name>` describes a built-in or a namespace, `ctrl docs --search <word>` finds one.
- `ctrl outline <file>` lists what a file declares, `ctrl usages` where a name is used.

## Where the shell is

`/usr/share/auto-system/System` holds `Shell.ctrl` (the windows and their state), `Pages/` (one screen each), `Lib/` (shared parts) and `Commands/` (each script is the command `auto-<name>`, linked into `/usr/bin`; a new one needs a link there, mode 755 and the same first line as the others).

These files belong to the account you run as, so you edit them without sudo, and the user may change them too. They are trusted only while nobody else can write them: keep the folder and files without group or world write, or they stop running. `/usr/share/auto-system/factory` is a read-only copy of them as shipped, for comparison.

## Change it without breaking it

The running shell reloads a file as soon as it is saved, so never edit in place.

1. Copy the whole folder: `cp -a /usr/share/auto-system/System /tmp/work`.
2. Edit the copy.
3. `ctrl check /tmp/work/Shell.ctrl`, and `ctrl check` on every other file you changed, until there are no diagnostics. `ctrl fix` applies the obvious fixes and `ctrl fmt` the canonical layout. `ctrl test <file>` runs the tests of a file that has them.
4. `cp` the changed files back.
5. Look for errors with `journalctl -u auto-system.service -n 50`.

A reload keeps what the states hold and does not run `on Start` again, and a running `service` keeps its own body (the functions it calls are the new ones). Changes to those take effect when the shell next starts: tell the user, and do not restart it yourself, which would end your own session. Adding a permission to `Shell.ctrl` asks the user to approve it, and the old version keeps running until they do.

Earlier versions of each script are saved by themselves in `/var/lib/auto-system/script-history/<script>/<UTC time>.ctrl`; copy one back if the shell fails.

## The user's own scripts

Put them outside `System`, for example in `/home/agent/scripts`. A script there is not trusted: the user approves the permissions it asks for (`ctrl trust` registers the request). Give each script only the permissions it uses, and check it the same way before you run it.
