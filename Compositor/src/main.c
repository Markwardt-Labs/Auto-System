#define _GNU_SOURCE
#include <errno.h>
#include <getopt.h>
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <sys/wait.h>
#include <time.h>
#include <unistd.h>

#include <wlr/backend/headless.h>
#include <wlr/interfaces/wlr_keyboard.h>
#include <wlr/render/allocator.h>
#include <wlr/types/wlr_cursor_shape_v1.h>
#include <wlr/types/wlr_data_device.h>
#include <wlr/types/wlr_fractional_scale_v1.h>
#include <wlr/types/wlr_primary_selection_v1.h>
#include <wlr/types/wlr_data_control_v1.h>
#include <wlr/types/wlr_presentation_time.h>
#include <wlr/types/wlr_relative_pointer_v1.h>
#include <wlr/types/wlr_screencopy_v1.h>
#include <wlr/types/wlr_single_pixel_buffer_v1.h>
#include <wlr/types/wlr_subcompositor.h>
#include <wlr/types/wlr_viewporter.h>
#include <wlr/types/wlr_xdg_activation_v1.h>
#include <wlr/types/wlr_xdg_output_v1.h>
#include <wlr/util/log.h>

#include "server.h"

static struct wlr_xdg_activation_v1 *activation;
static struct wl_listener activation_listener;
static struct timespec shell_started;

uint32_t now_msec(void) {
	struct timespec ts;
	clock_gettime(CLOCK_MONOTONIC, &ts);
	return (uint32_t)(ts.tv_sec * 1000 + ts.tv_nsec / 1000000);
}

bool path_is_dir(const char *path) {
	struct stat st;
	return stat(path, &st) == 0 && S_ISDIR(st.st_mode);
}

static void mkdir_p(const char *path, mode_t mode) {
	char tmp[400];
	snprintf(tmp, sizeof(tmp), "%s", path);
	for (char *p = tmp + 1; *p; p++) {
		if (*p == '/') {
			*p = 0;
			mkdir(tmp, mode);
			*p = '/';
		}
	}
	mkdir(tmp, mode);
}

/* Programs the compositor does not start, such as the agent service, find the desktop through this file. */
static void publish_environment(struct server *s, bool publish) {
	const char *runtime = getenv("XDG_RUNTIME_DIR");
	char path[512], partial[520];
	snprintf(path, sizeof(path), "%s/desktop.env", runtime);
	if (!publish) {
		unlink(path);
		return;
	}
	snprintf(partial, sizeof(partial), "%s.part", path);
	FILE *file = fopen(partial, "w");
	if (!file) {
		wlr_log_errno(WLR_ERROR, "failed to write %s", partial);
		return;
	}
	fprintf(file, "WAYLAND_DISPLAY=%s\nAUTOSYS_IPC_SOCKET=%s\nAUTOSYS_THUMB_DIR=%s\n", s->socket, s->ipc_path, s->thumb_dir);
	if (s->xwayland && s->xwayland->display_name) {
		fprintf(file, "DISPLAY=%s\n", s->xwayland->display_name);
	}
	fclose(file);
	if (rename(partial, path) != 0) {
		wlr_log_errno(WLR_ERROR, "failed to write %s", path);
	}
}

void server_quit(struct server *s) {
	s->quitting = true;
	wl_display_terminate(s->display);
}

static int shell_respawn(void *data) {
	struct server *s = data;
	if (!s->quitting) {
		server_spawn_shell(s);
	}
	return 0;
}

/* Runs a command of the configuration as a client of this compositor. */
pid_t server_spawn(struct server *s, const char *command) {
	pid_t pid = fork();
	if (pid < 0) {
		wlr_log_errno(WLR_ERROR, "fork failed for %s", command);
		return 0;
	}
	if (pid == 0) {
		sigset_t set;
		sigemptyset(&set);
		sigprocmask(SIG_SETMASK, &set, NULL);
		setsid();
		setenv("WAYLAND_DISPLAY", s->socket, true);
		setenv("AUTOSYS_IPC_SOCKET", s->ipc_path, true);
		setenv("AUTOSYS_THUMB_DIR", s->thumb_dir, true);
		if (s->xwayland && s->xwayland->display_name) {
			setenv("DISPLAY", s->xwayland->display_name, true);
		}
		execl("/bin/sh", "/bin/sh", "-c", command, (char *)NULL);
		_exit(127);
	}
	return pid;
}

