<?php
declare(strict_types=1);

const PASSWORD_OPTIONS = ['memory_cost' => 19456, 'time_cost' => 2, 'threads' => 1];
const DUMMY_HASH = '$argon2id$v=19$m=19456,t=2,p=1$VTMyeHVEUUFhZ2I1YzRFeQ$Lr9yjKMrr8O6IhzKgg4s7TRoh1I6/zPwW8gfjnvO+KY';
const RATE_WINDOW = 600;

function respond(int $status, array $data): never
{
    http_response_code($status);
    echo json_encode($data, JSON_THROW_ON_ERROR);
    exit;
}

function reject(int $status, string $message): never
{
    respond($status, ['error' => $message]);
}

function database(array $config): PDO
{
    return new PDO(
        sprintf('mysql:host=%s;port=%d;dbname=%s;charset=utf8mb4', $config['host'], $config['port'], $config['name']),
        $config['user'],
        $config['password'],
        [
            PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
            PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
            PDO::ATTR_EMULATE_PREPARES => false,
        ]
    );
}

function jsonBody(?int $maxBytes = 8192): array
{
    $mediaType = strtolower(trim(explode(';', $_SERVER['CONTENT_TYPE'] ?? '')[0]));
    if ($mediaType !== 'application/json') {
        reject(415, 'Send the request as JSON.');
    }

    $readLimit = $maxBytes === null ? null : $maxBytes + 1;
    $raw = file_get_contents('php://input', false, null, 0, $readLimit);
    if ($raw === false || ($maxBytes !== null && strlen($raw) > $maxBytes)) {
        reject(413, 'Request is too large.');
    }

    $body = json_decode($raw, true, 8);
    if (!is_array($body)) {
        reject(400, 'Send a valid JSON object.');
    }
    return $body;
}

function credentials(): array
{
    $body = jsonBody(null);
    $email = $body['email'] ?? null;
    $password = $body['password'] ?? null;
    if (!is_string($email) || !is_string($password)) {
        reject(400, 'Enter a valid email and password.');
    }

    $email = strtolower(trim($email));
    if (strlen($email) > 254 || !filter_var($email, FILTER_VALIDATE_EMAIL)) {
        reject(400, 'Enter a valid email address.');
    }
    return [$email, $password];
}

function throttle(PDO $db, string $key, int $limit): void
{
    $now = time();
    $windowStart = intdiv($now, RATE_WINDOW) * RATE_WINDOW;
    $bucket = hash('sha256', $key);
    $db->beginTransaction();
    $increment = $db->prepare(
        'INSERT INTO tmmstone_playtest_rate_limits (bucket, window_start, attempts)
         VALUES (UNHEX(?), ?, 1)
         ON DUPLICATE KEY UPDATE attempts = attempts + 1'
    );
    $increment->execute([$bucket, $windowStart]);
    $count = $db->prepare(
        'SELECT attempts FROM tmmstone_playtest_rate_limits WHERE bucket = UNHEX(?) AND window_start = ?'
    );
    $count->execute([$bucket, $windowStart]);
    $attempts = (int) $count->fetchColumn();
    $db->commit();

    if ($attempts > $limit) {
        header('Retry-After: ' . ($windowStart + RATE_WINDOW - $now));
        reject(429, 'Too many attempts. Try again in a few minutes.');
    }
}

function issueToken(PDO $db, string $userId): string
{
    $token = bin2hex(random_bytes(32));
    $insert = $db->prepare(
        'INSERT INTO tmmstone_playtest_sessions (token_hash, user_id, expires_at)
         VALUES (UNHEX(?), ?, UTC_TIMESTAMP() + INTERVAL 8 HOUR)'
    );
    $insert->execute([hash('sha256', $token), $userId]);
    return $token;
}

function registerAccount(PDO $db, string $email, string $password): never
{
    $hash = password_hash($password, PASSWORD_ARGON2ID, PASSWORD_OPTIONS);
    $db->beginTransaction();
    $insert = $db->prepare(
        'INSERT INTO tmmstone_playtest_users (email, password_hash, created_at) VALUES (?, ?, UTC_TIMESTAMP())'
    );
    try {
        $insert->execute([$email, $hash]);
    } catch (PDOException $error) {
        if ((int) ($error->errorInfo[1] ?? 0) !== 1062) {
            throw $error;
        }
        $db->rollBack();
        reject(409, 'An account already uses this email. Log in to continue.');
    }
    $userId = $db->lastInsertId();
    $token = issueToken($db, $userId);
    $db->commit();
    respond(201, ['token' => $token, 'email' => $email, 'account' => $userId]);
}

