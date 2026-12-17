CREATE TABLE IF NOT EXISTS tmmstone_playtest_opponent_guesses (
    match_id CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    player_id BIGINT UNSIGNED NOT NULL,
    choice ENUM('human', 'bot') NOT NULL,
    PRIMARY KEY (match_id, player_id),
    KEY playtest_guess_player (player_id),
    CONSTRAINT playtest_guess_match FOREIGN KEY (match_id) REFERENCES tmmstone_playtest_matches (id),
    CONSTRAINT playtest_guess_player FOREIGN KEY (player_id) REFERENCES tmmstone_playtest_users (id)
) ENGINE=InnoDB;
