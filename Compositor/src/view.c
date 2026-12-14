#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <wlr/types/wlr_xdg_activation_v1.h>
#include <wlr/util/log.h>

#include "server.h"

struct deco_ref {
	struct view *view;
	struct wlr_xdg_toplevel_decoration_v1 *deco;
	struct wl_listener request_mode;
	struct wl_listener destroy;
};

static bool match_role(const char *text, enum view_role *role, char *output_name, size_t size) {
	if (!text) {
		return false;
	}
	if (!strcmp(text, "auto-system.control")) {
		*role = ROLE_CONTROL;
		return true;
	}
	if (!strncmp(text, "auto-system.overview.", 21)) {
		*role = ROLE_OVERVIEW;
		snprintf(output_name, size, "%s", text + 21);
		return true;
	}
	if (!strcmp(text, "auto-system.activity")) {
		*role = ROLE_ACTIVITY;
		return true;
	}
	if (!strncmp(text, "auto-system.query.", 18)) {
		*role = ROLE_QUERY;
		snprintf(output_name, size, "%s", text + 18);
		return true;
	}
	return false;
}

struct wlr_surface *view_surface(struct view *v) {
	if (v->kind == VIEW_XDG) {
		return v->xdg->base->surface;
	}
	return v->xsurf ? v->xsurf->surface : NULL;
}

int view_deco_height(struct view *v) {
	if (v->has_ssd && !v->fullscreen && v->role == ROLE_NORMAL && !v->override_redirect) {
		return v->server->cfg.title_height;
	}
	return 0;
}

bool view_close_only(struct view *v) {
	return v->app_id && !strcmp(v->app_id, "auto-system-signin");
}

void view_outer_box(struct view *v, struct wlr_box *box) {
	int th = view_deco_height(v);
	box->x = v->geo.x;
	box->y = v->geo.y - th;
	box->width = v->geo.width;
	box->height = v->geo.height + th;
}

struct output *view_output(struct view *v) {
	struct server *s = v->server;
	struct wlr_box b;
	view_outer_box(v, &b);
	struct output *o = output_at(s, b.x + b.width / 2.0, b.y + b.height / 2.0);
	if (!o) {
		o = output_primary(s);
	}
	return o;
}

struct view *view_by_id(struct server *s, uint32_t id) {
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->id == id) {
			return v;
		}
	}
	return NULL;
}

struct view *view_from_surface(struct server *s, struct wlr_surface *surface) {
	if (!surface) {
		return NULL;
	}
	struct wlr_surface *root = wlr_surface_get_root_surface(surface);
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (view_surface(v) == root) {
			return v;
		}
	}
	return NULL;
}

struct view *view_top_normal(struct server *s) {
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role == ROLE_NORMAL && v->mapped && !v->override_redirect) {
			return v;
		}
	}
	return NULL;
}

json_object *view_to_json(struct view *v) {
	json_object *j = json_object_new_object();
	struct output *o = view_output(v);
	json_object_object_add(j, "id", json_object_new_int64(v->id));
	json_object_object_add(j, "title", json_object_new_string(v->title ? v->title : ""));
	json_object_object_add(j, "app_id", json_object_new_string(v->app_id ? v->app_id : ""));
	json_object_object_add(j, "pid", json_object_new_int(v->pid));
	json_object_object_add(j, "uid", json_object_new_int(v->uid));
	json_object_object_add(j, "kind", json_object_new_string(v->kind == VIEW_XDG ? "wayland" : "x11"));
	const char *role = v->role == ROLE_CONTROL ? "control" : v->role == ROLE_OVERVIEW ? "overview" : v->role == ROLE_QUERY ? "query" : v->role == ROLE_ACTIVITY ? "activity" : "normal";
	json_object_object_add(j, "role", json_object_new_string(role));
	json_object_object_add(j, "x", json_object_new_int(v->geo.x));
	json_object_object_add(j, "y", json_object_new_int(v->geo.y));
	json_object_object_add(j, "width", json_object_new_int(v->geo.width));
	json_object_object_add(j, "height", json_object_new_int(v->geo.height));
	json_object_object_add(j, "output", json_object_new_string(o ? o->wlr_output->name : ""));
	json_object_object_add(j, "maximized", json_object_new_boolean(v->maximized));
	json_object_object_add(j, "fullscreen", json_object_new_boolean(v->fullscreen));
	json_object_object_add(j, "focused", json_object_new_boolean(v->server->focused == v));
	json_object_object_add(j, "mapped", json_object_new_boolean(v->mapped));
	json_object_object_add(j, "decorated", json_object_new_boolean(v->has_ssd));
	json_object_object_add(j, "thumb_seq", json_object_new_int64(v->thumb_seq));
	return j;
}

