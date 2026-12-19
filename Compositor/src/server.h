#ifndef AUTOSYS_SERVER_H
#define AUTOSYS_SERVER_H

#include <cairo.h>
#include <stdbool.h>
#include <stdint.h>
#include <sys/types.h>
#include <json-c/json.h>
#include <wayland-server-core.h>
#include <wlr/backend.h>
#include <wlr/backend/session.h>
#include <wlr/render/allocator.h>
#include <wlr/render/drm_format_set.h>
#include <wlr/render/wlr_renderer.h>
#include <wlr/types/wlr_compositor.h>
#include <wlr/types/wlr_cursor.h>
#include <wlr/types/wlr_keyboard.h>
#include <wlr/types/wlr_output.h>
#include <wlr/types/wlr_output_layout.h>
#include <wlr/types/wlr_pointer_constraints_v1.h>
#include <wlr/types/wlr_scene.h>
#include <wlr/types/wlr_seat.h>
#include <wlr/types/wlr_xcursor_manager.h>
#include <wlr/types/wlr_xdg_decoration_v1.h>
#include <wlr/types/wlr_xdg_shell.h>
#include <wlr/xwayland.h>
#include <xkbcommon/xkbcommon.h>

struct server;
struct view;
struct deco_ref;

/* Cairo cannot make a surface wider than 32767 pixels, and nothing on a screen needs even this much. */
#define VIEW_MAX_SIZE 16384
#define CLIPBOARD_ITEMS 20
#define NIGHT_NEUTRAL 6500

enum view_kind {
	VIEW_XDG,
	VIEW_X11,
};

/* NORMAL: an application window. CONTROL: the shell's always-maximized control
 * screen on the primary output. OVERVIEW: the shell's per-output overview. */
enum view_role {
	ROLE_NORMAL,
	ROLE_CONTROL,
	ROLE_OVERVIEW,
	ROLE_QUERY,
	/* The shell's small window that shows what the agents are doing, in a corner above everything else. */
	ROLE_ACTIVITY,
};

/* DESKTOP: every window is minimized so that only the wallpapers show. */
enum mode {
	MODE_APP,
	MODE_OVERVIEW,
	MODE_CONTROL,
	MODE_DESKTOP,
};

enum cursor_mode {
	CURSOR_PASSTHROUGH,
	CURSOR_MOVE,
	CURSOR_RESIZE,
};

enum hit_kind {
	HIT_NONE,
	HIT_SURFACE,
	HIT_TITLEBAR,
	HIT_BTN_MAXIMIZE,
	HIT_BTN_CLOSE,
	HIT_BORDER,
};

struct output_conf {
	struct wl_list link;
	char name[64];
	int width, height;
	int refresh_mhz;
	bool has_mode;
	int x, y;
	bool has_pos;
	float scale;
	bool has_scale;
	/* Degrees the picture is turned counter-clockwise: 0, 90, 180 or 270. */
	int rotation;
	bool has_rotation;
	char wallpapers[16][512];
	int wallpaper_count;
	int wallpaper_index;
	/* Cleared by the user, which has to outlast a picture named in the configuration file. */
	bool wallpaper_cleared;
};

struct config {
	char shell[1024];
	char rescue[1024];
	char primary[64];
	char xkb_layout[64];
	char xkb_variant[64];
	char xkb_options[128];
	char xkb_model[64];
	float background[4];
	int title_height;
	int border;
	bool default_maximize;
	bool focus_new_windows;
	bool xwayland;
	bool splash;
	char x11_allow_user[64];
	int voice_hold_ms;
	int wallpaper_interval_s;
	int thumb_interval_ms;
	int overview_thumb_interval_ms;
	int idle_timeout_s;
	int suspend_timeout_s;
	bool suspend_always;
	char suspend_command[256];
	bool tap_to_click;
	bool natural_scroll;
	double pointer_speed;
	bool left_handed;
	struct wl_list outputs;
};