void server_spawn_shell(struct server *s) {
	if (!s->cfg.shell[0]) {
		return;
	}
	clock_gettime(CLOCK_MONOTONIC, &shell_started);
	s->shell_pid = server_spawn(s, s->cfg.shell);
	if (s->shell_pid > 0) {
		wlr_log(WLR_INFO, "started shell pid %d", s->shell_pid);
	}
}

static int handle_sigchld(int signo, void *data) {
	struct server *s = data;
	int status;
	if (s->rescue_pid > 0 && waitpid(s->rescue_pid, &status, WNOHANG) == s->rescue_pid) {
		wlr_log(WLR_INFO, "rescue pid %d exited", s->rescue_pid);
		s->rescue_pid = 0;
	}
	if (s->vt_pid > 0 && waitpid(s->vt_pid, &status, WNOHANG) == s->vt_pid) {
		s->vt_pid = 0;
	}
	if (s->shell_pid > 0 && waitpid(s->shell_pid, &status, WNOHANG) == s->shell_pid) {
		struct timespec now;
		clock_gettime(CLOCK_MONOTONIC, &now);
		long ran_ms = (now.tv_sec - shell_started.tv_sec) * 1000 + (now.tv_nsec - shell_started.tv_nsec) / 1000000;
		wlr_log(WLR_INFO, "shell pid %d exited after %ld ms", s->shell_pid, ran_ms);
		s->shell_pid = 0;
		if (ran_ms > 10000) {
			s->shell_backoff_ms = 500;
			s->shell_quick_exits = 0;
			s->rescue_offered = false;
		} else {
			s->shell_quick_exits++;
			if (s->shell_backoff_ms < 8000) {
				s->shell_backoff_ms *= 2;
			}
		}
		if (!s->quitting) {
			wl_event_source_timer_update(s->shell_timer, s->shell_backoff_ms);
			/* A shell that cannot stay up leaves nothing to ask for help, so the rescue window comes by itself. */
			if (s->shell_quick_exits >= 3 && !s->rescue_offered && !s->locked) {
				s->rescue_offered = true;
				rescue_open(s);
			}
		}
	}
	return 0;
}

static int handle_term(int signo, void *data) {
	server_quit(data);
	return 0;
}

static void activation_request(struct wl_listener *listener, void *data) {
	const struct wlr_xdg_activation_v1_request_activate_event *event = data;
	struct server *s = wl_container_of(listener, s, new_input);
	(void)s;
	(void)event;
}

static void usage(const char *argv0) {
	printf("Usage: %s [--config FILE] [--shell CMD] [--ipc PATH] [--headless-outputs WxH[,WxH...]]\n"
		"Environment: AUTOSYS_BACKEND=headless, AUTOSYS_IPC_SOCKET, AUTOSYS_THUMB_DIR\n", argv0);
}

static bool create_backend(struct server *s, const char *headless_outputs) {
	const char *backend_env = getenv("AUTOSYS_BACKEND");
	s->headless = (backend_env && !strcmp(backend_env, "headless")) || headless_outputs != NULL;
	if (s->headless) {
		s->backend = wlr_headless_backend_create(s->loop);
		if (!s->backend) {
			return false;
		}
		char spec[256];
		snprintf(spec, sizeof(spec), "%s", headless_outputs ? headless_outputs : "1280x720");
		char *save = NULL;
		for (char *tok = strtok_r(spec, ",", &save); tok; tok = strtok_r(NULL, ",", &save)) {
			int w = 1280, h = 720;
			if (sscanf(tok, "%dx%d", &w, &h) != 2) {
				continue;
			}
			wlr_headless_add_output(s->backend, w, h);
		}
	} else {
		s->backend = wlr_backend_autocreate(s->loop, &s->session);
	}
	return s->backend != NULL;
}