static void view_state_changed(struct view *v) {
	if (v->in_list) {
		ipc_emit_window(v->server, "window_changed", v);
	}
}

void view_mark_dirty(struct view *v) {
	v->dirty = true;
}

void view_set_box(struct view *v, int x, int y, int w, int h) {
	v->geo.x = x;
	v->geo.y = y;
	w = w > VIEW_MAX_SIZE ? VIEW_MAX_SIZE : w;
	h = h > VIEW_MAX_SIZE ? VIEW_MAX_SIZE : h;
	if (w > 0 && h > 0) {
		v->geo.width = w;
		v->geo.height = h;
	}
	wlr_scene_node_set_position(&v->tree->node, x, y);
	if (v->kind == VIEW_XDG) {
		if (w > 0 && h > 0) {
			wlr_xdg_toplevel_set_size(v->xdg, w, h);
		}
	} else if (v->xsurf) {
		wlr_xwayland_surface_configure(v->xsurf, x, y, v->geo.width > 0 ? v->geo.width : 1,
			v->geo.height > 0 ? v->geo.height : 1);
	}
	decor_update(v);
}

void view_move(struct view *v, int x, int y) {
	v->geo.x = x;
	v->geo.y = y;
	wlr_scene_node_set_position(&v->tree->node, x, y);
	if (v->kind == VIEW_X11 && v->xsurf) {
		wlr_xwayland_surface_configure(v->xsurf, x, y, v->geo.width, v->geo.height);
	}
	view_state_changed(v);
}

static void apply_states(struct view *v) {
	if (v->kind == VIEW_XDG) {
		wlr_xdg_toplevel_set_maximized(v->xdg, v->maximized || v->role == ROLE_CONTROL || v->role == ROLE_OVERVIEW);
		wlr_xdg_toplevel_set_fullscreen(v->xdg, v->fullscreen || v->role == ROLE_OVERVIEW);
	} else if (v->xsurf) {
		wlr_xwayland_surface_set_maximized(v->xsurf, v->maximized);
		wlr_xwayland_surface_set_fullscreen(v->xsurf, v->fullscreen);
	}
}

void view_refit(struct view *v) {
	struct server *s = v->server;
	struct wlr_box ob;
	struct output *o = NULL;
	if (v->override_redirect) {
		return;
	}
	switch (v->role) {
	case ROLE_CONTROL:
		o = output_primary(s);
		if (!o) {
			return;
		}
		output_box(o, &ob);
		v->maximized = true;
		apply_states(v);
		view_set_box(v, ob.x, ob.y, ob.width, ob.height);
		break;
	case ROLE_OVERVIEW:
		o = output_by_name(s, v->output_name);
		if (!o) {
			return;
		}
		output_box(o, &ob);
		v->fullscreen = true;
		apply_states(v);
		view_set_box(v, ob.x, ob.y, ob.width, ob.height);
		break;
	case ROLE_QUERY:
		o = output_by_name(s, v->output_name);
		if (!o) {
			return;
		}
		output_box(o, &ob);
		apply_states(v);
		view_set_box(v, ob.x + (ob.width - 800) / 2, ob.y + ob.height * 28 / 100, 800, 76);
		break;
	case ROLE_ACTIVITY:
		o = output_primary(s);
		if (!o) {
			return;
		}
		output_box(o, &ob);
		apply_states(v);
		view_set_box(v, ob.x + ob.width - v->geo.width - 16, ob.y + ob.height - v->geo.height - 16, v->geo.width, v->geo.height);
		break;
	case ROLE_NORMAL:
		o = view_output(v);
		if (!o) {
			return;
		}
		output_box(o, &ob);
		if (v->fullscreen) {
			apply_states(v);
			view_set_box(v, ob.x, ob.y, ob.width, ob.height);
		} else if (v->maximized) {
			int th = view_deco_height(v);
			apply_states(v);
			view_set_box(v, ob.x, ob.y + th, ob.width, ob.height - th);
		}
		break;
	}
}

