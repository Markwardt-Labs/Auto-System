#define _GNU_SOURCE
#include <errno.h>
#include <pwd.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <sys/un.h>
#include <unistd.h>
#include <linux/input-event-codes.h>

#include <wlr/util/log.h>

#include "server.h"

/* The longest request line: typed text and notifications for the compositor's own programs, and much less for the
 * socket that other users can reach. */
#define LINE_LIMIT (1024 * 1024)
#define RESTRICTED_LINE_LIMIT (64 * 1024)

static void client_destroy(struct ipc_client *c) {
	hotkey_client_gone(c->server, c);
	wl_event_source_remove(c->source);
	close(c->fd);
	wl_list_remove(&c->link);
	free(c->buf);
	free(c);
}

/* A client is never destroyed here: it may be the one whose request is being handled, or the next one of a broadcast. */
static bool client_send(struct ipc_client *c, json_object *obj) {
	if (c->dead || c->mute) {
		return false;
	}
	const char *str = json_object_to_json_string_ext(obj, JSON_C_TO_STRING_PLAIN);
	size_t len = strlen(str);
	char *line = malloc(len + 1);
	memcpy(line, str, len);
	line[len] = '\n';
	size_t off = 0;
	bool ok = true;
	int spins = 0;
	while (off < len + 1) {
		ssize_t n = send(c->fd, line + off, len + 1 - off, MSG_NOSIGNAL);
		if (n < 0) {
			if ((errno == EAGAIN || errno == EWOULDBLOCK) && spins++ < 200) {
				usleep(1000);
				continue;
			}
			ok = false;
			break;
		}
		off += (size_t)n;
	}
	if (!ok && (errno == EPIPE || errno == ECONNRESET)) {
		/* It has stopped listening, but what it sent before is still to be done. */
		c->mute = true;
	} else if (!ok) {
		/* It does not take its messages, or has half of one: shutting down makes its own handler drop it. */
		c->dead = true;
		shutdown(c->fd, SHUT_RDWR);
	}
	free(line);
	return ok;
}

bool ipc_send(struct ipc_client *c, json_object *event) {
	return client_send(c, event);
}

void ipc_broadcast(struct server *s, json_object *event) {
	struct ipc_client *c;
	wl_list_for_each(c, &s->ipc_clients, link) {
		if (c->subscribed) {
			client_send(c, event);
		}
	}
	json_object_put(event);
}

void ipc_emit_window(struct server *s, const char *name, struct view *v) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string(name));
	json_object_object_add(ev, "window", view_to_json(v));
	ipc_broadcast(s, ev);
}

void ipc_emit_mode(struct server *s) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("mode_changed"));
	json_object_object_add(ev, "mode", json_object_new_string(mode_name(s->mode)));
	json_object_object_add(ev, "return_id", json_object_new_int64(s->return_view ? s->return_view->id : 0));
	ipc_broadcast(s, ev);
}

void ipc_emit_thumbnail(struct server *s, struct view *v) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("thumbnail"));
	json_object_object_add(ev, "window_id", json_object_new_int64(v->id));
	json_object_object_add(ev, "seq", json_object_new_int64(v->thumb_seq));
	json_object_object_add(ev, "width", json_object_new_int(v->thumb_w));
	json_object_object_add(ev, "height", json_object_new_int(v->thumb_h));
	char path[400];
	snprintf(path, sizeof(path), "%s/%u.bgra", s->thumb_dir, v->id);
	json_object_object_add(ev, "path", json_object_new_string(path));
	ipc_broadcast(s, ev);
}

static const char *get_str(json_object *req, const char *key) {
	json_object *o;
	if (json_object_object_get_ex(req, key, &o) && json_object_is_type(o, json_type_string)) {
		return json_object_get_string(o);
	}
	return NULL;
}

static bool get_int(json_object *req, const char *key, int64_t *out) {
	json_object *o;
	if (json_object_object_get_ex(req, key, &o) && (json_object_is_type(o, json_type_int) || json_object_is_type(o, json_type_double))) {
		*out = json_object_get_int64(o);
		return true;
	}
	return false;
}

static bool get_double(json_object *req, const char *key, double *out) {
	json_object *o;
	if (json_object_object_get_ex(req, key, &o) && (json_object_is_type(o, json_type_int) || json_object_is_type(o, json_type_double))) {
		*out = json_object_get_double(o);
		return true;
	}
	return false;
}

static bool get_bool(json_object *req, const char *key, bool def) {
	json_object *o;
	if (json_object_object_get_ex(req, key, &o) && json_object_is_type(o, json_type_boolean)) {
		return json_object_get_boolean(o);
	}
	return def;
}

