project('auto-system-compositor', 'c',
  version: '0.1.0',
  license: 'MIT',
  meson_version: '>=1.0.0',
  default_options: ['c_std=gnu11', 'warning_level=2', 'werror=false'])

add_project_arguments(
  '-DWLR_USE_UNSTABLE',
  '-Wno-unused-parameter',
  '-Wno-missing-field-initializers',
  language: 'c')

wlroots = dependency('wlroots-0.18')
wayland_server = dependency('wayland-server')
wayland_client = dependency('wayland-client')
xkbcommon = dependency('xkbcommon')
pixman = dependency('pixman-1')
cairo = dependency('cairo')
pangocairo = dependency('pangocairo')
json_c = dependency('json-c')
libdrm = dependency('libdrm')
libinput = dependency('libinput')
libm = meson.get_compiler('c').find_library('m')
xcb = dependency('xcb')
libsystemd = dependency('libsystemd')
wayland_protos = dependency('wayland-protocols')

wayland_scanner = find_program('wayland-scanner')
protocols_dir = wayland_protos.get_variable('pkgdatadir')

server_protocols = [
  'stable/xdg-shell/xdg-shell.xml',
  'stable/viewporter/viewporter.xml',
  'stable/presentation-time/presentation-time.xml',
  'stable/tablet/tablet-v2.xml',
  'unstable/xdg-decoration/xdg-decoration-unstable-v1.xml',
  'unstable/pointer-constraints/pointer-constraints-unstable-v1.xml',
  'unstable/relative-pointer/relative-pointer-unstable-v1.xml',
  'unstable/idle-inhibit/idle-inhibit-unstable-v1.xml',
  'unstable/text-input/text-input-unstable-v3.xml',
  'unstable/xdg-output/xdg-output-unstable-v1.xml',
  'unstable/primary-selection/primary-selection-unstable-v1.xml',
  'staging/fractional-scale/fractional-scale-v1.xml',
  'staging/cursor-shape/cursor-shape-v1.xml',
  'staging/xdg-activation/xdg-activation-v1.xml',
  'staging/single-pixel-buffer/single-pixel-buffer-v1.xml',
  'staging/tearing-control/tearing-control-v1.xml',
]

generated = []
foreach xml : server_protocols
  name = xml.split('/')[-1].replace('.xml', '')
  generated += custom_target(name + '-server-protocol.h',
    input: protocols_dir / xml,
    output: name + '-protocol.h',
    command: [wayland_scanner, 'server-header', '@INPUT@', '@OUTPUT@'])
endforeach

xdg_shell_xml = protocols_dir / 'stable/xdg-shell/xdg-shell.xml'
xdg_client_header = custom_target('xdg-shell-client-protocol.h',
  input: xdg_shell_xml,
  output: 'xdg-shell-client-protocol.h',
  command: [wayland_scanner, 'client-header', '@INPUT@', '@OUTPUT@'])
xdg_client_code = custom_target('xdg-shell-client-protocol.c',
  input: xdg_shell_xml,
  output: 'xdg-shell-client-protocol.c',
  command: [wayland_scanner, 'private-code', '@INPUT@', '@OUTPUT@'])
deco_xml = protocols_dir / 'unstable/xdg-decoration/xdg-decoration-unstable-v1.xml'
deco_client_header = custom_target('xdg-decoration-client-protocol.h',
  input: deco_xml,
  output: 'xdg-decoration-client-protocol.h',
  command: [wayland_scanner, 'client-header', '@INPUT@', '@OUTPUT@'])
deco_client_code = custom_target('xdg-decoration-client-protocol.c',
  input: deco_xml,
  output: 'xdg-decoration-client-protocol.c',
  command: [wayland_scanner, 'private-code', '@INPUT@', '@OUTPUT@'])

compositor_sources = files(
  'src/main.c',
  'src/config.c',
  'src/output.c',
  'src/view.c',
  'src/decor.c',
  'src/input.c',
  'src/typing.c',
  'src/hotkey.c',
  'src/mode.c',
  'src/ipc.c',
  'src/thumb.c',
  'src/xwl.c',
  'src/wallpaper.c',
  'src/splash.c',
  'src/popup.c',
  'src/lock.c',
  'src/rescue.c',
  'src/assist.c',
  'src/idle.c',
  'src/notifications.c',
  'src/quiet.c',
  'src/clipboard.c',
  'src/night.c',
  'src/pointer.c',
)

executable('auto-system-compositor',
  compositor_sources, generated,
  dependencies: [wlroots, wayland_server, xkbcommon, pixman, cairo, pangocairo, json_c, libdrm, libinput, libm, xcb],
  install: true)

executable('auto-system-notifyd',
  files('notifyd/main.c'),
  dependencies: [libsystemd],
  install: true)

executable('autosys-test-x11',
  files('tools/test-x11.c'),
  dependencies: [xcb],
  install: false)

executable('autosys-test-client',
  files('tools/test-client.c'), xdg_client_header, xdg_client_code, deco_client_header, deco_client_code,
  dependencies: [wayland_client],
  install: false)

install_data('auto-system-compositor.conf.example', install_dir: get_option('sysconfdir') / 'auto-system')