void view_set_maximized(struct view *v, bool maximized) {
	if (v->role != ROLE_NORMAL || (maximized && view_close_only(v))) {
		apply_states(v);
		return;
	}
	if (maximized == v->maximized && !v->fullscreen) {
		apply_states(v);
		return;
	}
	if (maximized) {
		if (!v->has_restore && !v->fullscreen) {
			v->restore = v->geo;
			v->has_restore = true;
		}
		v->maximized = true;
		view_refit(v);
	} else {
		v->maximized = false;
		struct output *o = view_output(v);
		struct wlr_box ob = {0};
		if (o) {
			output_box(o, &ob);
		}
		struct wlr_box r = v->restore;
		if (!v->has_restore || r.width <= 0 || r.height <= 0) {
			r.width = ob.width * 7 / 10;
			r.height = ob.height * 7 / 10;
			r.x = ob.x + (ob.width - r.width) / 2;
			r.y = ob.y + (ob.height - r.height) / 2 + view_deco_height(v);
		}
		v->has_restore = false;
		apply_states(v);
		view_set_box(v, r.x, r.y, r.width, r.height);
	}
	view_state_changed(v);
}

void view_snap(struct view *v, int dx, int dy) {
	if (v->role != ROLE_NORMAL || view_close_only(v) || v->fullscreen || v->override_redirect || !v->mapped) {
		return;
	}
	if (dy < 0) {
		view_set_maximized(v, true);
		return;
	}
	if (dy > 0) {
		if (v->maximized || v->has_restore) {
			view_set_maximized(v, false);
		}
		return;
	}
	struct output *o = view_output(v);
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	if (!v->has_restore && !v->maximized) {
		v->restore = v->geo;
		v->has_restore = true;
	}
	v->maximized = false;
	int th = view_deco_height(v);
	int width = ob.width / 2;
	int x = dx < 0 ? ob.x : ob.x + ob.width - width;
	apply_states(v);
	view_set_box(v, x, ob.y + th, width, ob.height - th);
	view_state_changed(v);
}

void view_set_fullscreen(struct view *v, bool fullscreen) {
	if (v->role != ROLE_NORMAL) {
		apply_states(v);
		return;
	}
	if (fullscreen == v->fullscreen) {
		apply_states(v);
		return;
	}
	if (fullscreen) {
		if (!v->has_restore && !v->maximized) {
			v->restore = v->geo;
			v->has_restore = true;
		}
		v->fullscreen = true;
		view_refit(v);
		wlr_scene_node_raise_to_top(&v->tree->node);
	} else {
		v->fullscreen = false;
		if (v->maximized) {
			view_refit(v);
		} else {
			struct wlr_box r = v->restore;
			v->has_restore = false;
			apply_states(v);
			if (r.width > 0 && r.height > 0) {
				view_set_box(v, r.x, r.y, r.width, r.height);
			}
		}
	}
	decor_update(v);
	view_state_changed(v);
}

void view_close(struct view *v) {
	if (v->kind == VIEW_XDG) {
		wlr_xdg_toplevel_send_close(v->xdg);
	} else if (v->xsurf) {
		wlr_xwayland_surface_close(v->xsurf);
	}
}

void view_kill(struct view *v) {
	if (v->kind == VIEW_XDG) {
		struct wl_client *client = wl_resource_get_client(v->xdg->base->resource);
		wl_client_destroy(client);
	} else if (v->xsurf) {
		xwl_kill_client(v->server, v->xsurf->window_id);
	}
}

