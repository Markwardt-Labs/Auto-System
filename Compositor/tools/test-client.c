/* Minimal xdg-shell test client used by the compositor tests. */
#define _GNU_SOURCE
#include <getopt.h>
#include <poll.h>
#include <stdbool.h>
#include <signal.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/mman.h>
#include <time.h>
#include <unistd.h>
#include <wayland-client.h>

#include "xdg-decoration-client-protocol.h"
#include "xdg-shell-client-protocol.h"

struct client {
	struct wl_display *display;
	struct wl_compositor *compositor;
	struct wl_shm *shm;
	struct xdg_wm_base *wm_base;
	struct zxdg_decoration_manager_v1 *deco_manager;
	struct wl_surface *surface;
	struct xdg_surface *xdg_surface;
	struct xdg_toplevel *toplevel;
	struct zxdg_toplevel_decoration_v1 *deco;
	struct wl_seat *seat;
	struct wl_keyboard *keyboard;
	struct wl_pointer *pointer;
	int width, height;
	int pending_w, pending_h;
	bool configured, closed, fullscreen, mapped;
	uint32_t color;
	uint32_t frames;
	int exit_after;
	struct wl_data_device_manager *data_manager;
	const char *copy;
};

static void buffer_release(void *data, struct wl_buffer *buffer) {
	wl_buffer_destroy(buffer);
}

static const struct wl_buffer_listener buffer_listener = { .release = buffer_release };

static void draw(struct client *c) {
	int w = c->width, h = c->height;
	int stride = w * 4;
	size_t size = (size_t)stride * h;
	int fd = memfd_create("autosys-test", 0);
	if (fd < 0 || ftruncate(fd, (off_t)size) != 0) {
		return;
	}
	uint32_t *data = mmap(NULL, size, PROT_READ | PROT_WRITE, MAP_SHARED, fd, 0);
	if (data == MAP_FAILED) {
		close(fd);
		return;
	}
	for (int y = 0; y < h; y++) {
		for (int x = 0; x < w; x++) {
			bool border = x < 3 || y < 3 || x >= w - 3 || y >= h - 3;
			uint32_t px = border ? 0xffffffff : (0xff000000 | c->color);
			data[y * w + x] = px;
		}
	}
	munmap(data, size);
	struct wl_shm_pool *pool = wl_shm_create_pool(c->shm, fd, (int32_t)size);
	struct wl_buffer *buffer = wl_shm_pool_create_buffer(pool, 0, w, h, stride, WL_SHM_FORMAT_ARGB8888);
	wl_shm_pool_destroy(pool);
	close(fd);
	wl_buffer_add_listener(buffer, &buffer_listener, NULL);
	wl_surface_attach(c->surface, buffer, 0, 0);
	wl_surface_damage_buffer(c->surface, 0, 0, w, h);
	wl_surface_commit(c->surface);
	c->frames++;
	if (!c->mapped) {
		c->mapped = true;
		printf("MAPPED %dx%d\n", w, h);
		fflush(stdout);
	}
}

static void wm_base_ping(void *data, struct xdg_wm_base *wm_base, uint32_t serial) {
	xdg_wm_base_pong(wm_base, serial);
}

static const struct xdg_wm_base_listener wm_base_listener = { .ping = wm_base_ping };

static void xdg_surface_configure(void *data, struct xdg_surface *surface, uint32_t serial) {
	struct client *c = data;
	xdg_surface_ack_configure(surface, serial);
	if (c->pending_w > 0 && c->pending_h > 0) {
		c->width = c->pending_w;
		c->height = c->pending_h;
	}
	c->configured = true;
	draw(c);
}

static const struct xdg_surface_listener xdg_surface_listener = { .configure = xdg_surface_configure };

static void toplevel_configure(void *data, struct xdg_toplevel *toplevel, int32_t w, int32_t h, struct wl_array *states) {
	struct client *c = data;
	c->pending_w = w;
	c->pending_h = h;
	printf("CONFIGURE %d %d", w, h);
	uint32_t *state;
	wl_array_for_each(state, states) {
		if (*state == XDG_TOPLEVEL_STATE_MAXIMIZED) {
			printf(" maximized");
		} else if (*state == XDG_TOPLEVEL_STATE_FULLSCREEN) {
			printf(" fullscreen");
		} else if (*state == XDG_TOPLEVEL_STATE_ACTIVATED) {
			printf(" activated");
		}
	}
	printf("\n");
	fflush(stdout);
}

