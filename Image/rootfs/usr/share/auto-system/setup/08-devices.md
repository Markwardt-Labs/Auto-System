# Other devices

Estimate: 90

Goal: every other device of this computer works. Look first (`lsusb`, `dmidecode -t system`, `ip link`, `rfkill list`, `lspci -nnk`, the kernel log), then install only what is needed. Call report_progress after each part.

- Firmware for Wi-Fi, Bluetooth and sound: `firmware-linux`, `firmware-iwlwifi`, `firmware-realtek`, `firmware-atheros`, `firmware-misc-nonfree`, `firmware-sof-signed`, only those the devices require. Skip everything on a virtual machine.
- Laptops: power profiles (`power-profiles-daemon` or `tlp`), brightness and lid handling in logind. Skip on desktops.
- Touchpad: write any libinput preferences into /etc/auto-system/compositor.conf. The keyboard layout and time zone are asked in the Region step, not here.
- Laptops: `auto-brightness` changes the screen backlight (`brightnessctl` is installed); check that it reports a level.
- Set sensible output modes and the primary monitor in /etc/auto-system/compositor.conf (`auto-monitors` lists the monitors).

Report in one or two sentences what you found and installed. Set rebootRequired to true if firmware or a kernel module that needs a restart was added.