struct output {
	struct wl_list link;
	struct server *server;
	struct wlr_output *wlr_output;
	struct wlr_scene_output *scene_output;
	struct wlr_scene_rect *background;
	struct wlr_scene_buffer *wallpaper;
	struct wlr_scene_rect *splash_bg;
	struct wlr_scene_buffer *splash_logo;
	int wallpaper_w, wallpaper_h;
	char wallpaper_path[512];
	struct wl_listener frame;
	struct wl_listener request_state;
	struct wl_listener destroy;
};

struct view {
	struct wl_list link;
	struct server *server;
	enum view_kind kind;
	enum view_role role;
	uint32_t id;

	struct wlr_xdg_toplevel *xdg;
	struct wlr_xwayland_surface *xsurf;

	struct wlr_scene_tree *tree;
	struct wlr_scene_tree *content;
	struct wlr_scene_buffer *deco;
	struct wlr_xdg_toplevel_decoration_v1 *deco_obj;
	struct deco_ref *decoration;

	bool mapped;
	bool in_list;
	bool override_redirect;
	bool maximized;
	bool fullscreen;
	bool has_ssd;
	bool dirty;
	bool is_dialog;
	bool initialized;

	/* Content box (window geometry) in layout coordinates. */
	struct wlr_box geo;
	struct wlr_box restore;
	bool has_restore;

	char *title;
	char *app_id;
	pid_t pid;
	uid_t uid;
	char output_name[64];

	int deco_w;
	bool deco_focused;
	char *deco_title;
	bool deco_max;
	bool deco_close_only;

	uint32_t thumb_seq;
	int thumb_w, thumb_h;

	struct wl_listener map;
	struct wl_listener unmap;
	struct wl_listener commit;
	struct wl_listener destroy;
	struct wl_listener request_move;
	struct wl_listener request_resize;
	struct wl_listener request_maximize;
	struct wl_listener request_fullscreen;
	struct wl_listener set_title;
	struct wl_listener set_app_id;
	struct wl_listener set_parent;

	struct wl_listener associate;
	struct wl_listener dissociate;
	struct wl_listener request_configure;
	struct wl_listener request_activate;
	struct wl_listener request_close;
	struct wl_listener set_class;
	struct wl_listener set_override_redirect;
	struct wl_listener set_geometry;
	struct wl_listener set_decorations;
	/* The X11 surface tree; an xdg one goes with the view. */
	struct wl_listener content_destroy;
};

struct keyboard {
	struct wl_list link;
	struct server *server;
	struct wlr_keyboard *wlr_keyboard;
	struct wl_listener modifiers;
	struct wl_listener key;
	struct wl_listener destroy;
};

struct ipc_client {
	struct wl_list link;
	struct server *server;
	int fd;
	struct wl_event_source *source;
	bool subscribed;
	bool restricted;
	/* No longer listening, so nothing more is sent to it. */
	bool mute;
	/* To be dropped by its own handler, without another request of it being handled. */
	bool dead;
	char *buf;
	size_t len, cap;
};

struct hotkey {
	struct wl_list link;
	struct ipc_client *client;
	int64_t id;
	uint32_t keycode;
	uint32_t modifiers;
};

struct constraint {
	struct wl_listener destroy;
	struct server *server;
	struct wlr_pointer_constraint_v1 *constraint;
};

#define NOTIFICATION_HISTORY 30

struct notification_entry {
	char title[160];
	char body[512];
	int64_t time_ms;
};

struct server {
	struct wl_display *display;
	struct wl_event_loop *loop;
	struct wlr_backend *backend;
	struct wlr_session *session;
	bool headless;
	struct wlr_renderer *renderer;
	struct wlr_allocator *allocator;
	struct wlr_compositor *compositor;
	const char *socket;