function login(PDO $db, string $email, string $password): never
{
    $lookup = $db->prepare('SELECT id, password_hash FROM tmmstone_playtest_users WHERE email = ?');
    $lookup->execute([$email]);
    $user = $lookup->fetch();
    $verified = password_verify($password, $user['password_hash'] ?? DUMMY_HASH);
    if (!$verified || $user === false) {
        reject(401, 'Email or password is incorrect.');
    }

    $token = issueToken($db, (string) $user['id']);
    respond(200, ['token' => $token, 'email' => $email, 'account' => (string) $user['id']]);
}

function bearerToken(): string
{
    $auth = $_SERVER['HTTP_AUTHORIZATION'] ?? $_SERVER['REDIRECT_HTTP_AUTHORIZATION'] ?? '';
    if (!preg_match('/\ABearer ([a-f0-9]{64})\z/i', $auth, $matches)) {
        reject(401, 'Log in to continue.');
    }

    return $matches[1];
}

function sessionUser(PDO $db, string $token): array
{
    $lookup = $db->prepare(
        'SELECT users.id, users.email
         FROM tmmstone_playtest_sessions AS sessions
         JOIN tmmstone_playtest_users AS users ON users.id = sessions.user_id
         WHERE sessions.token_hash = UNHEX(?) AND sessions.expires_at > UTC_TIMESTAMP()'
    );
    $lookup->execute([hash('sha256', $token)]);
    $user = $lookup->fetch();
    if ($user === false) {
        reject(401, 'Your session expired. Log in to continue.');
    }

    return $user;
}

header('Content-Type: application/json; charset=utf-8');
header('Cache-Control: no-store');
header('Vary: Origin');
header('X-Content-Type-Options: nosniff');

try {
    $configPath = dirname(__DIR__, 2) . '/tmmstone-auth-private/config.php';
    if (!is_file($configPath)) {
        throw new RuntimeException('Missing playtest API configuration.');
    }
    $config = require $configPath;
    $ip = $_SERVER['REMOTE_ADDR'] ?? '';
    $localHttp = ($config['allow_local_http'] ?? false) && PHP_SAPI === 'cli-server'
        && in_array($ip, ['127.0.0.1', '::1'], true);
    if (!in_array(strtolower($_SERVER['HTTPS'] ?? ''), ['on', '1'], true) && !$localHttp) {
        reject(403, 'Use HTTPS for the playtest API.');
    }

    $origin = $_SERVER['HTTP_ORIGIN'] ?? '';
    $allowedOrigin = $origin !== '' && in_array($origin, $config['allowed_origins'] ?? [], true);
    if ($allowedOrigin) {
        header('Access-Control-Allow-Origin: ' . $origin);
    }

    $method = $_SERVER['REQUEST_METHOD'];
    if ($method === 'OPTIONS') {
        if (!$allowedOrigin) reject(403, 'This origin is not allowed.');
        header('Access-Control-Allow-Methods: GET, POST, OPTIONS');
        header('Access-Control-Allow-Headers: Content-Type, Authorization, X-Unity-Version');
        http_response_code(204);
        exit;
    }

    $action = $_GET['action'] ?? '';
    $requiredMethod = match ($action) {
        'register', 'login', 'queue', 'assignment', 'cancel', 'relay', 'result', 'guess' => 'POST',
        'session' => 'GET',
        default => reject(404, 'Unknown endpoint.'),
    };
    if ($method !== $requiredMethod) {
        header('Allow: ' . $requiredMethod . ', OPTIONS');
        reject(405, 'Method not allowed.');
    }
    if ($action !== 'register' && $action !== 'login') {
        $token = bearerToken();
        $db = database($config['database']);
        $user = sessionUser($db, $token);
        if ($action === 'session') {
            respond(200, ['email' => $user['email']]);
        }

        require dirname(__DIR__, 2) . '/tmmstone-auth-private/matchmaking.php';
        handleMatchmaking($db, (string) $user['id'], $action, jsonBody());
    }

    $registering = $action === 'register';
    [$email, $password] = credentials();
    if (!in_array(PASSWORD_ARGON2ID, password_algos(), true)) {
        throw new RuntimeException('Argon2id support is required.');
    }
    $db = database($config['database']);
    throttle($db, $action . ':ip:' . $ip, $registering ? 10 : 40);
    if (!$registering) {
        throttle($db, 'login:account:' . $email, 10);
    }
    if (random_int(1, 100) === 1) {
        $db->exec('DELETE FROM tmmstone_playtest_sessions WHERE expires_at <= UTC_TIMESTAMP() LIMIT 1000');
        $cleanup = $db->prepare('DELETE FROM tmmstone_playtest_rate_limits WHERE window_start < ? LIMIT 1000');
        $cleanup->execute([time() - 86400]);
    }

    if ($registering) registerAccount($db, $email, $password);
    login($db, $email, $password);
} catch (Throwable $error) {
    if (isset($db) && $db->inTransaction()) {
        $db->rollBack();
    }
    error_log('TMMStone auth request failed (' . $error::class . ', code ' . $error->getCode() . ')');
    reject(503, 'The playtest service is unavailable. Try again later.');
}
