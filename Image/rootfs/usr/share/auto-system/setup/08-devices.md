# Other devices

Estimate: 90

Goal: every other device of this computer works. Look first (`lsusb`, `dmidecode -t system`, `ip link`, `rfkill list`, `lspci -nnk`, the kernel log), then install only what is needed. Call report_progress after each part.

- Firmware for Wi-Fi, Bluetooth and sound: `firmware-linux`, `firmware-iwlwifi`, `firmware-realtek`, `firmware-atheros`, `firmware-misc-nonfree`, `firmware-sof-signed`, only those the devices require. Skip everything on a virtual machine.
- Laptops: power profiles (`power-profiles-daemon` or `tlp`), brightness and lid handling in logind. Skip on desktops.
- Touchpad and keyboard: write the matching `xkb_layout` and any libinput preferences into /etc/auto-system/compositor.conf. Use `ask_user` once if you cannot tell the keyboard layout.
- Set sensible output modes and the primary monitor in /etc/auto-system/compositor.conf (`autoctl outputs` lists the monitors).

Report in one or two sentences what you found and installed. Set rebootRequired to true if firmware or a kernel module that needs a restart was added.
