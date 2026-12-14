# Graphics

Estimate: 120

Goal: the graphics card works well and the compositor keeps starting. Do not assume a particular machine: look first, then install what is needed.

Inspect with `lspci -nnk`, `ls /sys/class/drm`, `lsmod` and the kernel log. Call report_progress after the inspection and after each change.

Protect the machine first: before you install or remove a graphics driver, change the kernel command line, modprobe or initramfs settings, run `sudo /usr/libexec/auto-system/graphics-guard begin "<what you change>"`. It snapshots the settings and package list and arms a boot check: if the next start does not bring the display up (or only reaches software rendering), the change is undone automatically and the machine restarts. After the change works (the compositor restarted, a screenshot looks right, `vulkaninfo --summary` shows the GPU) run `sudo /usr/libexec/auto-system/graphics-guard confirm`; if you find the result bad before that, run `sudo /usr/libexec/auto-system/graphics-guard rollback`.
- NVIDIA: install the proprietary driver from Debian (`nvidia-driver`, `firmware-misc-nonfree`), set `nvidia-drm.modeset=1` on the kernel command line (for example in /etc/default/grub, then `update-grub`) and rebuild the initramfs. If the card is too old for the packaged driver, keep the open Nouveau driver with Mesa.
- AMD: Mesa is already installed; add `firmware-amd-graphics`, and `mesa-vulkan-drivers`.
- Intel: add `intel-media-va-driver` and the Mesa Vulkan driver.
- Virtual machines need nothing extra.
- Hybrid graphics: if there are two GPUs, choose the one that drives the displays and list it first in `WLR_DRM_DEVICES` in the environment file /etc/auto-system/compositor.env (create it; the compositor service reads it).
- Verify with `vulkaninfo --summary` and `glxinfo -B` run as the apps user under launch_app. Only when a driver or setting changed, make sure the compositor still starts: restart it with `sudo systemd-run --no-block systemctl restart auto-system.service`, then confirm with `auto-windows` and a screenshot (`auto-screenshot /tmp/check.png`). If the display no longer works, undo the change.

Report in one or two sentences what you found and installed. Set rebootRequired to true if a kernel module or the kernel command line changed.
