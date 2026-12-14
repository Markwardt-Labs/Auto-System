#define _GNU_SOURCE
#include <cairo.h>
#include <drm_fourcc.h>
#include <pango/pangocairo.h>
#include <stdlib.h>
#include <string.h>

#include <wlr/interfaces/wlr_buffer.h>
#include <wlr/types/wlr_buffer.h>

#include "server.h"

struct cairo_buffer {
	struct wlr_buffer base;
	cairo_surface_t *surface;
};

static void cairo_buffer_destroy(struct wlr_buffer *wlr_buffer) {
	struct cairo_buffer *buffer = wl_container_of(wlr_buffer, buffer, base);
	cairo_surface_destroy(buffer->surface);
	free(buffer);
}

static bool cairo_buffer_begin(struct wlr_buffer *wlr_buffer, uint32_t flags,
		void **data, uint32_t *format, size_t *stride) {
	struct cairo_buffer *buffer = wl_container_of(wlr_buffer, buffer, base);
	if (flags & WLR_BUFFER_DATA_PTR_ACCESS_WRITE) {
		return false;
	}
	cairo_surface_flush(buffer->surface);
	*data = cairo_image_surface_get_data(buffer->surface);
	*format = DRM_FORMAT_ARGB8888;
	*stride = (size_t)cairo_image_surface_get_stride(buffer->surface);
	return true;
}

static void cairo_buffer_end(struct wlr_buffer *wlr_buffer) {
}

static const struct wlr_buffer_impl cairo_buffer_impl = {
	.destroy = cairo_buffer_destroy,
	.begin_data_ptr_access = cairo_buffer_begin,
	.end_data_ptr_access = cairo_buffer_end,
};

struct wlr_buffer *cairo_buffer_new(int width, int height, cairo_surface_t **surface) {
	struct cairo_buffer *buffer = calloc(1, sizeof(*buffer));
	buffer->surface = cairo_image_surface_create(CAIRO_FORMAT_ARGB32, width, height);
	wlr_buffer_init(&buffer->base, &cairo_buffer_impl, width, height);
	*surface = buffer->surface;
	return &buffer->base;
}

static struct cairo_buffer *cairo_buffer_create(int width, int height) {
	struct cairo_buffer *buffer = calloc(1, sizeof(*buffer));
	buffer->surface = cairo_image_surface_create(CAIRO_FORMAT_ARGB32, width, height);
	wlr_buffer_init(&buffer->base, &cairo_buffer_impl, width, height);
	return buffer;
}

static void set_source(cairo_t *cr, unsigned rgb) {
	cairo_set_source_rgb(cr, ((rgb >> 16) & 0xff) / 255.0, ((rgb >> 8) & 0xff) / 255.0, (rgb & 0xff) / 255.0);
}

static void draw_buttons(cairo_t *cr, int w, int th, bool maximized, bool close_only, unsigned fg) {
	set_source(cr, fg);
	cairo_set_line_width(cr, 1.2);
	double cy = th / 2.0;
	double close_cx = w - th / 2.0;
	double d = 5.0;
	cairo_move_to(cr, close_cx - d, cy - d);
	cairo_line_to(cr, close_cx + d, cy + d);
	cairo_move_to(cr, close_cx + d, cy - d);
	cairo_line_to(cr, close_cx - d, cy + d);
	cairo_stroke(cr);
	if (close_only) {
		return;
	}
	double max_cx = w - th * 1.5;
	if (maximized) {
		cairo_rectangle(cr, max_cx - d + 2.5, cy - d - 0.5 + 0.5, 2 * d - 2.5, 2 * d - 2.5);
		cairo_stroke(cr);
		cairo_rectangle(cr, max_cx - d + 0.5, cy - d + 2.5 + 0.5, 2 * d - 2.5, 2 * d - 2.5);
		cairo_stroke(cr);
	} else {
		cairo_rectangle(cr, max_cx - d + 0.5, cy - d + 0.5, 2 * d, 2 * d);
		cairo_stroke(cr);
	}
}