int main(int argc, char *argv[]) {
	wlr_log_init(getenv("AUTOSYS_DEBUG") ? WLR_DEBUG : WLR_INFO, NULL);

	struct server s = {0};
	config_defaults(&s.cfg);
	s.shell_backoff_ms = 500;

	const char *config_path = getenv("AUTOSYS_CONFIG");
	const char *shell_override = NULL;
	const char *ipc_override = getenv("AUTOSYS_IPC_SOCKET");
	const char *headless_outputs = NULL;
	static const struct option options[] = {
		{"config", required_argument, NULL, 'c'},
		{"shell", required_argument, NULL, 's'},
		{"ipc", required_argument, NULL, 'i'},
		{"headless-outputs", required_argument, NULL, 'o'},
		{"help", no_argument, NULL, 'h'},
		{0},
	};
	int c;
	while ((c = getopt_long(argc, argv, "c:s:i:o:h", options, NULL)) != -1) {
		switch (c) {
		case 'c': config_path = optarg; break;
		case 's': shell_override = optarg; break;
		case 'i': ipc_override = optarg; break;
		case 'o': headless_outputs = optarg; break;
		default: usage(argv[0]); return c == 'h' ? 0 : 1;
		}
	}

	if (config_path) {
		if (!config_load(&s.cfg, config_path)) {
			wlr_log(WLR_ERROR, "cannot read config %s", config_path);
			return 1;
		}
	} else {
		config_load(&s.cfg, "/etc/auto-system/compositor.conf");
	}
	outputs_state_load(&s);
	wallpaper_init(&s);
	if (shell_override) {
		snprintf(s.cfg.shell, sizeof(s.cfg.shell), "%s", shell_override);
	}

	const char *runtime = getenv("XDG_RUNTIME_DIR");
	if (!runtime || !runtime[0]) {
		wlr_log(WLR_ERROR, "XDG_RUNTIME_DIR is not set");
		return 1;
	}
	snprintf(s.runtime_dir, sizeof(s.runtime_dir), "%s", runtime);
	snprintf(s.ipc_path, sizeof(s.ipc_path), "%s", ipc_override ? ipc_override : "");
	if (!s.ipc_path[0]) {
		snprintf(s.ipc_path, sizeof(s.ipc_path), "%s/auto-system.sock", runtime);
	}
	const char *thumb_env = getenv("AUTOSYS_THUMB_DIR");
	if (thumb_env && thumb_env[0]) {
		snprintf(s.thumb_dir, sizeof(s.thumb_dir), "%s", thumb_env);
	} else {
		snprintf(s.thumb_dir, sizeof(s.thumb_dir), "%s/auto-system/thumbs", runtime);
	}
	mkdir_p(s.thumb_dir, 0700);

	s.display = wl_display_create();
	s.loop = wl_display_get_event_loop(s.display);

	if (!create_backend(&s, headless_outputs)) {
		wlr_log(WLR_ERROR, "failed to create backend");
		return 1;
	}
	s.renderer = wlr_renderer_autocreate(s.backend);
	if (!s.renderer && !getenv("WLR_RENDERER")) {
		/* No usable GPU renderer (a virtual GPU without 3D, a broken driver): draw in software so the screen still works. */
		wlr_log(WLR_ERROR, "no hardware renderer available, falling back to software rendering");
		setenv("WLR_RENDERER", "pixman", true);
		const char *rt = getenv("XDG_RUNTIME_DIR");
		if (rt) {
			char marker[400];
			snprintf(marker, sizeof(marker), "%s/software-render", rt);
			FILE *m = fopen(marker, "w");
			if (m) {
				fclose(m);
			}
		}
		s.renderer = wlr_renderer_autocreate(s.backend);
	}
	if (!s.renderer) {
		wlr_log(WLR_ERROR, "failed to create renderer");
		return 1;
	}
	wlr_renderer_init_wl_display(s.renderer, s.display);
	s.allocator = wlr_allocator_autocreate(s.backend, s.renderer);
	if (!s.allocator) {
		wlr_log(WLR_ERROR, "failed to create allocator");
		return 1;
	}

	s.compositor = wlr_compositor_create(s.display, 6, s.renderer);
	wlr_subcompositor_create(s.display);
	wlr_data_device_manager_create(s.display);
	wlr_primary_selection_v1_device_manager_create(s.display);
	wlr_data_control_manager_v1_create(s.display);
	wlr_screencopy_manager_v1_create(s.display);
	wlr_viewporter_create(s.display);
	wlr_fractional_scale_manager_v1_create(s.display, 1);
	wlr_single_pixel_buffer_manager_v1_create(s.display);
	wlr_presentation_create(s.display, s.backend);

	s.output_layout = wlr_output_layout_create(s.display);
	wlr_xdg_output_manager_v1_create(s.display, s.output_layout);

	s.scene = wlr_scene_create();
	s.scene_layout = wlr_scene_attach_output_layout(s.scene, s.output_layout);
	s.layer_bg = wlr_scene_tree_create(&s.scene->tree);
	s.layer_splash = wlr_scene_tree_create(&s.scene->tree);
	s.layer_views = wlr_scene_tree_create(&s.scene->tree);
	s.layer_control = wlr_scene_tree_create(&s.scene->tree);
	s.layer_overview = wlr_scene_tree_create(&s.scene->tree);
	s.layer_activity = wlr_scene_tree_create(&s.scene->tree);
	s.layer_query = wlr_scene_tree_create(&s.scene->tree);
	s.layer_popup = wlr_scene_tree_create(&s.scene->tree);
	s.layer_drag = wlr_scene_tree_create(&s.scene->tree);
	s.mode = MODE_CONTROL;

	wl_list_init(&s.views);
	wl_list_init(&s.outputs);
	wl_list_init(&s.keyboards);
	wl_list_init(&s.pointers);
	wl_list_init(&s.ipc_clients);
	wl_list_init(&s.hotkeys);
	popup_init(&s);
	mode_apply_layers(&s);

	splash_init(&s);
	outputs_init(&s);
	views_init(&s);
	input_init(&s);
	assist_init(&s);
	idle_init(&s);
	quiet_init(&s);
	clipboard_init(&s);
	thumb_init(&s);

	activation = wlr_xdg_activation_v1_create(s.display);
	(void)activation_request;
	(void)activation_listener;

	mode_t previous_umask = umask(0);
	s.socket = wl_display_add_socket_auto(s.display);
	umask(previous_umask);
	if (!s.socket) {
		wlr_log(WLR_ERROR, "failed to add wayland socket");
		wlr_backend_destroy(s.backend);
		return 1;
	}
	setenv("WAYLAND_DISPLAY", s.socket, true);

	if (s.cfg.xwayland) {
		xwl_init(&s);
	}

	s.shell_timer = wl_event_loop_add_timer(s.loop, shell_respawn, &s);
	s.sigchld = wl_event_loop_add_signal(s.loop, SIGCHLD, handle_sigchld, &s);
	s.sigterm = wl_event_loop_add_signal(s.loop, SIGTERM, handle_term, &s);
	s.sigint = wl_event_loop_add_signal(s.loop, SIGINT, handle_term, &s);
	signal(SIGPIPE, SIG_IGN);

	wallpaper_start_timer(&s);
	if (lock_password_set()) {
		lock_begin(&s);
	}
	if (!ipc_init(&s)) {
		wlr_log(WLR_ERROR, "failed to start IPC at %s", s.ipc_path);
		wlr_backend_destroy(s.backend);
		return 1;
	}

	if (!wlr_backend_start(s.backend)) {
		wlr_log(WLR_ERROR, "failed to start backend");
		wlr_backend_destroy(s.backend);
		wl_display_destroy(s.display);
		return 1;
	}

	wlr_log(WLR_INFO, "running on WAYLAND_DISPLAY=%s, IPC=%s", s.socket, s.ipc_path);
	printf("READY %s %s\n", s.socket, s.ipc_path);
	fflush(stdout);
	publish_environment(&s, true);
	server_spawn_shell(&s);

	wl_display_run(s.display);

	s.quitting = true;
	if (s.shell_pid > 0) {
		kill(s.shell_pid, SIGTERM);
		waitpid(s.shell_pid, NULL, 0);
	}
	publish_environment(&s, false);
	clipboard_finish(&s);
	ipc_finish(&s);
	if (s.xwayland) {
		wlr_xwayland_destroy(s.xwayland);
		s.xwayland = NULL;
	}
	wl_display_destroy_clients(s.display);
	wlr_keyboard_finish(&s.virtual_kbd);
	/* Destroying the backend destroys the outputs, whose handlers still remove their scene nodes. */
	wlr_backend_destroy(s.backend);
	wlr_scene_node_destroy(&s.scene->tree.node);
	wlr_xcursor_manager_destroy(s.cursor_mgr);
	wlr_cursor_destroy(s.cursor);
	wlr_allocator_destroy(s.allocator);
	wlr_renderer_destroy(s.renderer);
	wl_display_destroy(s.display);
	return 0;
}
