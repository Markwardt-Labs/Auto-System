#define _GNU_SOURCE
#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <linux/input-event-codes.h>

#include <wlr/interfaces/wlr_keyboard.h>
#include <wlr/types/wlr_cursor.h>
#include <wlr/types/wlr_cursor_shape_v1.h>
#include <wlr/types/wlr_data_device.h>
#include <wlr/types/wlr_input_device.h>
#include <wlr/types/wlr_pointer.h>
#include <wlr/types/wlr_primary_selection.h>
#include <wlr/types/wlr_primary_selection_v1.h>
#include <wlr/types/wlr_relative_pointer_v1.h>
#include <wlr/util/log.h>

#include "server.h"

static struct wlr_cursor_shape_manager_v1 *shape_manager;

static const struct wlr_keyboard_impl virtual_keyboard_impl = { .name = "autosys-virtual" };

void seat_clear_focus(struct server *s) {
	struct view *prev = s->keyboard_view;
	if (prev) {
		if (prev->kind == VIEW_XDG) {
			wlr_xdg_toplevel_set_activated(prev->xdg, false);
		} else if (prev->xsurf) {
			wlr_xwayland_surface_activate(prev->xsurf, false);
		}
	}
	s->keyboard_view = NULL;
	wlr_seat_keyboard_notify_clear_focus(s->seat);
}

void seat_focus_view(struct server *s, struct view *v) {
	struct wlr_surface *surface = view_surface(v);
	if (!surface || v->override_redirect) {
		return;
	}
	struct wlr_seat *seat = s->seat;
	if (s->keyboard_view == v && seat->keyboard_state.focused_surface == surface) {
		return;
	}
	struct view *prev = s->keyboard_view;
	if (prev && prev != v) {
		if (prev->kind == VIEW_XDG) {
			wlr_xdg_toplevel_set_activated(prev->xdg, false);
		} else if (prev->xsurf) {
			wlr_xwayland_surface_activate(prev->xsurf, false);
		}
	}
	s->keyboard_view = v;
	if (v->kind == VIEW_XDG) {
		wlr_xdg_toplevel_set_activated(v->xdg, true);
	} else if (v->xsurf) {
		wlr_xwayland_surface_activate(v->xsurf, true);
	}
	struct wlr_keyboard *kb = wlr_seat_get_keyboard(seat);
	if (kb) {
		wlr_seat_keyboard_notify_enter(seat, surface, kb->keycodes, kb->num_keycodes, &kb->modifiers);
	} else {
		wlr_seat_keyboard_notify_enter(seat, surface, NULL, 0, NULL);
	}
}

static bool role_visible(struct server *s, struct view *v) {
	if (v->role == ROLE_ACTIVITY) {
		return s->mode != MODE_CONTROL;
	}
	if (v->role == ROLE_QUERY) {
		return s->query_open && !strcmp(v->output_name, s->query_output);
	}
	if (s->query_open) {
		return false;
	}
	switch (s->mode) {
	case MODE_APP:
		return v->role == ROLE_NORMAL;
	case MODE_OVERVIEW:
		return v->role == ROLE_OVERVIEW;
	case MODE_CONTROL:
		if (v->role == ROLE_CONTROL) {
			return true;
		}
		return v->role == ROLE_NORMAL && view_output(v) != output_primary(s);
	case MODE_DESKTOP:
		return false;
	}
	return false;
}

static struct view *view_at(struct server *s, double lx, double ly, struct wlr_surface **surface,
		double *sx, double *sy, enum hit_kind *hit, uint32_t *edges) {
	*surface = NULL;
	*hit = HIT_NONE;
	*edges = 0;
	double nx, ny;
	struct wlr_scene_node *node = wlr_scene_node_at(&s->scene->tree.node, lx, ly, &nx, &ny);
	struct view *under = NULL;
	if (node) {
		struct wlr_scene_node *walk = node;
		while (walk && !walk->data) {
			walk = walk->parent ? &walk->parent->node : NULL;
		}
		under = walk ? walk->data : NULL;
	}

	/* Resize borders and title bars of windows above the one under the pointer. An X11 menu is above all of them and is
	 * not in the list of views. */
	if (s->mode != MODE_OVERVIEW && !(under && under->override_redirect)) {
		struct view *c;
		wl_list_for_each(c, &s->views, link) {
			if (c == under) {
				break;
			}
			if (c->role != ROLE_NORMAL || !c->mapped || !role_visible(s, c)) {
				continue;
			}
			uint32_t e = decor_edges(c, lx, ly);
			if (e) {
				*edges = e;
				*hit = HIT_BORDER;
				return c;
			}
		}
	}

	if (!under) {
		return NULL;
	}
	if (!role_visible(s, under) && !(under->override_redirect && s->mode == MODE_APP)) {
		return NULL;
	}
	if (node->type == WLR_SCENE_NODE_BUFFER) {
		struct wlr_scene_buffer *sb = wlr_scene_buffer_from_node(node);
		struct wlr_scene_surface *ss = wlr_scene_surface_try_from_buffer(sb);
		if (ss) {
			*surface = ss->surface;
			*sx = nx;
			*sy = ny;
			*hit = HIT_SURFACE;
			return under;
		}
		enum hit_kind d = decor_hit(under, lx, ly);
		if (d != HIT_NONE) {
			*hit = d;
			return under;
		}
	}
	return under;
}

