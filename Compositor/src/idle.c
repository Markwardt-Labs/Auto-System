#include <stdlib.h>

#include <wlr/types/wlr_idle_inhibit_v1.h>
#include <wlr/types/wlr_output.h>
#include <wlr/types/wlr_scene.h>
#include <wlr/util/log.h>

#include "server.h"

struct inhibitor {
	struct server *server;
	struct wl_listener destroy;
};

static void outputs_power(struct server *s, bool on) {
	struct output *o;
	wl_list_for_each(o, &s->outputs, link) {
		if (o->wlr_output->enabled == on) {
			continue;
		}
		struct wlr_output_state state;
		wlr_output_state_init(&state);
		wlr_output_state_set_enabled(&state, on);
		if (!wlr_output_commit_state(o->wlr_output, &state)) {
			wlr_log(WLR_ERROR, "failed to switch %s %s", o->wlr_output->name, on ? "on" : "off");
		} else if (on) {
			wlr_output_schedule_frame(o->wlr_output);
		}
		wlr_output_state_finish(&state);
	}
}

static void arm(struct server *s) {
	if (s->idle_timer) {
		wl_event_source_timer_update(s->idle_timer, s->cfg.idle_timeout_s > 0 ? s->cfg.idle_timeout_s * 1000 : 0);
	}
}

static int idle_fired(void *data) {
	struct server *s = data;
	if (s->idle_inhibitors > 0 || s->awake) {
		arm(s);
		return 0;
	}
	idle_blank(s);
	return 0;
}

void idle_blank(struct server *s) {
	if (!s->screens_off) {
		/* The lock only exists when the user set a password: without one the screen just goes dark. */
		if (!s->locked && lock_password_set()) {
			lock_begin(s);
		}
		s->screens_off = true;
		outputs_power(s, false);
	}
}

static void inhibitor_destroy(struct wl_listener *listener, void *data) {
	struct inhibitor *i = wl_container_of(listener, i, destroy);
	(void)data;
	i->server->idle_inhibitors--;
	wl_list_remove(&i->destroy.link);
	free(i);
}

static void new_inhibitor(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, new_idle_inhibitor);
	struct wlr_idle_inhibitor_v1 *wlr_inhibitor = data;
	struct inhibitor *i = calloc(1, sizeof(*i));
	if (!i) {
		return;
	}
	i->server = s;
	i->destroy.notify = inhibitor_destroy;
	wl_signal_add(&wlr_inhibitor->events.destroy, &i->destroy);
	s->idle_inhibitors++;
	idle_activity(s);
}

void idle_activity(struct server *s) {
	if (s->screens_off) {
		s->screens_off = false;
		outputs_power(s, true);
	}
	arm(s);
}

static int awake_expired(void *data) {
	idle_set_awake(data, false, 0);
	return 0;
}

void idle_set_awake(struct server *s, bool enabled, int seconds) {
	s->awake = enabled;
	wl_event_source_timer_update(s->awake_timer, enabled && seconds > 0 ? seconds * 1000 : 0);
	if (enabled) {
		idle_activity(s);
	}
}

void idle_set_timeout(struct server *s, int seconds) {
	s->cfg.idle_timeout_s = seconds;
	arm(s);
}

void idle_init(struct server *s) {
	s->awake_timer = wl_event_loop_add_timer(s->loop, awake_expired, s);
	s->idle_timer = wl_event_loop_add_timer(s->loop, idle_fired, s);
	s->idle_inhibit = wlr_idle_inhibit_v1_create(s->display);
	s->new_idle_inhibitor.notify = new_inhibitor;
	wl_signal_add(&s->idle_inhibit->events.new_inhibitor, &s->new_idle_inhibitor);
	arm(s);
}
