#include <stdlib.h>

#include <libinput.h>
#include <wlr/backend/libinput.h>
#include <wlr/types/wlr_input_device.h>

#include "server.h"

struct pointer_device {
	struct wl_list link;
	struct server *server;
	struct wlr_input_device *device;
	struct wl_listener destroy;
};

static bool is_touchpad(struct libinput_device *handle) {
	return libinput_device_config_tap_get_finger_count(handle) > 0;
}

static void configure(struct server *s, struct libinput_device *handle) {
	if (is_touchpad(handle)) {
		libinput_device_config_tap_set_enabled(handle, s->cfg.tap_to_click ? LIBINPUT_CONFIG_TAP_ENABLED : LIBINPUT_CONFIG_TAP_DISABLED);
		if (libinput_device_config_scroll_has_natural_scroll(handle)) {
			libinput_device_config_scroll_set_natural_scroll_enabled(handle, s->cfg.natural_scroll);
		}
	}
	if (libinput_device_config_accel_is_available(handle)) {
		libinput_device_config_accel_set_speed(handle, s->cfg.pointer_speed);
	}
	if (libinput_device_config_left_handed_is_available(handle)) {
		libinput_device_config_left_handed_set(handle, s->cfg.left_handed);
	}
}

static void pointer_destroyed(struct wl_listener *listener, void *data) {
	struct pointer_device *p = wl_container_of(listener, p, destroy);
	wl_list_remove(&p->destroy.link);
	wl_list_remove(&p->link);
	free(p);
}

void pointer_attach(struct server *s, struct wlr_input_device *device) {
	if (!wlr_input_device_is_libinput(device)) {
		return;
	}
	struct pointer_device *p = calloc(1, sizeof(*p));
	if (!p) {
		return;
	}
	p->server = s;
	p->device = device;
	p->destroy.notify = pointer_destroyed;
	wl_signal_add(&device->events.destroy, &p->destroy);
	wl_list_insert(&s->pointers, &p->link);
	configure(s, wlr_libinput_get_device_handle(device));
}

int pointer_apply(struct server *s) {
	int count = 0;
	struct pointer_device *p;
	wl_list_for_each(p, &s->pointers, link) {
		configure(s, wlr_libinput_get_device_handle(p->device));
		count++;
	}
	return count;
}