static const char *cursor_name_for_edges(uint32_t edges) {
	switch (edges) {
	case WLR_EDGE_TOP: return "n-resize";
	case WLR_EDGE_BOTTOM: return "s-resize";
	case WLR_EDGE_LEFT: return "w-resize";
	case WLR_EDGE_RIGHT: return "e-resize";
	case WLR_EDGE_TOP | WLR_EDGE_LEFT: return "nw-resize";
	case WLR_EDGE_TOP | WLR_EDGE_RIGHT: return "ne-resize";
	case WLR_EDGE_BOTTOM | WLR_EDGE_LEFT: return "sw-resize";
	case WLR_EDGE_BOTTOM | WLR_EDGE_RIGHT: return "se-resize";
	default: return "default";
	}
}

static void update_constraint(struct server *s, struct wlr_surface *surface) {
	struct wlr_pointer_constraint_v1 *c = surface
		? wlr_pointer_constraints_v1_constraint_for_surface(s->constraints, surface, s->seat) : NULL;
	if (c == s->active_constraint) {
		return;
	}
	if (s->active_constraint) {
		wlr_pointer_constraint_v1_send_deactivated(s->active_constraint);
	}
	s->active_constraint = c;
	if (c) {
		wlr_pointer_constraint_v1_send_activated(c);
	}
}

static void stop_grab(struct server *s) {
	s->cursor_mode = CURSOR_PASSTHROUGH;
	s->grabbed = NULL;
}

void input_cancel_grab(struct view *v) {
	if (v->server->grabbed == v) {
		stop_grab(v->server);
	}
}

/* The releases that would end these are not acted on while locked, so nothing of them may survive into it. */
void input_reset(struct server *s) {
	s->super_down = false;
	s->super_dirty = false;
	s->esc_swallowed = false;
	stop_grab(s);
	wlr_seat_pointer_end_grab(s->seat);
	wlr_seat_keyboard_end_grab(s->seat);
}

static void start_move(struct view *v) {
	struct server *s = v->server;
	if (v->role != ROLE_NORMAL || v->fullscreen) {
		return;
	}
	if (v->maximized) {
		struct wlr_box ob;
		struct output *o = view_output(v);
		if (o) {
			output_box(o, &ob);
		} else {
			ob = v->geo;
		}
		double ratio = ob.width > 0 ? (s->cursor->x - ob.x) / ob.width : 0.5;
		view_set_maximized(v, false);
		int th = view_deco_height(v);
		int x = (int)(s->cursor->x - ratio * v->geo.width);
		int y = (int)(s->cursor->y - th / 2.0 + th);
		view_move(v, x, y);
	}
	s->grabbed = v;
	s->cursor_mode = CURSOR_MOVE;
	s->grab_x = s->cursor->x - v->geo.x;
	s->grab_y = s->cursor->y - v->geo.y;
}

static void start_resize(struct view *v, uint32_t edges) {
	struct server *s = v->server;
	if (v->role != ROLE_NORMAL || v->fullscreen || v->maximized || edges == 0) {
		return;
	}
	s->grabbed = v;
	s->cursor_mode = CURSOR_RESIZE;
	struct wlr_box ob;
	view_outer_box(v, &ob);
	double border_x = ob.x + ((edges & WLR_EDGE_RIGHT) ? ob.width : 0);
	double border_y = ob.y + ((edges & WLR_EDGE_BOTTOM) ? ob.height : 0);
	s->grab_x = s->cursor->x - border_x;
	s->grab_y = s->cursor->y - border_y;
	s->grab_geo = ob;
	s->resize_edges = edges;
}

void input_begin_move(struct view *v) {
	struct server *s = v->server;
	struct wlr_surface *focused = s->seat->pointer_state.focused_surface;
	if (!focused || wlr_surface_get_root_surface(focused) != view_surface(v)) {
		return;
	}
	start_move(v);
}

void input_begin_resize(struct view *v, uint32_t edges) {
	struct server *s = v->server;
	struct wlr_surface *focused = s->seat->pointer_state.focused_surface;
	if (!focused || wlr_surface_get_root_surface(focused) != view_surface(v)) {
		return;
	}
	start_resize(v, edges);
}

