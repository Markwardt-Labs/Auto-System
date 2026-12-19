#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "server.h"

static void trim(char *s) {
	size_t n = strlen(s);
	while (n > 0 && isspace((unsigned char)s[n - 1])) {
		s[--n] = 0;
	}
	size_t lead = 0;
	while (s[lead] && isspace((unsigned char)s[lead])) {
		lead++;
	}
	if (lead > 0) {
		memmove(s, s + lead, strlen(s + lead) + 1);
	}
}

static bool parse_bool(const char *v) {
	return !strcmp(v, "true") || !strcmp(v, "1") || !strcmp(v, "yes") || !strcmp(v, "on");
}

static bool parse_color(const char *v, float out[4]) {
	if (v[0] != '#' || strlen(v) < 7) {
		return false;
	}
	unsigned r, g, b;
	if (sscanf(v + 1, "%2x%2x%2x", &r, &g, &b) != 3) {
		return false;
	}
	out[0] = r / 255.0f;
	out[1] = g / 255.0f;
	out[2] = b / 255.0f;
	out[3] = 1.0f;
	return true;
}

void config_defaults(struct config *c) {
	memset(c, 0, sizeof(*c));
	wl_list_init(&c->outputs);
	strcpy(c->xkb_layout, "us");
	/* No configuration file of the terminal is read, so that a broken one cannot keep the window from opening. */
	strcpy(c->rescue, "exec foot --config=/dev/null --app-id=auto-system.rescue --title='Auto System Rescue' "
			"--term=xterm-256color --font=monospace:size=12 --override=colors.background=101418 /usr/bin/auto-rescue");
	parse_color("#1e1e1e", c->background);
	c->title_height = 28;
	c->voice_hold_ms = 500;
	c->border = 4;
	c->default_maximize = true;
	c->focus_new_windows = true;
	c->xwayland = true;
	c->wallpaper_interval_s = 600;
	c->thumb_interval_ms = 500;
	c->overview_thumb_interval_ms = 150;
	c->idle_timeout_s = 900;
	snprintf(c->suspend_command, sizeof(c->suspend_command), "systemctl suspend");
	c->tap_to_click = true;
}

struct output_conf *config_output(struct config *c, const char *name) {
	struct output_conf *o;
	wl_list_for_each(o, &c->outputs, link) {
		if (!strcmp(o->name, name)) {
			return o;
		}
	}
	o = calloc(1, sizeof(*o));
	snprintf(o->name, sizeof(o->name), "%s", name);
	o->scale = 1.0f;
	wl_list_insert(&c->outputs, &o->link);
	return o;
}

static void apply_output_key(struct config *c, const char *key, const char *value) {
	const char *rest = key + strlen("output.");
	const char *dot = strrchr(rest, '.');
	if (!dot) {
		return;
	}
	char name[64];
	size_t n = (size_t)(dot - rest);
	if (n >= sizeof(name)) {
		return;
	}
	memcpy(name, rest, n);
	name[n] = 0;
	struct output_conf *o = config_output(c, name);
	const char *prop = dot + 1;
	if (!strcmp(prop, "mode")) {
		int w, h;
		double refresh = 0;
		if (sscanf(value, "%dx%d@%lf", &w, &h, &refresh) >= 2) {
			o->width = w;
			o->height = h;
			o->refresh_mhz = refresh > 0 ? (int)(refresh * 1000 + 0.5) : 0;
			o->has_mode = true;
		}
	} else if (!strcmp(prop, "pos")) {
		int x, y;
		if (sscanf(value, "%d,%d", &x, &y) == 2) {
			o->x = x;
			o->y = y;
			o->has_pos = true;
		}
	} else if (!strcmp(prop, "wallpaper")) {
		if (o->wallpaper_count < 16) {
			snprintf(o->wallpapers[o->wallpaper_count++], sizeof(o->wallpapers[0]), "%s", value);
		}
	} else if (!strcmp(prop, "rotation")) {
		int degrees = atoi(value);
		if (degrees == 0 || degrees == 90 || degrees == 180 || degrees == 270) {
			o->rotation = degrees;
			o->has_rotation = true;
		}
	} else if (!strcmp(prop, "scale")) {
		o->scale = (float)atof(value);
		o->has_scale = o->scale > 0.0f;
	}
}