void view_update_query_visibility(struct server *s) {
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role == ROLE_QUERY) {
			bool show = s->query_open && !strcmp(v->output_name, s->query_output);
			wlr_scene_node_set_enabled(&v->tree->node, show);
		}
	}
}

void view_focus(struct view *v) {
	struct server *s = v->server;
	if (v->role != ROLE_NORMAL || v->override_redirect || !v->mapped) {
		return;
	}
	struct view *prev = s->focused;
	s->focused = v;
	wlr_scene_node_raise_to_top(&v->tree->node);
	if (v->in_list) {
		wl_list_remove(&v->link);
		wl_list_insert(&s->views, &v->link);
	}
	if (s->mode == MODE_APP) {
		seat_focus_view(s, v);
	}
	if (prev && prev != v) {
		decor_update(prev);
	}
	decor_update(v);
	if (prev != v) {
		json_object *ev = json_object_new_object();
		json_object_object_add(ev, "event", json_object_new_string("focus_changed"));
		json_object_object_add(ev, "window_id", json_object_new_int64(v->id));
		ipc_broadcast(s, ev);
	}
}

void view_unfocus_all(struct server *s) {
	struct view *prev = s->focused;
	s->focused = NULL;
	if (prev) {
		decor_update(prev);
	}
}

void view_update_title(struct view *v) {
	free(v->title);
	const char *t = NULL;
	if (v->kind == VIEW_XDG) {
		t = v->xdg->title;
	} else if (v->xsurf) {
		t = v->xsurf->title;
	}
	v->title = strdup(t ? t : "");
	decor_update(v);
	view_state_changed(v);
}

void view_set_ssd(struct view *v, bool ssd) {
	if (ssd == v->has_ssd) {
		return;
	}
	v->has_ssd = ssd;
	if (v->deco_obj) {
		wlr_xdg_toplevel_decoration_v1_set_mode(v->deco_obj,
			ssd ? WLR_XDG_TOPLEVEL_DECORATION_V1_MODE_SERVER_SIDE : WLR_XDG_TOPLEVEL_DECORATION_V1_MODE_CLIENT_SIDE);
	}
	if (v->maximized) {
		view_refit(v);
	} else if (ssd) {
		/* Keep the content where it is; the bar sits above it. */
	}
	decor_update(v);
}

void view_classify(struct view *v) {
	struct server *s = v->server;
	if (v->initialized && v->mapped) {
		return;
	}
	enum view_role role = ROLE_NORMAL;
	if (v->kind == VIEW_XDG && v->uid == geteuid()) {
		if (!match_role(v->app_id, &role, v->output_name, sizeof(v->output_name))) {
			match_role(v->title, &role, v->output_name, sizeof(v->output_name));
		}
	}
	if (role != v->role || !v->initialized) {
		v->role = role;
		struct wlr_scene_tree *layer = s->layer_views;
		if (role == ROLE_CONTROL) {
			layer = s->layer_control;
		} else if (role == ROLE_OVERVIEW) {
			layer = s->layer_overview;
		} else if (role == ROLE_QUERY) {
			layer = s->layer_query;
		} else if (role == ROLE_ACTIVITY) {
			layer = s->layer_activity;
		}
		wlr_scene_node_reparent(&v->tree->node, layer);
		if (role != ROLE_NORMAL) {
			view_set_ssd(v, false);
		}
	}
	v->initialized = true;
}

static void deco_apply(struct deco_ref *d);