static void process_grab(struct server *s) {
	struct view *v = s->grabbed;
	if (s->cursor_mode == CURSOR_MOVE) {
		view_move(v, (int)(s->cursor->x - s->grab_x), (int)(s->cursor->y - s->grab_y));
		return;
	}
	double border_x = s->cursor->x - s->grab_x;
	double border_y = s->cursor->y - s->grab_y;
	int left = s->grab_geo.x, right = s->grab_geo.x + s->grab_geo.width;
	int top = s->grab_geo.y, bottom = s->grab_geo.y + s->grab_geo.height;
	int min_w = 120, min_h = 80;
	if (s->resize_edges & WLR_EDGE_TOP) {
		top = (int)border_y;
		if (bottom - top < min_h) {
			top = bottom - min_h;
		}
	} else if (s->resize_edges & WLR_EDGE_BOTTOM) {
		bottom = (int)border_y;
		if (bottom - top < min_h) {
			bottom = top + min_h;
		}
	}
	if (s->resize_edges & WLR_EDGE_LEFT) {
		left = (int)border_x;
		if (right - left < min_w) {
			left = right - min_w;
		}
	} else if (s->resize_edges & WLR_EDGE_RIGHT) {
		right = (int)border_x;
		if (right - left < min_w) {
			right = left + min_w;
		}
	}
	int th = view_deco_height(v);
	view_set_box(v, left, top + th, right - left, bottom - top - th);
}

static void place_drag_icon(struct server *s) {
	wlr_scene_node_set_position(&s->layer_drag->node, (int)s->cursor->x, (int)s->cursor->y);
}

static void process_cursor_motion(struct server *s, uint32_t time) {
	idle_activity(s);
	place_drag_icon(s);
	if (s->locked) {
		wlr_seat_pointer_clear_focus(s->seat);
		return;
	}
	if (s->region.active) {
		region_motion(s);
		return;
	}
	if (s->cursor_mode != CURSOR_PASSTHROUGH && s->grabbed) {
		process_grab(s);
		return;
	}
	double sx = 0, sy = 0;
	struct wlr_surface *surface = NULL;
	enum hit_kind hit;
	uint32_t edges;
	struct view *v = view_at(s, s->cursor->x, s->cursor->y, &surface, &sx, &sy, &hit, &edges);
	if (hit == HIT_BORDER) {
		wlr_cursor_set_xcursor(s->cursor, s->cursor_mgr, cursor_name_for_edges(edges));
	} else if (!v || hit != HIT_SURFACE) {
		wlr_cursor_set_xcursor(s->cursor, s->cursor_mgr, "default");
	}
	if (surface && hit == HIT_SURFACE) {
		update_constraint(s, surface);
		wlr_seat_pointer_notify_enter(s->seat, surface, sx, sy);
		wlr_seat_pointer_notify_motion(s->seat, time, sx, sy);
	} else {
		update_constraint(s, NULL);
		wlr_seat_pointer_clear_focus(s->seat);
	}
}

void input_refocus_pointer(struct server *s) {
	process_cursor_motion(s, now_msec());
}

static void cursor_motion(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, cursor_motion);
	struct wlr_pointer_motion_event *event = data;
	wlr_relative_pointer_manager_v1_send_relative_motion(s->relative_pointer, s->seat,
		(uint64_t)event->time_msec * 1000, event->delta_x, event->delta_y,
		event->unaccel_dx, event->unaccel_dy);
	if (s->active_constraint && s->active_constraint->type == WLR_POINTER_CONSTRAINT_V1_LOCKED) {
		return;
	}
	wlr_cursor_move(s->cursor, &event->pointer->base, event->delta_x, event->delta_y);
	process_cursor_motion(s, event->time_msec);
}

static void cursor_motion_absolute(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, cursor_motion_absolute);
	struct wlr_pointer_motion_absolute_event *event = data;
	wlr_cursor_warp_absolute(s->cursor, &event->pointer->base, event->x, event->y);
	process_cursor_motion(s, event->time_msec);
}

static void snap_at_edge(struct server *s) {
	if (s->cursor_mode != CURSOR_MOVE || !s->grabbed || s->shortcuts_locked) {
		return;
	}
	struct output *o = output_at(s, s->cursor->x, s->cursor->y);
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	if (s->cursor->x <= ob.x + 2) {
		view_snap(s->grabbed, -1, 0);
	} else if (s->cursor->x >= ob.x + ob.width - 3) {
		view_snap(s->grabbed, 1, 0);
	} else if (s->cursor->y <= ob.y + 2) {
		view_snap(s->grabbed, 0, -1);
	}
}