	struct wlr_scene *scene;
	struct wlr_scene_output_layout *scene_layout;
	struct wlr_scene_tree *layer_bg;
	struct wlr_scene_tree *layer_splash;
	bool splash_visible;
	bool ready_written;
	struct wlr_scene_tree *layer_views;
	struct wlr_scene_tree *layer_control;
	struct wlr_scene_tree *layer_overview;
	struct wlr_scene_tree *layer_activity;
	struct wlr_scene_tree *layer_query;
	struct wlr_scene_tree *layer_popup;
	struct wlr_scene_tree *layer_drag;
	struct wlr_output_layout *output_layout;
	struct wl_list outputs;
	struct wl_listener new_output;
	struct output *primary_hint;
	/* The primary output was chosen at run time, so it is saved with the output settings. */
	bool primary_chosen;

	struct wlr_xdg_shell *xdg_shell;
	struct wl_listener new_xdg_toplevel;
	struct wl_listener new_xdg_popup;
	struct wlr_xdg_decoration_manager_v1 *deco_mgr;
	struct wl_listener new_deco;

	struct wlr_xwayland *xwayland;
	struct wl_listener xw_ready;
	struct wl_listener xw_new_surface;

	struct wlr_cursor *cursor;
	struct wlr_xcursor_manager *cursor_mgr;
	struct wl_listener cursor_motion;
	struct wl_listener cursor_motion_absolute;
	struct wl_listener cursor_button;
	struct wl_listener cursor_axis;
	struct wl_listener cursor_frame;

	struct wlr_seat *seat;
	struct wl_listener new_input;
	struct wl_listener request_cursor;
	struct wl_listener request_set_selection;
	struct wl_listener request_set_primary_selection;
	struct wl_listener request_set_cursor_shape;
	struct wl_listener request_start_drag;
	struct wl_listener start_drag;
	struct wl_list keyboards;
	struct wl_list pointers;

	struct wlr_pointer_constraints_v1 *constraints;
	struct wl_listener new_constraint;
	struct wlr_relative_pointer_manager_v1 *relative_pointer;
	struct wlr_pointer_constraint_v1 *active_constraint;

	struct wlr_keyboard virtual_kbd;
	bool virtual_ready;

	struct wl_list hotkeys;
	bool hotkey_down[768];

	struct wl_list views;
	struct view *focused;
	struct view *return_view;
	struct view *keyboard_view;
	uint32_t next_view_id;

	enum mode mode;
	bool shortcuts_locked;
	enum mode desktop_back;

	bool locked;
	char lock_input[1024];
	int lock_len;
	bool lock_wrong;
	struct wlr_scene_buffer *lock_node;
	struct wl_event_source *lock_timer;

	bool query_open;
	char query_output[64];

	int night_kelvin;
	bool quiet;
	int quiet_missed;
	struct notification_entry notifications[NOTIFICATION_HISTORY];
	int notification_count;
	struct wl_event_source *quiet_timer;

	struct wl_event_source *idle_timer;
	struct wl_event_source *suspend_timer;
	struct wl_event_source *resume_timer;
	/* How long the machine had been suspended in total at the last look, to notice a resume. */
	int64_t suspended_ms;
	struct wlr_idle_inhibit_manager_v1 *idle_inhibit;
	struct wl_listener new_idle_inhibitor;
	int idle_inhibitors;
	bool awake;
	struct wl_event_source *awake_timer;
	bool screens_off;

	struct {
		bool active;
		bool by_super;
		char output[64];
		uint32_t ids[64];
		int count;
		int index;
		struct wlr_scene_buffer *node;
	} switcher;

	struct {
		bool open;
		uint32_t view_id;
		struct wlr_scene_buffer *node;
	} confirm;

	struct wl_list toasts;
	struct wl_event_source *wallpaper_timer;

	enum cursor_mode cursor_mode;
	struct view *grabbed;
	double grab_x, grab_y;
	struct wlr_box grab_geo;
	uint32_t resize_edges;
	uint32_t last_click_time;
	struct view *last_click_view;

