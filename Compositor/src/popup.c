#define _GNU_SOURCE
#include <cairo.h>
#include <pango/pangocairo.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <xkbcommon/xkbcommon-keysyms.h>

#include <wlr/types/wlr_buffer.h>
#include <wlr/util/log.h>

#include "server.h"

struct toast {
	struct wl_list link;
	struct server *server;
	struct wlr_scene_buffer *node;
	struct wl_event_source *timer;
	char *group;
	int height;
};

static void set_rgb(cairo_t *cr, unsigned rgb, double alpha) {
	cairo_set_source_rgba(cr, ((rgb >> 16) & 0xff) / 255.0, ((rgb >> 8) & 0xff) / 255.0, (rgb & 0xff) / 255.0, alpha);
}

static void rounded(cairo_t *cr, double x, double y, double w, double h, double r) {
	cairo_new_sub_path(cr);
	cairo_arc(cr, x + w - r, y + r, r, -G_PI_2, 0);
	cairo_arc(cr, x + w - r, y + h - r, r, 0, G_PI_2);
	cairo_arc(cr, x + r, y + h - r, r, G_PI_2, G_PI);
	cairo_arc(cr, x + r, y + r, r, G_PI, 3 * G_PI_2);
	cairo_close_path(cr);
}

static int text(cairo_t *cr, const char *str, const char *font, unsigned rgb, double x, double y, double width, int lines, bool center) {
	PangoLayout *layout = pango_cairo_create_layout(cr);
	PangoFontDescription *desc = pango_font_description_from_string(font);
	pango_layout_set_font_description(layout, desc);
	pango_font_description_free(desc);
	pango_layout_set_text(layout, str, -1);
	pango_layout_set_width(layout, (int)(width * PANGO_SCALE));
	pango_layout_set_ellipsize(layout, PANGO_ELLIPSIZE_END);
	pango_layout_set_height(layout, -lines);
	if (center) {
		pango_layout_set_alignment(layout, PANGO_ALIGN_CENTER);
	}
	set_rgb(cr, rgb, 1.0);
	cairo_move_to(cr, x, y);
	pango_cairo_show_layout(cr, layout);
	int w, h;
	pango_layout_get_pixel_size(layout, &w, &h);
	g_object_unref(layout);
	return h;
}

static struct wlr_scene_buffer *place(struct server *s, struct wlr_scene_buffer *node, struct wlr_buffer *buffer, int x, int y) {
	if (!node) {
		node = wlr_scene_buffer_create(s->layer_popup, NULL);
	}
	wlr_scene_buffer_set_buffer(node, buffer);
	wlr_buffer_drop(buffer);
	wlr_scene_node_set_position(&node->node, x, y);
	wlr_scene_node_set_enabled(&node->node, true);
	return node;
}

struct output *focus_output(struct server *s) {
	if (s->mode == MODE_APP && s->focused && s->focused->role == ROLE_NORMAL && s->focused->mapped) {
		struct output *o = view_output(s->focused);
		if (o) {
			return o;
		}
	}
	struct output *o = output_at(s, s->cursor->x, s->cursor->y);
	return o ? o : output_primary(s);
}

void popup_init(struct server *s) {
	wl_list_init(&s->toasts);
}