static void handle_button(struct server *s, uint32_t time, uint32_t button, bool pressed) {
	idle_activity(s);
	if (s->locked) {
		/* The seat counts the buttons held, so it still has to hear of one let go. */
		if (!pressed) {
			wlr_seat_pointer_notify_button(s->seat, time, button, WL_POINTER_BUTTON_STATE_RELEASED);
		}
		return;
	}
	if (s->region.active) {
		if (button == BTN_LEFT) {
			region_button(s, pressed);
		} else if (pressed) {
			region_cancel(s);
		}
		return;
	}
	if (!pressed) {
		bool dragging = s->seat->drag != NULL;
		wlr_seat_pointer_notify_button(s->seat, time, button, WL_POINTER_BUTTON_STATE_RELEASED);
		snap_at_edge(s);
		stop_grab(s);
		if (dragging) {
			/* The drag took the pointer focus; give it back without waiting for the pointer to move. */
			input_refocus_pointer(s);
		}
		return;
	}
	double sx, sy;
	struct wlr_surface *surface = NULL;
	enum hit_kind hit;
	uint32_t edges;
	struct view *v = view_at(s, s->cursor->x, s->cursor->y, &surface, &sx, &sy, &hit, &edges);
	if (s->query_open && (!v || v->role != ROLE_QUERY)) {
		query_close(s);
		v = view_at(s, s->cursor->x, s->cursor->y, &surface, &sx, &sy, &hit, &edges);
	}
	if (v && v->role == ROLE_NORMAL && s->mode == MODE_CONTROL) {
		mode_focus_view(s, v);
	}
	/* The activity window takes the keyboard only when it is clicked, so that it never takes it from what is being typed. */
	if (v && v->role == ROLE_ACTIVITY) {
		seat_focus_view(s, v);
	}
	struct wlr_keyboard *kb = wlr_seat_get_keyboard(s->seat);
	uint32_t mods = kb ? wlr_keyboard_get_modifiers(kb) : 0;

	if (v && v->role == ROLE_NORMAL && s->mode == MODE_APP && !v->override_redirect) {
		bool alt = (mods & WLR_MODIFIER_ALT) != 0;
		if (hit == HIT_TITLEBAR || hit == HIT_BTN_CLOSE || hit == HIT_BTN_MAXIMIZE || hit == HIT_BORDER
				|| (alt && (button == BTN_LEFT || button == BTN_RIGHT))) {
			view_focus(v);
			if (hit == HIT_BTN_CLOSE) {
				view_close(v);
			} else if (hit == HIT_BTN_MAXIMIZE) {
				view_set_maximized(v, !v->maximized);
			} else if (hit == HIT_TITLEBAR && button == BTN_LEFT) {
				uint32_t t = time;
				if (s->last_click_view == v && t - s->last_click_time < 400) {
					s->last_click_view = NULL;
					view_set_maximized(v, !v->maximized);
				} else {
					s->last_click_view = v;
					s->last_click_time = t;
					start_move(v);
				}
			} else if (hit == HIT_BORDER) {
				start_resize(v, edges);
			} else if (alt && button == BTN_LEFT) {
				start_move(v);
			} else if (alt && button == BTN_RIGHT) {
				double cx = s->cursor->x - (v->geo.x + v->geo.width / 2.0);
				double cy = s->cursor->y - (v->geo.y + v->geo.height / 2.0);
				uint32_t e = (cx < 0 ? WLR_EDGE_LEFT : WLR_EDGE_RIGHT) | (cy < 0 ? WLR_EDGE_TOP : WLR_EDGE_BOTTOM);
				start_resize(v, e);
			}
			return;
		}
	}
	wlr_seat_pointer_notify_button(s->seat, time, button, WL_POINTER_BUTTON_STATE_PRESSED);
	if (v && v->role == ROLE_NORMAL && s->mode == MODE_APP && !v->override_redirect) {
		view_focus(v);
	}
}

static void cursor_button(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, cursor_button);
	struct wlr_pointer_button_event *event = data;
	handle_button(s, event->time_msec, event->button, event->state == WL_POINTER_BUTTON_STATE_PRESSED);
}

static void cursor_axis(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, cursor_axis);
	struct wlr_pointer_axis_event *event = data;
	idle_activity(s);
	if (s->locked) {
		return;
	}
	wlr_seat_pointer_notify_axis(s->seat, event->time_msec, event->orientation, event->delta,
		event->delta_discrete, event->source, event->relative_direction);
}

static void cursor_frame(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, cursor_frame);
	wlr_seat_pointer_notify_frame(s->seat);
}

static void keyboard_handle_modifiers(struct wl_listener *listener, void *data) {
	struct keyboard *kb = wl_container_of(listener, kb, modifiers);
	wlr_seat_set_keyboard(kb->server->seat, kb->wlr_keyboard);
	wlr_seat_keyboard_notify_modifiers(kb->server->seat, &kb->wlr_keyboard->modifiers);
}

static bool is_alt(xkb_keysym_t sym) {
	return sym == XKB_KEY_Alt_L || sym == XKB_KEY_Alt_R;
}

static bool is_super(xkb_keysym_t sym) {
	return sym == XKB_KEY_Super_L || sym == XKB_KEY_Super_R;
}

/* Without polkit, logind lets only root switch terminals, so sudo does it when the session may not. */
static void switch_vt(struct server *s, unsigned vt) {
	if (!wlr_session_change_vt(s->session, vt)) {
		char command[64];
		snprintf(command, sizeof(command), "exec sudo -n chvt %u", vt);
		s->vt_pid = server_spawn(s, command);
	}
}

