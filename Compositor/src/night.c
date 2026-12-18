#include <math.h>
#include <stdlib.h>

#include "server.h"

static double clamp_unit(double value) {
	return value < 0 ? 0 : value > 1 ? 1 : value;
}

/* The colour of a black body at that temperature as shares of full white (the usual approximation of Tanner Helland). */
static void kelvin_to_rgb(int kelvin, double rgb[3]) {
	double t = kelvin / 100.0;
	double r = t <= 66 ? 255 : 329.698727446 * pow(t - 60, -0.1332047592);
	double g = t <= 66 ? 99.4708025861 * log(t) - 161.1195681661 : 288.1221695283 * pow(t - 60, -0.0755148492);
	double b = t >= 66 ? 255 : t <= 19 ? 0 : 138.5177312231 * log(t - 10) - 305.0447927307;
	rgb[0] = clamp_unit(r / 255);
	rgb[1] = clamp_unit(g / 255);
	rgb[2] = clamp_unit(b / 255);
}

bool night_apply(struct server *s, struct wlr_output *wlr_output, struct wlr_output_state *state) {
	size_t size = wlr_output_get_gamma_size(wlr_output);
	if (size == 0) {
		return false;
	}
	if (s->night_kelvin >= NIGHT_NEUTRAL) {
		return wlr_output_state_set_gamma_lut(state, 0, NULL, NULL, NULL);
	}
	uint16_t *ramp = malloc(size * 3 * sizeof(uint16_t));
	if (!ramp) {
		return false;
	}
	double rgb[3];
	kelvin_to_rgb(s->night_kelvin, rgb);
	for (size_t channel = 0; channel < 3; channel++) {
		for (size_t i = 0; i < size; i++) {
			ramp[channel * size + i] = (uint16_t)(65535.0 * ((double)i / (double)(size > 1 ? size - 1 : 1)) * rgb[channel]);
		}
	}
	bool ok = wlr_output_state_set_gamma_lut(state, size, ramp, ramp + size, ramp + 2 * size);
	free(ramp);
	return ok;
}

int night_set(struct server *s, int kelvin) {
	s->night_kelvin = kelvin;
	int applied = 0;
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		struct wlr_output_state state;
		wlr_output_state_init(&state);
		if (night_apply(s, o->wlr_output, &state) && wlr_output_commit_state(o->wlr_output, &state)) {
			applied++;
		}
		wlr_output_state_finish(&state);
	}
	return applied;
}

int night_supported(struct server *s) {
	int supported = 0;
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (wlr_output_get_gamma_size(o->wlr_output) > 0) {
			supported++;
		}
	}
	return supported;
}
