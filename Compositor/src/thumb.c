#define _GNU_SOURCE
#include <cairo.h>
#include <drm_fourcc.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <wlr/render/drm_format_set.h>
#include <wlr/render/pass.h>
#include <wlr/render/wlr_texture.h>
#include <wlr/util/log.h>

#include "server.h"

#define THUMB_MAX_W 480
#define THUMB_MAX_H 300

struct thumb_header {
	uint32_t magic;
	uint32_t version;
	uint32_t seq;
	uint32_t width;
	uint32_t height;
	uint32_t stride;
	uint32_t format;
	uint32_t reserved;
};

static bool read_buffer(struct server *s, struct wlr_buffer *buffer, uint32_t format, void *dst, uint32_t stride) {
	struct wlr_texture *texture = wlr_texture_from_buffer(s->renderer, buffer);
	if (!texture) {
		return false;
	}
	struct wlr_texture_read_pixels_options options = {
		.data = dst,
		.format = format,
		.stride = stride,
	};
	bool ok = wlr_texture_read_pixels(texture, &options);
	wlr_texture_destroy(texture);
	return ok;
}

bool buffer_write_png(struct server *s, struct wlr_buffer *buffer, const char *path, const struct wlr_box *crop) {
	uint32_t stride = (uint32_t)buffer->width * 4;
	void *data = calloc(1, (size_t)stride * buffer->height);
	if (!data) {
		return false;
	}
	struct wlr_box all = { 0, 0, buffer->width, buffer->height }, part = all;
	if (crop && !wlr_box_intersection(&part, crop, &all)) {
		free(data);
		return false;
	}
	bool ok = read_buffer(s, buffer, DRM_FORMAT_XRGB8888, data, stride);
	if (ok) {
		cairo_surface_t *surface = cairo_image_surface_create_for_data(
			(unsigned char *)data + (size_t)part.y * stride + (size_t)part.x * 4, CAIRO_FORMAT_RGB24,
			part.width, part.height, (int)stride);
		ok = cairo_surface_write_to_png(surface, path) == CAIRO_STATUS_SUCCESS;
		cairo_surface_destroy(surface);
	}
	free(data);
	return ok;
}

struct window_draw {
	struct wlr_render_pass *pass;
};

static void draw_surface(struct wlr_surface *surface, int sx, int sy, void *data) {
	struct window_draw *draw = data;
	struct wlr_texture *texture = wlr_surface_get_texture(surface);
	if (!texture) {
		return;
	}
	struct wlr_render_texture_options options = {
		.texture = texture,
		.dst_box = { sx, sy, surface->current.width, surface->current.height },
		.filter_mode = WLR_SCALE_FILTER_BILINEAR,
	};
	wlr_render_pass_add_texture(draw->pass, &options);
}

/* One window at its own size, also when another one covers it. */
bool view_screenshot(struct server *s, struct view *v, const char *path) {
	struct wlr_surface *surface = view_surface(v);
	if (!surface || !wlr_surface_has_buffer(surface) || surface->current.width < 1 || surface->current.height < 1) {
		return false;
	}
	struct wlr_buffer *buffer = wlr_allocator_create_buffer(s->allocator, surface->current.width,
		surface->current.height, render_format(s));
	if (!buffer) {
		return false;
	}
	struct window_draw draw = { .pass = wlr_renderer_begin_buffer_pass(s->renderer, buffer, NULL) };
	if (!draw.pass) {
		wlr_buffer_drop(buffer);
		return false;
	}
	wlr_render_pass_add_rect(draw.pass, &(struct wlr_render_rect_options){
		.box = { 0, 0, surface->current.width, surface->current.height },
		.color = { 0, 0, 0, 1 },
	});
	wlr_surface_for_each_surface(surface, draw_surface, &draw);
	bool ok = wlr_render_pass_submit(draw.pass) && buffer_write_png(s, buffer, path, NULL);
	wlr_buffer_drop(buffer);
	return ok;
}

