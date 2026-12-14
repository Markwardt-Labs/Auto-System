#define _GNU_SOURCE
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <wlr/util/log.h>
#include <xcb/xcb.h>
#include <xcb/xcb_icccm.h>

#include "server.h"

/* wlroots destroys the surface tree by itself when the surface goes first, so the view must forget it then. */
static void xw_content_destroy(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, content_destroy);
	wl_list_remove(&v->content_destroy.link);
	v->content = NULL;
}

static void xw_map(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, map);
	struct server *s = v->server;
	struct wlr_xwayland_surface *x = v->xsurf;
	v->mapped = true;
	view_mark_dirty(v);
	v->override_redirect = x->override_redirect;
	if (!v->content) {
		v->content = wlr_scene_subsurface_tree_create(v->tree, x->surface);
		v->content->node.data = v;
		v->content_destroy.notify = xw_content_destroy;
		wl_signal_add(&v->content->node.events.destroy, &v->content_destroy);
	}
	v->geo.x = x->x;
	v->geo.y = x->y;
	v->geo.width = x->width;
	v->geo.height = x->height;
	if (v->override_redirect) {
		wlr_scene_node_set_position(&v->tree->node, x->x, x->y);
		wlr_scene_node_raise_to_top(&v->tree->node);
		return;
	}
	view_update_title(v);
	free(v->app_id);
	v->app_id = strdup(x->class ? x->class : "");
	v->pid = x->pid;
	v->is_dialog = x->parent != NULL;
	if (x->size_hints && (x->size_hints->flags & XCB_ICCCM_SIZE_HINT_P_MIN_SIZE)
			&& (x->size_hints->flags & XCB_ICCCM_SIZE_HINT_P_MAX_SIZE)
			&& x->size_hints->min_width == x->size_hints->max_width
			&& x->size_hints->min_height == x->size_hints->max_height) {
		v->is_dialog = true;
	}
	v->has_ssd = x->decorations == WLR_XWAYLAND_SURFACE_DECORATIONS_ALL;
	v->initialized = true;
	view_default_placement(v);
	view_register_mapped(v);
	if (x->fullscreen) {
		view_set_fullscreen(v, true);
	}
	if (s->cfg.focus_new_windows) {
		mode_focus_view(s, v);
	} else {
		view_focus(v);
	}
}

static void xw_unmap(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, unmap);
	struct server *s = v->server;
	v->mapped = false;
	if (s->grabbed == v) {
		input_cancel_grab(v);
	}
	if (v->override_redirect) {
		return;
	}
	decor_update(v);
	view_register_unmapped(v);
	mode_view_gone(s, v);
}

static void xw_commit(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, commit);
	if (v->mapped) {
		view_mark_dirty(v);
	}
}

static void xw_associate(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, associate);
	v->map.notify = xw_map;
	wl_signal_add(&v->xsurf->surface->events.map, &v->map);
	v->unmap.notify = xw_unmap;
	wl_signal_add(&v->xsurf->surface->events.unmap, &v->unmap);
	v->commit.notify = xw_commit;
	wl_signal_add(&v->xsurf->surface->events.commit, &v->commit);
}

static void xw_dissociate(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, dissociate);
	wl_list_remove(&v->map.link);
	wl_list_remove(&v->unmap.link);
	wl_list_remove(&v->commit.link);
	if (v->content) {
		wlr_scene_node_destroy(&v->content->node);
	}
}

static void xw_destroy(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, destroy);
	struct server *s = v->server;
	wl_list_remove(&v->destroy.link);
	wl_list_remove(&v->request_configure.link);
	wl_list_remove(&v->request_move.link);
	wl_list_remove(&v->request_resize.link);
	wl_list_remove(&v->request_maximize.link);
	wl_list_remove(&v->request_fullscreen.link);
	wl_list_remove(&v->request_activate.link);
	wl_list_remove(&v->associate.link);
	wl_list_remove(&v->dissociate.link);
	wl_list_remove(&v->set_title.link);
	wl_list_remove(&v->set_class.link);
	wl_list_remove(&v->set_geometry.link);
	wl_list_remove(&v->set_decorations.link);
	view_destroy_common(v);
	wlr_scene_node_destroy(&v->tree->node);
	v->xsurf->data = NULL;
	free(v);
	mode_refocus(s);
}

static void xw_request_configure(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_configure);
	struct wlr_xwayland_surface_configure_event *e = data;
	if (!v->mapped || v->override_redirect) {
		wlr_xwayland_surface_configure(v->xsurf, e->x, e->y, e->width, e->height);
		if (v->override_redirect) {
			wlr_scene_node_set_position(&v->tree->node, e->x, e->y);
		}
		return;
	}
	if (v->maximized || v->fullscreen || v->role != ROLE_NORMAL) {
		wlr_xwayland_surface_configure(v->xsurf, v->geo.x, v->geo.y, v->geo.width, v->geo.height);
		return;
	}
	view_set_box(v, v->geo.x, v->geo.y, e->width, e->height);
}

static void xw_request_move(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_move);
	input_begin_move(v);
}

static void xw_request_resize(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_resize);
	struct wlr_xwayland_resize_event *e = data;
	input_begin_resize(v, e->edges);
}

static void xw_request_maximize(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_maximize);
	if (v->mapped && !v->override_redirect) {
		view_set_maximized(v, v->xsurf->maximized_vert && v->xsurf->maximized_horz);
	}
}

static void xw_request_fullscreen(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_fullscreen);
	if (v->mapped && !v->override_redirect) {
		view_set_fullscreen(v, v->xsurf->fullscreen);
	}
}