static json_object *err(const char *message) {
	json_object *r = json_object_new_object();
	json_object_object_add(r, "ok", json_object_new_boolean(false));
	json_object_object_add(r, "error", json_object_new_string(message));
	return r;
}

static json_object *ok(void) {
	json_object *r = json_object_new_object();
	json_object_object_add(r, "ok", json_object_new_boolean(true));
	return r;
}

static struct view *req_view(struct server *s, json_object *req) {
	int64_t id;
	if (!get_int(req, "window", &id)) {
		return NULL;
	}
	return view_by_id(s, (uint32_t)id);
}

static int button_from_name(const char *name) {
	if (!strcasecmp(name, "left")) {
		return BTN_LEFT;
	}
	if (!strcasecmp(name, "right")) {
		return BTN_RIGHT;
	}
	if (!strcasecmp(name, "middle")) {
		return BTN_MIDDLE;
	}
	return atoi(name);
}

static json_object *handle_command(struct server *s, struct ipc_client *client, const char *cmd, json_object *req) {
	if (client->restricted && strcmp(cmd, "notify") != 0) {
		return err("this socket only accepts notify");
	}
	if (!strcmp(cmd, "hello")) {
		json_object *r = ok();
		json_object_object_add(r, "version", json_object_new_string("1"));
		json_object_object_add(r, "mode", json_object_new_string(mode_name(s->mode)));
		json_object_object_add(r, "wayland_display", json_object_new_string(s->socket));
		json_object_object_add(r, "thumb_dir", json_object_new_string(s->thumb_dir));
		json_object_object_add(r, "debug_input", json_object_new_boolean(s->virtual_ready));
		json_object_object_add(r, "uid", json_object_new_int(geteuid()));
		if (s->xwayland && s->xwayland->display_name) {
			json_object_object_add(r, "x_display", json_object_new_string(s->xwayland->display_name));
		}
		return r;
	}
	if (!strcmp(cmd, "subscribe")) {
		client->subscribed = true;
		return ok();
	}
	if (!strcmp(cmd, "list_windows")) {
		json_object *r = ok();
		json_object *arr = json_object_new_array();
		struct view *v;
		wl_list_for_each(v, &s->views, link) {
			if (v->mapped) {
				json_object_array_add(arr, view_to_json(v));
			}
		}
		json_object_object_add(r, "windows", arr);
		return r;
	}
	if (!strcmp(cmd, "list_outputs")) {
		json_object *r = ok();
		json_object_object_add(r, "outputs", outputs_to_json(s));
		return r;
	}
	if (!strcmp(cmd, "get_mode")) {
		json_object *r = ok();
		json_object_object_add(r, "mode", json_object_new_string(mode_name(s->mode)));
		json_object_object_add(r, "return_id", json_object_new_int64(s->return_view ? s->return_view->id : 0));
		json_object_object_add(r, "focused_id", json_object_new_int64(s->focused ? s->focused->id : 0));
		json_object_object_add(r, "locked", json_object_new_boolean(s->locked));
		json_object_object_add(r, "query_open", json_object_new_boolean(s->query_open));
		return r;
	}
	if (!strcmp(cmd, "open_query")) {
		query_open(s);
		return ok();
	}
	if (!strcmp(cmd, "close_query")) {
		query_close(s);
		return ok();
	}
	if (!strcmp(cmd, "lock")) {
		if (s->shortcuts_locked) {
			return err("the shortcuts are locked");
		}
		lock_begin(s);
		return ok();
	}
	if (!strcmp(cmd, "notify")) {
		const char *title = get_str(req, "title");
		const char *body = get_str(req, "body");
		bool urgent = get_bool(req, "urgent", false);
		int64_t timeout = 5000;
		get_int(req, "timeout_ms", &timeout);
		json_object *ev = json_object_new_object();
		json_object_object_add(ev, "event", json_object_new_string("notification"));
		json_object_object_add(ev, "title", json_object_new_string(title ? title : ""));
		json_object_object_add(ev, "body", json_object_new_string(body ? body : ""));
		json_object_object_add(ev, "urgent", json_object_new_boolean(urgent));
		ipc_broadcast(s, ev);
		if (!urgent) {
			notifications_add(s, title, body);
		}
		if (!quiet_hold(s, urgent)) {
			idle_activity(s);
			toast_show(s, title, body, (int)timeout, get_str(req, "group"));
		}
		return ok();
	}
	if (!strcmp(cmd, "set_keyboard")) {
		const char *layout = get_str(req, "layout");
		const char *variant = get_str(req, "variant");
		const char *options = get_str(req, "options");
		if (!layout || !layout[0] || strlen(layout) >= sizeof(s->cfg.xkb_layout)
				|| (variant && strlen(variant) >= sizeof(s->cfg.xkb_variant))
				|| (options && strlen(options) >= sizeof(s->cfg.xkb_options))) {
			return err("bad arguments");
		}
		return input_set_layout(s, layout, variant ? variant : "", options ? options : s->cfg.xkb_options) ? ok() : err("unknown keyboard layout");
	}
	if (!strcmp(cmd, "get_keyboard")) {
		json_object *reply = ok();
		json_object_object_add(reply, "layout", json_object_new_string(s->cfg.xkb_layout));
		json_object_object_add(reply, "variant", json_object_new_string(s->cfg.xkb_variant));
		json_object_object_add(reply, "options", json_object_new_string(s->cfg.xkb_options));
		return reply;
	}
	if (!strcmp(cmd, "set_awake")) {
		int64_t seconds = 0;
		get_int(req, "seconds", &seconds);
		idle_set_awake(s, get_bool(req, "enabled", true), seconds > 0 && seconds < 86400 * 7 ? (int)seconds : 0);
		return ok();
	}
	if (!strcmp(cmd, "get_awake")) {
		json_object *reply = ok();
		json_object_object_add(reply, "enabled", json_object_new_boolean(s->awake));
		return reply;
	}
	if (!strcmp(cmd, "set_idle")) {
		int64_t seconds;
		if (!get_int(req, "seconds", &seconds) || seconds < 0 || seconds > 86400 * 7) {
			return err("bad arguments");
		}
		idle_set_timeout(s, (int)seconds);
		return ok();
	}
	if (!strcmp(cmd, "get_idle")) {
		json_object *reply = ok();
		json_object_object_add(reply, "seconds", json_object_new_int(s->cfg.idle_timeout_s));
		return reply;
	}
	if (!strcmp(cmd, "set_suspend")) {
		int64_t seconds;
		if (!get_int(req, "seconds", &seconds) || seconds < 0 || seconds > 86400 * 7) {
			return err("bad arguments");
		}
		idle_set_suspend(s, (int)seconds, get_bool(req, "always", false));
		return ok();
	}
	if (!strcmp(cmd, "get_suspend")) {
		json_object *reply = ok();
		json_object_object_add(reply, "seconds", json_object_new_int(s->cfg.suspend_timeout_s));
		json_object_object_add(reply, "always", json_object_new_boolean(s->cfg.suspend_always));
		return reply;
	}
	if (!strcmp(cmd, "simulate_resume")) {
		idle_resumed(s);
		return ok();
	}
	if (!strcmp(cmd, "blank_screens")) {
		idle_blank(s);
		return ok();
	}
	if (!strcmp(cmd, "set_pointer")) {
		json_object *value;
		double speed;
		if (json_object_object_get_ex(req, "tap_to_click", &value) && json_object_is_type(value, json_type_boolean)) {
			s->cfg.tap_to_click = json_object_get_boolean(value);
		}
		if (json_object_object_get_ex(req, "natural_scroll", &value) && json_object_is_type(value, json_type_boolean)) {
			s->cfg.natural_scroll = json_object_get_boolean(value);
		}
		if (json_object_object_get_ex(req, "left_handed", &value) && json_object_is_type(value, json_type_boolean)) {
			s->cfg.left_handed = json_object_get_boolean(value);
		}
		if (json_object_object_get_ex(req, "pointer_speed", &value) && (json_object_is_type(value, json_type_double) || json_object_is_type(value, json_type_int))) {
			speed = json_object_get_double(value);
			if (speed < -1 || speed > 1) {
				return err("bad arguments");
			}
			s->cfg.pointer_speed = speed;
		}
		json_object *reply = ok();
		json_object_object_add(reply, "devices", json_object_new_int(pointer_apply(s)));
		return reply;
	}
	if (!strcmp(cmd, "get_pointer")) {
		json_object *reply = ok();
		json_object_object_add(reply, "tap_to_click", json_object_new_boolean(s->cfg.tap_to_click));
		json_object_object_add(reply, "natural_scroll", json_object_new_boolean(s->cfg.natural_scroll));
		json_object_object_add(reply, "left_handed", json_object_new_boolean(s->cfg.left_handed));
		json_object_object_add(reply, "pointer_speed", json_object_new_double(s->cfg.pointer_speed));
		json_object_object_add(reply, "devices", json_object_new_int(wl_list_length(&s->pointers)));
		return reply;
	}
	if (!strcmp(cmd, "set_night")) {
		int64_t kelvin = NIGHT_NEUTRAL;
		get_int(req, "kelvin", &kelvin);
		if (kelvin < 1000 || kelvin > 20000) {
			return err("bad arguments");
		}
		json_object *reply = ok();
		json_object_object_add(reply, "applied", json_object_new_int(night_set(s, (int)kelvin)));
		return reply;
	}
	if (!strcmp(cmd, "get_night")) {
		json_object *reply = ok();
		json_object_object_add(reply, "kelvin", json_object_new_int(s->night_kelvin > 0 ? s->night_kelvin : NIGHT_NEUTRAL));
		json_object_object_add(reply, "supported", json_object_new_int(night_supported(s)));
		return reply;
	}
	if (!strcmp(cmd, "get_clipboard")) {
		json_object *reply = ok();
		json_object *items = json_object_new_array();
		for (int i = 0; i < s->clipboard.count; i++) {
			json_object_array_add(items, json_object_new_string(s->clipboard.items[i]));
		}
		json_object_object_add(reply, "items", items);
		return reply;
	}
	if (!strcmp(cmd, "set_clipboard")) {
		const char *text = get_str(req, "text");
		return text && clipboard_set(s, text, get_bool(req, "secret", false)) ? ok() : err("bad arguments");
	}
	if (!strcmp(cmd, "clear_clipboard")) {
		clipboard_forget(s);
		return ok();
	}
	if (!strcmp(cmd, "set_quiet")) {
		int64_t seconds = 0;
		get_int(req, "seconds", &seconds);
		quiet_set(s, get_bool(req, "enabled", true), seconds > 0 && seconds < 86400 * 7 ? (int)seconds : 0);
		return ok();
	}
	if (!strcmp(cmd, "get_notifications")) {
		json_object *reply = ok();
		json_object_object_add(reply, "items", notifications_list(s));
		return reply;
	}
	if (!strcmp(cmd, "clear_notifications")) {
		notifications_clear(s);
		return ok();
	}
	if (!strcmp(cmd, "get_quiet")) {
		json_object *reply = ok();
		json_object_object_add(reply, "enabled", json_object_new_boolean(s->quiet));
		json_object_object_add(reply, "missed", json_object_new_int(s->quiet_missed));
		return reply;
	}
	if (!strcmp(cmd, "add_wallpaper") || !strcmp(cmd, "remove_wallpaper")) {
		const char *output = get_str(req, "output");
		const char *path = get_str(req, "path");
		const char *error = NULL;
		if (!output || !path) {
			return err("bad arguments");
		}
		bool done = !strcmp(cmd, "add_wallpaper") ? wallpaper_add(s, output, path, &error) : wallpaper_remove(s, output, path, &error);
		return done ? ok() : err(error);
	}
	if (!strcmp(cmd, "set_wallpaper_interval")) {
		int64_t seconds;
		if (!get_int(req, "seconds", &seconds)) {
			return err("bad arguments");
		}
		wallpaper_set_interval(s, (int)seconds);
		return ok();
	}
	if (!strcmp(cmd, "next_wallpaper")) {
		wallpaper_next(s);
		return ok();
	}
	if (!strcmp(cmd, "set_wallpaper")) {
		const char *output = get_str(req, "output");
		const char *path = get_str(req, "path");
		const char *error = NULL;
		if (!output) {
			return err("bad arguments");
		}
		if (!wallpaper_set(s, output, path, &error)) {
			return err(error);
		}
		return ok();
	}
	if (!strcmp(cmd, "lock_shortcuts")) {
		json_object *locked;
		if (!json_object_object_get_ex(req, "locked", &locked) || !json_object_is_type(locked, json_type_boolean)) {
			return err("bad arguments");
		}
		s->shortcuts_locked = json_object_get_boolean(locked);
		if (s->shortcuts_locked && (s->mode == MODE_OVERVIEW || s->mode == MODE_DESKTOP)) {
			mode_set(s, MODE_CONTROL);
		}
		return ok();
	}
	if (!strcmp(cmd, "set_mode")) {
		const char *name = get_str(req, "mode");
		enum mode m;
		if (!name || !mode_from_name(name, &m)) {
			return err("unknown mode");
		}
		if ((m == MODE_OVERVIEW || m == MODE_DESKTOP) && s->shortcuts_locked) {
			return err("the shortcuts are locked");
		}
		if (m == MODE_OVERVIEW && s->mode == MODE_APP) {
			s->return_view = s->focused;
		}
		mode_set(s, m);
		return ok();
	}
	if (!strcmp(cmd, "focus")) {
		struct view *v = req_view(s, req);
		if (!v || v->role != ROLE_NORMAL) {
			return err("no such window");
		}
		mode_focus_view(s, v);
		return ok();
	}
	if (!strcmp(cmd, "close")) {
		struct view *v = req_view(s, req);
		if (!v) {
			return err("no such window");
		}
		view_close(v);
		return ok();
	}
	if (!strcmp(cmd, "maximize")) {
		struct view *v = req_view(s, req);
		if (!v || v->role != ROLE_NORMAL) {
			return err("no such window");
		}
		view_set_maximized(v, get_bool(req, "value", true));
		return ok();
	}
	if (!strcmp(cmd, "fullscreen")) {
		struct view *v = req_view(s, req);
		if (!v || v->role != ROLE_NORMAL) {
			return err("no such window");
		}
		view_set_fullscreen(v, get_bool(req, "value", true));
		return ok();
	}
	if (!strcmp(cmd, "snap")) {
		struct view *v = req_view(s, req);
		const char *side = get_str(req, "side");
		if (!v || v->role != ROLE_NORMAL || !side) {
			return err("bad arguments");
		}
		if (!strcmp(side, "left")) {
			view_snap(v, -1, 0);
		} else if (!strcmp(side, "right")) {
			view_snap(v, 1, 0);
		} else if (!strcmp(side, "up")) {
			view_snap(v, 0, -1);
		} else if (!strcmp(side, "down")) {
			view_snap(v, 0, 1);
		} else {
			return err("bad arguments");
		}
		return ok();
	}
	if (!strcmp(cmd, "move")) {
		struct view *v = req_view(s, req);
		int64_t x, y;
		if (!v || v->role != ROLE_NORMAL || !get_int(req, "x", &x) || !get_int(req, "y", &y)) {
			return err("bad arguments");
		}
		if (v->maximized) {
			view_set_maximized(v, false);
		}
		view_move(v, (int)x, (int)y + view_deco_height(v));
		return ok();
	}
	if (!strcmp(cmd, "resize")) {
		struct view *v = req_view(s, req);
		int64_t w, h;
		if (!v || v->role != ROLE_NORMAL || !get_int(req, "width", &w) || !get_int(req, "height", &h)) {
			return err("bad arguments");
		}
		if (v->maximized) {
			view_set_maximized(v, false);
		}
		w = w < 1 ? 1 : w > VIEW_MAX_SIZE ? VIEW_MAX_SIZE : w;
		h = h < 1 ? 1 : h > VIEW_MAX_SIZE ? VIEW_MAX_SIZE : h;
		view_set_box(v, v->geo.x, v->geo.y, (int)w, (int)h);
		return ok();
	}
	if (!strcmp(cmd, "screenshot")) {
		const char *name = get_str(req, "output");
		const char *path = get_str(req, "path");
		if (!path) {
			return err("path required");
		}
		int64_t window = 0;
		if (get_int(req, "window", &window)) {
			struct view *v = req_view(s, req);
			if (!v || !view_screenshot(s, v, path)) {
				return err("screenshot failed");
			}
			json_object *r = ok();
			json_object_object_add(r, "path", json_object_new_string(path));
			return r;
		}
		struct output *o = name ? output_by_name(s, name) : output_primary(s);
		if (!o) {
			return err("no such output");
		}
		int64_t x = 0, y = 0, width = 0, height = 0;
		bool cropped = get_int(req, "x", &x) && get_int(req, "y", &y) && get_int(req, "width", &width) && get_int(req, "height", &height);
		struct wlr_box crop = { (int)x, (int)y, (int)width, (int)height };
		struct wlr_box all = { 0, 0, o->wlr_output->width, o->wlr_output->height }, part = all;
		if ((cropped && !wlr_box_intersection(&part, &crop, &all)) || !output_screenshot(s, o, path, cropped ? &part : NULL)) {
			return err("screenshot failed");
		}
		json_object *r = ok();
		json_object_object_add(r, "path", json_object_new_string(path));
		json_object_object_add(r, "width", json_object_new_int(part.width));
		json_object_object_add(r, "height", json_object_new_int(part.height));
		return r;
	}
	if (!strcmp(cmd, "select_region")) {
		return region_begin(s) ? ok() : err("a region cannot be selected now");
	}
	if (!strcmp(cmd, "request_selection")) {
		selection_request(s);
		return ok();
	}
	if (!strcmp(cmd, "thumbnail")) {
		struct view *v = req_view(s, req);
		if (!v || !thumb_render(s, v)) {
			return err("thumbnail failed");
		}
		json_object *r = ok();
		char path[400];
		snprintf(path, sizeof(path), "%s/%u.bgra", s->thumb_dir, v->id);
		json_object_object_add(r, "path", json_object_new_string(path));
		json_object_object_add(r, "width", json_object_new_int(v->thumb_w));
		json_object_object_add(r, "height", json_object_new_int(v->thumb_h));
		json_object_object_add(r, "seq", json_object_new_int64(v->thumb_seq));
		return r;
	}
	if (!strcmp(cmd, "set_primary")) {
		const char *name = get_str(req, "output");
		if (!name || !output_by_name(s, name)) {
			return err("no such output");
		}
		snprintf(s->cfg.primary, sizeof(s->cfg.primary), "%s", name);
		s->primary_chosen = true;
		outputs_state_save(s);
		outputs_arrange(s);
		json_object *ev = json_object_new_object();
		json_object_object_add(ev, "event", json_object_new_string("outputs_changed"));
		ipc_broadcast(s, ev);
		return ok();
	}
	if (!strcmp(cmd, "set_output")) {
		const char *name = get_str(req, "output");
		struct output *o = name ? output_by_name(s, name) : NULL;
		if (!o) {
			return err("no such output");
		}
		int width = 0, height = 0;
		double refresh = 0, scale = 0, x = 0, y = 0;
		const char *mode = get_str(req, "mode");
		if (mode && mode[0]) {
			if (sscanf(mode, "%dx%d@%lf", &width, &height, &refresh) < 2) {
				return err("the mode must look like 1920x1080 or 1920x1080@60");
			}
		}
		get_double(req, "scale", &scale);
		bool has_pos = get_double(req, "x", &x) && get_double(req, "y", &y);
		double degrees = -1;
		if (get_double(req, "rotation", &degrees) && degrees != 0 && degrees != 90 && degrees != 180 && degrees != 270) {
			return err("the rotation must be 0, 90, 180 or 270");
		}
		if (width <= 0 && scale <= 0 && !has_pos && degrees < 0) {
			return err("nothing to change");
		}
		const char *failure = output_configure(s, o, width, height, (int)(refresh * 1000), scale, (int)degrees, has_pos, (int)x, (int)y);
		return failure ? err(failure) : ok();
	}
	if (!strcmp(cmd, "pointer")) {
		json_object *r = ok();
		json_object_object_add(r, "x", json_object_new_double(s->cursor->x));
		json_object_object_add(r, "y", json_object_new_double(s->cursor->y));
		return r;
	}
	if (!strcmp(cmd, "inject_key") || !strcmp(cmd, "inject_motion") || !strcmp(cmd, "inject_button")) {
		if (!strcmp(cmd, "inject_key")) {
			const char *key = get_str(req, "key");
			const char *state = get_str(req, "state");
			int code = key ? input_keycode_from_name(key) : -1;
			if (code < 0) {
				return err("unknown key");
			}
			if (!state || !strcmp(state, "tap")) {
				input_inject_key(s, (uint32_t)code, true);
				input_inject_key(s, (uint32_t)code, false);
			} else {
				input_inject_key(s, (uint32_t)code, !strcmp(state, "press"));
			}
			return ok();
		}
		if (!strcmp(cmd, "inject_motion")) {
			double x, y;
			if (!get_double(req, "x", &x) || !get_double(req, "y", &y)) {
				return err("bad arguments");
			}
			input_inject_motion(s, x, y);
			return ok();
		}
		const char *button = get_str(req, "button");
		const char *state = get_str(req, "state");
		int code = button ? button_from_name(button) : BTN_LEFT;
		if (!state || !strcmp(state, "click")) {
			input_inject_button(s, (uint32_t)code, true);
			input_inject_button(s, (uint32_t)code, false);
		} else {
			input_inject_button(s, (uint32_t)code, !strcmp(state, "press"));
		}
		return ok();
	}
	if (!strcmp(cmd, "inject_axis")) {
		double dx = 0, dy = 0;
		bool has_dx = get_double(req, "dx", &dx);
		bool has_dy = get_double(req, "dy", &dy);
		if (!has_dx && !has_dy) {
			return err("bad arguments");
		}
		input_inject_axis(s, dx, dy);
		return ok();
	}
	if (!strcmp(cmd, "inject_text")) {
		const char *text = get_str(req, "text");
		char error[160];
		if (!text) {
			return err("bad arguments");
		}
		return typing_type(s, text, error, sizeof(error)) ? ok() : err(error);
	}
	if (!strcmp(cmd, "grab_hotkey")) {
		int64_t id;
		const char *key = get_str(req, "key");
		json_object *mods;
		if (!get_int(req, "hotkey", &id) || !key || !json_object_object_get_ex(req, "modifiers", &mods)
				|| !json_object_is_type(mods, json_type_array)) {
			return err("bad arguments");
		}
		int code = input_keycode_from_name(key);
		if (code <= 0 || code >= (int)sizeof(s->hotkey_down)) {
			return err("unknown key");
		}
		uint32_t modifiers = 0;
		size_t count = json_object_array_length(mods);
		for (size_t i = 0; i < count; i++) {
			json_object *m = json_object_array_get_idx(mods, i);
			const char *name = json_object_is_type(m, json_type_string) ? json_object_get_string(m) : "";
			if (!strcasecmp(name, "shift")) {
				modifiers |= WLR_MODIFIER_SHIFT;
			} else if (!strcasecmp(name, "control") || !strcasecmp(name, "ctrl")) {
				modifiers |= WLR_MODIFIER_CTRL;
			} else if (!strcasecmp(name, "alt")) {
				modifiers |= WLR_MODIFIER_ALT;
			} else if (!strcasecmp(name, "super")) {
				modifiers |= WLR_MODIFIER_LOGO;
			} else {
				return err("unknown modifier");
			}
		}
		const char *failure = hotkey_grab(s, client, id, (uint32_t)code, modifiers);
		return failure ? err(failure) : ok();
	}
	if (!strcmp(cmd, "ungrab_hotkey")) {
		int64_t id;
		if (!get_int(req, "hotkey", &id)) {
			return err("bad arguments");
		}
		const char *failure = hotkey_ungrab(s, client, id);
		return failure ? err(failure) : ok();
	}
	if (!strcmp(cmd, "quit")) {
		server_quit(s);
		return ok();
	}
	return err("unknown command");
}

