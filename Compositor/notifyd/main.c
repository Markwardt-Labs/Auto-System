/* The desktop notification service of Auto System: org.freedesktop.Notifications on the session bus of the
 * unprivileged apps user. It forwards every notification to the compositor, which draws the toast. */
#define _GNU_SOURCE
#include <errno.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>

#include <systemd/sd-bus.h>

static uint32_t last_id = 0;

static const char *socket_path(void) {
	const char *path = getenv("AUTOSYS_NOTIFY_SOCKET");
	return path && path[0] ? path : "/run/auto-system/notify.sock";
}

/* Notification bodies may carry a little markup; the toast shows plain text. */
static void plain(const char *in, char *out, size_t size) {
	size_t o = 0;
	for (size_t i = 0; in[i] && o + 1 < size; ) {
		if (in[i] == '<') {
			while (in[i] && in[i] != '>') {
				i++;
			}
			if (in[i]) {
				i++;
			}
		} else if (!strncmp(in + i, "&amp;", 5)) {
			out[o++] = '&';
			i += 5;
		} else if (!strncmp(in + i, "&lt;", 4)) {
			out[o++] = '<';
			i += 4;
		} else if (!strncmp(in + i, "&gt;", 4)) {
			out[o++] = '>';
			i += 4;
		} else if (!strncmp(in + i, "&quot;", 6)) {
			out[o++] = '"';
			i += 6;
		} else {
			out[o++] = in[i++];
		}
	}
	out[o] = 0;
}

static void json_escape(const char *in, char *out, size_t size) {
	size_t o = 0;
	for (size_t i = 0; in[i] && o + 7 < size; i++) {
		unsigned char c = (unsigned char)in[i];
		if (c == '"' || c == '\\') {
			out[o++] = '\\';
			out[o++] = (char)c;
		} else if (c == '\n') {
			out[o++] = '\\';
			out[o++] = 'n';
		} else if (c < 0x20) {
			o += (size_t)snprintf(out + o, size - o, "\\u%04x", c);
		} else {
			out[o++] = (char)c;
		}
	}
	out[o] = 0;
}

static void forward(const char *title, const char *body, int timeout_ms) {
	struct sockaddr_un addr = { .sun_family = AF_UNIX };
	snprintf(addr.sun_path, sizeof(addr.sun_path), "%s", socket_path());
	int fd = socket(AF_UNIX, SOCK_STREAM | SOCK_CLOEXEC, 0);
	if (fd < 0) {
		return;
	}
	if (connect(fd, (struct sockaddr *)&addr, sizeof(addr)) == 0) {
		char plain_title[512], plain_body[2048], jt[1200], jb[4200], line[5600];
		plain(title, plain_title, sizeof(plain_title));
		plain(body, plain_body, sizeof(plain_body));
		json_escape(plain_title, jt, sizeof(jt));
		json_escape(plain_body, jb, sizeof(jb));
		int n = snprintf(line, sizeof(line), "{\"cmd\":\"notify\",\"title\":\"%s\",\"body\":\"%s\",\"timeout_ms\":%d}\n", jt, jb, timeout_ms);
		if (n > 0 && write(fd, line, (size_t)n) < 0) {
			fprintf(stderr, "cannot reach the compositor: %s\n", strerror(errno));
		}
	} else {
		fprintf(stderr, "cannot reach the compositor at %s: %s\n", socket_path(), strerror(errno));
	}
	close(fd);
}

static int method_notify(sd_bus_message *m, void *userdata, sd_bus_error *error) {
	const char *app, *icon, *summary, *body;
	uint32_t replaces;
	int32_t timeout;
	int r = sd_bus_message_read(m, "susss", &app, &replaces, &icon, &summary, &body);
	if (r < 0) {
		return r;
	}
	r = sd_bus_message_skip(m, "asa{sv}");
	if (r < 0) {
		return r;
	}
	r = sd_bus_message_read(m, "i", &timeout);
	if (r < 0) {
		return r;
	}
	int ms = timeout < 0 ? 0 : timeout == 0 ? 15000 : timeout;
	forward(summary && summary[0] ? summary : app, body ? body : "", ms);
	uint32_t id = replaces ? replaces : ++last_id;
	return sd_bus_reply_method_return(m, "u", id);
}

static int method_close(sd_bus_message *m, void *userdata, sd_bus_error *error) {
	uint32_t id;
	int r = sd_bus_message_read(m, "u", &id);
	if (r < 0) {
		return r;
	}
	sd_bus_emit_signal(sd_bus_message_get_bus(m), "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "NotificationClosed", "uu", id, 3);
	return sd_bus_reply_method_return(m, NULL);
}

static int method_capabilities(sd_bus_message *m, void *userdata, sd_bus_error *error) {
	return sd_bus_reply_method_return(m, "as", 1, "body");
}

static int method_info(sd_bus_message *m, void *userdata, sd_bus_error *error) {
	return sd_bus_reply_method_return(m, "ssss", "Auto System", "Markwardt Labs", "1.0", "1.2");
}

static const sd_bus_vtable vtable[] = {
	SD_BUS_VTABLE_START(0),
	SD_BUS_METHOD("GetCapabilities", "", "as", method_capabilities, SD_BUS_VTABLE_UNPRIVILEGED),
	SD_BUS_METHOD("Notify", "susssasa{sv}i", "u", method_notify, SD_BUS_VTABLE_UNPRIVILEGED),
	SD_BUS_METHOD("CloseNotification", "u", "", method_close, SD_BUS_VTABLE_UNPRIVILEGED),
	SD_BUS_METHOD("GetServerInformation", "", "ssss", method_info, SD_BUS_VTABLE_UNPRIVILEGED),
	SD_BUS_SIGNAL("NotificationClosed", "uu", 0),
	SD_BUS_SIGNAL("ActionInvoked", "us", 0),
	SD_BUS_VTABLE_END
};

int main(void) {
	sd_bus *bus = NULL;
	int r = sd_bus_open_user(&bus);
	if (r < 0) {
		fprintf(stderr, "cannot connect to the session bus: %s\n", strerror(-r));
		return 1;
	}
	r = sd_bus_add_object_vtable(bus, NULL, "/org/freedesktop/Notifications", "org.freedesktop.Notifications", vtable, NULL);
	if (r < 0) {
		fprintf(stderr, "cannot register the object: %s\n", strerror(-r));
		return 1;
	}
	r = sd_bus_request_name(bus, "org.freedesktop.Notifications", 0);
	if (r < 0) {
		fprintf(stderr, "cannot take the name org.freedesktop.Notifications: %s\n", strerror(-r));
		return 1;
	}
	for (;;) {
		r = sd_bus_process(bus, NULL);
		if (r < 0) {
			fprintf(stderr, "bus error: %s\n", strerror(-r));
			return 1;
		}
		if (r > 0) {
			continue;
		}
		r = sd_bus_wait(bus, UINT64_MAX);
		if (r < 0 && r != -EINTR) {
			return 1;
		}
	}
}
