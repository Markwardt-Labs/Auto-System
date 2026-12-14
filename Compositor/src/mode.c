#define _GNU_SOURCE
#include <string.h>

#include <wlr/util/log.h>

#include "server.h"

const char *mode_name(enum mode mode) {
	switch (mode) {
	case MODE_APP: return "app";
	case MODE_OVERVIEW: return "overview";
	case MODE_CONTROL: return "control";
	case MODE_DESKTOP: return "desktop";
	}
	return "app";
}

bool mode_from_name(const char *name, enum mode *mode) {
	if (!strcmp(name, "app")) {
		*mode = MODE_APP;
	} else if (!strcmp(name, "overview")) {
		*mode = MODE_OVERVIEW;
	} else if (!strcmp(name, "control")) {
		*mode = MODE_CONTROL;
	} else if (!strcmp(name, "desktop")) {
		*mode = MODE_DESKTOP;
	} else {
		return false;
	}
	return true;
}

static struct view *find_role(struct server *s, enum view_role role, struct output *prefer) {
	struct view *fallback = NULL;
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role != role || !v->mapped) {
			continue;
		}
		if ((role == ROLE_OVERVIEW || role == ROLE_QUERY) && prefer && !strcmp(v->output_name, prefer->wlr_output->name)) {
			return v;
		}
		if (!fallback) {
			fallback = v;
		}
	}
	return fallback;
}

void mode_refocus(struct server *s) {
	if (s->locked) {
		seat_clear_focus(s);
		return;
	}
	if (s->query_open) {
		struct view *q = find_role(s, ROLE_QUERY, output_by_name(s, s->query_output));
		if (q && !strcmp(q->output_name, s->query_output)) {
			seat_focus_view(s, q);
			return;
		}
	}
	switch (s->mode) {
	case MODE_APP: {
		struct view *v = s->focused;
		if (!v || !v->mapped || v->role != ROLE_NORMAL) {
			v = view_top_normal(s);
		}
		if (v) {
			s->focused = v;
			seat_focus_view(s, v);
		} else {
			s->focused = NULL;
			mode_set(s, MODE_CONTROL);
		}
		break;
	}
	case MODE_OVERVIEW: {
		struct output *o = output_at(s, s->cursor->x, s->cursor->y);
		struct view *v = find_role(s, ROLE_OVERVIEW, o);
		if (v) {
			seat_focus_view(s, v);
		} else {
			seat_clear_focus(s);
		}
		break;
	}
	case MODE_CONTROL: {
		struct view *v = find_role(s, ROLE_CONTROL, NULL);
		if (v) {
			seat_focus_view(s, v);
		} else {
			seat_clear_focus(s);
		}
		break;
	}
	case MODE_DESKTOP:
		seat_clear_focus(s);
		break;
	}
}

void mode_apply_layers(struct server *s) {
	bool open = !s->locked;
	wlr_scene_node_set_enabled(&s->layer_views->node, open && s->mode != MODE_DESKTOP);
	wlr_scene_node_set_enabled(&s->layer_control->node, open && s->mode == MODE_CONTROL);
	wlr_scene_node_set_enabled(&s->layer_overview->node, open && s->mode == MODE_OVERVIEW);
	wlr_scene_node_set_enabled(&s->layer_activity->node, open && s->mode != MODE_CONTROL);
	wlr_scene_node_set_enabled(&s->layer_query->node, open && s->query_open);
	view_update_query_visibility(s);
}

static void emit_query(struct server *s, const char *event) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string(event));
	json_object_object_add(ev, "output", json_object_new_string(s->query_output));
	ipc_broadcast(s, ev);
}

void query_open(struct server *s) {
	if (s->shortcuts_locked || s->locked || s->query_open) {
		return;
	}
	struct output *o = focus_output(s);
	if (!o) {
		return;
	}
	snprintf(s->query_output, sizeof(s->query_output), "%s", o->wlr_output->name);
	s->query_open = true;
	mode_apply_layers(s);
	mode_refocus(s);
	input_refocus_pointer(s);
	emit_query(s, "query_opened");
}

void query_close(struct server *s) {
	if (!s->query_open) {
		return;
	}
	s->query_open = false;
	mode_apply_layers(s);
	mode_refocus(s);
	input_refocus_pointer(s);
	emit_query(s, "query_closed");
}

void mode_set(struct server *s, enum mode mode) {
	if (s->query_open) {
		s->query_open = false;
		emit_query(s, "query_closed");
	}
	bool changed = s->mode != mode;
	s->mode = mode;
	mode_apply_layers(s);
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role != ROLE_NORMAL) {
			view_refit(v);
		}
	}
	mode_refocus(s);
	if (changed) {
		wlr_log(WLR_INFO, "mode -> %s", mode_name(s->mode));
		ipc_emit_mode(s);
	}
	input_refocus_pointer(s);
	if (s->focused) {
		decor_update(s->focused);
	}
}

void mode_super_tap(struct server *s) {
	if (s->shortcuts_locked) {
		return;
	}
	if (s->locked) {
		return;
	}
	if (s->query_open) {
		query_close(s);
		s->return_view = s->mode == MODE_APP ? s->focused : NULL;
		mode_set(s, MODE_OVERVIEW);
		return;
	}
	if (s->mode == MODE_OVERVIEW) {
		mode_set(s, MODE_CONTROL);
		return;
	}
	query_open(s);
}

void mode_toggle_desktop(struct server *s) {
	if (s->shortcuts_locked) {
		return;
	}
	if (s->mode == MODE_DESKTOP) {
		mode_set(s, s->desktop_back == MODE_DESKTOP ? MODE_CONTROL : s->desktop_back);
		return;
	}
	s->desktop_back = s->mode == MODE_OVERVIEW ? MODE_APP : s->mode;
	mode_set(s, MODE_DESKTOP);
}

void mode_escape(struct server *s) {
	if (s->mode != MODE_OVERVIEW || s->shortcuts_locked) {
		return;
	}
	struct view *back = s->return_view;
	if (back && back->mapped && back->role == ROLE_NORMAL) {
		view_focus(back);
		s->return_view = NULL;
		mode_set(s, MODE_APP);
	} else {
		mode_set(s, MODE_CONTROL);
	}
}

void mode_focus_view(struct server *s, struct view *v) {
	if (!v || v->role != ROLE_NORMAL || !v->mapped) {
		return;
	}
	view_focus(v);
	s->return_view = NULL;
	if (s->mode != MODE_APP) {
		mode_set(s, MODE_APP);
	}
}

void mode_view_gone(struct server *s, struct view *v) {
	if (s->focused == v) {
		s->focused = NULL;
	}
	if (s->return_view == v) {
		s->return_view = NULL;
	}
	if (s->keyboard_view == v) {
		seat_clear_focus(s);
	}
	mode_refocus(s);
}