void decor_update(struct view *v) {
	struct server *s = v->server;
	int th = view_deco_height(v);
	if (th <= 0 || !v->mapped || v->geo.width <= 0) {
		if (v->deco) {
			wlr_scene_node_set_enabled(&v->deco->node, false);
		}
		return;
	}
	bool focused = s->focused == v;
	int w = v->geo.width < VIEW_MAX_SIZE ? v->geo.width : VIEW_MAX_SIZE;
	const char *title = v->title ? v->title : "";
	if (v->deco && v->deco_w == w && v->deco_focused == focused && v->deco_max == v->maximized
			&& v->deco_close_only == view_close_only(v) && v->deco_title && !strcmp(v->deco_title, title)) {
		wlr_scene_node_set_enabled(&v->deco->node, true);
		wlr_scene_node_set_position(&v->deco->node, 0, -th);
		return;
	}
	struct cairo_buffer *buffer = cairo_buffer_create(w, th);
	if (cairo_surface_status(buffer->surface) != CAIRO_STATUS_SUCCESS) {
		/* Such a surface has no pixels to upload. */
		wlr_buffer_drop(&buffer->base);
		return;
	}
	cairo_t *cr = cairo_create(buffer->surface);
	set_source(cr, focused ? 0x3c3c3c : 0x2d2d2d);
	cairo_paint(cr);
	set_source(cr, 0x1e1e1e);
	cairo_rectangle(cr, 0, th - 1, w, 1);
	cairo_fill(cr);

	unsigned fg = focused ? 0xcccccc : 0x969696;
	PangoLayout *layout = pango_cairo_create_layout(cr);
	PangoFontDescription *font = pango_font_description_from_string("DejaVu Sans 9");
	pango_layout_set_font_description(layout, font);
	pango_font_description_free(font);
	pango_layout_set_text(layout, title, -1);
	int text_w = w - 2 * th - 20;
	if (text_w < 0) {
		text_w = 0;
	}
	pango_layout_set_width(layout, text_w * PANGO_SCALE);
	pango_layout_set_ellipsize(layout, PANGO_ELLIPSIZE_END);
	int tw, tpx;
	pango_layout_get_pixel_size(layout, &tw, &tpx);
	set_source(cr, fg);
	cairo_move_to(cr, 10, (th - tpx) / 2.0);
	pango_cairo_show_layout(cr, layout);
	g_object_unref(layout);

	draw_buttons(cr, w, th, v->maximized, view_close_only(v), fg);
	cairo_destroy(cr);

	if (!v->deco) {
		v->deco = wlr_scene_buffer_create(v->tree, NULL);
	}
	wlr_scene_buffer_set_buffer(v->deco, &buffer->base);
	wlr_buffer_drop(&buffer->base);
	wlr_scene_node_set_enabled(&v->deco->node, true);
	wlr_scene_node_set_position(&v->deco->node, 0, -th);

	v->deco_w = w;
	v->deco_focused = focused;
	v->deco_max = v->maximized;
	v->deco_close_only = view_close_only(v);
	free(v->deco_title);
	v->deco_title = strdup(title);
}

void decor_destroy(struct view *v) {
	v->deco = NULL;
}

enum hit_kind decor_hit(struct view *v, double lx, double ly) {
	int th = view_deco_height(v);
	if (th <= 0) {
		return HIT_NONE;
	}
	if (lx < v->geo.x || lx >= v->geo.x + v->geo.width || ly < v->geo.y - th || ly >= v->geo.y) {
		return HIT_NONE;
	}
	double rx = lx - v->geo.x;
	if (rx >= v->geo.width - th) {
		return HIT_BTN_CLOSE;
	}
	if (rx >= v->geo.width - 2 * th && !view_close_only(v)) {
		return HIT_BTN_MAXIMIZE;
	}
	return HIT_TITLEBAR;
}

uint32_t decor_edges(struct view *v, double lx, double ly) {
	if (v->maximized || v->fullscreen || view_deco_height(v) <= 0) {
		return 0;
	}
	struct wlr_box b;
	view_outer_box(v, &b);
	int m = v->server->cfg.border;
	if (lx < b.x - m || lx >= b.x + b.width + m || ly < b.y - m || ly >= b.y + b.height + m) {
		return 0;
	}
	uint32_t edges = 0;
	if (lx < b.x) {
		edges |= WLR_EDGE_LEFT;
	} else if (lx >= b.x + b.width) {
		edges |= WLR_EDGE_RIGHT;
	}
	if (ly >= b.y + b.height) {
		edges |= WLR_EDGE_BOTTOM;
	}
	if (ly < b.y) {
		edges |= WLR_EDGE_TOP;
	}
	return edges;
}