static void toplevel_close(void *data, struct xdg_toplevel *toplevel) {
	struct client *c = data;
	c->closed = true;
	printf("CLOSE\n");
	fflush(stdout);
}

static void toplevel_bounds(void *data, struct xdg_toplevel *t, int32_t w, int32_t h) {}
static void toplevel_caps(void *data, struct xdg_toplevel *t, struct wl_array *caps) {}

static const struct xdg_toplevel_listener toplevel_listener = {
	.configure = toplevel_configure,
	.close = toplevel_close,
	.configure_bounds = toplevel_bounds,
	.wm_capabilities = toplevel_caps,
};

static void deco_configure(void *data, struct zxdg_toplevel_decoration_v1 *d, uint32_t mode) {
	printf("DECORATION %s\n", mode == ZXDG_TOPLEVEL_DECORATION_V1_MODE_SERVER_SIDE ? "server" : "client");
	fflush(stdout);
}

static const struct zxdg_toplevel_decoration_v1_listener deco_listener = { .configure = deco_configure };

static void keyboard_keymap(void *data, struct wl_keyboard *k, uint32_t format, int32_t fd, uint32_t size) {
	close(fd);
}

static void source_target(void *data, struct wl_data_source *source, const char *type) {}

static void source_send(void *data, struct wl_data_source *source, const char *type, int32_t fd) {
	struct client *c = data;
	if (write(fd, c->copy, strlen(c->copy)) < 0) {
		perror("write");
	}
	close(fd);
}

static void source_cancelled(void *data, struct wl_data_source *source) {
	wl_data_source_destroy(source);
}

static const struct wl_data_source_listener source_listener = {
	.target = source_target,
	.send = source_send,
	.cancelled = source_cancelled,
};

static void keyboard_enter(void *data, struct wl_keyboard *k, uint32_t serial, struct wl_surface *surface, struct wl_array *keys) {
	struct client *c = data;
	if (c->copy && c->data_manager && c->seat) {
		struct wl_data_source *source = wl_data_device_manager_create_data_source(c->data_manager);
		wl_data_source_add_listener(source, &source_listener, c);
		wl_data_source_offer(source, "text/plain;charset=utf-8");
		struct wl_data_device *device = wl_data_device_manager_get_data_device(c->data_manager, c->seat);
		wl_data_device_set_selection(device, source, serial);
		printf("COPIED\n");
	}
	printf("KEYBOARD_ENTER\n");
	fflush(stdout);
}

static void keyboard_leave(void *data, struct wl_keyboard *k, uint32_t serial, struct wl_surface *surface) {
	printf("KEYBOARD_LEAVE\n");
	fflush(stdout);
}

static void keyboard_key(void *data, struct wl_keyboard *k, uint32_t serial, uint32_t time, uint32_t key, uint32_t state) {
	printf("KEY %u %s\n", key, state == WL_KEYBOARD_KEY_STATE_PRESSED ? "pressed" : "released");
	fflush(stdout);
}

static void keyboard_modifiers(void *data, struct wl_keyboard *k, uint32_t serial, uint32_t depressed, uint32_t latched, uint32_t locked, uint32_t group) {}
static void keyboard_repeat(void *data, struct wl_keyboard *k, int32_t rate, int32_t delay) {}

static const struct wl_keyboard_listener keyboard_listener = {
	.keymap = keyboard_keymap,
	.enter = keyboard_enter,
	.leave = keyboard_leave,
	.key = keyboard_key,
	.modifiers = keyboard_modifiers,
	.repeat_info = keyboard_repeat,
};

static void pointer_enter(void *data, struct wl_pointer *p, uint32_t serial, struct wl_surface *surface, wl_fixed_t x, wl_fixed_t y) {
	printf("POINTER_ENTER\n");
	fflush(stdout);
}