static void view_initial_configure(struct view *v) {
	struct server *s = v->server;
	struct wlr_box ob = {0};
	struct output *o = NULL;
	if (v->role == ROLE_CONTROL) {
		o = output_primary(s);
	} else if (v->role == ROLE_OVERVIEW || v->role == ROLE_QUERY) {
		o = output_by_name(s, v->output_name);
	} else {
		struct output *c = output_at(s, s->cursor->x, s->cursor->y);
		o = c ? c : output_primary(s);
	}
	if (o) {
		output_box(o, &ob);
	}
	if (v->role == ROLE_CONTROL) {
		wlr_xdg_toplevel_set_maximized(v->xdg, true);
		wlr_xdg_toplevel_set_size(v->xdg, ob.width, ob.height);
	} else if (v->role == ROLE_OVERVIEW) {
		wlr_xdg_toplevel_set_fullscreen(v->xdg, true);
		wlr_xdg_toplevel_set_size(v->xdg, ob.width, ob.height);
	} else if (v->role == ROLE_QUERY) {
		wlr_xdg_toplevel_set_size(v->xdg, 800, 76);
	} else if (v->role == ROLE_ACTIVITY) {
		wlr_xdg_toplevel_set_size(v->xdg, 0, 0);
	} else if (!v->is_dialog && s->cfg.default_maximize && o) {
		int th = view_deco_height(v);
		wlr_xdg_toplevel_set_maximized(v->xdg, true);
		wlr_xdg_toplevel_set_size(v->xdg, ob.width, ob.height - th);
	} else {
		wlr_xdg_toplevel_set_size(v->xdg, 0, 0);
	}
}

void view_default_placement(struct view *v) {
	struct server *s = v->server;
	struct output *o = output_at(s, s->cursor->x, s->cursor->y);
	if (!o) {
		o = output_primary(s);
	}
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	if (!v->is_dialog && !view_close_only(v) && s->cfg.default_maximize) {
		v->maximized = true;
		v->geo.x = ob.x;
		v->geo.y = ob.y;
		view_refit(v);
		return;
	}
	int w = v->geo.width > 0 ? v->geo.width : 800;
	int h = v->geo.height > 0 ? v->geo.height : 600;
	int th = view_deco_height(v);
	int x = ob.x + (ob.width - w) / 2;
	int y = ob.y + (ob.height - h - th) / 2 + th;
	view_set_box(v, x, y, w, h);
}

void view_register_mapped(struct view *v) {
	struct server *s = v->server;
	if (v->in_list) {
		return;
	}
	wl_list_insert(&s->views, &v->link);
	v->in_list = true;
	if (v->role == ROLE_CONTROL || v->role == ROLE_NORMAL) {
		splash_hide(s);
	}
	ipc_emit_window(s, "window_opened", v);
}

void view_register_unmapped(struct view *v) {
	struct server *s = v->server;
	if (!v->in_list) {
		return;
	}
	wl_list_remove(&v->link);
	v->in_list = false;
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("window_closed"));
	json_object_object_add(ev, "window_id", json_object_new_int64(v->id));
	ipc_broadcast(s, ev);
}

/* The toplevel can go before its decoration (a killed client), so the decoration must not keep the view. */
static void deco_detach(struct view *v) {
	struct deco_ref *d = v->decoration;
	if (!d) {
		return;
	}
	wl_list_remove(&d->request_mode.link);
	wl_list_remove(&d->destroy.link);
	free(d);
	v->decoration = NULL;
	v->deco_obj = NULL;
}

void view_destroy_common(struct view *v) {
	struct server *s = v->server;
	if (s->grabbed == v) {
		input_cancel_grab(v);
	}
	if (s->focused == v) {
		s->focused = NULL;
	}
	if (s->return_view == v) {
		s->return_view = NULL;
	}
	if (s->keyboard_view == v) {
		s->keyboard_view = NULL;
	}
	if (s->last_click_view == v) {
		s->last_click_view = NULL;
	}
	if (v->in_list) {
		view_register_unmapped(v);
	}
	deco_detach(v);
	decor_destroy(v);
	free(v->title);
	free(v->app_id);
	free(v->deco_title);
	v->title = v->app_id = v->deco_title = NULL;
}

struct view *view_new(struct server *s, enum view_kind kind) {
	struct view *v = calloc(1, sizeof(*v));
	v->server = s;
	v->kind = kind;
	v->role = ROLE_NORMAL;
	v->id = ++s->next_view_id;
	return v;
}

