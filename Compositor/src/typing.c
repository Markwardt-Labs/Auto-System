#include <stdio.h>
#include <string.h>
#include <linux/input-event-codes.h>

#include <wlr/types/wlr_keyboard.h>
#include <xkbcommon/xkbcommon.h>

#include "server.h"

struct typed_key {
	xkb_keycode_t keycode;
	bool shift;
};

static bool decode_utf8(const char **text, uint32_t *ch) {
	const unsigned char *p = (const unsigned char *)*text;
	uint32_t c = p[0];
	int extra;
	if (c < 0x80) {
		extra = 0;
	} else if ((c & 0xe0) == 0xc0) {
		c &= 0x1f;
		extra = 1;
	} else if ((c & 0xf0) == 0xe0) {
		c &= 0x0f;
		extra = 2;
	} else if ((c & 0xf8) == 0xf0) {
		c &= 0x07;
		extra = 3;
	} else {
		return false;
	}
	for (int i = 1; i <= extra; i++) {
		if ((p[i] & 0xc0) != 0x80) {
			return false;
		}
		c = (c << 6) | (p[i] & 0x3f);
	}
	if (c > 0x10ffff || (c >= 0xd800 && c <= 0xdfff)) {
		return false;
	}
	*text += extra + 1;
	*ch = c;
	return true;
}

static bool find_key(struct server *s, uint32_t ch, struct typed_key *out) {
	struct xkb_keymap *keymap = s->virtual_kbd.keymap;
	struct xkb_state *state = s->virtual_kbd.xkb_state;
	if (!keymap || !state) {
		return false;
	}
	if (ch == '\n') {
		ch = '\r';
	}
	xkb_mod_index_t shift_index = xkb_keymap_mod_get_index(keymap, XKB_MOD_NAME_SHIFT);
	if (shift_index == XKB_MOD_INVALID) {
		return false;
	}
	xkb_mod_mask_t shift_mask = 1u << shift_index;
	bool found = false;
	xkb_keycode_t min = xkb_keymap_min_keycode(keymap), max = xkb_keymap_max_keycode(keymap);
	for (xkb_keycode_t code = min; code <= max; code++) {
		xkb_layout_index_t layout = xkb_state_key_get_layout(state, code);
		if (layout == XKB_LAYOUT_INVALID) {
			continue;
		}
		xkb_level_index_t levels = xkb_keymap_num_levels_for_key(keymap, code, layout);
		for (xkb_level_index_t level = 0; level < levels; level++) {
			const xkb_keysym_t *syms;
			if (xkb_keymap_key_get_syms_by_level(keymap, code, layout, level, &syms) != 1 || xkb_keysym_to_utf32(syms[0]) != ch) {
				continue;
			}
			xkb_mod_mask_t masks[4];
			size_t n = xkb_keymap_key_get_mods_for_level(keymap, code, layout, level, masks, 4);
			for (size_t i = 0; i < n; i++) {
				bool plain = masks[i] == 0;
				if (!plain && masks[i] != shift_mask) {
					continue;
				}
				if (!found || (found && out->shift && plain)) {
					out->keycode = code;
					out->shift = !plain;
					found = true;
				}
			}
		}
		if (found && !out->shift) {
			return true;
		}
	}
	return found;
}

static void describe(char *error, size_t error_len, const char *start, const char *end, uint32_t ch) {
	if (ch < 0x20 || ch == 0x7f) {
		snprintf(error, error_len, "cannot type U+%04X", ch);
	} else {
		snprintf(error, error_len, "cannot type '%.*s' (U+%04X)", (int)(end - start), start, ch);
	}
}

bool typing_type(struct server *s, const char *text, char *error, size_t error_len) {
	const char *p = text;
	while (*p) {
		const char *start = p;
		uint32_t ch;
		if (!decode_utf8(&p, &ch)) {
			snprintf(error, error_len, "the text is not valid UTF-8");
			return false;
		}
		struct typed_key key;
		if (!find_key(s, ch, &key)) {
			describe(error, error_len, start, p, ch);
			return false;
		}
	}
	p = text;
	while (*p) {
		uint32_t ch;
		struct typed_key key;
		decode_utf8(&p, &ch);
		find_key(s, ch, &key);
		if (key.shift) {
			input_inject_key(s, KEY_LEFTSHIFT, true);
		}
		input_inject_key(s, key.keycode - 8, true);
		input_inject_key(s, key.keycode - 8, false);
		if (key.shift) {
			input_inject_key(s, KEY_LEFTSHIFT, false);
		}
	}
	return true;
}
