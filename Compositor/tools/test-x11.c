/* Minimal X11 test window for the compositor tests: a menu (override-redirect) or a window that maps fullscreen. */
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <xcb/xcb.h>

static xcb_atom_t atom(xcb_connection_t *conn, const char *name) {
	xcb_intern_atom_reply_t *reply = xcb_intern_atom_reply(conn, xcb_intern_atom(conn, 0, (uint16_t)strlen(name), name), NULL);
	xcb_atom_t result = reply ? reply->atom : XCB_ATOM_NONE;
	free(reply);
	return result;
}

/* Usage: autosys-test-x11 menu|fullscreen X Y WIDTH HEIGHT */
int main(int argc, char **argv) {
	if (argc != 6) {
		return 2;
	}
	bool menu = !strcmp(argv[1], "menu");
	xcb_connection_t *conn = xcb_connect(NULL, NULL);
	if (xcb_connection_has_error(conn)) {
		fprintf(stderr, "cannot connect to X\n");
		return 1;
	}
	xcb_screen_t *screen = xcb_setup_roots_iterator(xcb_get_setup(conn)).data;
	xcb_window_t window = xcb_generate_id(conn);
	uint32_t values[] = { 0xff8800, menu ? 1 : 0, XCB_EVENT_MASK_BUTTON_PRESS };
	xcb_create_window(conn, XCB_COPY_FROM_PARENT, window, screen->root, (int16_t)atoi(argv[2]), (int16_t)atoi(argv[3]),
		(uint16_t)atoi(argv[4]), (uint16_t)atoi(argv[5]), 0, XCB_WINDOW_CLASS_INPUT_OUTPUT, screen->root_visual,
		XCB_CW_BACK_PIXEL | XCB_CW_OVERRIDE_REDIRECT | XCB_CW_EVENT_MASK, values);
	xcb_change_property(conn, XCB_PROP_MODE_REPLACE, window, XCB_ATOM_WM_CLASS, XCB_ATOM_STRING, 8, 22, "autosys-x11\0autosys-x11");
	/* The window manager hears of properties only once it has seen the window, and writes its own state over those it
	 * missed when the window is mapped. */
	xcb_flush(conn);
	usleep(300000);
	if (!menu) {
		xcb_atom_t fullscreen = atom(conn, "_NET_WM_STATE_FULLSCREEN");
		xcb_change_property(conn, XCB_PROP_MODE_REPLACE, window, atom(conn, "_NET_WM_STATE"), XCB_ATOM_ATOM, 32, 1, &fullscreen);
	}
	xcb_map_window(conn, window);
	xcb_flush(conn);
	xcb_generic_event_t *event;
	while ((event = xcb_wait_for_event(conn))) {
		if ((event->response_type & 0x7f) == XCB_BUTTON_PRESS) {
			printf("PRESSED\n");
			fflush(stdout);
		}
		free(event);
	}
	xcb_disconnect(conn);
	return 0;
}