static void xdg_map(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, map);
	struct server *s = v->server;
	v->mapped = true;
	view_mark_dirty(v);
	view_update_title(v);
	free(v->app_id);
	v->app_id = strdup(v->xdg->app_id ? v->xdg->app_id : "");
	struct wlr_box g;
	wlr_xdg_surface_get_geometry(v->xdg->base, &g);
	if (g.width > 0 && g.height > 0) {
		v->geo.width = g.width;
		v->geo.height = g.height;
	}
	if (v->role == ROLE_NORMAL) {
		view_default_placement(v);
		view_register_mapped(v);
		if (s->cfg.focus_new_windows || view_is_rescue(v)) {
			mode_focus_view(s, v);
		} else {
			view_focus(v);
		}
	} else {
		view_register_mapped(v);
		view_refit(v);
		mode_refocus(s);
	}
}

static void xdg_unmap(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, unmap);
	struct server *s = v->server;
	v->mapped = false;
	if (s->grabbed == v) {
		input_cancel_grab(v);
	}
	decor_update(v);
	view_register_unmapped(v);
	mode_view_gone(s, v);
}

static void xdg_commit(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, commit);
	if (v->xdg->base->initial_commit) {
		view_classify(v);
		view_initial_configure(v);
		/* A decoration asked for before now could not be answered yet. */
		if (v->decoration) {
			deco_apply(v->decoration);
		}
		return;
	}
	if (!v->mapped) {
		return;
	}
	struct wlr_box g;
	wlr_xdg_surface_get_geometry(v->xdg->base, &g);
	if (g.width > 0 && g.height > 0 && (g.width != v->geo.width || g.height != v->geo.height)) {
		v->geo.width = g.width;
		v->geo.height = g.height;
		decor_update(v);
		view_state_changed(v);
		if (v->role == ROLE_ACTIVITY) {
			view_refit(v);
		}
	}
	view_mark_dirty(v);
}

static void forget_popup_trees(struct wlr_xdg_surface *surface) {
	struct wlr_xdg_popup *popup;
	wl_list_for_each(popup, &surface->popups, link) {
		forget_popup_trees(popup->base);
		popup->base->data = NULL;
	}
}

static void xdg_destroy(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, destroy);
	wl_list_remove(&v->map.link);
	wl_list_remove(&v->unmap.link);
	wl_list_remove(&v->commit.link);
	wl_list_remove(&v->destroy.link);
	wl_list_remove(&v->request_move.link);
	wl_list_remove(&v->request_resize.link);
	wl_list_remove(&v->request_maximize.link);
	wl_list_remove(&v->request_fullscreen.link);
	wl_list_remove(&v->set_title.link);
	wl_list_remove(&v->set_app_id.link);
	wl_list_remove(&v->set_parent.link);
	struct server *s = v->server;
	view_destroy_common(v);
	forget_popup_trees(v->xdg->base);
	v->xdg->base->data = NULL;
	/* wlroots destroys only the surface tree inside this one, when the xdg surface goes. */
	wlr_scene_node_destroy(&v->tree->node);
	free(v);
	mode_refocus(s);
}

static void xdg_request_move(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_move);
	if (v->role == ROLE_NORMAL) {
		input_begin_move(v);
	}
}

static void xdg_request_resize(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_resize);
	struct wlr_xdg_toplevel_resize_event *event = data;
	if (v->role == ROLE_NORMAL) {
		input_begin_resize(v, event->edges);
	}
}

static void xdg_request_maximize(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_maximize);
	if (!v->xdg->base->initialized) {
		return;
	}
	if (v->role == ROLE_NORMAL) {
		view_set_maximized(v, v->xdg->requested.maximized);
	} else {
		wlr_xdg_surface_schedule_configure(v->xdg->base);
	}
}

static void xdg_request_fullscreen(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_fullscreen);
	if (!v->xdg->base->initialized) {
		return;
	}
	if (v->role == ROLE_NORMAL) {
		view_set_fullscreen(v, v->xdg->requested.fullscreen);
	} else {
		wlr_xdg_surface_schedule_configure(v->xdg->base);
	}
}

static void xdg_set_title(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_title);
	view_update_title(v);
	if (!v->mapped) {
		view_classify(v);
	}
}

