#include <dirent.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/wait.h>
#include <time.h>
#include <unistd.h>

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

static void arm_suspend(struct server *s) {
	if (s->suspend_timer) {
		wl_event_source_timer_update(s->suspend_timer, s->screens_off && s->cfg.suspend_timeout_s > 0 ? s->cfg.suspend_timeout_s * 1000 : 0);
	}
}

static bool on_battery(void) {
	DIR *dir = opendir("/sys/class/power_supply");
	if (!dir) {
		return false;
	}
	bool discharging = false;
	struct dirent *entry;
	while (!discharging && (entry = readdir(dir))) {
		if (strncmp(entry->d_name, "BAT", 3)) {
			continue;
		}
		char path[300];
		snprintf(path, sizeof(path), "/sys/class/power_supply/%s/status", entry->d_name);
		FILE *file = fopen(path, "r");
		if (file) {
			char status[32] = "";
			if (fgets(status, sizeof(status), file)) {
				discharging = !strncmp(status, "Discharging", 11);
			}
			fclose(file);
		}
	}
	closedir(dir);
	return discharging;
}

/* The command runs in a grandchild, so no zombie is left and the event loop never waits for the machine to wake up again. */
static void run_suspend_command(struct server *s) {
	pid_t child = fork();
	if (child == 0) {
		if (fork() == 0) {
			execl("/bin/sh", "sh", "-c", s->cfg.suspend_command, (char *)NULL);
			_exit(127);
		}
		_exit(0);
	}
	if (child > 0) {
		waitpid(child, NULL, 0);
	}
}

static int suspend_fired(void *data) {
	struct server *s = data;
	if (!s->screens_off || s->cfg.suspend_timeout_s <= 0) {
		return 0;
	}
	if (!s->cfg.suspend_always && !on_battery()) {
		wl_event_source_timer_update(s->suspend_timer, 60000);
		return 0;
	}
	wlr_log(WLR_INFO, "suspending after %d seconds without use", s->cfg.suspend_timeout_s);
	run_suspend_command(s);
	return 0;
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
		arm_suspend(s);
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
		arm_suspend(s);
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

void idle_set_suspend(struct server *s, int seconds, bool always) {
	s->cfg.suspend_timeout_s = seconds;
	s->cfg.suspend_always = always;
	arm_suspend(s);
}

/* CLOCK_BOOTTIME keeps counting while the machine sleeps and CLOCK_MONOTONIC does not, so their difference is the time spent suspended. */
static int64_t suspended_total_ms(void) {
	struct timespec boot, mono;
	clock_gettime(CLOCK_BOOTTIME, &boot);
	clock_gettime(CLOCK_MONOTONIC, &mono);
	return ((int64_t)boot.tv_sec - mono.tv_sec) * 1000 + (boot.tv_nsec - mono.tv_nsec) / 1000000;
}

void idle_resumed(struct server *s) {
	if (!s->locked && lock_password_set()) {
		lock_begin(s);
	}
	idle_activity(s);
}

static int resume_tick(void *data) {
	struct server *s = data;
	int64_t total = suspended_total_ms();
	if (total - s->suspended_ms > 2000) {
		idle_resumed(s);
	}
	s->suspended_ms = total;
	wl_event_source_timer_update(s->resume_timer, 500);
	return 0;
}

void idle_init(struct server *s) {
	s->suspended_ms = suspended_total_ms();
	s->resume_timer = wl_event_loop_add_timer(s->loop, resume_tick, s);
	wl_event_source_timer_update(s->resume_timer, 500);
	s->awake_timer = wl_event_loop_add_timer(s->loop, awake_expired, s);
	s->idle_timer = wl_event_loop_add_timer(s->loop, idle_fired, s);
	s->suspend_timer = wl_event_loop_add_timer(s->loop, suspend_fired, s);
	s->idle_inhibit = wlr_idle_inhibit_v1_create(s->display);
	s->new_idle_inhibitor.notify = new_inhibitor;
	wl_signal_add(&s->idle_inhibit->events.new_inhibitor, &s->new_idle_inhibitor);
	arm(s);
}
