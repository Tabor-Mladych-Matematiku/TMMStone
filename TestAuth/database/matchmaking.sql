CREATE TABLE IF NOT EXISTS tmmstone_playtest_matches (
    id CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    player_one_id BIGINT UNSIGNED NOT NULL,
    player_two_id BIGINT UNSIGNED NULL,
    bot VARCHAR(32) CHARACTER SET ascii NULL,
    relay_code VARCHAR(16) CHARACTER SET ascii COLLATE ascii_bin NULL,
    player_one_report ENUM('player_one', 'player_two', 'draw', 'abandoned') NULL,
    player_two_report ENUM('player_one', 'player_two', 'draw', 'abandoned') NULL,
    outcome ENUM('player_one', 'player_two', 'draw', 'abandoned', 'disputed') NULL,
    created_at DATETIME NOT NULL,
    finished_at DATETIME NULL,
    stats JSON NULL,
    PRIMARY KEY (id),
    KEY playtest_player_one (player_one_id, created_at),
    KEY playtest_player_two (player_two_id, created_at),
    CONSTRAINT playtest_match_player_one FOREIGN KEY (player_one_id) REFERENCES tmmstone_playtest_users (id),
    CONSTRAINT playtest_match_player_two FOREIGN KEY (player_two_id) REFERENCES tmmstone_playtest_users (id),
    CONSTRAINT playtest_match_opponent CHECK (
        (player_two_id IS NULL AND bot IS NOT NULL)
        OR (player_two_id IS NOT NULL AND player_one_id <> player_two_id AND bot IS NULL)
    )
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS tmmstone_playtest_queue (
    user_id BIGINT UNSIGNED NOT NULL,
    ticket CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    match_id CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NULL,
    queued_at DATETIME(6) NOT NULL,
    expires_at DATETIME NOT NULL,
    PRIMARY KEY (user_id),
    KEY playtest_queue_waiting (match_id, queued_at),
    KEY playtest_queue_expiry (expires_at),
    CONSTRAINT playtest_queue_user FOREIGN KEY (user_id) REFERENCES tmmstone_playtest_users (id) ON DELETE CASCADE,
    CONSTRAINT playtest_queue_match FOREIGN KEY (match_id) REFERENCES tmmstone_playtest_matches (id)
) ENGINE=InnoDB;
