#define _GNU_SOURCE
#include <drm_fourcc.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

#include <wlr/render/drm_format_set.h>
#include <wlr/render/swapchain.h>
#include <wlr/types/wlr_damage_ring.h>
#include <wlr/util/log.h>

#include "server.h"

static void output_frame(struct wl_listener *listener, void *data) {
	struct output *output = wl_container_of(listener, output, frame);
	struct wlr_scene_output *scene_output = output->scene_output;
	wlr_scene_output_commit(scene_output, NULL);
	compositor_ready(output->server);
	struct timespec now;
	clock_gettime(CLOCK_MONOTONIC, &now);
	wlr_scene_output_send_frame_done(scene_output, &now);
}

static void output_request_state(struct wl_listener *listener, void *data) {
	struct output *output = wl_container_of(listener, output, request_state);
	const struct wlr_output_event_request_state *event = data;
	wlr_output_commit_state(output->wlr_output, event->state);
	outputs_arrange(output->server);
}

static void output_destroy(struct wl_listener *listener, void *data) {
	struct output *output = wl_container_of(listener, output, destroy);
	struct server *s = output->server;
	wl_list_remove(&output->frame.link);
	wl_list_remove(&output->request_state.link);
	wl_list_remove(&output->destroy.link);
	wl_list_remove(&output->link);
	/* The layout drops it only after this handler, and nothing may be arranged onto it. */
	wlr_output_layout_remove(s->output_layout, output->wlr_output);
	wlr_scene_node_destroy(&output->background->node);
	if (output->splash_bg) {
		wlr_scene_node_destroy(&output->splash_bg->node);
	}
	if (output->splash_logo) {
		wlr_scene_node_destroy(&output->splash_logo->node);
	}
	if (output->wallpaper) {
		wlr_scene_node_destroy(&output->wallpaper->node);
	}
	free(output);
	if (s->quitting) {
		return;
	}
	outputs_arrange(s);
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("outputs_changed"));
	ipc_broadcast(s, ev);
}

/* The mode of a size whose refresh rate is closest to the wanted one, or the highest when none is wanted. */
static struct wlr_output_mode *find_mode(struct wlr_output *output, int width, int height, int refresh_mhz) {
	struct wlr_output_mode *best = NULL, *m;
	wl_list_for_each(m, &output->modes, link) {
		if (m->width != width || m->height != height) {
			continue;
		}
		if (!best || (refresh_mhz > 0 ? abs(m->refresh - refresh_mhz) < abs(best->refresh - refresh_mhz)
				: m->refresh > best->refresh)) {
			best = m;
		}
	}
	return best;
}

/* The output transform that turns the picture by a number of degrees. */
static enum wl_output_transform transform_of(int rotation) {
	switch (rotation) {
	case 90:
		return WL_OUTPUT_TRANSFORM_90;
	case 180:
		return WL_OUTPUT_TRANSFORM_180;
	case 270:
		return WL_OUTPUT_TRANSFORM_270;
	default:
		return WL_OUTPUT_TRANSFORM_NORMAL;
	}
}

static int rotation_of(enum wl_output_transform transform) {
	switch (transform) {
	case WL_OUTPUT_TRANSFORM_90:
		return 90;
	case WL_OUTPUT_TRANSFORM_180:
		return 180;
	case WL_OUTPUT_TRANSFORM_270:
		return 270;
	default:
		return 0;
	}
}