static void keyboard_handle_key(struct wl_listener *listener, void *data) {
	struct keyboard *kb = wl_container_of(listener, kb, key);
	struct server *s = kb->server;
	struct wlr_keyboard_key_event *event = data;
	idle_activity(s);
	uint32_t keycode = event->keycode + 8;
	const xkb_keysym_t *syms;
	int nsyms = xkb_state_key_get_syms(kb->wlr_keyboard->xkb_state, keycode, &syms);
	bool pressed = event->state == WL_KEYBOARD_KEY_STATE_PRESSED;
	bool handled = false;
	uint32_t modifiers = wlr_keyboard_get_modifiers(kb->wlr_keyboard);

	if (s->locked) {
		if (pressed && nsyms > 0) {
			char utf8[16] = "";
			xkb_state_key_get_utf8(kb->wlr_keyboard->xkb_state, keycode, utf8, sizeof(utf8));
			lock_key(s, syms[0], utf8);
		}
		return;
	}
	if (s->confirm.open) {
		if (!pressed && nsyms > 0 && is_super(syms[0])) {
			s->super_down = false;
			assist_super_released(s);
		}
		if (pressed && nsyms > 0) {
			confirm_key(s, syms[0]);
		}
		return;
	}

	for (int i = 0; i < nsyms; i++) {
		xkb_keysym_t sym = syms[i];
		bool alt = (modifiers & WLR_MODIFIER_ALT) != 0;
		bool shift = (modifiers & WLR_MODIFIER_SHIFT) != 0;
		bool tab = sym == XKB_KEY_Tab || sym == XKB_KEY_ISO_Left_Tab;
		bool reverse = sym == XKB_KEY_ISO_Left_Tab || shift;

		if (!pressed && s->switcher.active && !s->switcher.by_super && is_alt(sym)) {
			switcher_commit(s);
		} else if (!pressed && s->switcher.active && s->switcher.by_super && is_super(sym)) {
			switcher_commit(s);
			s->super_down = false;
			assist_super_released(s);
			handled = true;
		} else if (pressed && s->super_down && sym == XKB_KEY_Escape) {
			s->super_dirty = true;
			s->esc_swallowed = true;
			rescue_open(s);
			handled = true;
		} else if (pressed && sym == XKB_KEY_Escape && s->region.active) {
			region_cancel(s);
			s->esc_swallowed = true;
			handled = true;
		} else if (pressed && sym == XKB_KEY_Escape && (s->switcher.active || s->query_open)) {
			if (s->switcher.active) {
				switcher_cancel(s);
			} else {
				query_close(s);
			}
			s->esc_swallowed = true;
			handled = true;
		} else if (pressed && alt && tab) {
			if (!s->shortcuts_locked) {
				if (s->switcher.active) {
					switcher_step(s, reverse);
				} else {
					switcher_begin(s, false);
				}
			}
			handled = true;
		} else if (pressed && s->super_down && tab) {
			s->super_dirty = true;
			if (!s->shortcuts_locked) {
				if (s->switcher.active) {
					switcher_step(s, reverse);
				} else {
					switcher_begin(s, true);
				}
			}
			handled = true;
		} else if (pressed && alt && sym == XKB_KEY_F4) {
			if (!s->shortcuts_locked && s->mode == MODE_APP && s->focused && s->focused->role == ROLE_NORMAL && s->focused->mapped) {
				confirm_open(s, s->focused);
			}
			handled = true;
		} else if (pressed && s->super_down && (sym == XKB_KEY_d || sym == XKB_KEY_D)) {
			s->super_dirty = true;
			mode_toggle_desktop(s);
			handled = true;
		} else if (pressed && s->super_down && (sym == XKB_KEY_l || sym == XKB_KEY_L)) {
			s->super_dirty = true;
			lock_begin(s);
			handled = true;
		} else if (pressed && s->super_down && (sym == XKB_KEY_Left || sym == XKB_KEY_Right || sym == XKB_KEY_Up || sym == XKB_KEY_Down)) {
			s->super_dirty = true;
			if (!s->shortcuts_locked && s->mode == MODE_APP && s->focused) {
				view_snap(s->focused, sym == XKB_KEY_Left ? -1 : sym == XKB_KEY_Right ? 1 : 0, sym == XKB_KEY_Up ? -1 : sym == XKB_KEY_Down ? 1 : 0);
			}
			handled = true;
		} else if (is_super(sym)) {
			if (pressed) {
				s->super_down = true;
				s->super_dirty = false;
				s->super_swallowed = true;
				assist_super_pressed(s);
			} else if (s->super_down) {
				s->super_down = false;
				if (!assist_super_released(s) && !s->super_dirty) {
					mode_super_tap(s);
				}
			}
			handled = true;
		} else if (sym == XKB_KEY_Escape && s->mode == MODE_OVERVIEW && pressed) {
			s->esc_swallowed = true;
			mode_escape(s);
			handled = true;
		} else if (sym == XKB_KEY_Escape && !pressed && s->esc_swallowed) {
			s->esc_swallowed = false;
			handled = true;
		} else if (pressed && sym >= XKB_KEY_XF86Switch_VT_1 && sym <= XKB_KEY_XF86Switch_VT_12 && s->session) {
			switch_vt(s, sym - XKB_KEY_XF86Switch_VT_1 + 1);
			handled = true;
		}
	}
	if (!handled && pressed && s->super_down) {
		s->super_dirty = true;
	}
	if (!handled && hotkey_handle(s, event->keycode, hotkey_modifier_mask(modifiers), pressed)) {
		handled = true;
	}
	if (!handled) {
		wlr_seat_set_keyboard(s->seat, kb->wlr_keyboard);
		wlr_seat_keyboard_notify_key(s->seat, event->time_msec, event->keycode, event->state);
	}
}