static void pointer_leave(void *data, struct wl_pointer *p, uint32_t serial, struct wl_surface *surface) {
	printf("POINTER_LEAVE\n");
	fflush(stdout);
}

static void pointer_motion(void *data, struct wl_pointer *p, uint32_t time, wl_fixed_t x, wl_fixed_t y) {}
static void pointer_button(void *data, struct wl_pointer *p, uint32_t serial, uint32_t time, uint32_t button, uint32_t state) {}

static const char *axis_name(uint32_t axis) {
	return axis == WL_POINTER_AXIS_VERTICAL_SCROLL ? "vertical" : "horizontal";
}

static void pointer_axis(void *data, struct wl_pointer *p, uint32_t time, uint32_t axis, wl_fixed_t value) {
	printf("AXIS %s %.2f\n", axis_name(axis), wl_fixed_to_double(value));
	fflush(stdout);
}

static void pointer_frame(void *data, struct wl_pointer *p) {}
static void pointer_axis_source(void *data, struct wl_pointer *p, uint32_t source) {}
static void pointer_axis_stop(void *data, struct wl_pointer *p, uint32_t time, uint32_t axis) {}
static void pointer_axis_discrete(void *data, struct wl_pointer *p, uint32_t axis, int32_t discrete) {}

static void pointer_axis_value120(void *data, struct wl_pointer *p, uint32_t axis, int32_t value120) {
	printf("AXIS120 %s %d\n", axis_name(axis), value120);
	fflush(stdout);
}

static void pointer_axis_relative_direction(void *data, struct wl_pointer *p, uint32_t axis, uint32_t direction) {}

static const struct wl_pointer_listener pointer_listener = {
	.enter = pointer_enter,
	.leave = pointer_leave,
	.motion = pointer_motion,
	.button = pointer_button,
	.axis = pointer_axis,
	.frame = pointer_frame,
	.axis_source = pointer_axis_source,
	.axis_stop = pointer_axis_stop,
	.axis_discrete = pointer_axis_discrete,
	.axis_value120 = pointer_axis_value120,
	.axis_relative_direction = pointer_axis_relative_direction,
};

static void seat_capabilities(void *data, struct wl_seat *seat, uint32_t caps) {
	struct client *c = data;
	if ((caps & WL_SEAT_CAPABILITY_KEYBOARD) && !c->keyboard) {
		c->keyboard = wl_seat_get_keyboard(seat);
		wl_keyboard_add_listener(c->keyboard, &keyboard_listener, c);
	}
	if ((caps & WL_SEAT_CAPABILITY_POINTER) && !c->pointer) {
		c->pointer = wl_seat_get_pointer(seat);
		wl_pointer_add_listener(c->pointer, &pointer_listener, c);
	}
}

static void seat_name(void *data, struct wl_seat *seat, const char *name) {}

static const struct wl_seat_listener seat_listener = { .capabilities = seat_capabilities, .name = seat_name };

static void registry_global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version) {
	struct client *c = data;
	if (!strcmp(interface, wl_compositor_interface.name)) {
		c->compositor = wl_registry_bind(registry, name, &wl_compositor_interface, 4);
	} else if (!strcmp(interface, wl_shm_interface.name)) {
		c->shm = wl_registry_bind(registry, name, &wl_shm_interface, 1);
	} else if (!strcmp(interface, xdg_wm_base_interface.name)) {
		c->wm_base = wl_registry_bind(registry, name, &xdg_wm_base_interface, 2);
		xdg_wm_base_add_listener(c->wm_base, &wm_base_listener, c);
	} else if (!strcmp(interface, wl_seat_interface.name)) {
		c->seat = wl_registry_bind(registry, name, &wl_seat_interface, version < 8 ? version : 8);
		wl_seat_add_listener(c->seat, &seat_listener, c);
	} else if (!strcmp(interface, wl_data_device_manager_interface.name)) {
		c->data_manager = wl_registry_bind(registry, name, &wl_data_device_manager_interface, 1);
	} else if (!strcmp(interface, zxdg_decoration_manager_v1_interface.name)) {
		c->deco_manager = wl_registry_bind(registry, name, &zxdg_decoration_manager_v1_interface, 1);
	}
}

