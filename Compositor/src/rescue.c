#define _GNU_SOURCE
#include <string.h>
#include <unistd.h>

#include <wlr/util/log.h>

#include "server.h"

/* The rescue app runs in a terminal window as the compositor's own user, so that it works without the shell. */
bool view_is_rescue(struct view *v) {
	return v->kind == VIEW_XDG && v->uid == geteuid() && v->app_id && !strcmp(v->app_id, "auto-system.rescue");
}

void rescue_open(struct server *s) {
	if (s->locked) {
		return;
	}
	if (s->switcher.active) {
		switcher_cancel(s);
	}
	query_close(s);
	struct view *v;
	wl_list_for_each(v, &s->views, link) {
		if (v->mapped && view_is_rescue(v)) {
			mode_focus_view(s, v);
			return;
		}
	}
	if (s->rescue_pid > 0 || !s->cfg.rescue[0]) {
		return;
	}
	s->rescue_pid = server_spawn(s, s->cfg.rescue);
	wlr_log(WLR_INFO, "started rescue pid %d", s->rescue_pid);
}
