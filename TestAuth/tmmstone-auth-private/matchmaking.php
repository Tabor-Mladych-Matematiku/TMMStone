<?php
declare(strict_types=1);

final class MatchmakingError extends RuntimeException {}

function matchQuery(PDO $db, string $sql, array $parameters): PDOStatement
{
    $query = $db->prepare($sql);
    $query->execute($parameters);
    return $query;
}

function matchId(array $body, string $field): string
{
    $id = $body[$field] ?? null;
    if (!is_string($id) || !preg_match('/\A[a-f0-9]{32}\z/', $id)) {
        throw new MatchmakingError('Invalid matchmaking request.', 400);
    }
    return $id;
}

function createMatch(PDO $db, string $playerOne, ?string $playerTwo): string
{
    $id = bin2hex(random_bytes(16));
    matchQuery($db,
        'INSERT INTO tmmstone_playtest_matches (id, player_one_id, player_two_id, bot, created_at)
         VALUES (?, ?, ?, ?, UTC_TIMESTAMP())',
        [$id, $playerOne, $playerTwo, $playerTwo === null ? 'eager' : null]
    );
    return $id;
}

function participantMatch(PDO $db, string $id, string $userId): array
{
    $match = matchQuery($db,
        'SELECT * FROM tmmstone_playtest_matches
         WHERE id = ? AND (player_one_id = ? OR player_two_id = ?)',
        [$id, $userId, $userId]
    )->fetch();
    if ($match === false) {
        throw new MatchmakingError('Match not found.', 404);
    }
    return $match;
}

function queueAssignment(PDO $db, string $id, string $userId): array
{
    $match = participantMatch($db, $id, $userId);
    if ($match['outcome'] !== null) {
        throw new MatchmakingError('This match has closed. Press Play to search again.', 409);
    }
    return [
        'state' => $match['bot'] === null ? 'pvp' : 'bot',
        'match' => $id,
        'host' => $match['bot'] === null && (string) $match['player_one_id'] === $userId,
        'relay' => $match['relay_code'],
    ];
}

function currentMatchAssignment(PDO $db, string $userId, string $ticket): array
{
    $entry = matchQuery($db,
        'SELECT ticket, match_id FROM tmmstone_playtest_queue
         WHERE user_id = ? AND expires_at > UTC_TIMESTAMP()',
        [$userId]
    )->fetch();
    if ($entry === false) {
        throw new MatchmakingError('This search expired. Press Play to search again.', 409);
    }
    if ($entry['ticket'] !== $ticket) {
        throw new MatchmakingError('This account already has an active matchmaking request.', 409);
    }
    if ($entry['match_id'] !== null) {
        return queueAssignment($db, $entry['match_id'], $userId);
    }

    matchQuery($db,
        'UPDATE tmmstone_playtest_queue SET expires_at = UTC_TIMESTAMP() + INTERVAL 30 SECOND WHERE user_id = ?',
        [$userId]
    );
    return ['state' => 'waiting'];
}

function chooseHumanMatch(PDO $db): bool
{
    $samples = $db->query(
        "SELECT COUNT(CASE WHEN bot IS NULL THEN 1 END) AS human,
                COUNT(CASE WHEN bot IS NOT NULL THEN 1 END) AS bot
         FROM tmmstone_playtest_matches
         WHERE outcome IN ('player_one', 'player_two', 'draw')"
    )->fetch();

    // One bot assignment creates two games, so equal counts need two human assignments per bot assignment.
    // Start with one sample of each type so both outcomes remain possible from an empty database.
    $humanWeight = 2 * ((int) $samples['bot'] + 1);
    $botWeight = (int) $samples['human'] + 1;
    return random_int(1, $humanWeight + $botWeight) <= $humanWeight;
}