static void server_new_output(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_output);
	struct wlr_output *wlr_output = data;

	wlr_output_init_render(wlr_output, s->allocator, s->renderer);

	struct output_conf *conf = config_output(&s->cfg, wlr_output->name);

	struct wlr_output_state state;
	wlr_output_state_init(&state);
	wlr_output_state_set_enabled(&state, true);
	struct wlr_output_mode *mode = NULL;
	if (conf->has_mode) {
		mode = find_mode(wlr_output, conf->width, conf->height, conf->refresh_mhz);
		if (!mode && wl_list_empty(&wlr_output->modes)) {
			wlr_output_state_set_custom_mode(&state, conf->width, conf->height, conf->refresh_mhz);
		}
	}
	if (!mode) {
		mode = wlr_output_preferred_mode(wlr_output);
	}
	if (mode) {
		wlr_output_state_set_mode(&state, mode);
	}
	if (conf->has_scale) {
		wlr_output_state_set_scale(&state, conf->scale);
	}
	if (conf->has_rotation) {
		wlr_output_state_set_transform(&state, transform_of(conf->rotation));
	}
	if (s->night_kelvin > 0 && s->night_kelvin < NIGHT_NEUTRAL) {
		night_apply(s, wlr_output, &state);
	}
	if (!wlr_output_commit_state(wlr_output, &state)) {
		wlr_log(WLR_ERROR, "failed to commit initial state of %s", wlr_output->name);
	}
	wlr_output_state_finish(&state);

	struct output *output = calloc(1, sizeof(*output));
	output->wlr_output = wlr_output;
	output->server = s;
	output->frame.notify = output_frame;
	wl_signal_add(&wlr_output->events.frame, &output->frame);
	output->request_state.notify = output_request_state;
	wl_signal_add(&wlr_output->events.request_state, &output->request_state);
	output->destroy.notify = output_destroy;
	wl_signal_add(&wlr_output->events.destroy, &output->destroy);
	wl_list_insert(s->outputs.prev, &output->link);

	struct wlr_output_layout_output *l_output;
	if (conf->has_pos) {
		l_output = wlr_output_layout_add(s->output_layout, wlr_output, conf->x, conf->y);
	} else {
		l_output = wlr_output_layout_add_auto(s->output_layout, wlr_output);
	}
	output->scene_output = wlr_scene_output_create(s->scene, wlr_output);
	wlr_scene_output_layout_add_output(s->scene_layout, l_output, output->scene_output);
	output->background = wlr_scene_rect_create(s->layer_bg, 1, 1, s->cfg.background);

	wlr_xcursor_manager_load(s->cursor_mgr, wlr_output->scale);
	outputs_arrange(s);
	wlr_log(WLR_INFO, "output %s %dx%d", wlr_output->name, wlr_output->width, wlr_output->height);

	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("outputs_changed"));
	ipc_broadcast(s, ev);
}

static void outputs_state_path(char *buf, size_t size) {
	const char *dir = getenv("AUTOSYS_DATA");
	buf[0] = 0;
	if (dir && dir[0]) {
		snprintf(buf, size, "%s/outputs.conf", dir);
	}
}

void outputs_state_load(struct server *s) {
	char path[400];
	outputs_state_path(path, sizeof(path));
	if (!path[0]) {
		return;
	}
	char configured[sizeof(s->cfg.primary)];
	memcpy(configured, s->cfg.primary, sizeof(configured));
	s->cfg.primary[0] = 0;
	config_load(&s->cfg, path);
	s->primary_chosen = s->cfg.primary[0] != 0;
	if (!s->primary_chosen) {
		memcpy(s->cfg.primary, configured, sizeof(configured));
	}
}

void outputs_state_save(struct server *s) {
	char path[400];
	outputs_state_path(path, sizeof(path));
	if (!path[0]) {
		return;
	}
	mkdir(getenv("AUTOSYS_DATA"), 0700);
	FILE *f = fopen(path, "w");
	if (!f) {
		wlr_log(WLR_ERROR, "cannot save the output settings to %s", path);
		return;
	}
	if (s->primary_chosen) {
		fprintf(f, "primary = %s\n", s->cfg.primary);
	}
	struct output_conf *c;
	wl_list_for_each(c, &s->cfg.outputs, link) {
		if (c->has_mode && c->refresh_mhz > 0) {
			fprintf(f, "output.%s.mode = %dx%d@%.3f\n", c->name, c->width, c->height, c->refresh_mhz / 1000.0);
		} else if (c->has_mode) {
			fprintf(f, "output.%s.mode = %dx%d\n", c->name, c->width, c->height);
		}
		if (c->has_pos) {
			fprintf(f, "output.%s.pos = %d,%d\n", c->name, c->x, c->y);
		}
		if (c->has_scale) {
			fprintf(f, "output.%s.scale = %g\n", c->name, c->scale);
		}
		if (c->has_rotation) {
			fprintf(f, "output.%s.rotation = %d\n", c->name, c->rotation);
		}
	}
	fclose(f);
}