static void keyboard_handle_destroy(struct wl_listener *listener, void *data) {
	struct keyboard *kb = wl_container_of(listener, kb, destroy);
	wl_list_remove(&kb->modifiers.link);
	wl_list_remove(&kb->key.link);
	wl_list_remove(&kb->destroy.link);
	wl_list_remove(&kb->link);
	free(kb);
}

static struct xkb_keymap *keymap_compile(struct xkb_context *context, const char *model, const char *layout, const char *variant, const char *options) {
	struct xkb_rule_names rules = {
		.model = model[0] ? model : NULL,
		.layout = layout[0] ? layout : NULL,
		.variant = variant[0] ? variant : NULL,
		.options = options[0] ? options : NULL,
	};
	return xkb_keymap_new_from_names(context, &rules, XKB_KEYMAP_COMPILE_NO_FLAGS);
}

bool input_set_layout(struct server *s, const char *layout, const char *variant, const char *options) {
	struct xkb_context *context = xkb_context_new(XKB_CONTEXT_NO_FLAGS);
	struct xkb_keymap *keymap = keymap_compile(context, s->cfg.xkb_model, layout, variant, options);
	if (!keymap) {
		xkb_context_unref(context);
		return false;
	}
	snprintf(s->cfg.xkb_layout, sizeof(s->cfg.xkb_layout), "%s", layout);
	snprintf(s->cfg.xkb_variant, sizeof(s->cfg.xkb_variant), "%s", variant);
	snprintf(s->cfg.xkb_options, sizeof(s->cfg.xkb_options), "%s", options);
	struct keyboard *kb;
	wl_list_for_each(kb, &s->keyboards, link) {
		wlr_keyboard_set_keymap(kb->wlr_keyboard, keymap);
	}
	xkb_keymap_unref(keymap);
	xkb_context_unref(context);
	return true;
}

static void keyboard_attach(struct server *s, struct wlr_keyboard *wlr_keyboard) {
	struct keyboard *kb = calloc(1, sizeof(*kb));
	kb->server = s;
	kb->wlr_keyboard = wlr_keyboard;

	struct xkb_context *context = xkb_context_new(XKB_CONTEXT_NO_FLAGS);
	struct xkb_keymap *keymap = keymap_compile(context, s->cfg.xkb_model, s->cfg.xkb_layout, s->cfg.xkb_variant, s->cfg.xkb_options);
	if (!keymap) {
		wlr_log(WLR_ERROR, "invalid keyboard layout, falling back to defaults");
		keymap = xkb_keymap_new_from_names(context, NULL, XKB_KEYMAP_COMPILE_NO_FLAGS);
	}
	wlr_keyboard_set_keymap(wlr_keyboard, keymap);
	xkb_keymap_unref(keymap);
	xkb_context_unref(context);
	wlr_keyboard_set_repeat_info(wlr_keyboard, 25, 600);

	kb->modifiers.notify = keyboard_handle_modifiers;
	wl_signal_add(&wlr_keyboard->events.modifiers, &kb->modifiers);
	kb->key.notify = keyboard_handle_key;
	wl_signal_add(&wlr_keyboard->events.key, &kb->key);
	kb->destroy.notify = keyboard_handle_destroy;
	wl_signal_add(&wlr_keyboard->base.events.destroy, &kb->destroy);
	wlr_seat_set_keyboard(s->seat, wlr_keyboard);
	wl_list_insert(&s->keyboards, &kb->link);
}

static void update_capabilities(struct server *s) {
	uint32_t caps = WL_SEAT_CAPABILITY_POINTER;
	if (!wl_list_empty(&s->keyboards)) {
		caps |= WL_SEAT_CAPABILITY_KEYBOARD;
	}
	wlr_seat_set_capabilities(s->seat, caps);
}

static void server_new_input(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_input);
	struct wlr_input_device *device = data;
	switch (device->type) {
	case WLR_INPUT_DEVICE_KEYBOARD:
		keyboard_attach(s, wlr_keyboard_from_input_device(device));
		break;
	case WLR_INPUT_DEVICE_POINTER:
		wlr_cursor_attach_input_device(s->cursor, device);
		pointer_attach(s, device);
		break;
	default:
		break;
	}
	update_capabilities(s);
}

static void seat_request_cursor(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, request_cursor);
	struct wlr_seat_pointer_request_set_cursor_event *event = data;
	if (s->seat->pointer_state.focused_client == event->seat_client) {
		wlr_cursor_set_surface(s->cursor, event->surface, event->hotspot_x, event->hotspot_y);
	}
}

static void seat_request_set_selection(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, request_set_selection);
	struct wlr_seat_request_set_selection_event *event = data;
	wlr_seat_set_selection(s->seat, event->source, event->serial);
}