	bool super_down;
	bool super_dirty;
	bool esc_swallowed;
	bool super_swallowed;

	bool voice_active;
	struct wl_event_source *voice_timer;
	struct {
		bool active;
		bool dragging;
		int start_x, start_y;
		struct wlr_scene_rect *node;
	} region;
	struct {
		int fd;
		struct wl_event_source *source;
		struct wl_event_source *timer;
		char *data;
		size_t length;
	} selection;
	struct {
		char *items[CLIPBOARD_ITEMS];
		int count;
		struct wl_listener set_selection;
		int fd;
		struct wl_event_source *source;
		struct wl_event_source *timer;
		char *data;
		size_t length;
		struct wlr_data_source *secret;
		struct wl_event_source *secret_timer;
	} clipboard;

	struct config cfg;
	char runtime_dir[256];
	char thumb_dir[320];
	char ipc_path[320];
	char config_path[320];

	int ipc_fd;
	struct wl_event_source *ipc_source;
	int notify_fd;
	struct wl_event_source *notify_source;
	char notify_path[320];
	struct wl_list ipc_clients;

	pid_t shell_pid;
	int shell_backoff_ms;
	struct wl_event_source *shell_timer;
	int shell_quick_exits;
	bool rescue_offered;
	pid_t rescue_pid;
	pid_t vt_pid;
	struct wl_event_source *sigchld;
	struct wl_event_source *sigterm;
	struct wl_event_source *sigint;
	struct wl_event_source *thumb_timer;
	struct wl_event_source *shell_check;

	bool quitting;
};

/* idle.c */
void idle_init(struct server *s);
void idle_activity(struct server *s);
/* Turns the monitors off now (and locks when a password is set), as the idle timeout does. */
void idle_blank(struct server *s);
void idle_resumed(struct server *s);
/* Keeps the monitors on whatever the idle time, for the seconds given or until switched off. */
void idle_set_awake(struct server *s, bool enabled, int seconds);
void idle_set_timeout(struct server *s, int seconds);
/* Suspends the machine this many seconds after the screens went dark (0 never), only on battery unless always is set. */
void idle_set_suspend(struct server *s, int seconds, bool always);

/* quiet.c: do not disturb, which keeps toasts away (the shell still hears of them) until switched off or until its time is up. */
void quiet_init(struct server *s);
void quiet_set(struct server *s, bool enabled, int seconds);
bool quiet_hold(struct server *s, bool urgent);

/* notifications.c: the last notifications that were not urgent, oldest first, so that what was missed can be read later. */
void notifications_add(struct server *s, const char *title, const char *body);
json_object *notifications_list(struct server *s);
void notifications_clear(struct server *s);

/* config.c */
void config_defaults(struct config *c);
bool config_load(struct config *c, const char *path);
struct output_conf *config_output(struct config *c, const char *name);

/* splash.c */
void splash_init(struct server *s);
void splash_arrange(struct server *s);
void splash_hide(struct server *s);
void compositor_ready(struct server *s);

/* output.c */
void outputs_init(struct server *s);
struct output *output_primary(struct server *s);
struct output *output_by_name(struct server *s, const char *name);
struct output *output_at(struct server *s, double x, double y);
void output_box(struct output *o, struct wlr_box *box);
void outputs_arrange(struct server *s);
void outputs_state_load(struct server *s);
void outputs_state_save(struct server *s);
const char *output_configure(struct server *s, struct output *o, int width, int height, int refresh_mhz,
		double scale, int rotation, bool has_pos, int x, int y);
const struct wlr_drm_format *render_format(struct server *s);
bool output_screenshot(struct server *s, struct output *o, const char *path, const struct wlr_box *crop);
json_object *outputs_to_json(struct server *s);

