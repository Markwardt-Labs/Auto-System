/* What helps the user point the agent at something: holding Super to speak, dragging out a region of the screen and reading
 * the selected text. */
#define _GNU_SOURCE
#include <fcntl.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <wlr/types/wlr_data_device.h>
#include <wlr/types/wlr_primary_selection.h>
#include <wlr/util/log.h>

#include "server.h"

#define SELECTION_LIMIT 65536
/* A program that offers a selection may never finish writing it. */
#define SELECTION_TIMEOUT_MS 3000

static void emit_voice(struct server *s, const char *state) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("voice"));
	json_object_object_add(ev, "state", json_object_new_string(state));
	ipc_broadcast(s, ev);
}

static int voice_held(void *data) {
	struct server *s = data;
	if (s->super_down && !s->super_dirty && !s->shortcuts_locked && !s->locked && !s->region.active) {
		s->voice_active = true;
		query_open(s);
		emit_voice(s, "started");
	}
	return 0;
}

void assist_super_pressed(struct server *s) {
	if (s->cfg.voice_hold_ms > 0 && s->voice_timer) {
		wl_event_source_timer_update(s->voice_timer, s->cfg.voice_hold_ms);
	}
}

bool assist_super_released(struct server *s) {
	if (s->voice_timer) {
		wl_event_source_timer_update(s->voice_timer, 0);
	}
	if (!s->voice_active) {
		return false;
	}
	s->voice_active = false;
	emit_voice(s, s->super_dirty ? "cancelled" : "stopped");
	return true;
}

void assist_cancel(struct server *s) {
	wl_event_source_timer_update(s->voice_timer, 0);
	if (s->voice_active) {
		s->voice_active = false;
		emit_voice(s, "cancelled");
	}
	region_cancel(s);
}

static void emit_region(struct server *s, struct output *o, const struct wlr_box *box) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("region"));
	json_object_object_add(ev, "cancelled", json_object_new_boolean(!o));
	if (o) {
		json_object_object_add(ev, "output", json_object_new_string(o->wlr_output->name));
		json_object_object_add(ev, "x", json_object_new_int(box->x));
		json_object_object_add(ev, "y", json_object_new_int(box->y));
		json_object_object_add(ev, "width", json_object_new_int(box->width));
		json_object_object_add(ev, "height", json_object_new_int(box->height));
	}
	ipc_broadcast(s, ev);
}

static void region_end(struct server *s) {
	s->region.active = false;
	s->region.dragging = false;
	if (s->region.node) {
		wlr_scene_node_destroy(&s->region.node->node);
		s->region.node = NULL;
	}
	input_refocus_pointer(s);
}

bool region_begin(struct server *s) {
	if (s->locked || s->region.active) {
		return false;
	}
	query_close(s);
	s->region.active = true;
	s->region.dragging = false;
	wlr_seat_pointer_clear_focus(s->seat);
	wlr_cursor_set_xcursor(s->cursor, s->cursor_mgr, "crosshair");
	toast_show(s, "Select a region", "Drag with the mouse. Escape cancels.", 2500, NULL);
	return true;
}

void region_cancel(struct server *s) {
	if (s->region.active) {
		region_end(s);
		emit_region(s, NULL, NULL);
	}
}

static struct wlr_box region_box(struct server *s) {
	int x = (int)s->cursor->x, y = (int)s->cursor->y;
	struct wlr_box box = {
		.x = x < s->region.start_x ? x : s->region.start_x,
		.y = y < s->region.start_y ? y : s->region.start_y,
		.width = abs(x - s->region.start_x),
		.height = abs(y - s->region.start_y),
	};
	return box;
}

void region_motion(struct server *s) {
	wlr_cursor_set_xcursor(s->cursor, s->cursor_mgr, "crosshair");
	if (!s->region.dragging) {
		return;
	}
	struct wlr_box box = region_box(s);
	wlr_scene_rect_set_size(s->region.node, box.width, box.height);
	wlr_scene_node_set_position(&s->region.node->node, box.x, box.y);
}