const char *output_configure(struct server *s, struct output *o, int width, int height, int refresh_mhz,
		double scale, int rotation, bool has_pos, int x, int y) {
	struct wlr_output *wo = o->wlr_output;
	struct output_conf *conf = config_output(&s->cfg, wo->name);
	struct wlr_output_state state;
	wlr_output_state_init(&state);
	int chosen_refresh = refresh_mhz > 0 ? refresh_mhz : 0;
	if (width > 0 && height > 0) {
		struct wlr_output_mode *best = find_mode(wo, width, height, refresh_mhz);
		if (best) {
			chosen_refresh = best->refresh;
			wlr_output_state_set_mode(&state, best);
		} else if (wl_list_empty(&wo->modes)) {
			wlr_output_state_set_custom_mode(&state, width, height, chosen_refresh);
		} else {
			wlr_output_state_finish(&state);
			return "this monitor has no such mode";
		}
	}
	if (scale > 0) {
		wlr_output_state_set_scale(&state, (float)scale);
	}
	if (rotation >= 0) {
		wlr_output_state_set_transform(&state, transform_of(rotation));
	}
	if (!wlr_output_commit_state(wo, &state)) {
		wlr_output_state_finish(&state);
		return "the monitor refused the change";
	}
	wlr_output_state_finish(&state);
	if (width > 0 && height > 0) {
		conf->width = width;
		conf->height = height;
		conf->refresh_mhz = chosen_refresh;
		conf->has_mode = true;
	}
	if (scale > 0) {
		conf->scale = (float)scale;
		conf->has_scale = true;
		wlr_xcursor_manager_load(s->cursor_mgr, wo->scale);
	}
	if (rotation >= 0) {
		conf->rotation = rotation;
		conf->has_rotation = true;
	}
	if (has_pos) {
		wlr_output_layout_add(s->output_layout, wo, x, y);
		conf->x = x;
		conf->y = y;
		conf->has_pos = true;
	}
	outputs_state_save(s);
	outputs_arrange(s);
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("outputs_changed"));
	ipc_broadcast(s, ev);
	return NULL;
}

void outputs_init(struct server *s) {
	s->new_output.notify = server_new_output;
	wl_signal_add(&s->backend->events.new_output, &s->new_output);
}

void output_box(struct output *o, struct wlr_box *box) {
	wlr_output_layout_get_box(o->server->output_layout, o->wlr_output, box);
}

struct output *output_by_name(struct server *s, const char *name) {
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (!strcmp(o->wlr_output->name, name)) {
			return o;
		}
	}
	return NULL;
}

struct output *output_primary(struct server *s) {
	if (s->cfg.primary[0]) {
		struct output *o = output_by_name(s, s->cfg.primary);
		if (o) {
			return o;
		}
	}
	if (wl_list_empty(&s->outputs)) {
		return NULL;
	}
	return wl_container_of(s->outputs.next, (struct output *)NULL, link);
}

struct output *output_at(struct server *s, double x, double y) {
	struct wlr_output *w = wlr_output_layout_output_at(s->output_layout, x, y);
	if (!w) {
		return NULL;
	}
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (o->wlr_output == w) {
			return o;
		}
	}
	return NULL;
}