static void draw_switcher(struct server *s) {
	struct output *o = output_by_name(s, s->switcher.output);
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	int card_w = 200, card_h = 128, gap = 12, pad = 16;
	int visible = (ob.width - 80) / (card_w + gap);
	if (visible > s->switcher.count) {
		visible = s->switcher.count;
	}
	if (visible < 1) {
		visible = 1;
	}
	int start = s->switcher.index - visible / 2;
	if (start < 0) {
		start = 0;
	}
	if (start > s->switcher.count - visible) {
		start = s->switcher.count - visible;
	}
	int w = visible * (card_w + gap) - gap + 2 * pad;
	int h = card_h + 2 * pad;
	cairo_surface_t *surface;
	struct wlr_buffer *buffer = cairo_buffer_new(w, h, &surface);
	cairo_t *cr = cairo_create(surface);
	cairo_set_operator(cr, CAIRO_OPERATOR_CLEAR);
	cairo_paint(cr);
	cairo_set_operator(cr, CAIRO_OPERATOR_OVER);
	rounded(cr, 0.5, 0.5, w - 1, h - 1, 12);
	set_rgb(cr, 0x252526, 0.96);
	cairo_fill_preserve(cr);
	set_rgb(cr, 0x3c3c3c, 1.0);
	cairo_set_line_width(cr, 1);
	cairo_stroke(cr);
	for (int i = 0; i < visible; i++) {
		int idx = start + i;
		struct view *v = view_by_id(s, s->switcher.ids[idx]);
		double x = pad + i * (card_w + gap);
		double y = pad;
		rounded(cr, x, y, card_w, card_h, 8);
		set_rgb(cr, idx == s->switcher.index ? 0x094771 : 0x2d2d2d, 1.0);
		cairo_fill_preserve(cr);
		if (idx == s->switcher.index) {
			set_rgb(cr, 0x007acc, 1.0);
			cairo_set_line_width(cr, 3);
			cairo_stroke(cr);
		} else {
			cairo_new_path(cr);
		}
		char initial[8] = "?";
		const char *name = v && v->app_id && v->app_id[0] ? v->app_id : (v && v->title ? v->title : "");
		if (name[0]) {
			snprintf(initial, sizeof(initial), "%c", name[0] >= 'a' && name[0] <= 'z' ? name[0] - 32 : name[0]);
		}
		set_rgb(cr, 0x007acc, 1.0);
		cairo_arc(cr, x + card_w / 2.0, y + 40, 24, 0, 2 * G_PI);
		cairo_fill(cr);
		text(cr, initial, "DejaVu Sans Bold 20", 0xffffff, x, y + 24, card_w, 1, true);
		text(cr, v && v->title && v->title[0] ? v->title : name, "DejaVu Sans 10", 0xcccccc, x + 10, y + 78, card_w - 20, 2, true);
	}
	cairo_destroy(cr);
	s->switcher.node = place(s, s->switcher.node, buffer, ob.x + (ob.width - w) / 2, ob.y + (ob.height - h) / 2);
}

void switcher_begin(struct server *s, bool by_super) {
	if (s->shortcuts_locked || s->locked) {
		return;
	}
	struct output *o = focus_output(s);
	if (!o) {
		return;
	}
	s->switcher.count = 0;
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role != ROLE_NORMAL || !v->mapped || v->override_redirect || s->switcher.count >= 64) {
			continue;
		}
		if (by_super && view_output(v) != o) {
			continue;
		}
		s->switcher.ids[s->switcher.count++] = v->id;
	}
	if (s->switcher.count == 0) {
		return;
	}
	if (s->query_open) {
		query_close(s);
	}
	s->switcher.active = true;
	s->switcher.by_super = by_super;
	snprintf(s->switcher.output, sizeof(s->switcher.output), "%s", o->wlr_output->name);
	s->switcher.index = s->switcher.count > 1 ? 1 : 0;
	draw_switcher(s);
}

void switcher_step(struct server *s, bool reverse) {
	if (!s->switcher.active) {
		return;
	}
	int n = s->switcher.count;
	s->switcher.index = (s->switcher.index + (reverse ? -1 : 1) + n) % n;
	draw_switcher(s);
}

static void switcher_hide(struct server *s) {
	s->switcher.active = false;
	if (s->switcher.node) {
		wlr_scene_node_set_enabled(&s->switcher.node->node, false);
	}
}

void switcher_commit(struct server *s) {
	if (!s->switcher.active) {
		return;
	}
	struct view *v = view_by_id(s, s->switcher.ids[s->switcher.index]);
	switcher_hide(s);
	if (v) {
		mode_focus_view(s, v);
	}
}

void switcher_cancel(struct server *s) {
	switcher_hide(s);
}