/* view.c */
void views_init(struct server *s);
struct view *view_by_id(struct server *s, uint32_t id);
struct wlr_surface *view_surface(struct view *v);
int view_deco_height(struct view *v);
bool view_close_only(struct view *v);
void view_outer_box(struct view *v, struct wlr_box *box);
struct output *view_output(struct view *v);
void view_set_box(struct view *v, int x, int y, int w, int h);
void view_move(struct view *v, int x, int y);
void view_set_maximized(struct view *v, bool maximized);
void view_set_fullscreen(struct view *v, bool fullscreen);
void view_refit(struct view *v);
void view_focus(struct view *v);
void view_close(struct view *v);
void view_kill(struct view *v);
void view_snap(struct view *v, int dx, int dy);
void view_update_query_visibility(struct server *s);
void view_unfocus_all(struct server *s);
void view_update_title(struct view *v);
void view_mark_dirty(struct view *v);
void view_register_mapped(struct view *v);
void view_register_unmapped(struct view *v);
void view_classify(struct view *v);
void view_default_placement(struct view *v);
json_object *view_to_json(struct view *v);
struct view *view_top_normal(struct server *s);
void server_new_xdg_toplevel(struct wl_listener *listener, void *data);
void server_new_xdg_popup(struct wl_listener *listener, void *data);
void server_new_deco(struct wl_listener *listener, void *data);
void view_set_ssd(struct view *v, bool ssd);
void view_destroy_common(struct view *v);
struct view *view_new(struct server *s, enum view_kind kind);

/* popup.c */
void popup_init(struct server *s);
void switcher_begin(struct server *s, bool by_super);
void switcher_step(struct server *s, bool reverse);
void switcher_commit(struct server *s);
void switcher_cancel(struct server *s);
void confirm_open(struct server *s, struct view *v);
void confirm_close(struct server *s);
void confirm_key(struct server *s, uint32_t sym);
/* A toast with a group replaces the toasts of that group, so a key pressed again updates what is shown. */
void toast_show(struct server *s, const char *title, const char *body, int timeout_ms, const char *group);
void lock_begin(struct server *s);
void lock_redraw(struct server *s);
void lock_key(struct server *s, uint32_t sym, const char *utf8);
bool lock_password_set(void);
bool lock_password_check(const char *attempt);
struct output *focus_output(struct server *s);

/* wallpaper.c */
void wallpaper_init(struct server *s);
void wallpaper_refresh(struct server *s, struct output *o);
bool wallpaper_set(struct server *s, const char *output_name, const char *path, const char **error);
bool wallpaper_add(struct server *s, const char *output_name, const char *path, const char **error);
bool wallpaper_remove(struct server *s, const char *output_name, const char *path, const char **error);
void wallpaper_next(struct server *s);
void wallpaper_start_timer(struct server *s);
void wallpaper_set_interval(struct server *s, int seconds);
const char *wallpaper_of(struct server *s, struct output *o);

/* decor.c */
struct wlr_buffer *cairo_buffer_new(int width, int height, cairo_surface_t **surface);
void decor_update(struct view *v);
void decor_destroy(struct view *v);
enum hit_kind decor_hit(struct view *v, double lx, double ly);
uint32_t decor_edges(struct view *v, double lx, double ly);

/* input.c */
void input_init(struct server *s);
void seat_focus_view(struct server *s, struct view *v);
void seat_clear_focus(struct server *s);
void input_begin_move(struct view *v);
void input_begin_resize(struct view *v, uint32_t edges);
void input_cancel_grab(struct view *v);
void input_inject_key(struct server *s, uint32_t keycode, bool pressed);
void input_inject_motion(struct server *s, double x, double y);
void input_inject_button(struct server *s, uint32_t button, bool pressed);
void input_inject_axis(struct server *s, double dx, double dy);
int input_keycode_from_name(const char *name);
bool input_set_layout(struct server *s, const char *layout, const char *variant, const char *options);
void input_refocus_pointer(struct server *s);
void input_reset(struct server *s);

