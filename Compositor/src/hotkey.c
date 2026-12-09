#include <stdlib.h>
#include <strings.h>
#include <linux/input-event-codes.h>

#include <wlr/types/wlr_keyboard.h>

#include "server.h"

#define HOTKEY_LIMIT 32

uint32_t hotkey_modifier_mask(uint32_t wlr_modifiers) {
	return wlr_modifiers & (WLR_MODIFIER_SHIFT | WLR_MODIFIER_CTRL | WLR_MODIFIER_ALT | WLR_MODIFIER_LOGO);
}

static bool is_modifier_key(uint32_t keycode) {
	switch (keycode) {
	case KEY_LEFTSHIFT: case KEY_RIGHTSHIFT: case KEY_LEFTCTRL: case KEY_RIGHTCTRL:
	case KEY_LEFTALT: case KEY_RIGHTALT: case KEY_LEFTMETA: case KEY_RIGHTMETA:
		return true;
	default:
		return false;
	}
}

/* Mirrors the shortcuts keyboard_handle_key handles itself, by keycode and modifier set. */
static bool is_reserved(uint32_t keycode, uint32_t modifiers) {
	bool alt = (modifiers & WLR_MODIFIER_ALT) != 0;
	bool super = (modifiers & WLR_MODIFIER_LOGO) != 0;
	bool ctrl = (modifiers & WLR_MODIFIER_CTRL) != 0;
	if (is_modifier_key(keycode) || keycode == KEY_ESC) {
		return true;
	}
	if (keycode == KEY_TAB && (alt || super)) {
		return true;
	}
	if (keycode == KEY_F4 && alt) {
		return true;
	}
	if (super && (keycode == KEY_D || keycode == KEY_L || keycode == KEY_LEFT || keycode == KEY_RIGHT
			|| keycode == KEY_UP || keycode == KEY_DOWN)) {
		return true;
	}
	return ctrl && alt && ((keycode >= KEY_F1 && keycode <= KEY_F10) || keycode == KEY_F11 || keycode == KEY_F12);
}

const char *hotkey_grab(struct server *s, struct ipc_client *c, int64_t id, uint32_t keycode, uint32_t modifiers) {
	if (is_reserved(keycode, modifiers)) {
		return "reserved";
	}
	int count = 0;
	struct hotkey *h;
	wl_list_for_each(h, &s->hotkeys, link) {
		if (h->keycode == keycode && h->modifiers == modifiers) {
			return "already grabbed";
		}
		if (h->client == c) {
			if (h->id == id) {
				return "hotkey id in use";
			}
			count++;
		}
	}
	if (count >= HOTKEY_LIMIT) {
		return "too many hotkeys";
	}
	h = calloc(1, sizeof(*h));
	h->client = c;
	h->id = id;
	h->keycode = keycode;
	h->modifiers = modifiers;
	wl_list_insert(s->hotkeys.prev, &h->link);
	return NULL;
}

const char *hotkey_ungrab(struct server *s, struct ipc_client *c, int64_t id) {
	struct hotkey *h;
	wl_list_for_each(h, &s->hotkeys, link) {
		if (h->client == c && h->id == id) {
			wl_list_remove(&h->link);
			free(h);
			return NULL;
		}
	}
	return "no such hotkey";
}

void hotkey_client_gone(struct server *s, struct ipc_client *c) {
	struct hotkey *h, *tmp;
	wl_list_for_each_safe(h, tmp, &s->hotkeys, link) {
		if (h->client == c) {
			wl_list_remove(&h->link);
			free(h);
		}
	}
}

bool hotkey_handle(struct server *s, uint32_t keycode, uint32_t modifiers, bool pressed) {
	if (keycode >= sizeof(s->hotkey_down)) {
		return false;
	}
	if (!pressed) {
		bool swallow = s->hotkey_down[keycode];
		s->hotkey_down[keycode] = false;
		return swallow;
	}
	s->hotkey_down[keycode] = false;
	struct hotkey *h;
	wl_list_for_each(h, &s->hotkeys, link) {
		if (h->keycode == keycode && h->modifiers == modifiers) {
			s->hotkey_down[keycode] = true;
			json_object *ev = json_object_new_object();
			json_object_object_add(ev, "event", json_object_new_string("hotkey"));
			json_object_object_add(ev, "hotkey", json_object_new_int64(h->id));
			ipc_send(h->client, ev);
			json_object_put(ev);
			return true;
		}
	}
	return false;
}