function queuePlayer(PDO $db, string $userId, string $ticket): array
{
    $db->exec('DELETE FROM tmmstone_playtest_queue WHERE expires_at <= UTC_TIMESTAMP() LIMIT 100');
    $active = matchQuery($db,
        'SELECT 1 FROM tmmstone_playtest_queue WHERE user_id = ? AND expires_at > UTC_TIMESTAMP()',
        [$userId]
    )->fetchColumn();
    if ($active !== false) {
        return currentMatchAssignment($db, $userId, $ticket);
    }

    matchQuery($db, 'DELETE FROM tmmstone_playtest_queue WHERE user_id = ?', [$userId]);
    $waiting = matchQuery($db,
        'SELECT user_id FROM tmmstone_playtest_queue
         WHERE match_id IS NULL AND expires_at > UTC_TIMESTAMP()
         ORDER BY queued_at, user_id LIMIT 1',
        []
    )->fetchColumn();
    if ($waiting === false) {
        matchQuery($db,
            'INSERT INTO tmmstone_playtest_queue (user_id, ticket, queued_at, expires_at)
             VALUES (?, ?, UTC_TIMESTAMP(6), UTC_TIMESTAMP() + INTERVAL 30 SECOND)',
            [$userId, $ticket]
        );
        return ['state' => 'waiting'];
    }

    $hostId = (string) $waiting;
    $humanMatch = chooseHumanMatch($db);
    $hostMatch = createMatch($db, $hostId, $humanMatch ? $userId : null);
    $guestMatch = $humanMatch ? $hostMatch : createMatch($db, $userId, null);
    matchQuery($db,
        'UPDATE tmmstone_playtest_queue
         SET match_id = ?, expires_at = UTC_TIMESTAMP() + INTERVAL 2 MINUTE WHERE user_id = ?',
        [$hostMatch, $hostId]
    );
    matchQuery($db,
        'INSERT INTO tmmstone_playtest_queue (user_id, ticket, match_id, queued_at, expires_at)
         VALUES (?, ?, ?, UTC_TIMESTAMP(6), UTC_TIMESTAMP() + INTERVAL 2 MINUTE)',
        [$userId, $ticket, $guestMatch]
    );
    return queueAssignment($db, $guestMatch, $userId);
}

function cancelQueue(PDO $db, string $userId, string $ticket): array
{
    $id = matchQuery($db,
        'SELECT match_id FROM tmmstone_playtest_queue WHERE user_id = ? AND ticket = ?',
        [$userId, $ticket]
    )->fetchColumn();
    if (is_string($id)) {
        matchQuery($db,
            "UPDATE tmmstone_playtest_matches SET outcome = 'abandoned', relay_code = NULL,
                finished_at = UTC_TIMESTAMP() WHERE id = ? AND outcome IS NULL",
            [$id]
        );
    }
    matchQuery($db, 'DELETE FROM tmmstone_playtest_queue WHERE user_id = ? AND ticket = ?', [$userId, $ticket]);
    return ['state' => 'cancelled'];
}

function publishRelay(PDO $db, string $userId, array $body): array
{
    $id = matchId($body, 'match');
    $code = $body['relay'] ?? null;
    if (!is_string($code) || !preg_match('/\A[A-Z0-9]{4,16}\z/', $code)) {
        throw new MatchmakingError('Invalid Relay code.', 400);
    }
    $match = participantMatch($db, $id, $userId);
    if ((string) $match['player_one_id'] !== $userId || $match['player_two_id'] === null) {
        throw new MatchmakingError('Only the online match host can publish Relay details.', 403);
    }
    if ($match['outcome'] !== null || ($match['relay_code'] !== null && $match['relay_code'] !== $code)) {
        throw new MatchmakingError('This match is no longer accepting Relay details.', 409);
    }
    matchQuery($db, 'UPDATE tmmstone_playtest_matches SET relay_code = ? WHERE id = ?', [$code, $id]);
    return ['state' => 'published'];
}