/* typing.c */
bool typing_type(struct server *s, const char *text, char *error, size_t error_len);

/* hotkey.c */
const char *hotkey_grab(struct server *s, struct ipc_client *c, int64_t id, uint32_t keycode, uint32_t modifiers);
const char *hotkey_ungrab(struct server *s, struct ipc_client *c, int64_t id);
void hotkey_client_gone(struct server *s, struct ipc_client *c);
bool hotkey_handle(struct server *s, uint32_t keycode, uint32_t modifiers, bool pressed);
uint32_t hotkey_modifier_mask(uint32_t wlr_modifiers);

/* mode.c */
void mode_set(struct server *s, enum mode mode);
void mode_super_tap(struct server *s);
void mode_toggle_desktop(struct server *s);
void mode_apply_layers(struct server *s);
void query_open(struct server *s);
void query_close(struct server *s);
void mode_escape(struct server *s);
void mode_focus_view(struct server *s, struct view *v);
void mode_view_gone(struct server *s, struct view *v);
const char *mode_name(enum mode mode);
bool mode_from_name(const char *name, enum mode *mode);
void mode_refocus(struct server *s);

/* ipc.c */
bool ipc_init(struct server *s);
void ipc_finish(struct server *s);
void ipc_broadcast(struct server *s, json_object *event);
void ipc_emit_window(struct server *s, const char *event, struct view *v);
void ipc_emit_mode(struct server *s);
void ipc_emit_thumbnail(struct server *s, struct view *v);
bool ipc_send(struct ipc_client *c, json_object *event);

/* thumb.c */
void thumb_init(struct server *s);
bool thumb_render(struct server *s, struct view *v);
bool buffer_write_png(struct server *s, struct wlr_buffer *buffer, const char *path, const struct wlr_box *crop);
bool view_screenshot(struct server *s, struct view *v, const char *path);
struct view *view_from_surface(struct server *s, struct wlr_surface *surface);

/* xwl.c */
void xwl_init(struct server *s);
void xwl_kill_client(struct server *s, uint32_t window);

/* main.c */
void server_spawn_shell(struct server *s);
pid_t server_spawn(struct server *s, const char *command);

/* assist.c */
void assist_init(struct server *s);
void assist_super_pressed(struct server *s);
bool assist_super_released(struct server *s);
void assist_cancel(struct server *s);
bool region_begin(struct server *s);
void region_cancel(struct server *s);
void region_motion(struct server *s);
void region_button(struct server *s, bool pressed);
void selection_request(struct server *s);
const char *text_mime_type(struct wl_array *types);

/* pointer.c: touchpad and mouse settings (tap to click, natural scrolling on touchpads, speed, left handed) for every libinput device, as configured and as changed at run time. */
void pointer_attach(struct server *s, struct wlr_input_device *device);
int pointer_apply(struct server *s);

/* night.c: a warmer screen colour for the evening, as a colour ramp on every output that has one (night_kelvin of NIGHT_NEUTRAL or more is the normal colour). */
bool night_apply(struct server *s, struct wlr_output *wlr_output, struct wlr_output_state *state);
int night_set(struct server *s, int kelvin);
int night_supported(struct server *s);

/* clipboard.c: the text that was copied lately (the newest first, in memory only, never what a password manager marks secret) and putting one back. A secret one (a generated password) is not listed and leaves the clipboard after a minute. */
void clipboard_init(struct server *s);
void clipboard_finish(struct server *s);
bool clipboard_set(struct server *s, const char *text, bool secret);
void clipboard_clear(struct server *s);
void clipboard_forget(struct server *s);

/* rescue.c */
bool view_is_rescue(struct view *v);
void rescue_open(struct server *s);
void server_quit(struct server *s);
uint32_t now_msec(void);
bool path_is_dir(const char *path);

#endif
