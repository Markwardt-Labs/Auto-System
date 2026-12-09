#define _GNU_SOURCE
#include <cairo.h>
#include <pango/pangocairo.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/wait.h>
#include <unistd.h>

#include <wlr/types/wlr_buffer.h>
#include <wlr/util/log.h>

#include "server.h"

#define SPLASH_W 360
#define SPLASH_H 330

struct wlr_buffer *cairo_buffer_new(int width, int height, cairo_surface_t **surface);

static struct wlr_buffer *splash_logo_buffer(void) {
	cairo_surface_t *surface;
	struct wlr_buffer *buffer = cairo_buffer_new(SPLASH_W, SPLASH_H, &surface);
	cairo_t *cr = cairo_create(surface);
	cairo_set_operator(cr, CAIRO_OPERATOR_CLEAR);
	cairo_paint(cr);
	cairo_set_operator(cr, CAIRO_OPERATOR_OVER);

	const char *path = getenv("AUTOSYS_LOGO");
	if (!path || !path[0]) {
		path = "/usr/share/auto-system/logo.png";
	}
	cairo_surface_t *logo = cairo_image_surface_create_from_png(path);
	if (cairo_surface_status(logo) == CAIRO_STATUS_SUCCESS) {
		int lw = cairo_image_surface_get_width(logo);
		int lh = cairo_image_surface_get_height(logo);
		cairo_save(cr);
		cairo_translate(cr, (SPLASH_W - 256) / 2.0, 0);
		cairo_scale(cr, 256.0 / lw, 256.0 / lh);
		cairo_set_source_surface(cr, logo, 0, 0);
		cairo_paint(cr);
		cairo_restore(cr);
	}
	cairo_surface_destroy(logo);

	PangoLayout *layout = pango_cairo_create_layout(cr);
	PangoFontDescription *font = pango_font_description_from_string("DejaVu Sans 20");
	pango_layout_set_font_description(layout, font);
	pango_font_description_free(font);
	pango_layout_set_text(layout, "Auto System", -1);
	int tw, th;
	pango_layout_get_pixel_size(layout, &tw, &th);
	cairo_set_source_rgb(cr, 0.8, 0.8, 0.8);
	cairo_move_to(cr, (SPLASH_W - tw) / 2.0, 274);
	pango_cairo_show_layout(cr, layout);
	g_object_unref(layout);
	cairo_destroy(cr);
	return buffer;
}

void splash_init(struct server *s) {
	s->splash_visible = s->cfg.splash;
}

void splash_arrange(struct server *s) {
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (!s->splash_visible) {
			continue;
		}
		struct wlr_box box;
		output_box(o, &box);
		if (!o->splash_bg) {
			float colour[4] = {0x1e / 255.0f, 0x1e / 255.0f, 0x1e / 255.0f, 1.0f};
			o->splash_bg = wlr_scene_rect_create(s->layer_splash, 1, 1, colour);
		}
		wlr_scene_node_set_position(&o->splash_bg->node, box.x, box.y);
		wlr_scene_rect_set_size(o->splash_bg, box.width, box.height);
		if (!o->splash_logo) {
			struct wlr_buffer *buffer = splash_logo_buffer();
			o->splash_logo = wlr_scene_buffer_create(s->layer_splash, buffer);
			wlr_buffer_drop(buffer);
		}
		wlr_scene_node_set_position(&o->splash_logo->node, box.x + (box.width - SPLASH_W) / 2, box.y + (box.height - SPLASH_H) / 2);
	}
}

void splash_hide(struct server *s) {
	if (!s->splash_visible) {
		return;
	}
	s->splash_visible = false;
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (o->splash_bg) {
			wlr_scene_node_destroy(&o->splash_bg->node);
			o->splash_bg = NULL;
		}
		if (o->splash_logo) {
			wlr_scene_node_destroy(&o->splash_logo->node);
			o->splash_logo = NULL;
		}
	}
}

void compositor_ready(struct server *s) {
	if (s->ready_written) {
		return;
	}
	s->ready_written = true;
	char marker[400];
	snprintf(marker, sizeof(marker), "%s/compositor-ready", s->runtime_dir);
	FILE *f = fopen(marker, "w");
	if (f) {
		fclose(f);
	}
	wlr_log(WLR_INFO, "the first frame was presented");
	const char *hook = getenv("AUTOSYS_READY_HOOK");
	if (hook && hook[0]) {
		pid_t child = fork();
		if (child == 0) {
			if (fork() == 0) {
				setsid();
				execl("/bin/sh", "sh", "-c", hook, (char *)NULL);
				_exit(127);
			}
			_exit(0);
		} else if (child > 0) {
			waitpid(child, NULL, 0);
		}
	}
}
