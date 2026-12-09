#define _GNU_SOURCE
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "server.h"

struct sha256 {
	uint32_t h[8];
	uint8_t block[64];
	uint64_t length;
	size_t used;
};

static const uint32_t k[64] = {
	0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
	0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
	0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
	0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
	0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
	0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
	0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
	0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
};

static uint32_t rotr(uint32_t x, int n) {
	return (x >> n) | (x << (32 - n));
}

static void compress(struct sha256 *c, const uint8_t *p) {
	uint32_t w[64];
	for (int i = 0; i < 16; i++) {
		w[i] = (uint32_t)p[i * 4] << 24 | (uint32_t)p[i * 4 + 1] << 16 | (uint32_t)p[i * 4 + 2] << 8 | p[i * 4 + 3];
	}
	for (int i = 16; i < 64; i++) {
		uint32_t s0 = rotr(w[i - 15], 7) ^ rotr(w[i - 15], 18) ^ (w[i - 15] >> 3);
		uint32_t s1 = rotr(w[i - 2], 17) ^ rotr(w[i - 2], 19) ^ (w[i - 2] >> 10);
		w[i] = w[i - 16] + s0 + w[i - 7] + s1;
	}
	uint32_t a = c->h[0], b = c->h[1], cc = c->h[2], d = c->h[3], e = c->h[4], f = c->h[5], g = c->h[6], h = c->h[7];
	for (int i = 0; i < 64; i++) {
		uint32_t s1 = rotr(e, 6) ^ rotr(e, 11) ^ rotr(e, 25);
		uint32_t ch = (e & f) ^ (~e & g);
		uint32_t t1 = h + s1 + ch + k[i] + w[i];
		uint32_t s0 = rotr(a, 2) ^ rotr(a, 13) ^ rotr(a, 22);
		uint32_t maj = (a & b) ^ (a & cc) ^ (b & cc);
		uint32_t t2 = s0 + maj;
		h = g; g = f; f = e; e = d + t1; d = cc; cc = b; b = a; a = t1 + t2;
	}
	c->h[0] += a; c->h[1] += b; c->h[2] += cc; c->h[3] += d; c->h[4] += e; c->h[5] += f; c->h[6] += g; c->h[7] += h;
}

static void sha_init(struct sha256 *c) {
	static const uint32_t init[8] = {0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19};
	memcpy(c->h, init, sizeof(init));
	c->length = 0;
	c->used = 0;
}

static void sha_update(struct sha256 *c, const uint8_t *data, size_t n) {
	c->length += n;
	while (n > 0) {
		size_t take = 64 - c->used < n ? 64 - c->used : n;
		memcpy(c->block + c->used, data, take);
		c->used += take;
		data += take;
		n -= take;
		if (c->used == 64) {
			compress(c, c->block);
			c->used = 0;
		}
	}
}

static void sha_final(struct sha256 *c, uint8_t out[32]) {
	uint64_t bits = c->length * 8;
	uint8_t pad = 0x80;
	sha_update(c, &pad, 1);
	uint8_t zero = 0;
	while (c->used != 56) {
		sha_update(c, &zero, 1);
	}
	uint8_t len[8];
	for (int i = 0; i < 8; i++) {
		len[i] = (uint8_t)(bits >> (56 - 8 * i));
	}
	sha_update(c, len, 8);
	for (int i = 0; i < 8; i++) {
		out[i * 4] = (uint8_t)(c->h[i] >> 24);
		out[i * 4 + 1] = (uint8_t)(c->h[i] >> 16);
		out[i * 4 + 2] = (uint8_t)(c->h[i] >> 8);
		out[i * 4 + 3] = (uint8_t)c->h[i];
	}
}

static void hmac(const uint8_t *key, size_t key_len, const uint8_t *data, size_t n, const uint8_t *data2, size_t n2, uint8_t out[32]) {
	uint8_t kb[64] = {0};
	if (key_len > 64) {
		struct sha256 c;
		sha_init(&c);
		sha_update(&c, key, key_len);
		sha_final(&c, kb);
	} else {
		memcpy(kb, key, key_len);
	}
	uint8_t ipad[64], opad[64];
	for (int i = 0; i < 64; i++) {
		ipad[i] = kb[i] ^ 0x36;
		opad[i] = kb[i] ^ 0x5c;
	}
	uint8_t inner[32];
	struct sha256 c;
	sha_init(&c);
	sha_update(&c, ipad, 64);
	sha_update(&c, data, n);
	if (n2) {
		sha_update(&c, data2, n2);
	}
	sha_final(&c, inner);
	sha_init(&c);
	sha_update(&c, opad, 64);
	sha_update(&c, inner, 32);
	sha_final(&c, out);
}

static void pbkdf2(const char *password, const uint8_t *salt, size_t salt_len, int iterations, uint8_t out[32]) {
	uint8_t block[4] = {0, 0, 0, 1};
	uint8_t u[32], t[32];
	hmac((const uint8_t *)password, strlen(password), salt, salt_len, block, 4, u);
	memcpy(t, u, 32);
	for (int i = 1; i < iterations; i++) {
		hmac((const uint8_t *)password, strlen(password), u, 32, NULL, 0, u);
		for (int j = 0; j < 32; j++) {
			t[j] ^= u[j];
		}
	}
	memcpy(out, t, 32);
}

static int unhex(char c) {
	if (c >= '0' && c <= '9') {
		return c - '0';
	}
	if (c >= 'a' && c <= 'f') {
		return c - 'a' + 10;
	}
	return -1;
}

static size_t from_hex(const char *hex, uint8_t *out, size_t max) {
	size_t n = 0;
	while (hex[0] && hex[1] && n < max) {
		int a = unhex(hex[0]), b = unhex(hex[1]);
		if (a < 0 || b < 0) {
			break;
		}
		out[n++] = (uint8_t)(a << 4 | b);
		hex += 2;
	}
	return n;
}

static bool read_record(char *line, size_t size) {
	const char *dir = getenv("AUTOSYS_DATA");
	if (!dir || !dir[0]) {
		return false;
	}
	char path[400];
	snprintf(path, sizeof(path), "%s/lock", dir);
	FILE *f = fopen(path, "r");
	if (!f) {
		return false;
	}
	bool ok = fgets(line, (int)size, f) != NULL;
	fclose(f);
	line[strcspn(line, "\r\n")] = 0;
	return ok && strncmp(line, "pbkdf2-sha256$", 14) == 0;
}

bool lock_password_set(void) {
	char line[400];
	return read_record(line, sizeof(line));
}

bool lock_password_check(const char *attempt) {
	char line[400];
	if (!read_record(line, sizeof(line))) {
		return true;
	}
	char *iters = line + 14;
	char *salt_hex = strchr(iters, '$');
	if (!salt_hex) {
		return false;
	}
	*salt_hex++ = 0;
	char *hash_hex = strchr(salt_hex, '$');
	if (!hash_hex) {
		return false;
	}
	*hash_hex++ = 0;
	int iterations = atoi(iters);
	uint8_t salt[64], expected[32], actual[32];
	size_t salt_len = from_hex(salt_hex, salt, sizeof(salt));
	if (iterations < 1 || salt_len == 0 || from_hex(hash_hex, expected, 32) != 32) {
		return false;
	}
	pbkdf2(attempt, salt, salt_len, iterations, actual);
	uint8_t diff = 0;
	for (int i = 0; i < 32; i++) {
		diff |= expected[i] ^ actual[i];
	}
	return diff == 0;
}