static void xdg_set_app_id(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_app_id);
	free(v->app_id);
	v->app_id = strdup(v->xdg->app_id ? v->xdg->app_id : "");
	if (!v->mapped) {
		view_classify(v);
	}
	if (v->in_list) {
		ipc_emit_window(v->server, "window_changed", v);
	}
}

static void xdg_set_parent(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_parent);
	v->is_dialog = v->xdg->parent != NULL;
}

void server_new_xdg_toplevel(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_xdg_toplevel);
	struct wlr_xdg_toplevel *xdg = data;

	struct view *v = view_new(s, VIEW_XDG);
	v->xdg = xdg;
	struct wl_client *client = wl_resource_get_client(xdg->resource);
	pid_t pid = 0;
	uid_t uid = 0;
	gid_t gid = 0;
	wl_client_get_credentials(client, &pid, &uid, &gid);
	v->pid = pid;
	v->uid = uid;
	v->tree = wlr_scene_tree_create(s->layer_views);
	v->tree->node.data = v;
	v->content = wlr_scene_xdg_surface_create(v->tree, xdg->base);
	v->content->node.data = v;
	xdg->base->data = v->content;
	v->title = strdup("");
	v->app_id = strdup("");
	v->is_dialog = xdg->parent != NULL;

	v->map.notify = xdg_map;
	wl_signal_add(&xdg->base->surface->events.map, &v->map);
	v->unmap.notify = xdg_unmap;
	wl_signal_add(&xdg->base->surface->events.unmap, &v->unmap);
	v->commit.notify = xdg_commit;
	wl_signal_add(&xdg->base->surface->events.commit, &v->commit);
	v->destroy.notify = xdg_destroy;
	wl_signal_add(&xdg->events.destroy, &v->destroy);
	v->request_move.notify = xdg_request_move;
	wl_signal_add(&xdg->events.request_move, &v->request_move);
	v->request_resize.notify = xdg_request_resize;
	wl_signal_add(&xdg->events.request_resize, &v->request_resize);
	v->request_maximize.notify = xdg_request_maximize;
	wl_signal_add(&xdg->events.request_maximize, &v->request_maximize);
	v->request_fullscreen.notify = xdg_request_fullscreen;
	wl_signal_add(&xdg->events.request_fullscreen, &v->request_fullscreen);
	v->set_title.notify = xdg_set_title;
	wl_signal_add(&xdg->events.set_title, &v->set_title);
	v->set_app_id.notify = xdg_set_app_id;
	wl_signal_add(&xdg->events.set_app_id, &v->set_app_id);
	v->set_parent.notify = xdg_set_parent;
	wl_signal_add(&xdg->events.set_parent, &v->set_parent);
}

struct popup {
	struct wlr_xdg_popup *xdg_popup;
	struct server *server;
	struct wl_listener commit;
	struct wl_listener destroy;
};

static void popup_commit(struct wl_listener *listener, void *data) {
	struct popup *popup = wl_container_of(listener, popup, commit);
	if (!popup->xdg_popup->base->initial_commit) {
		return;
	}
	struct wlr_xdg_surface *root = wlr_xdg_surface_try_from_wlr_surface(popup->xdg_popup->parent);
	while (root && root->role == WLR_XDG_SURFACE_ROLE_POPUP) {
		root = wlr_xdg_surface_try_from_wlr_surface(root->popup->parent);
	}
	if (root && root->data) {
		struct wlr_scene_tree *tree = root->data;
		struct view *v = tree->node.data;
		struct output *o = v ? view_output(v) : NULL;
		if (o) {
			struct wlr_box ob;
			output_box(o, &ob);
			struct wlr_box rel = { ob.x - v->geo.x, ob.y - v->geo.y, ob.width, ob.height };
			wlr_xdg_popup_unconstrain_from_box(popup->xdg_popup, &rel);
		}
	}
	wlr_xdg_surface_schedule_configure(popup->xdg_popup->base);
}

static void popup_destroy(struct wl_listener *listener, void *data) {
	struct popup *popup = wl_container_of(listener, popup, destroy);
	wl_list_remove(&popup->commit.link);
	wl_list_remove(&popup->destroy.link);
	free(popup);
}

