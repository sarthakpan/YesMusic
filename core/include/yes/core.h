#pragma once

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define YES_API __attribute__((visibility("default")))

// App version
YES_API const char* yes_version(void);

// Initialization & Configuration
YES_API void yes_init(const char* data_dir);
YES_API char* yes_config_refresh(void);
YES_API void yes_set_locale(const char* language, const char* region);
YES_API char* yes_update_check(void);
YES_API int yes_report_available(void);
YES_API char* yes_report_upload(const char* text);
YES_API int yes_selftest(void);

// Logging
YES_API void yes_log_init_udp(const char* host, int port);
YES_API void yes_log_line(const char* text);
YES_API int yes_log_tail(char* buf, int buf_size, int max_lines);

// Player
typedef struct yes_player yes_player;

typedef struct {
    int32_t state;
    int32_t eos;
    int64_t position_ms;
    int64_t video_queued_ms;
    int64_t audio_queued_ms;
    int64_t video_submitted_ms;
    int64_t audio_submitted_ms;
    int64_t longest_stall_ms;
    uint32_t video_underruns;
    uint32_t audio_underruns;
    uint32_t stalls;
    uint32_t errors;
    double video_kbps;
    double audio_kbps;
    int64_t duration_ms;
    int32_t reconnecting;
    int32_t reserved;
} yes_player_stats;

YES_API yes_player* yes_player_create(void* ecore_wl2_window, int width, int height, const char* video_url, const char* audio_url);
YES_API yes_player* yes_player_create_youtube(void* ecore_wl2_window, int width, int height, const char* video_id,
                                              int max_height, const char* codecs, int64_t start_ms,
                                              const char* audio_track, int audio_only);
YES_API char* yes_player_last_error(void);
YES_API char* yes_player_formats(yes_player* player);
YES_API void yes_player_toggle_pause(yes_player* player);
YES_API int yes_player_seek(yes_player* player, int64_t position_ms);
YES_API int yes_player_set_rate(yes_player* player, double rate);
YES_API void yes_player_get_stats(yes_player* player, yes_player_stats* out);
YES_API void yes_player_destroy(yes_player* player);

// YouTube Music Catalog & Search
YES_API char* yes_yt_search(const char* query, const char* continuation);
YES_API char* yes_yt_suggest(const char* query);
YES_API char* yes_yt_browse(const char* browse_id, const char* continuation);
YES_API char* yes_yt_playlist(const char* video_id, const char* playlist_id);
YES_API char* yes_yt_playlist_page(const char* playlist_id, const char* continuation);
YES_API char* yes_yt_related(const char* video_id);
YES_API char* yes_yt_details(const char* video_id);
YES_API char* yes_yt_rate(const char* video_id, const char* rating);
YES_API char* yes_yt_subscribe(const char* channel_id, int subscribe);
YES_API char* yes_yt_channel(const char* channel_id, const char* continuation);
YES_API char* yes_yt_captions(const char* url, const char* translate_to);
YES_API char* yes_sb_segments(const char* video_id);

// YouTube Music specific browsing
YES_API char* yes_ytm_home(void);
YES_API char* yes_ytm_artist(const char* artist_id, const char* continuation);
YES_API char* yes_ytm_album(const char* browse_id);
YES_API char* yes_ytm_library(const char* browse_id);

YES_API void yes_free(void* p);

// Google Account (OAuth device flow)
YES_API void yes_auth_init(const char* token_path);
YES_API char* yes_auth_status(void);
YES_API char* yes_auth_begin(void);
YES_API char* yes_auth_poll(const char* device_code);
YES_API void yes_auth_sign_out(void);
YES_API char* yes_auth_account(void);
YES_API char* yes_qr_encode(const char* text);

#ifdef __cplusplus
}
#endif
