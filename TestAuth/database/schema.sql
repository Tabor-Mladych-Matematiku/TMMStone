CREATE TABLE IF NOT EXISTS tmmstone_playtest_users (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    email VARCHAR(254) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    password_hash VARCHAR(255) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    created_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY playtest_email (email)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS tmmstone_playtest_sessions (
    token_hash BINARY(32) NOT NULL,
    user_id BIGINT UNSIGNED NOT NULL,
    expires_at DATETIME NOT NULL,
    PRIMARY KEY (token_hash),
    KEY playtest_session_expiry (expires_at),
    CONSTRAINT playtest_session_user FOREIGN KEY (user_id)
        REFERENCES tmmstone_playtest_users (id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS tmmstone_playtest_rate_limits (
    bucket BINARY(32) NOT NULL,
    window_start BIGINT UNSIGNED NOT NULL,
    attempts INT UNSIGNED NOT NULL,
    PRIMARY KEY (bucket, window_start),
    KEY playtest_window_start (window_start)
) ENGINE=InnoDB;
