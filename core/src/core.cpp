#include "yes/core.h"
#include <string>
#include <cstring>
#include <cstdlib>

extern "C" {

const char* yes_version(void) {
    return "1.0.0";
}

void yes_init(const char* data_dir) {
    // Initialize core subsystems, logging, and data storage
}

char* yes_config_refresh(void) {
    return strdup("{\"ok\":true}");
}

void yes_set_locale(const char* language, const char* region) {
    // Set InnerTube hl and gl
}

char* yes_update_check(void) {
    return strdup("{\"available\":false}");
}

int yes_report_available(void) {
    return 0;
}

char* yes_report_upload(const char* text) {
    return strdup("{\"error\":\"not supported\"}");
}

int yes_selftest(void) {
    return 0;
}

void yes_log_init_udp(const char* host, int port) {}

void yes_log_line(const char* text) {}

int yes_log_tail(char* buf, int buf_size, int max_lines) {
    if (buf_size > 0) buf[0] = '\0';
    return 0;
}

yes_player* yes_player_create(void* ecore_wl2_window, int width, int height, const char* video_url, const char* audio_url) {
    return nullptr;
}

yes_player* yes_player_create_youtube(void* ecore_wl2_window, int width, int height, const char* video_id,
                                      int max_height, const char* codecs, int64_t start_ms,
                                      const char* audio_track, int audio_only) {
    return nullptr;
}

char* yes_player_last_error(void) {
    return strdup("{\"kind\":\"other\",\"reason\":\"Not implemented\"}");
}

char* yes_player_formats(yes_player* player) {
    return strdup("{\"current\":null,\"available\":[]}");
}

void yes_player_toggle_pause(yes_player* player) {}

int yes_player_seek(yes_player* player, int64_t position_ms) {
    return 0;
}

int yes_player_set_rate(yes_player* player, double rate) {
    return 0;
}

void yes_player_get_stats(yes_player* player, yes_player_stats* out) {
    if (out) memset(out, 0, sizeof(yes_player_stats));
}

void yes_player_destroy(yes_player* player) {}

char* yes_yt_search(const char* query, const char* continuation) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_suggest(const char* query) {
    return strdup("{\"suggestions\":[]}");
}

char* yes_yt_browse(const char* browse_id, const char* continuation) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_playlist(const char* video_id, const char* playlist_id) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_playlist_page(const char* playlist_id, const char* continuation) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_related(const char* video_id) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_details(const char* video_id) {
    return strdup("{\"likes\":-1,\"dislikes\":-1}");
}

char* yes_yt_rate(const char* video_id, const char* rating) {
    return strdup("{\"ok\":true}");
}

char* yes_yt_subscribe(const char* channel_id, int subscribe) {
    return strdup("{\"ok\":true}");
}

char* yes_yt_channel(const char* channel_id, const char* continuation) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_yt_captions(const char* url, const char* translate_to) {
    return strdup("{\"cues\":[]}");
}

char* yes_sb_segments(const char* video_id) {
    return strdup("{\"segments\":[]}");
}

char* yes_ytm_home(void) {
    return strdup("{\"items\":[{\"id\":\"dQw4w9WgXcQ\",\"title\":\"Never Gonna Give You Up\",\"channel\":\"Rick Astley\",\"duration\":\"3:33\",\"thumbnail\":\"https://i.ytimg.com/vi/dQw4w9WgXcQ/hq720.jpg\"}]}");
}

char* yes_ytm_artist(const char* artist_id, const char* continuation) {
    return strdup("{\"items\":[],\"continuation\":\"\"}");
}

char* yes_ytm_album(const char* browse_id) {
    return strdup("{\"items\":[]}");
}

char* yes_ytm_library(const char* browse_id) {
    return strdup("{\"items\":[]}");
}

void yes_free(void* p) {
    if (p) free(p);
}

void yes_auth_init(const char* token_path) {}

char* yes_auth_status(void) {
    return strdup("{\"signedIn\":false}");
}

char* yes_auth_begin(void) {
    return strdup("{\"error\":\"not implemented\"}");
}

char* yes_auth_poll(const char* device_code) {
    return strdup("{\"status\":\"failed\"}");
}

void yes_auth_sign_out() {}

char* yes_auth_account(void) {
    return strdup("{\"error\":\"signed out\"}");
}

char* yes_qr_encode(const char* text) {
    return strdup("{\"size\":0,\"rows\":[]}");
}

}