static void seat_request_set_primary_selection(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, request_set_primary_selection);
	struct wlr_seat_request_set_primary_selection_event *event = data;
	wlr_seat_set_primary_selection(s->seat, event->source, event->serial);
}

static void seat_request_set_cursor_shape(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, request_set_cursor_shape);
	struct wlr_cursor_shape_manager_v1_request_set_shape_event *event = data;
	if (s->seat->pointer_state.focused_client == event->seat_client) {
		wlr_cursor_set_xcursor(s->cursor, s->cursor_mgr, wlr_cursor_shape_v1_name(event->shape));
	}
}

static void seat_request_start_drag(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, request_start_drag);
	struct wlr_seat_request_start_drag_event *event = data;
	if (wlr_seat_validate_pointer_grab_serial(s->seat, event->origin, event->serial)) {
		wlr_seat_start_pointer_drag(s->seat, event->drag, event->serial);
	} else {
		wlr_data_source_destroy(event->drag->source);
	}
}

static void seat_start_drag(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, start_drag);
	struct wlr_drag *drag = data;
	if (drag->icon) {
		/* The node goes away with the icon; the layer follows the pointer. */
		wlr_scene_drag_icon_create(s->layer_drag, drag->icon);
		place_drag_icon(s);
	}
}

static void constraint_destroy(struct wl_listener *listener, void *data) {
	struct constraint *c = wl_container_of(listener, c, destroy);
	if (c->server->active_constraint == c->constraint) {
		c->server->active_constraint = NULL;
	}
	wl_list_remove(&c->destroy.link);
	free(c);
}

static void server_new_constraint(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_constraint);
	struct wlr_pointer_constraint_v1 *constraint = data;
	struct constraint *c = calloc(1, sizeof(*c));
	c->server = s;
	c->constraint = constraint;
	c->destroy.notify = constraint_destroy;
	wl_signal_add(&constraint->events.destroy, &c->destroy);
	if (s->seat->pointer_state.focused_surface == constraint->surface) {
		update_constraint(s, constraint->surface);
	}
}

void input_init(struct server *s) {
	s->cursor = wlr_cursor_create();
	wlr_cursor_attach_output_layout(s->cursor, s->output_layout);
	s->cursor_mgr = wlr_xcursor_manager_create(NULL, 24);

	s->cursor_motion.notify = cursor_motion;
	wl_signal_add(&s->cursor->events.motion, &s->cursor_motion);
	s->cursor_motion_absolute.notify = cursor_motion_absolute;
	wl_signal_add(&s->cursor->events.motion_absolute, &s->cursor_motion_absolute);
	s->cursor_button.notify = cursor_button;
	wl_signal_add(&s->cursor->events.button, &s->cursor_button);
	s->cursor_axis.notify = cursor_axis;
	wl_signal_add(&s->cursor->events.axis, &s->cursor_axis);
	s->cursor_frame.notify = cursor_frame;
	wl_signal_add(&s->cursor->events.frame, &s->cursor_frame);

	s->seat = wlr_seat_create(s->display, "seat0");
	s->new_input.notify = server_new_input;
	wl_signal_add(&s->backend->events.new_input, &s->new_input);
	s->request_cursor.notify = seat_request_cursor;
	wl_signal_add(&s->seat->events.request_set_cursor, &s->request_cursor);
	s->request_set_selection.notify = seat_request_set_selection;
	wl_signal_add(&s->seat->events.request_set_selection, &s->request_set_selection);
	s->request_set_primary_selection.notify = seat_request_set_primary_selection;
	wl_signal_add(&s->seat->events.request_set_primary_selection, &s->request_set_primary_selection);
	s->request_start_drag.notify = seat_request_start_drag;
	wl_signal_add(&s->seat->events.request_start_drag, &s->request_start_drag);
	s->start_drag.notify = seat_start_drag;
	wl_signal_add(&s->seat->events.start_drag, &s->start_drag);

	shape_manager = wlr_cursor_shape_manager_v1_create(s->display, 1);
	s->request_set_cursor_shape.notify = seat_request_set_cursor_shape;
	wl_signal_add(&shape_manager->events.request_set_shape, &s->request_set_cursor_shape);

	s->constraints = wlr_pointer_constraints_v1_create(s->display);
	s->new_constraint.notify = server_new_constraint;
	wl_signal_add(&s->constraints->events.new_constraint, &s->new_constraint);
	s->relative_pointer = wlr_relative_pointer_manager_v1_create(s->display);

	wlr_keyboard_init(&s->virtual_kbd, &virtual_keyboard_impl, "autosys-virtual");
	keyboard_attach(s, &s->virtual_kbd);
	s->virtual_ready = true;
	update_capabilities(s);
}

struct key_name {
	const char *name;
	int code;
};