static void process_line(struct server *s, struct ipc_client *c, char *line) {
	json_object *req = json_tokener_parse(line);
	json_object *resp;
	if (!req || !json_object_is_type(req, json_type_object)) {
		resp = err("invalid json");
	} else {
		const char *cmd = get_str(req, "cmd");
		resp = cmd ? handle_command(s, c, cmd, req) : err("cmd required");
		json_object *id;
		if (json_object_object_get_ex(req, "id", &id)) {
			json_object_object_add(resp, "id", json_object_get(id));
		}
	}
	client_send(c, resp);
	json_object_put(resp);
	if (req) {
		json_object_put(req);
	}
}

/* Keeps what was read until a line is complete. False when the client has to be dropped. */
static bool client_receive(struct ipc_client *c, const char *data, size_t n) {
	if (c->len + n > c->cap) {
		size_t cap = (c->len + n) * 2;
		char *grown = realloc(c->buf, cap);
		if (!grown) {
			return false;
		}
		c->buf = grown;
		c->cap = cap;
	}
	memcpy(c->buf + c->len, data, n);
	c->len += n;
	size_t limit = c->restricted ? RESTRICTED_LINE_LIMIT : LINE_LIMIT;
	while (!c->dead) {
		char *nl = memchr(c->buf, '\n', c->len);
		if (!nl) {
			break;
		}
		*nl = 0;
		size_t line_len = (size_t)(nl - c->buf);
		if (line_len > limit) {
			return false;
		}
		char *line = strndup(c->buf, line_len);
		if (!line) {
			return false;
		}
		memmove(c->buf, nl + 1, c->len - line_len - 1);
		c->len -= line_len + 1;
		if (line[0]) {
			process_line(c->server, c, line);
		}
		free(line);
	}
	return !c->dead && c->len <= limit;
}

