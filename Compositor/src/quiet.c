#include <json-c/json.h>

#include "server.h"

static void emit(struct server *s, int missed) {
	json_object *ev = json_object_new_object();
	json_object_object_add(ev, "event", json_object_new_string("quiet"));
	json_object_object_add(ev, "enabled", json_object_new_boolean(s->quiet));
	json_object_object_add(ev, "missed", json_object_new_int(missed));
	ipc_broadcast(s, ev);
}

static int quiet_expired(void *data) {
	struct server *s = data;
	quiet_set(s, false, 0);
	return 0;
}

void quiet_init(struct server *s) {
	s->quiet_timer = wl_event_loop_add_timer(s->loop, quiet_expired, s);
}

void quiet_set(struct server *s, bool enabled, int seconds) {
	bool changed = s->quiet != enabled;
	int missed = s->quiet_missed;
	s->quiet = enabled;
	if (enabled) {
		s->quiet_missed = changed ? 0 : s->quiet_missed;
	} else {
		s->quiet_missed = 0;
	}
	if (s->quiet_timer) {
		/* Zero disarms, so "until turned off" and "switched off" both leave no timer running. */
		wl_event_source_timer_update(s->quiet_timer, enabled && seconds > 0 ? seconds * 1000 : 0);
	}
	if (changed) {
		emit(s, enabled ? 0 : missed);
	}
}

bool quiet_hold(struct server *s, bool urgent) {
	if (!s->quiet || urgent) {
		return false;
	}
	s->quiet_missed++;
	return true;
}