bool config_load(struct config *c, const char *path) {
	FILE *f = fopen(path, "r");
	if (!f) {
		return false;
	}
	char line[1400];
	while (fgets(line, sizeof(line), f)) {
		char *hash = strchr(line, '#');
		/* '#' starts a comment unless it begins a color value. */
		if (hash) {
			char *eq = strchr(line, '=');
			if (!eq || hash < eq) {
				*hash = 0;
			}
		}
		trim(line);
		if (!line[0]) {
			continue;
		}
		char *eq = strchr(line, '=');
		if (!eq) {
			continue;
		}
		*eq = 0;
		char *key = line;
		char *value = eq + 1;
		trim(key);
		trim(value);
		if (!strcmp(key, "shell")) {
			snprintf(c->shell, sizeof(c->shell), "%s", value);
		} else if (!strcmp(key, "rescue")) {
			snprintf(c->rescue, sizeof(c->rescue), "%s", value);
		} else if (!strcmp(key, "primary")) {
			snprintf(c->primary, sizeof(c->primary), "%s", value);
		} else if (!strcmp(key, "xkb_layout")) {
			snprintf(c->xkb_layout, sizeof(c->xkb_layout), "%s", value);
		} else if (!strcmp(key, "xkb_variant")) {
			snprintf(c->xkb_variant, sizeof(c->xkb_variant), "%s", value);
		} else if (!strcmp(key, "xkb_options")) {
			snprintf(c->xkb_options, sizeof(c->xkb_options), "%s", value);
		} else if (!strcmp(key, "xkb_model")) {
			snprintf(c->xkb_model, sizeof(c->xkb_model), "%s", value);
		} else if (!strcmp(key, "background")) {
			parse_color(value, c->background);
		} else if (!strcmp(key, "title_height")) {
			c->title_height = atoi(value);
		} else if (!strcmp(key, "default_maximize")) {
			c->default_maximize = parse_bool(value);
		} else if (!strcmp(key, "focus_new_windows")) {
			c->focus_new_windows = parse_bool(value);
		} else if (!strcmp(key, "splash")) {
			c->splash = parse_bool(value);
		} else if (!strcmp(key, "xwayland")) {
			c->xwayland = parse_bool(value);
		} else if (!strcmp(key, "voice_hold_ms")) {
			c->voice_hold_ms = atoi(value);
		} else if (!strcmp(key, "x11_allow_user")) {
			snprintf(c->x11_allow_user, sizeof(c->x11_allow_user), "%s", value);
		} else if (!strcmp(key, "wallpaper_interval")) {
			c->wallpaper_interval_s = atoi(value);
		} else if (!strcmp(key, "thumb_interval_ms")) {
			c->thumb_interval_ms = atoi(value);
		} else if (!strcmp(key, "overview_thumb_interval_ms")) {
			c->overview_thumb_interval_ms = atoi(value);
		} else if (!strcmp(key, "idle_timeout")) {
			c->idle_timeout_s = atoi(value);
		} else if (!strcmp(key, "suspend_timeout")) {
			c->suspend_timeout_s = atoi(value);
		} else if (!strcmp(key, "suspend_always")) {
			c->suspend_always = parse_bool(value);
		} else if (!strcmp(key, "suspend_command")) {
			snprintf(c->suspend_command, sizeof(c->suspend_command), "%s", value);
		} else if (!strcmp(key, "tap_to_click")) {
			c->tap_to_click = parse_bool(value);
		} else if (!strcmp(key, "natural_scroll")) {
			c->natural_scroll = parse_bool(value);
		} else if (!strcmp(key, "pointer_speed")) {
			c->pointer_speed = atof(value) < -1 ? -1 : atof(value) > 1 ? 1 : atof(value);
		} else if (!strcmp(key, "left_handed")) {
			c->left_handed = parse_bool(value);
		} else if (!strncmp(key, "output.", 7)) {
			apply_output_key(c, key, value);
		}
	}
	fclose(f);
	return true;
}