/* One read for each call, so that no client keeps the compositor to itself. A client that has closed is still read to
 * the end, as the loop calls again until then. */
static int client_readable(int fd, uint32_t mask, void *data) {
	struct ipc_client *c = data;
	bool hangup = (mask & (WL_EVENT_HANGUP | WL_EVENT_ERROR)) != 0;
	char tmp[4096];
	ssize_t n = c->dead ? 0 : read(fd, tmp, sizeof(tmp));
	if (n < 0 && (errno == EAGAIN || errno == EINTR) && !hangup) {
		return 0;
	}
	if (n <= 0 || !client_receive(c, tmp, (size_t)n)) {
		client_destroy(c);
	}
	return 0;
}

static int ipc_accept(int fd, uint32_t mask, void *data) {
	struct server *s = data;
	int cfd = accept4(fd, NULL, NULL, SOCK_CLOEXEC | SOCK_NONBLOCK);
	if (cfd < 0) {
		return 0;
	}
	struct ucred cred;
	socklen_t len = sizeof(cred);
	if (getsockopt(cfd, SOL_SOCKET, SO_PEERCRED, &cred, &len) != 0 || cred.uid != geteuid()) {
		wlr_log(WLR_INFO, "rejected IPC client from uid %d", (int)cred.uid);
		close(cfd);
		return 0;
	}
	struct ipc_client *c = calloc(1, sizeof(*c));
	c->server = s;
	c->fd = cfd;
	c->source = wl_event_loop_add_fd(s->loop, cfd, WL_EVENT_READABLE, client_readable, c);
	wl_list_insert(&s->ipc_clients, &c->link);
	return 0;
}

