# Saved states, undo, installing and updating

The agent changes the system freely, so what lets a change be taken back is below it: btrfs snapshots, made by shell scripts in the image that depend on neither `ctrl` nor the shell.

## Layout

The disk has the subvolumes `@` (the system), `@home`, `@data` (`/var/lib/auto-system`), `@log` and `@snapshots`. Only `@` is saved and rolled back, so going back keeps the user's files, the conversations, the standing requests and the logs. The shell's scripts are part of the system and go back with it; their history lies in `@data`.

## Snapshots

`/usr/libexec/auto-system/snapshot` (`take`, `list`, `changes`, `restore`) keeps the newest 20. `restore` renames the running `@` aside and puts a writable copy of the snapshot in its place, which the next start mounts; the replaced one is deleted once the computer runs the restored one. On another file system the script fails and `ISnapshots` takes and lists nothing, so nothing else depends on it.

A system that no longer starts cannot run that script, so every `take` writes a GRUB entry to the boot partition that loads the newest snapshot's kernel with `auto-system.restore=<id>`, and an initramfs script does the same swap before the root is mounted. The user reaches the same from `/undo` in Rescue and from the Configuration page.

## Installing

The image is a system that can copy itself: `auto-system-install /dev/<disk> --erase` partitions the disk, makes the subvolumes, copies the running system with the user's files, and makes it bootable with an identity of its own. It refuses the disk it runs from. `auto-system-grow.service` grows the partition and file system at start to fill the disk, for an image written to a larger one.

## The user's files

`/usr/libexec/auto-system/home-snapshot` (`take`, `list`, `ls`, `restore`) keeps read-only snapshots of `@home` in `@home-snapshots`, apart from the system's, because going back to an earlier system must not take the user's files with it and a lost file must not need the whole system to go back. `auto-system-home-snapshot.timer` takes one a day (also after a start that missed one) and the newest 14 are kept; `snapshot take` for an agent's session also takes one, and the agent takes one before it deletes or rewrites many files. Those labelled otherwise are counted apart (newest 20). A restore copies one file or folder out of a saved state, by default next to the current version, so that nothing is lost by restoring; it refuses paths that leave `/home`. Saved states keep deleted files on disk, so nothing is saved when under 2 GB are free.

`/usr/libexec/auto-system/backup` (`run`, `last`, `restore`) is the copy that survives a lost disk: `run <folder on a drive>` mirrors `/home` into `Auto-System-Backup/home` there with rsync (without caches and trash; FAT, exFAT and NTFS drives get the files without owners and permissions), moves what the mirror drops into `removed/<date>` for 30 days, refuses a drive that is the disk `/home` is on, and records the time in `backup.last` in the data directory. Nothing starts it by itself: the agent offers it when a drive is plugged in and can arrange it as a standing request.

## Package updates

`auto-system-updates.timer` runs `/usr/libexec/auto-system/update-packages` after each start and every six hours, so fixes arrive without anyone asking. It installs what the configured apt sources offer, without removing packages to make room for one, keeps changed configuration files, purges old kernels and never restarts the computer: the Flatpak programs update in the same run, and a new kernel runs from the next start. It depends on neither `ctrl`, the shell nor the agent, and its output goes to the journal only.

A background install needs to stay undoable and out of the way:

- A snapshot is taken once the updates are downloaded, one for each set of them, however often installing it fails.
- A version that it installed and that is missing again (a restored snapshot, a downgrade) is pinned out for 14 days, or undoing a bad update would only last until the next run. The record lies in `/var/lib/auto-system`, which a restore keeps.
- It does nothing before the first run is complete, on battery or a metered connection, after a restore that has not taken effect, or while the graphics guard is armed, whose rollback would purge what it installed. `graphics-guard begin` waits for a running update.
- apt commands wait for its lock instead of failing (`DPkg::Lock::Timeout`), and a shutdown waits for the install that is running.

## Updating

Everything Auto System adds is one Debian package (`auto-system`, built by `Scripts/Package.cs`), which the image installs and an installed machine is updated with.

**Published releases.** Pushing a tag of the form `x.x.x` (no prefix or suffix) runs `release.yml`, which tests, builds the package and attaches it to the GitHub release with `SHA256SUMS`. The tag is the package's version. A local build is numbered `<newest tag it contains, or 0.0.0>+<build time>`, so it is newer than that release and older than the next, which replaces it. The background updates read `<address>/latest/download/SHA256SUMS`, the address being in `/etc/auto-system/releases`, and fetch the package it names when that is newer than the installed one. A published release reaches every machine, and the checksum only catches a broken download: whoever can publish there runs code as root on them.

**Installed at the next start, never under a running system.** A single-file program that is replaced while it runs fails when it next loads something, and new scripts would meet the old runtime. So `auto-system-update <package or https address>` only checks the package, downloads what it depends on and leaves it in `/var/lib/auto-system/updates/release`; the background updates go through the same command. `auto-system-apply-update.service` installs it before the shell and the agent start, with the splash still up, after taking a snapshot. An install that fails or is cut off is tried once more at a later start and then given up. A release that was installed or given up is not fetched again, so restoring the snapshot from before it stays undone until a newer one. A package chosen by hand is not replaced by a release before it is installed.

The shell's scripts belong to the user and the agent, so an update does not overwrite changed ones. The package keeps the shipped copy that was last merged (an update that was unpacked and never configured does not count), and `merge-scripts` works in a copy of the live tree: it replaces an unchanged script and merges a changed one line by line, then checks the merged ones against the whole new tree and moves the results into place, one file at a time. Where a merge fails or the result does not pass `ctrl check`, it keeps the machine's script, puts the new one under `/var/lib/auto-system/update` and asks the agent to merge the two.