bool thumb_render(struct server *s, struct view *v) {
	struct wlr_surface *surface = view_surface(v);
	if (!surface || !wlr_surface_has_buffer(surface)) {
		return false;
	}
	struct wlr_texture *texture = wlr_surface_get_texture(surface);
	if (!texture || texture->width == 0 || texture->height == 0) {
		return false;
	}
	double scale = 1.0;
	double sx = (double)THUMB_MAX_W / texture->width;
	double sy = (double)THUMB_MAX_H / texture->height;
	scale = sx < sy ? sx : sy;
	if (scale > 1.0) {
		scale = 1.0;
	}
	int tw = (int)(texture->width * scale);
	int th = (int)(texture->height * scale);
	if (tw < 1) {
		tw = 1;
	}
	if (th < 1) {
		th = 1;
	}

	const struct wlr_drm_format *format = render_format(s);
	struct wlr_buffer *buffer = wlr_allocator_create_buffer(s->allocator, tw, th, format);
	if (!buffer) {
		return false;
	}
	struct wlr_render_pass *pass = wlr_renderer_begin_buffer_pass(s->renderer, buffer, NULL);
	if (!pass) {
		wlr_buffer_drop(buffer);
		return false;
	}
	struct wlr_render_rect_options clear = {
		.box = { 0, 0, tw, th },
		.color = { 0, 0, 0, 0 },
		.blend_mode = WLR_RENDER_BLEND_MODE_NONE,
	};
	wlr_render_pass_add_rect(pass, &clear);
	struct wlr_render_texture_options draw = {
		.texture = texture,
		.dst_box = { 0, 0, tw, th },
		.filter_mode = WLR_SCALE_FILTER_BILINEAR,
	};
	wlr_render_pass_add_texture(pass, &draw);
	if (!wlr_render_pass_submit(pass)) {
		wlr_buffer_drop(buffer);
		return false;
	}

	size_t stride = (size_t)tw * 4;
	size_t total = sizeof(struct thumb_header) + stride * th;
	unsigned char *file = malloc(total);
	if (!file) {
		wlr_buffer_drop(buffer);
		return false;
	}
	bool ok = read_buffer(s, buffer, DRM_FORMAT_ARGB8888, file + sizeof(struct thumb_header), (uint32_t)stride);
	wlr_buffer_drop(buffer);
	if (!ok) {
		free(file);
		return false;
	}
	v->thumb_seq++;
	v->thumb_w = tw;
	v->thumb_h = th;
	struct thumb_header header = {
		.magic = 0x4D485441,
		.version = 1,
		.seq = v->thumb_seq,
		.width = (uint32_t)tw,
		.height = (uint32_t)th,
		.stride = (uint32_t)stride,
		.format = 0,
	};
	memcpy(file, &header, sizeof(header));

	char path[400], tmp[420];
	snprintf(path, sizeof(path), "%s/%u.bgra", s->thumb_dir, v->id);
	snprintf(tmp, sizeof(tmp), "%s.tmp", path);
	int fd = open(tmp, O_WRONLY | O_CREAT | O_TRUNC | O_CLOEXEC, 0600);
	if (fd < 0) {
		free(file);
		return false;
	}
	size_t off = 0;
	while (off < total) {
		ssize_t n = write(fd, file + off, total - off);
		if (n <= 0) {
			ok = false;
			break;
		}
		off += (size_t)n;
	}
	close(fd);
	free(file);
	if (!ok || rename(tmp, path) != 0) {
		unlink(tmp);
		return false;
	}
	v->dirty = false;
	ipc_emit_thumbnail(s, v);
	return true;
}

static int thumb_tick(void *data) {
	struct server *s = data;
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role == ROLE_NORMAL && v->mapped && (v->dirty || v->thumb_seq == 0)) {
			thumb_render(s, v);
		}
	}
	int interval = s->mode == MODE_OVERVIEW ? s->cfg.overview_thumb_interval_ms : s->cfg.thumb_interval_ms;
	if (interval < 20) {
		interval = 20;
	}
	wl_event_source_timer_update(s->thumb_timer, interval);
	return 0;
}

void thumb_init(struct server *s) {
	s->thumb_timer = wl_event_loop_add_timer(s->loop, thumb_tick, s);
	wl_event_source_timer_update(s->thumb_timer, s->cfg.thumb_interval_ms > 0 ? s->cfg.thumb_interval_ms : 500);
}