/* The notification socket is reachable by the unprivileged apps user (whose notification service forwards what programs send) and carries only the notify command. */
static int notify_accept(int fd, uint32_t mask, void *data) {
	struct server *s = data;
	int cfd = accept4(fd, NULL, NULL, SOCK_CLOEXEC | SOCK_NONBLOCK);
	if (cfd < 0) {
		return 0;
	}
	struct ucred cred;
	socklen_t len = sizeof(cred);
	bool allowed = getsockopt(cfd, SOL_SOCKET, SO_PEERCRED, &cred, &len) == 0 && cred.uid == geteuid();
	if (!allowed && s->cfg.x11_allow_user[0]) {
		struct passwd *pw = getpwnam(s->cfg.x11_allow_user);
		allowed = pw && getsockopt(cfd, SOL_SOCKET, SO_PEERCRED, &cred, &len) == 0 && cred.uid == pw->pw_uid;
	}
	if (!allowed) {
		close(cfd);
		return 0;
	}
	struct ipc_client *c = calloc(1, sizeof(*c));
	c->server = s;
	c->fd = cfd;
	c->restricted = true;
	c->source = wl_event_loop_add_fd(s->loop, cfd, WL_EVENT_READABLE, client_readable, c);
	wl_list_insert(&s->ipc_clients, &c->link);
	return 0;
}