void server_new_xdg_popup(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_xdg_popup);
	struct wlr_xdg_popup *xdg_popup = data;
	if (!xdg_popup->parent) {
		return;
	}
	struct wlr_xdg_surface *parent = wlr_xdg_surface_try_from_wlr_surface(xdg_popup->parent);
	if (!parent || !parent->data) {
		return;
	}
	struct popup *popup = calloc(1, sizeof(*popup));
	popup->xdg_popup = xdg_popup;
	popup->server = s;
	struct wlr_scene_tree *parent_tree = parent->data;
	xdg_popup->base->data = wlr_scene_xdg_surface_create(parent_tree, xdg_popup->base);
	popup->commit.notify = popup_commit;
	wl_signal_add(&xdg_popup->base->surface->events.commit, &popup->commit);
	popup->destroy.notify = popup_destroy;
	wl_signal_add(&xdg_popup->events.destroy, &popup->destroy);
}

static void deco_apply(struct deco_ref *d) {
	struct view *v = d->view;
	bool ssd = v->role == ROLE_NORMAL;
	v->deco_obj = d->deco;
	wlr_xdg_toplevel_decoration_v1_set_mode(d->deco,
		ssd ? WLR_XDG_TOPLEVEL_DECORATION_V1_MODE_SERVER_SIDE : WLR_XDG_TOPLEVEL_DECORATION_V1_MODE_CLIENT_SIDE);
	view_set_ssd(v, ssd);
}

static void deco_request_mode(struct wl_listener *listener, void *data) {
	struct deco_ref *d = wl_container_of(listener, d, request_mode);
	if (d->view->xdg->base->initialized) {
		deco_apply(d);
	}
}

static void deco_destroy(struct wl_listener *listener, void *data) {
	struct deco_ref *d = wl_container_of(listener, d, destroy);
	d->view->decoration = NULL;
	if (d->view->deco_obj == d->deco) {
		d->view->deco_obj = NULL;
		view_set_ssd(d->view, false);
	}
	wl_list_remove(&d->request_mode.link);
	wl_list_remove(&d->destroy.link);
	free(d);
}

void server_new_deco(struct wl_listener *listener, void *data) {
	struct wlr_xdg_toplevel_decoration_v1 *deco = data;
	struct wlr_scene_tree *tree = deco->toplevel->base->data;
	if (!tree || !tree->node.data) {
		return;
	}
	struct deco_ref *d = calloc(1, sizeof(*d));
	d->view = tree->node.data;
	d->deco = deco;
	d->request_mode.notify = deco_request_mode;
	wl_signal_add(&deco->events.request_mode, &d->request_mode);
	d->destroy.notify = deco_destroy;
	wl_signal_add(&deco->events.destroy, &d->destroy);
	d->view->deco_obj = deco;
	d->view->decoration = d;
	if (deco->toplevel->base->initialized) {
		deco_apply(d);
	} else {
		d->view->has_ssd = d->view->role == ROLE_NORMAL;
	}
}

static void activation_handle(struct wl_listener *listener, void *data) {
	const struct wlr_xdg_activation_v1_request_activate_event *event = data;
	struct server *s = wl_container_of(listener, s, new_xdg_toplevel);
	(void)s;
	(void)event;
}

static struct wl_listener activation_listener = { .notify = activation_handle };

void views_init(struct server *s) {
	s->xdg_shell = wlr_xdg_shell_create(s->display, 6);
	s->new_xdg_toplevel.notify = server_new_xdg_toplevel;
	wl_signal_add(&s->xdg_shell->events.new_toplevel, &s->new_xdg_toplevel);
	s->new_xdg_popup.notify = server_new_xdg_popup;
	wl_signal_add(&s->xdg_shell->events.new_popup, &s->new_xdg_popup);
	s->deco_mgr = wlr_xdg_decoration_manager_v1_create(s->display);
	s->new_deco.notify = server_new_deco;
	wl_signal_add(&s->deco_mgr->events.new_toplevel_decoration, &s->new_deco);
	(void)activation_listener;
}
