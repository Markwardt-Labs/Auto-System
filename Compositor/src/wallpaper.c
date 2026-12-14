#define _GNU_SOURCE
#include <cairo.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <wlr/types/wlr_buffer.h>
#include <wlr/util/log.h>

#include "server.h"

static bool state_path(char *buf, size_t size) {
	const char *dir = getenv("AUTOSYS_DATA");
	if (!dir || !dir[0]) {
		return false;
	}
	snprintf(buf, size, "%s/wallpapers.conf", dir);
	return true;
}

static void state_save(struct server *s) {
	char path[400];
	if (!state_path(path, sizeof(path))) {
		return;
	}
	FILE *f = fopen(path, "w");
	if (!f) {
		wlr_log(WLR_ERROR, "cannot save the wallpapers to %s", path);
		return;
	}
	fprintf(f, "wallpaper_interval = %d\n", s->cfg.wallpaper_interval_s);
	struct output_conf *c;
	wl_list_for_each(c, &s->cfg.outputs, link) {
		if (c->wallpaper_count == 0 && c->wallpaper_cleared) {
			fprintf(f, "output.%s.wallpaper_cleared = true\n", c->name);
		}
		for (int i = 0; i < c->wallpaper_count; i++) {
			fprintf(f, "output.%s.wallpaper = %s\n", c->name, c->wallpapers[i]);
		}
	}
	fclose(f);
}

const char *wallpaper_of(struct server *s, struct output *o) {
	struct output_conf *c = config_output(&s->cfg, o->wlr_output->name);
	if (c->wallpaper_count == 0) {
		return "";
	}
	return c->wallpapers[c->wallpaper_index % c->wallpaper_count];
}

void wallpaper_refresh(struct server *s, struct output *o) {
	const char *path = wallpaper_of(s, o);
	struct wlr_box box;
	output_box(o, &box);
	if (!path[0]) {
		if (o->wallpaper) {
			wlr_scene_node_destroy(&o->wallpaper->node);
			o->wallpaper = NULL;
		}
		o->wallpaper_path[0] = 0;
		return;
	}
	int w = o->wlr_output->width;
	int h = o->wlr_output->height;
	if (o->wallpaper && o->wallpaper_w == w && o->wallpaper_h == h && !strcmp(o->wallpaper_path, path)) {
		wlr_scene_node_set_position(&o->wallpaper->node, box.x, box.y);
		wlr_scene_buffer_set_dest_size(o->wallpaper, box.width, box.height);
		return;
	}
	cairo_surface_t *image = cairo_image_surface_create_from_png(path);
	if (cairo_surface_status(image) != CAIRO_STATUS_SUCCESS || w <= 0 || h <= 0) {
		wlr_log(WLR_ERROR, "cannot load the wallpaper %s", path);
		cairo_surface_destroy(image);
		return;
	}
	cairo_surface_t *target;
	struct wlr_buffer *buffer = cairo_buffer_new(w, h, &target);
	cairo_t *cr = cairo_create(target);
	double iw = cairo_image_surface_get_width(image);
	double ih = cairo_image_surface_get_height(image);
	double scale = (double)w / iw > (double)h / ih ? (double)w / iw : (double)h / ih;
	cairo_translate(cr, (w - iw * scale) / 2.0, (h - ih * scale) / 2.0);
	cairo_scale(cr, scale, scale);
	cairo_set_source_surface(cr, image, 0, 0);
	cairo_pattern_set_filter(cairo_get_source(cr), CAIRO_FILTER_GOOD);
	cairo_paint(cr);
	cairo_destroy(cr);
	cairo_surface_destroy(image);

	if (!o->wallpaper) {
		o->wallpaper = wlr_scene_buffer_create(s->layer_bg, NULL);
	}
	wlr_scene_buffer_set_buffer(o->wallpaper, buffer);
	wlr_buffer_drop(buffer);
	wlr_scene_node_set_position(&o->wallpaper->node, box.x, box.y);
	wlr_scene_buffer_set_dest_size(o->wallpaper, box.width, box.height);
	o->wallpaper_w = w;
	o->wallpaper_h = h;
	snprintf(o->wallpaper_path, sizeof(o->wallpaper_path), "%s", path);
}

static bool readable_png(const char *path) {
	cairo_surface_t *probe = cairo_image_surface_create_from_png(path);
	bool ok = cairo_surface_status(probe) == CAIRO_STATUS_SUCCESS;
	cairo_surface_destroy(probe);
	return ok;
}

static void changed(struct server *s, struct output *o) {
	wallpaper_refresh(s, o);
	state_save(s);
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("outputs_changed"));
	ipc_broadcast(s, ev);
}

