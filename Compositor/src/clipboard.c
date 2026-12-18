#define _GNU_SOURCE
#include <errno.h>
#include <fcntl.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <json-c/json.h>
#include <wlr/types/wlr_data_device.h>

#include "server.h"

#define CLIPBOARD_LIMIT 65536
#define CLIPBOARD_TIMEOUT_MS 1500
#define CLIPBOARD_SECRET_MS 60000

struct clipboard_source {
	struct wlr_data_source base;
	char *text;
	size_t length;
	struct server *server;
};

static void source_send(struct wlr_data_source *base, const char *mime_type, int32_t fd) {
	struct clipboard_source *source = wl_container_of(base, source, base);
	fcntl(fd, F_SETFL, O_NONBLOCK);
	size_t done = 0;
	while (done < source->length) {
		ssize_t n = write(fd, source->text + done, source->length - done);
		if (n <= 0) {
			break;
		}
		done += (size_t)n;
	}
	close(fd);
}

static void source_destroy(struct wlr_data_source *base) {
	struct clipboard_source *source = wl_container_of(base, source, base);
	if (source->server && source->server->clipboard.secret == base) {
		source->server->clipboard.secret = NULL;
	}
	free(source->text);
	free(source);
}

static const struct wlr_data_source_impl source_impl = {
	.send = source_send,
	.destroy = source_destroy,
};

static int secret_expired(void *data);

static void read_stop(struct server *s) {
	wl_event_source_timer_update(s->clipboard.timer, 0);
	if (s->clipboard.source) {
		wl_event_source_remove(s->clipboard.source);
		s->clipboard.source = NULL;
	}
	if (s->clipboard.fd >= 0) {
		close(s->clipboard.fd);
		s->clipboard.fd = -1;
	}
	free(s->clipboard.data);
	s->clipboard.data = NULL;
	s->clipboard.length = 0;
}

static bool blank(const char *text, size_t length) {
	for (size_t i = 0; i < length; i++) {
		if (text[i] != ' ' && text[i] != '\t' && text[i] != '\n' && text[i] != '\r') {
			return false;
		}
	}
	return true;
}

/* Takes the text; the newest item is first and an equal older one is dropped. */
static void remember(struct server *s, char *text, size_t length) {
	char *item = strndup(text, length);
	if (!item) {
		return;
	}
	int at = s->clipboard.count;
	for (int i = 0; i < s->clipboard.count; i++) {
		if (!strcmp(s->clipboard.items[i], item)) {
			at = i;
			break;
		}
	}
	if (at == s->clipboard.count) {
		if (s->clipboard.count == CLIPBOARD_ITEMS) {
			free(s->clipboard.items[--s->clipboard.count]);
			at = s->clipboard.count;
		}
		s->clipboard.count++;
	} else {
		free(s->clipboard.items[at]);
	}
	memmove(&s->clipboard.items[1], &s->clipboard.items[0], (size_t)at * sizeof(char *));
	s->clipboard.items[0] = item;
}

static void read_done(struct server *s) {
	if (s->clipboard.data && s->clipboard.length > 0 && !blank(s->clipboard.data, s->clipboard.length)) {
		remember(s, s->clipboard.data, s->clipboard.length);
	}
	read_stop(s);
}

static int read_readable(int fd, uint32_t mask, void *data) {
	struct server *s = data;
	char chunk[4096];
	ssize_t n = read(fd, chunk, sizeof(chunk));
	if (n < 0 && (errno == EAGAIN || errno == EINTR)) {
		return 0;
	}
	if (n > 0) {
		if (s->clipboard.length + (size_t)n > CLIPBOARD_LIMIT) {
			read_stop(s);
			return 0;
		}
		char *grown = realloc(s->clipboard.data, s->clipboard.length + (size_t)n);
		if (!grown) {
			read_stop(s);
			return 0;
		}
		memcpy(grown + s->clipboard.length, chunk, (size_t)n);
		s->clipboard.data = grown;
		s->clipboard.length += (size_t)n;
		return 0;
	}
	read_done(s);
	return 0;
}

static int read_expired(void *data) {
	read_stop(data);
	return 0;
}

static bool is_secret(struct wl_array *types) {
	char **type;
	wl_array_for_each(type, types) {
		if (!strcmp(*type, "x-kde-passwordManagerHint")) {
			return true;
		}
	}
	return false;
}

static void selection_changed(struct wl_listener *listener, void *data) {
	struct server *s = wl_container_of(listener, s, clipboard.set_selection);
	struct wlr_data_source *source = s->seat->selection_source;
	read_stop(s);
	if (!source || source->impl == &source_impl || is_secret(&source->mime_types)) {
		return;
	}
	const char *type = text_mime_type(&source->mime_types);
	int fds[2];
	if (!type || pipe2(fds, O_CLOEXEC) != 0) {
		return;
	}
	fcntl(fds[0], F_SETFL, O_NONBLOCK);
	s->clipboard.fd = fds[0];
	s->clipboard.source = wl_event_loop_add_fd(s->loop, fds[0], WL_EVENT_READABLE, read_readable, s);
	wl_event_source_timer_update(s->clipboard.timer, CLIPBOARD_TIMEOUT_MS);
	wlr_data_source_send(source, type, fds[1]);
}

void clipboard_init(struct server *s) {
	s->clipboard.fd = -1;
	s->clipboard.timer = wl_event_loop_add_timer(s->loop, read_expired, s);
	s->clipboard.secret_timer = wl_event_loop_add_timer(s->loop, secret_expired, s);
	s->clipboard.set_selection.notify = selection_changed;
	wl_signal_add(&s->seat->events.set_selection, &s->clipboard.set_selection);
}

void clipboard_finish(struct server *s) {
	read_stop(s);
	wl_list_remove(&s->clipboard.set_selection.link);
	wl_event_source_remove(s->clipboard.timer);
	wl_event_source_remove(s->clipboard.secret_timer);
	clipboard_clear(s);
}

static int secret_expired(void *data) {
	struct server *s = data;
	if (s->clipboard.secret && s->seat->selection_source == s->clipboard.secret) {
		wlr_seat_set_selection(s->seat, NULL, wl_display_next_serial(s->display));
	}
	return 0;
}

bool clipboard_set(struct server *s, const char *text, bool secret) {
	size_t length = strlen(text);
	if (length == 0 || length > CLIPBOARD_LIMIT) {
		return false;
	}
	struct clipboard_source *source = calloc(1, sizeof(*source));
	if (!source) {
		return false;
	}
	source->text = strdup(text);
	source->length = length;
	wlr_data_source_init(&source->base, &source_impl);
	char **type = wl_array_add(&source->base.mime_types, sizeof(char *));
	*type = strdup("text/plain;charset=utf-8");
	source->server = s;
	if (!secret) {
		remember(s, source->text, length);
	}
	wlr_seat_set_selection(s->seat, &source->base, wl_display_next_serial(s->display));
	s->clipboard.secret = secret ? &source->base : NULL;
	wl_event_source_timer_update(s->clipboard.secret_timer, secret ? CLIPBOARD_SECRET_MS : 0);
	return true;
}

void clipboard_clear(struct server *s) {
	for (int i = 0; i < s->clipboard.count; i++) {
		free(s->clipboard.items[i]);
		s->clipboard.items[i] = NULL;
	}
	s->clipboard.count = 0;
}

void clipboard_forget(struct server *s) {
	read_stop(s);
	clipboard_clear(s);
	wlr_seat_set_selection(s->seat, NULL, wl_display_next_serial(s->display));
}