static const struct key_name key_names[] = {
	{"esc", KEY_ESC}, {"escape", KEY_ESC}, {"enter", KEY_ENTER}, {"return", KEY_ENTER}, {"tab", KEY_TAB},
	{"space", KEY_SPACE}, {"backspace", KEY_BACKSPACE}, {"super", KEY_LEFTMETA}, {"meta", KEY_LEFTMETA},
	{"ctrl", KEY_LEFTCTRL}, {"alt", KEY_LEFTALT}, {"shift", KEY_LEFTSHIFT},
	{"left", KEY_LEFT}, {"right", KEY_RIGHT}, {"up", KEY_UP}, {"down", KEY_DOWN},
	{"f1", KEY_F1}, {"f2", KEY_F2}, {"f3", KEY_F3}, {"f4", KEY_F4}, {"f5", KEY_F5}, {"f6", KEY_F6},
	{"delete", KEY_DELETE}, {"insert", KEY_INSERT}, {"home", KEY_HOME}, {"end", KEY_END},
	{"pageup", KEY_PAGEUP}, {"pagedown", KEY_PAGEDOWN}, {"minus", KEY_MINUS}, {"equal", KEY_EQUAL},
	{"comma", KEY_COMMA}, {"period", KEY_DOT}, {"slash", KEY_SLASH}, {"semicolon", KEY_SEMICOLON},
	{"apostrophe", KEY_APOSTROPHE}, {"grave", KEY_GRAVE}, {"backslash", KEY_BACKSLASH},
	{"leftbrace", KEY_LEFTBRACE}, {"rightbrace", KEY_RIGHTBRACE}, {"print", KEY_SYSRQ}, {"pause", KEY_PAUSE},
	{"capslock", KEY_CAPSLOCK},
	{"f7", KEY_F7}, {"f8", KEY_F8}, {"f9", KEY_F9}, {"f10", KEY_F10}, {"f11", KEY_F11}, {"f12", KEY_F12},
	{"a", KEY_A}, {"b", KEY_B}, {"c", KEY_C}, {"d", KEY_D}, {"e", KEY_E}, {"f", KEY_F}, {"g", KEY_G},
	{"h", KEY_H}, {"i", KEY_I}, {"j", KEY_J}, {"k", KEY_K}, {"l", KEY_L}, {"m", KEY_M}, {"n", KEY_N},
	{"o", KEY_O}, {"p", KEY_P}, {"q", KEY_Q}, {"r", KEY_R}, {"s", KEY_S}, {"t", KEY_T}, {"u", KEY_U},
	{"v", KEY_V}, {"w", KEY_W}, {"x", KEY_X}, {"y", KEY_Y}, {"z", KEY_Z},
	{"0", KEY_0}, {"1", KEY_1}, {"2", KEY_2}, {"3", KEY_3}, {"4", KEY_4}, {"5", KEY_5}, {"6", KEY_6},
	{"7", KEY_7}, {"8", KEY_8}, {"9", KEY_9},
};

int input_keycode_from_name(const char *name) {
	for (size_t i = 0; i < sizeof(key_names) / sizeof(key_names[0]); i++) {
		if (!strcasecmp(key_names[i].name, name)) {
			return key_names[i].code;
		}
	}
	if (isdigit((unsigned char)name[0])) {
		return atoi(name);
	}
	return -1;
}

void input_inject_key(struct server *s, uint32_t keycode, bool pressed) {
	if (!s->virtual_ready) {
		return;
	}
	struct wlr_keyboard_key_event event = {
		.time_msec = now_msec(),
		.keycode = keycode,
		.update_state = true,
		.state = pressed ? WL_KEYBOARD_KEY_STATE_PRESSED : WL_KEYBOARD_KEY_STATE_RELEASED,
	};
	wlr_keyboard_notify_key(&s->virtual_kbd, &event);
}

void input_inject_motion(struct server *s, double x, double y) {
	wlr_cursor_warp(s->cursor, NULL, x, y);
	process_cursor_motion(s, now_msec());
	wlr_seat_pointer_notify_frame(s->seat);
}

void input_inject_button(struct server *s, uint32_t button, bool pressed) {
	handle_button(s, now_msec(), button, pressed);
	wlr_seat_pointer_notify_frame(s->seat);
}

void input_inject_axis(struct server *s, double dx, double dy) {
	idle_activity(s);
	if (s->locked) {
		return;
	}
	uint32_t time = now_msec();
	if (dx != 0) {
		wlr_seat_pointer_notify_axis(s->seat, time, WL_POINTER_AXIS_HORIZONTAL_SCROLL, dx * 15,
			(int32_t)(dx * 120 + (dx < 0 ? -0.5 : 0.5)), WL_POINTER_AXIS_SOURCE_WHEEL, WL_POINTER_AXIS_RELATIVE_DIRECTION_IDENTICAL);
	}
	if (dy != 0) {
		wlr_seat_pointer_notify_axis(s->seat, time, WL_POINTER_AXIS_VERTICAL_SCROLL, dy * 15,
			(int32_t)(dy * 120 + (dy < 0 ? -0.5 : 0.5)), WL_POINTER_AXIS_SOURCE_WHEEL, WL_POINTER_AXIS_RELATIVE_DIRECTION_IDENTICAL);
	}
	wlr_seat_pointer_notify_frame(s->seat);
}