function recordResult(PDO $db, string $userId, array $body): array
{
    $id = matchId($body, 'match');
    $match = participantMatch($db, $id, $userId);
    $isPlayerOne = (string) $match['player_one_id'] === $userId;
    $report = match ($body['outcome'] ?? '') {
        'win' => $isPlayerOne ? 'player_one' : 'player_two',
        'loss' => $isPlayerOne ? 'player_two' : 'player_one',
        'draw' => 'draw',
        'abandoned' => 'abandoned',
        default => throw new MatchmakingError('Invalid match result.', 400),
    };
    $ownColumn = $isPlayerOne ? 'player_one_report' : 'player_two_report';
    $otherReport = $match[$isPlayerOne ? 'player_two_report' : 'player_one_report'];
    $existing = $match[$ownColumn];
    if ($existing !== null && $existing !== $report) {
        throw new MatchmakingError('A different result was already submitted for this player.', 409);
    }
    if ($existing === null) {
        $outcome = $match['outcome'] ?? match (true) {
            $report === 'abandoned' => 'abandoned',
            $match['player_two_id'] === null => $report,
            $otherReport === null => null,
            $otherReport === $report => $report,
            default => 'disputed',
        };
        matchQuery($db,
            "UPDATE tmmstone_playtest_matches
             SET $ownColumn = ?, finished_at = IF(? IS NULL, finished_at, COALESCE(finished_at, UTC_TIMESTAMP())),
                 relay_code = IF(? IS NULL, relay_code, NULL), outcome = ?
             WHERE id = ?",
            [$report, $outcome, $outcome, $outcome, $id]
        );
    }
    matchQuery($db, 'DELETE FROM tmmstone_playtest_queue WHERE user_id = ? AND match_id = ?', [$userId, $id]);
    return ['state' => 'recorded'];
}

function recordOpponentGuess(PDO $db, string $userId, array $body): array
{
    $id = matchId($body, 'match');
    $choice = $body['choice'] ?? null;
    if ($choice !== 'human' && $choice !== 'bot') {
        throw new MatchmakingError('Choose Human or Bot.', 400);
    }

    participantMatch($db, $id, $userId);
    $saved = matchQuery($db,
        'SELECT choice FROM tmmstone_playtest_opponent_guesses WHERE match_id = ? AND player_id = ?',
        [$id, $userId]
    )->fetchColumn();
    if ($saved === false) {
        matchQuery($db,
            'INSERT INTO tmmstone_playtest_opponent_guesses (match_id, player_id, choice) VALUES (?, ?, ?)',
            [$id, $userId, $choice]
        );
        $saved = $choice;
    }
    return ['state' => 'recorded', 'choice' => $saved];
}

function handleMatchmaking(PDO $db, string $userId, string $action, array $body): never
{
    // Serialize pairing and assignment so simultaneous arrivals share one match decision.
    $lockName = "CONCAT('tmmstone_playtest:', LEFT(SHA2(DATABASE(), 256), 45))";
    if ((int) $db->query("SELECT GET_LOCK($lockName, 3)")->fetchColumn() !== 1) {
        reject(503, 'Matchmaking is busy. Try again.');
    }
    try {
        $db->beginTransaction();
        $data = match ($action) {
            'queue' => queuePlayer($db, $userId, matchId($body, 'ticket')),
            'assignment' => currentMatchAssignment($db, $userId, matchId($body, 'ticket')),
            'cancel' => cancelQueue($db, $userId, matchId($body, 'ticket')),
            'relay' => publishRelay($db, $userId, $body),
            'result' => recordResult($db, $userId, $body),
            'guess' => recordOpponentGuess($db, $userId, $body),
        };
        $db->commit();
    } catch (MatchmakingError $error) {
        $failure = $error;
    } finally {
        if ($db->inTransaction()) $db->rollBack();
        $db->query("SELECT RELEASE_LOCK($lockName)");
    }
    if (isset($failure)) {
        reject($failure->getCode(), $failure->getMessage());
    }
    respond(200, $data);
}