void region_button(struct server *s, bool pressed) {
	if (pressed) {
		s->region.dragging = true;
		s->region.start_x = (int)s->cursor->x;
		s->region.start_y = (int)s->cursor->y;
		const float shade[4] = { 0.0f, 0.19f, 0.32f, 0.4f };
		s->region.node = wlr_scene_rect_create(s->layer_popup, 0, 0, shade);
		region_motion(s);
		return;
	}
	if (!s->region.dragging) {
		return;
	}
	struct wlr_box box = region_box(s);
	struct output *o = output_at(s, s->region.start_x, s->region.start_y);
	region_end(s);
	if (!o || box.width < 4 || box.height < 4) {
		emit_region(s, NULL, NULL);
		return;
	}
	/* In the pixels of the output's picture, which is what a screenshot is made of. */
	struct wlr_box ob, inside;
	output_box(o, &ob);
	if (!wlr_box_intersection(&inside, &box, &ob)) {
		emit_region(s, NULL, NULL);
		return;
	}
	float scale = o->wlr_output->scale;
	struct wlr_box pixels = {
		.x = (int)((inside.x - ob.x) * scale),
		.y = (int)((inside.y - ob.y) * scale),
		.width = (int)(inside.width * scale),
		.height = (int)(inside.height * scale),
	};
	emit_region(s, o, &pixels);
}

static void selection_finish(struct server *s) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("selection"));
	json_object_object_add(ev, "text", json_object_new_string_len(s->selection.data ? s->selection.data : "", (int)s->selection.length));
	ipc_broadcast(s, ev);
	wl_event_source_timer_update(s->selection.timer, 0);
	if (s->selection.source) {
		wl_event_source_remove(s->selection.source);
		s->selection.source = NULL;
	}
	if (s->selection.fd >= 0) {
		close(s->selection.fd);
		s->selection.fd = -1;
	}
	free(s->selection.data);
	s->selection.data = NULL;
	s->selection.length = 0;
}

static int selection_readable(int fd, uint32_t mask, void *data) {
	struct server *s = data;
	char chunk[4096];
	ssize_t n = read(fd, chunk, sizeof(chunk));
	if (n < 0 && (errno == EAGAIN || errno == EINTR)) {
		return 0;
	}
	if (n > 0 && s->selection.length + (size_t)n <= SELECTION_LIMIT) {
		char *grown = realloc(s->selection.data, s->selection.length + (size_t)n);
		if (grown) {
			memcpy(grown + s->selection.length, chunk, (size_t)n);
			s->selection.data = grown;
			s->selection.length += (size_t)n;
			return 0;
		}
	}
	selection_finish(s);
	return 0;
}

static int selection_expired(void *data) {
	selection_finish(data);
	return 0;
}

const char *text_mime_type(struct wl_array *types) {
	const char *wanted[] = { "text/plain;charset=utf-8", "UTF8_STRING", "text/plain" };
	for (size_t i = 0; i < sizeof(wanted) / sizeof(wanted[0]); i++) {
		char **type;
		wl_array_for_each(type, types) {
			if (!strcmp(*type, wanted[i])) {
				return *type;
			}
		}
	}
	return NULL;
}

/* The text is sent as a "selection" event: the marked text, or what was copied when nothing is marked. */
void selection_request(struct server *s) {
	if (s->selection.source) {
		return;
	}
	struct wlr_primary_selection_source *primary = s->seat->primary_selection_source;
	struct wlr_data_source *clipboard = s->seat->selection_source;
	const char *type = primary ? text_mime_type(&primary->mime_types) : NULL;
	bool marked = type != NULL;
	if (!marked && clipboard) {
		type = text_mime_type(&clipboard->mime_types);
	}
	int fds[2];
	if (!type || pipe2(fds, O_CLOEXEC) != 0) {
		selection_finish(s);
		return;
	}
	fcntl(fds[0], F_SETFL, O_NONBLOCK);
	s->selection.fd = fds[0];
	s->selection.source = wl_event_loop_add_fd(s->loop, fds[0], WL_EVENT_READABLE, selection_readable, s);
	wl_event_source_timer_update(s->selection.timer, SELECTION_TIMEOUT_MS);
	/* The source takes the writing end and closes it. */
	if (marked) {
		wlr_primary_selection_source_send(primary, type, fds[1]);
	} else {
		wlr_data_source_send(clipboard, type, fds[1]);
	}
}

void assist_init(struct server *s) {
	s->selection.fd = -1;
	s->selection.timer = wl_event_loop_add_timer(s->loop, selection_expired, s);
	s->voice_timer = wl_event_loop_add_timer(s->loop, voice_held, s);
}