void outputs_arrange(struct server *s) {
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		struct wlr_box box;
		output_box(o, &box);
		wlr_scene_node_set_position(&o->background->node, box.x, box.y);
		wlr_scene_rect_set_size(o->background, box.width, box.height);
		wallpaper_refresh(s, o);
	}
	splash_arrange(s);
	lock_redraw(s);
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->role != ROLE_NORMAL || v->maximized || v->fullscreen) {
			view_refit(v);
		} else if (!output_at(s, v->geo.x + v->geo.width / 2.0, v->geo.y + v->geo.height / 2.0)) {
			struct output *p = output_primary(s);
			if (p) {
				struct wlr_box b;
				output_box(p, &b);
				view_move(v, b.x + 40, b.y + 40 + view_deco_height(v));
			}
		}
	}
}

json_object *outputs_to_json(struct server *s) {
	json_object *arr = json_object_new_array();
	struct output *primary = output_primary(s);
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		struct wlr_box box;
		output_box(o, &box);
		json_object *j = json_object_new_object();
		json_object_object_add(j, "name", json_object_new_string(o->wlr_output->name));
		json_object_object_add(j, "x", json_object_new_int(box.x));
		json_object_object_add(j, "y", json_object_new_int(box.y));
		json_object_object_add(j, "width", json_object_new_int(box.width));
		json_object_object_add(j, "height", json_object_new_int(box.height));
		json_object_object_add(j, "scale", json_object_new_double(o->wlr_output->scale));
		json_object_object_add(j, "rotation", json_object_new_int(rotation_of(o->wlr_output->transform)));
		json_object_object_add(j, "primary", json_object_new_boolean(o == primary));
		json_object_object_add(j, "refresh", json_object_new_int(o->wlr_output->refresh));
		json_object_object_add(j, "enabled", json_object_new_boolean(o->wlr_output->enabled));
		json_object *modes = json_object_new_array();
		struct wlr_output_mode *mode;
		wl_list_for_each(mode, &o->wlr_output->modes, link) {
			char text[48];
			snprintf(text, sizeof(text), "%dx%d@%.2f", mode->width, mode->height, mode->refresh / 1000.0);
			json_object_array_add(modes, json_object_new_string(text));
		}
		json_object_object_add(j, "modes", modes);
		json_object_object_add(j, "wallpaper", json_object_new_string(wallpaper_of(s, o)));
		struct output_conf *conf = config_output(&s->cfg, o->wlr_output->name);
		json_object *list = json_object_new_array();
		for (int i = 0; i < conf->wallpaper_count; i++) {
			json_object_array_add(list, json_object_new_string(conf->wallpapers[i]));
		}
		json_object_object_add(j, "wallpapers", list);
		json_object_object_add(j, "wallpaper_interval", json_object_new_int(s->cfg.wallpaper_interval_s));
		json_object_array_add(arr, j);
	}
	return arr;
}

const struct wlr_drm_format *render_format(struct server *s) {
	static struct wlr_drm_format fallback = { .format = DRM_FORMAT_ARGB8888 };
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (o->wlr_output->swapchain) {
			return &o->wlr_output->swapchain->format;
		}
	}
	return &fallback;
}

bool output_screenshot(struct server *s, struct output *o, const char *path, const struct wlr_box *crop) {
	int w = o->wlr_output->width;
	int h = o->wlr_output->height;
	const struct wlr_drm_format *format = render_format(s);
	struct wlr_swapchain *swapchain = wlr_swapchain_create(s->allocator, w, h, format);
	if (!swapchain) {
		return false;
	}
	struct wlr_output_state state;
	wlr_output_state_init(&state);
	struct wlr_scene_output_state_options options = { .swapchain = swapchain };
	/* A fullscreen window would otherwise be handed over as the output's own buffer, which cannot be read back. */
	bool scanout = s->scene->direct_scanout;
	s->scene->direct_scanout = false;
	bool ok = wlr_scene_output_build_state(o->scene_output, &state, &options) && state.buffer;
	s->scene->direct_scanout = scanout;
	if (ok) {
		ok = buffer_write_png(s, state.buffer, path, crop);
	}
	wlr_output_state_finish(&state);
	wlr_swapchain_destroy(swapchain);
	wlr_damage_ring_add_whole(&o->scene_output->damage_ring);
	wlr_output_schedule_frame(o->wlr_output);
	return ok;
}