bool wallpaper_set(struct server *s, const char *output_name, const char *path, const char **error) {
	struct output *o = output_by_name(s, output_name);
	if (!o) {
		*error = "unknown output";
		return false;
	}
	if (path && path[0] && !readable_png(path)) {
		*error = "the file is not a readable PNG image";
		return false;
	}
	struct output_conf *c = config_output(&s->cfg, output_name);
	c->wallpaper_count = 0;
	c->wallpaper_index = 0;
	if (path && path[0]) {
		snprintf(c->wallpapers[c->wallpaper_count++], sizeof(c->wallpapers[0]), "%s", path);
	}
	c->wallpaper_cleared = c->wallpaper_count == 0;
	changed(s, o);
	return true;
}

bool wallpaper_add(struct server *s, const char *output_name, const char *path, const char **error) {
	struct output *o = output_by_name(s, output_name);
	if (!o) {
		*error = "unknown output";
		return false;
	}
	if (!path || !path[0] || !readable_png(path)) {
		*error = "the file is not a readable PNG image";
		return false;
	}
	struct output_conf *c = config_output(&s->cfg, output_name);
	for (int i = 0; i < c->wallpaper_count; i++) {
		if (!strcmp(c->wallpapers[i], path)) {
			return true;
		}
	}
	if (c->wallpaper_count >= 16) {
		*error = "an output can have at most 16 wallpapers";
		return false;
	}
	snprintf(c->wallpapers[c->wallpaper_count++], sizeof(c->wallpapers[0]), "%s", path);
	c->wallpaper_cleared = false;
	changed(s, o);
	return true;
}

bool wallpaper_remove(struct server *s, const char *output_name, const char *path, const char **error) {
	struct output *o = output_by_name(s, output_name);
	if (!o) {
		*error = "unknown output";
		return false;
	}
	struct output_conf *c = config_output(&s->cfg, output_name);
	for (int i = 0; i < c->wallpaper_count; i++) {
		if (path && !strcmp(c->wallpapers[i], path)) {
			memmove(c->wallpapers[i], c->wallpapers[i + 1], (size_t)(c->wallpaper_count - i - 1) * sizeof(c->wallpapers[0]));
			c->wallpaper_count--;
			if (c->wallpaper_index >= c->wallpaper_count) {
				c->wallpaper_index = 0;
			}
			c->wallpaper_cleared = c->wallpaper_count == 0;
			changed(s, o);
			return true;
		}
	}
	*error = "that wallpaper is not in the list";
	return false;
}

void wallpaper_next(struct server *s) {
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		struct output_conf *c = config_output(&s->cfg, o->wlr_output->name);
		if (c->wallpaper_count > 1) {
			c->wallpaper_index = (c->wallpaper_index + 1) % c->wallpaper_count;
			wallpaper_refresh(s, o);
		}
	}
}

static int wallpaper_tick(void *data) {
	struct server *s = data;
	wallpaper_next(s);
	wallpaper_start_timer(s);
	return 0;
}

void wallpaper_start_timer(struct server *s) {
	if (!s->wallpaper_timer) {
		s->wallpaper_timer = wl_event_loop_add_timer(s->loop, wallpaper_tick, s);
	}
	int seconds = s->cfg.wallpaper_interval_s;
	wl_event_source_timer_update(s->wallpaper_timer, seconds > 0 ? seconds * 1000 : 0);
}

void wallpaper_set_interval(struct server *s, int seconds) {
	s->cfg.wallpaper_interval_s = seconds < 0 ? 0 : seconds;
	state_save(s);
	wallpaper_start_timer(s);
}

void wallpaper_init(struct server *s) {
	char path[400];
	if (!state_path(path, sizeof(path))) {
		return;
	}
	FILE *f = fopen(path, "r");
	if (!f) {
		return;
	}
	char line[700];
	char seen[16][64];
	int seen_count = 0;
	while (fgets(line, sizeof(line), f)) {
		line[strcspn(line, "\r\n")] = 0;
		int interval;
		if (sscanf(line, "wallpaper_interval = %d", &interval) == 1) {
			s->cfg.wallpaper_interval_s = interval;
			continue;
		}
		char name[64], file[512];
		if (sscanf(line, "output.%63[^.].wallpaper_cleared = %511s", name, file) == 2) {
			struct output_conf *c = config_output(&s->cfg, name);
			c->wallpaper_count = 0;
			c->wallpaper_cleared = true;
			continue;
		}
		if (sscanf(line, "output.%63[^.].wallpaper = %511[^\n]", name, file) == 2) {
			struct output_conf *c = config_output(&s->cfg, name);
			bool first = true;
			for (int i = 0; i < seen_count; i++) {
				if (!strcmp(seen[i], name)) {
					first = false;
				}
			}
			if (first && seen_count < 16) {
				snprintf(seen[seen_count++], sizeof(seen[0]), "%s", name);
				c->wallpaper_count = 0;
			}
			if (c->wallpaper_count < 16) {
				snprintf(c->wallpapers[c->wallpaper_count++], sizeof(c->wallpapers[0]), "%s", file);
			}
		}
	}
	fclose(f);
}
