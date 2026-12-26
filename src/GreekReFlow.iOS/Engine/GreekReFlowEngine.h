// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

// The functions of Exports.cs. Text is UTF-16.

#pragma once
#include <stdint.h>

enum { GRF_KEYBOARD_FIX = 1, GRF_UNDO = 2, GRF_GREEK_QUESTION_MARK = 4 };
enum { GRF_CHARACTER = 0, GRF_BACKSPACE = 1, GRF_PAUSE = 2 };
enum { GRF_MAX_INSERT = 512 };

typedef struct {
    int32_t delete_count;
    int32_t switch_to; // 0: stay, 1: English, 2: Greek
    int32_t insert_length;
    uint16_t insert[512];
} grf_edit;

int32_t grf_load(int32_t options, const char *words_path, const char *kept_words_path);
void grf_reset(void);
int32_t grf_key(int32_t key, uint16_t character, const uint16_t *before, int32_t before_length,
                const uint16_t *after, int32_t after_length, int32_t fast, grf_edit *edit);