static void draw_confirm(struct server *s) {
	struct view *v = view_by_id(s, s->confirm.view_id);
	struct output *o = focus_output(s);
	if (!v || !o) {
		confirm_close(s);
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	int w = 540, h = 184;
	cairo_surface_t *surface;
	struct wlr_buffer *buffer = cairo_buffer_new(w, h, &surface);
	cairo_t *cr = cairo_create(surface);
	cairo_set_operator(cr, CAIRO_OPERATOR_CLEAR);
	cairo_paint(cr);
	cairo_set_operator(cr, CAIRO_OPERATOR_OVER);
	rounded(cr, 0.5, 0.5, w - 1, h - 1, 10);
	set_rgb(cr, 0x252526, 0.98);
	cairo_fill_preserve(cr);
	set_rgb(cr, 0xc74e39, 1.0);
	cairo_set_line_width(cr, 2);
	cairo_stroke(cr);
	text(cr, "Force close this window?", "DejaVu Sans Bold 14", 0xeeeeee, 28, 24, w - 56, 1, false);
	text(cr, v->title && v->title[0] ? v->title : (v->app_id ? v->app_id : "Window"), "DejaVu Sans 11", 0xcccccc, 28, 58, w - 56, 1, false);
	text(cr, "The program is stopped at once; anything it has not saved is lost.", "DejaVu Sans 10", 0x969696, 28, 88, w - 56, 2, false);
	rounded(cr, 28, 128, 220, 34, 6);
	set_rgb(cr, 0xc74e39, 1.0);
	cairo_fill(cr);
	text(cr, "Enter   Close it", "DejaVu Sans Bold 10", 0xffffff, 28, 136, 220, 1, true);
	rounded(cr, 262, 128, 250, 34, 6);
	set_rgb(cr, 0x3c3c3c, 1.0);
	cairo_fill(cr);
	text(cr, "Esc   Keep it open", "DejaVu Sans Bold 10", 0xffffff, 262, 136, 250, 1, true);
	cairo_destroy(cr);
	s->confirm.node = place(s, s->confirm.node, buffer, ob.x + (ob.width - w) / 2, ob.y + (ob.height - h) / 2);
}

void confirm_open(struct server *s, struct view *v) {
	if (s->confirm.open || s->shortcuts_locked || s->locked) {
		return;
	}
	s->confirm.open = true;
	s->confirm.view_id = v->id;
	draw_confirm(s);
}

void confirm_close(struct server *s) {
	s->confirm.open = false;
	if (s->confirm.node) {
		wlr_scene_node_set_enabled(&s->confirm.node->node, false);
	}
}

void confirm_key(struct server *s, uint32_t sym) {
	if (sym == XKB_KEY_Return || sym == XKB_KEY_KP_Enter || sym == XKB_KEY_y || sym == XKB_KEY_Y) {
		struct view *v = view_by_id(s, s->confirm.view_id);
		confirm_close(s);
		if (v && v->role == ROLE_NORMAL && v->mapped) {
			view_kill(v);
		}
	} else if (sym == XKB_KEY_Escape || sym == XKB_KEY_n || sym == XKB_KEY_N) {
		confirm_close(s);
	}
}

static void toasts_layout(struct server *s) {
	struct output *o = output_primary(s);
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	int y = ob.y + 16;
	struct toast *t;
	wl_list_for_each(t, &s->toasts, link) {
		wlr_scene_node_set_position(&t->node->node, ob.x + (ob.width - 360) / 2, y);
		y += t->height + 10;
	}
}

static void toast_destroy(struct toast *t) {
	struct server *s = t->server;
	wl_list_remove(&t->link);
	wl_event_source_remove(t->timer);
	wlr_scene_node_destroy(&t->node->node);
	free(t->group);
	free(t);
	toasts_layout(s);
}

static int toast_expired(void *data) {
	toast_destroy(data);
	return 0;
}

void toast_show(struct server *s, const char *title, const char *body, int timeout_ms, const char *group) {
	if (group && group[0]) {
		struct toast *same, *next;
		wl_list_for_each_safe(same, next, &s->toasts, link) {
			if (same->group && !strcmp(same->group, group)) {
				toast_destroy(same);
			}
		}
	}
	int count = 0;
	struct toast *old;
	wl_list_for_each(old, &s->toasts, link) {
		count++;
	}
	while (count >= 5 && !wl_list_empty(&s->toasts)) {
		toast_destroy(wl_container_of(s->toasts.prev, (struct toast *)NULL, link));
		count--;
	}
	int w = 360;
	cairo_surface_t *probe_surface = cairo_image_surface_create(CAIRO_FORMAT_ARGB32, w, 10);
	cairo_t *probe = cairo_create(probe_surface);
	int body_h = body && body[0] ? text(probe, body, "DejaVu Sans 10", 0, 0, 0, w - 32, 4, false) : 0;
	cairo_destroy(probe);
	cairo_surface_destroy(probe_surface);
	int h = 16 + 22 + (body_h ? body_h + 6 : 0) + 16;
	cairo_surface_t *surface;
	struct wlr_buffer *buffer = cairo_buffer_new(w, h, &surface);
	cairo_t *cr = cairo_create(surface);
	cairo_set_operator(cr, CAIRO_OPERATOR_CLEAR);
	cairo_paint(cr);
	cairo_set_operator(cr, CAIRO_OPERATOR_OVER);
	rounded(cr, 0.5, 0.5, w - 1, h - 1, 8);
	set_rgb(cr, 0x2d2d2d, 0.97);
	cairo_fill_preserve(cr);
	set_rgb(cr, 0x007acc, 1.0);
	cairo_set_line_width(cr, 1.5);
	cairo_stroke(cr);
	text(cr, title && title[0] ? title : "Notification", "DejaVu Sans Bold 11", 0xeeeeee, 16, 14, w - 32, 1, false);
	if (body_h) {
		text(cr, body, "DejaVu Sans 10", 0xbbbbbb, 16, 14 + 22 + 6, w - 32, 4, false);
	}
	cairo_destroy(cr);

	struct toast *t = calloc(1, sizeof(*t));
	t->server = s;
	t->height = h;
	t->group = group && group[0] ? strdup(group) : NULL;
	t->node = place(s, NULL, buffer, 0, 0);
	t->timer = wl_event_loop_add_timer(s->loop, toast_expired, t);
	wl_event_source_timer_update(t->timer, timeout_ms > 0 ? timeout_ms : 5000);
	wl_list_insert(&s->toasts, &t->link);
	toasts_layout(s);
}

static void draw_lock(struct server *s) {
	struct output *o = output_primary(s);
	if (!o) {
		return;
	}
	struct wlr_box ob;
	output_box(o, &ob);
	int w = 460, h = 280;
	cairo_surface_t *surface;
	struct wlr_buffer *buffer = cairo_buffer_new(w, h, &surface);
	cairo_t *cr = cairo_create(surface);
	cairo_set_operator(cr, CAIRO_OPERATOR_CLEAR);
	cairo_paint(cr);
	cairo_set_operator(cr, CAIRO_OPERATOR_OVER);
	rounded(cr, 0.5, 0.5, w - 1, h - 1, 14);
	set_rgb(cr, 0x1e1e1e, 0.84);
	cairo_fill(cr);
	time_t now = time(NULL);
	struct tm tm;
	localtime_r(&now, &tm);
	char clock[16], date[64];
	strftime(clock, sizeof(clock), "%H:%M", &tm);
	strftime(date, sizeof(date), "%A, %B %d", &tm);
	text(cr, clock, "DejaVu Sans Light 44", 0xffffff, 0, 24, w, 1, true);
	text(cr, date, "DejaVu Sans 12", 0xcccccc, 0, 92, w, 1, true);
	if (lock_password_set()) {
		rounded(cr, 60, 140, w - 120, 40, 6);
		set_rgb(cr, 0x000000, 0.55);
		cairo_fill_preserve(cr);
		set_rgb(cr, s->lock_wrong ? 0xc74e39 : 0x007acc, 1.0);
		cairo_set_line_width(cr, 1.5);
		cairo_stroke(cr);
		/* Forty dots of four bytes each and the end of the text. */
		char dots[40 * 4 + 1] = {0};
		int shown = 0;
		for (int i = 0; i < s->lock_len && shown < 40; i++) {
			/* One dot for each character, however many bytes it takes. */
			if ((s->lock_input[i] & 0xc0) != 0x80) {
				strcat(dots, "\xe2\x80\xa2 ");
				shown++;
			}
		}
		text(cr, dots, "DejaVu Sans 14", 0xffffff, 70, 148, w - 140, 1, true);
		text(cr, s->lock_wrong ? "Wrong password" : "Type your password and press Enter", "DejaVu Sans 10", s->lock_wrong ? 0xe0705c : 0xaaaaaa, 0, 198, w, 1, true);
	} else {
		text(cr, "Press any key to unlock", "DejaVu Sans 12", 0xdddddd, 0, 170, w, 1, true);
	}
	cairo_destroy(cr);
	s->lock_node = place(s, s->lock_node, buffer, ob.x + (ob.width - w) / 2, ob.y + (ob.height - h) / 2);
}

static int lock_tick(void *data) {
	struct server *s = data;
	if (!s->locked) {
		return 0;
	}
	s->lock_wrong = false;
	draw_lock(s);
	wl_event_source_timer_update(s->lock_timer, 30000);
	return 0;
}

static void emit_locked(struct server *s) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("lock_changed"));
	json_object_object_add(ev, "locked", json_object_new_boolean(s->locked));
	ipc_broadcast(s, ev);
}