static void xw_request_activate(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, request_activate);
	if (v->mapped && !v->override_redirect) {
		mode_focus_view(v->server, v);
	}
}

static void xw_set_title(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_title);
	if (!v->override_redirect) {
		view_update_title(v);
	}
}

static void xw_set_class(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_class);
	free(v->app_id);
	v->app_id = strdup(v->xsurf->class ? v->xsurf->class : "");
}

static void xw_set_geometry(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_geometry);
	if (v->override_redirect) {
		wlr_scene_node_set_position(&v->tree->node, v->xsurf->x, v->xsurf->y);
	}
}

static void xw_set_decorations(struct wl_listener *listener, void *data) {
	struct view *v = wl_container_of(listener, v, set_decorations);
	if (v->mapped && !v->override_redirect) {
		view_set_ssd(v, v->xsurf->decorations == WLR_XWAYLAND_SURFACE_DECORATIONS_ALL);
	}
}

static void xw_new_surface(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, xw_new_surface);
	struct wlr_xwayland_surface *x = data;
	struct view *v = view_new(s, VIEW_X11);
	v->xsurf = x;
	v->pid = x->pid;
	v->uid = geteuid();
	v->tree = wlr_scene_tree_create(s->layer_views);
	v->tree->node.data = v;
	v->title = strdup("");
	v->app_id = strdup("");
	x->data = v;

	v->destroy.notify = xw_destroy;
	wl_signal_add(&x->events.destroy, &v->destroy);
	v->request_configure.notify = xw_request_configure;
	wl_signal_add(&x->events.request_configure, &v->request_configure);
	v->request_move.notify = xw_request_move;
	wl_signal_add(&x->events.request_move, &v->request_move);
	v->request_resize.notify = xw_request_resize;
	wl_signal_add(&x->events.request_resize, &v->request_resize);
	v->request_maximize.notify = xw_request_maximize;
	wl_signal_add(&x->events.request_maximize, &v->request_maximize);
	v->request_fullscreen.notify = xw_request_fullscreen;
	wl_signal_add(&x->events.request_fullscreen, &v->request_fullscreen);
	v->request_activate.notify = xw_request_activate;
	wl_signal_add(&x->events.request_activate, &v->request_activate);
	v->associate.notify = xw_associate;
	wl_signal_add(&x->events.associate, &v->associate);
	v->dissociate.notify = xw_dissociate;
	wl_signal_add(&x->events.dissociate, &v->dissociate);
	v->set_title.notify = xw_set_title;
	wl_signal_add(&x->events.set_title, &v->set_title);
	v->set_class.notify = xw_set_class;
	wl_signal_add(&x->events.set_class, &v->set_class);
	v->set_geometry.notify = xw_set_geometry;
	wl_signal_add(&x->events.set_geometry, &v->set_geometry);
	v->set_decorations.notify = xw_set_decorations;
	wl_signal_add(&x->events.set_decorations, &v->set_decorations);
}

/* Applications run as another user, and X11 only lets the server's own user connect unless others are listed. */
static void allow_x11_user(struct server *s) {
	const char *user = s->cfg.x11_allow_user;
	if (!user[0]) {
		return;
	}
	xcb_connection_t *conn = xcb_connect(s->xwayland->display_name, NULL);
	if (xcb_connection_has_error(conn)) {
		wlr_log(WLR_ERROR, "cannot connect to XWayland to allow user %s", user);
		xcb_disconnect(conn);
		return;
	}
	uint8_t address[160];
	size_t len = 0;
	memcpy(address, "localuser", 9);
	len = 9;
	address[len++] = 0;
	size_t user_len = strlen(user);
	memcpy(address + len, user, user_len);
	len += user_len;
	xcb_void_cookie_t cookie = xcb_change_hosts_checked(conn, XCB_HOST_MODE_INSERT, XCB_FAMILY_SERVER_INTERPRETED, (uint16_t)len, address);
	xcb_generic_error_t *error = xcb_request_check(conn, cookie);
	if (error) {
		wlr_log(WLR_ERROR, "could not allow X11 user %s (error %d)", user, error->error_code);
		free(error);
	} else {
		wlr_log(WLR_INFO, "allowed X11 clients of user %s", user);
	}
	xcb_disconnect(conn);
}

void xwl_kill_client(struct server *s, uint32_t window) {
	if (!s->xwayland) {
		return;
	}
	xcb_connection_t *conn = xcb_connect(s->xwayland->display_name, NULL);
	if (!xcb_connection_has_error(conn)) {
		xcb_kill_client(conn, window);
		xcb_flush(conn);
	}
	xcb_disconnect(conn);
}

static void xw_ready(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, xw_ready);
	allow_x11_user(s);
	wlr_xwayland_set_seat(s->xwayland, s->seat);
	wlr_log(WLR_INFO, "XWayland ready on %s", s->xwayland->display_name);
}

void xwl_init(struct server *s) {
	s->xwayland = wlr_xwayland_create(s->display, s->compositor, false);
	if (!s->xwayland) {
		wlr_log(WLR_ERROR, "failed to start XWayland");
		return;
	}
	s->xw_ready.notify = xw_ready;
	wl_signal_add(&s->xwayland->events.ready, &s->xw_ready);
	s->xw_new_surface.notify = xw_new_surface;
	wl_signal_add(&s->xwayland->events.new_surface, &s->xw_new_surface);
	setenv("DISPLAY", s->xwayland->display_name, true);
}
