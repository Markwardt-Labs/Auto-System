#include <stdio.h>
#include <string.h>
#include <time.h>
#include <json-c/json.h>

#include "server.h"

void notifications_add(struct server *s, const char *title, const char *body) {
	if (s->notification_count == NOTIFICATION_HISTORY) {
		memmove(s->notifications, s->notifications + 1, sizeof(s->notifications[0]) * (NOTIFICATION_HISTORY - 1));
		s->notification_count--;
	}
	struct notification_entry *entry = &s->notifications[s->notification_count++];
	snprintf(entry->title, sizeof(entry->title), "%s", title ? title : "");
	snprintf(entry->body, sizeof(entry->body), "%s", body ? body : "");
	struct timespec now;
	clock_gettime(CLOCK_REALTIME, &now);
	entry->time_ms = (int64_t)now.tv_sec * 1000 + now.tv_nsec / 1000000;
}

json_object *notifications_list(struct server *s) {
	json_object *items = json_object_new_array();
	for (int i = 0; i < s->notification_count; i++) {
		json_object *item = json_object_new_object();
		json_object_object_add(item, "title", json_object_new_string(s->notifications[i].title));
		json_object_object_add(item, "body", json_object_new_string(s->notifications[i].body));
		json_object_object_add(item, "time_ms", json_object_new_int64(s->notifications[i].time_ms));
		json_object_array_add(items, item);
	}
	return items;
}

void notifications_clear(struct server *s) {
	s->notification_count = 0;
}