void lock_begin(struct server *s) {
	if (s->locked || s->shortcuts_locked) {
		return;
	}
	switcher_cancel(s);
	confirm_close(s);
	assist_cancel(s);
	input_reset(s);
	s->query_open = false;
	s->locked = true;
	s->lock_len = 0;
	s->lock_wrong = false;
	mode_apply_layers(s);
	mode_refocus(s);
	input_refocus_pointer(s);
	if (!s->lock_timer) {
		s->lock_timer = wl_event_loop_add_timer(s->loop, lock_tick, s);
	}
	wl_event_source_timer_update(s->lock_timer, 30000);
	draw_lock(s);
	emit_locked(s);
}

static void lock_end(struct server *s) {
	s->locked = false;
	s->lock_len = 0;
	if (s->lock_node) {
		wlr_scene_node_set_enabled(&s->lock_node->node, false);
	}
	wl_event_source_timer_update(s->lock_timer, 0);
	mode_apply_layers(s);
	mode_refocus(s);
	input_refocus_pointer(s);
	emit_locked(s);
}

void lock_key(struct server *s, uint32_t sym, const char *utf8) {
	if (sym >= XKB_KEY_Shift_L && sym <= XKB_KEY_Hyper_R) {
		return;
	}
	if (!lock_password_set()) {
		lock_end(s);
		return;
	}
	if (sym == XKB_KEY_Return || sym == XKB_KEY_KP_Enter) {
		bool ok = lock_password_check(s->lock_input);
		memset(s->lock_input, 0, sizeof(s->lock_input));
		s->lock_len = 0;
		if (ok) {
			lock_end(s);
			return;
		}
		s->lock_wrong = true;
		wl_event_source_timer_update(s->lock_timer, 2000);
	} else if (sym == XKB_KEY_BackSpace) {
		/* A whole UTF-8 character: its continuation bytes and then the byte that leads them. */
		while (s->lock_len > 0) {
			unsigned char removed = (unsigned char)s->lock_input[--s->lock_len];
			s->lock_input[s->lock_len] = 0;
			if ((removed & 0xc0) != 0x80) {
				break;
			}
		}
	} else if (sym == XKB_KEY_Escape) {
		memset(s->lock_input, 0, sizeof(s->lock_input));
		s->lock_len = 0;
	} else if (utf8 && utf8[0] && (unsigned char)utf8[0] >= 0x20 && s->lock_len + (int)strlen(utf8) < (int)sizeof(s->lock_input) - 1) {
		strcat(s->lock_input, utf8);
		s->lock_len += (int)strlen(utf8);
	}
	draw_lock(s);
}

void lock_redraw(struct server *s) {
	if (s->locked) {
		draw_lock(s);
	}
}