static void notify_init(struct server *s) {
	struct sockaddr_un addr = { .sun_family = AF_UNIX };
	if (strlen(s->notify_path) >= sizeof(addr.sun_path)) {
		return;
	}
	strcpy(addr.sun_path, s->notify_path);
	unlink(s->notify_path);
	int fd = socket(AF_UNIX, SOCK_STREAM | SOCK_CLOEXEC | SOCK_NONBLOCK, 0);
	if (fd < 0) {
		return;
	}
	mode_t old = umask(0);
	int rc = bind(fd, (struct sockaddr *)&addr, sizeof(addr));
	umask(old);
	if (rc != 0 || listen(fd, 16) != 0) {
		close(fd);
		return;
	}
	chmod(s->notify_path, 0666);
	s->notify_fd = fd;
	s->notify_source = wl_event_loop_add_fd(s->loop, fd, WL_EVENT_READABLE, notify_accept, s);
}

bool ipc_init(struct server *s) {
	snprintf(s->notify_path, sizeof(s->notify_path), "%s", s->ipc_path);
	char *slash = strrchr(s->notify_path, '/');
	if (slash) {
		snprintf(slash + 1, sizeof(s->notify_path) - (size_t)(slash + 1 - s->notify_path), "notify.sock");
	}
	notify_init(s);
	struct sockaddr_un addr = { .sun_family = AF_UNIX };
	if (strlen(s->ipc_path) >= sizeof(addr.sun_path)) {
		return false;
	}
	strcpy(addr.sun_path, s->ipc_path);
	unlink(s->ipc_path);
	int fd = socket(AF_UNIX, SOCK_STREAM | SOCK_CLOEXEC | SOCK_NONBLOCK, 0);
	if (fd < 0) {
		return false;
	}
	mode_t old = umask(0077);
	int rc = bind(fd, (struct sockaddr *)&addr, sizeof(addr));
	umask(old);
	if (rc != 0 || listen(fd, 16) != 0) {
		close(fd);
		return false;
	}
	chmod(s->ipc_path, 0600);
	s->ipc_fd = fd;
	s->ipc_source = wl_event_loop_add_fd(s->loop, fd, WL_EVENT_READABLE, ipc_accept, s);
	return true;
}

void ipc_finish(struct server *s) {
	struct ipc_client *c, *tmp;
	wl_list_for_each_safe(c, tmp, &s->ipc_clients, link) {
		client_destroy(c);
	}
	if (s->notify_source) {
		wl_event_source_remove(s->notify_source);
		close(s->notify_fd);
		unlink(s->notify_path);
	}
	if (s->ipc_source) {
		wl_event_source_remove(s->ipc_source);
		close(s->ipc_fd);
		unlink(s->ipc_path);
	}
}