static void registry_remove(void *data, struct wl_registry *registry, uint32_t name) {}

static const struct wl_registry_listener registry_listener = {
	.global = registry_global,
	.global_remove = registry_remove,
};

int main(int argc, char **argv) {
	struct client c = { .width = 400, .height = 300, .color = 0x3366cc };
	const char *app_id = "autosys.test";
	const char *title = "Test";
	const char *deco_mode = "none";
	static const struct option options[] = {
		{"app-id", required_argument, NULL, 'a'},
		{"title", required_argument, NULL, 't'},
		{"width", required_argument, NULL, 'w'},
		{"height", required_argument, NULL, 'h'},
		{"color", required_argument, NULL, 'c'},
		{"decoration", required_argument, NULL, 'd'},
		{"fullscreen", no_argument, NULL, 'f'},
		{"exit-after", required_argument, NULL, 'x'},
		{"copy", required_argument, NULL, 'y'},
		{0},
	};
	int opt;
	while ((opt = getopt_long(argc, argv, "a:t:w:h:c:d:fx:y:", options, NULL)) != -1) {
		switch (opt) {
		case 'a': app_id = optarg; break;
		case 't': title = optarg; break;
		case 'w': c.width = atoi(optarg); break;
		case 'h': c.height = atoi(optarg); break;
		case 'c': c.color = (uint32_t)strtoul(optarg, NULL, 16); break;
		case 'd': deco_mode = optarg; break;
		case 'f': c.fullscreen = true; break;
		case 'x': c.exit_after = atoi(optarg); break;
		case 'y': c.copy = optarg; break;
		default: return 2;
		}
	}
	c.display = wl_display_connect(NULL);
	if (!c.display) {
		fprintf(stderr, "cannot connect to wayland\n");
		return 1;
	}
	struct wl_registry *registry = wl_display_get_registry(c.display);
	wl_registry_add_listener(registry, &registry_listener, &c);
	wl_display_roundtrip(c.display);
	if (!c.compositor || !c.shm || !c.wm_base) {
		fprintf(stderr, "missing globals\n");
		return 1;
	}
	c.surface = wl_compositor_create_surface(c.compositor);
	c.xdg_surface = xdg_wm_base_get_xdg_surface(c.wm_base, c.surface);
	xdg_surface_add_listener(c.xdg_surface, &xdg_surface_listener, &c);
	c.toplevel = xdg_surface_get_toplevel(c.xdg_surface);
	xdg_toplevel_add_listener(c.toplevel, &toplevel_listener, &c);
	xdg_toplevel_set_title(c.toplevel, title);
	xdg_toplevel_set_app_id(c.toplevel, app_id);
	if (c.fullscreen) {
		xdg_toplevel_set_fullscreen(c.toplevel, NULL);
	}
	if (c.deco_manager && strcmp(deco_mode, "none") != 0) {
		c.deco = zxdg_decoration_manager_v1_get_toplevel_decoration(c.deco_manager, c.toplevel);
		zxdg_toplevel_decoration_v1_add_listener(c.deco, &deco_listener, &c);
		zxdg_toplevel_decoration_v1_set_mode(c.deco, !strcmp(deco_mode, "server")
			? ZXDG_TOPLEVEL_DECORATION_V1_MODE_SERVER_SIDE : ZXDG_TOPLEVEL_DECORATION_V1_MODE_CLIENT_SIDE);
	}
	wl_surface_commit(c.surface);

	time_t start = time(NULL);
	while (!c.closed) {
		wl_display_flush(c.display);
		struct pollfd pfd = { .fd = wl_display_get_fd(c.display), .events = POLLIN };
		if (poll(&pfd, 1, 200) > 0) {
			if (wl_display_dispatch(c.display) < 0) {
				break;
			}
		} else {
			wl_display_dispatch_pending(c.display);
		}
		if (c.exit_after > 0 && time(NULL) - start >= c.exit_after) {
			break;
		}
	}
	return 0;
}
