# TMMStone playtest login and matchmaking

## Choose the startup scene

In Unity 2022.3, open **File > Build Settings > Scenes In Build**. Move
`Assets/Scenes/PlaytestEntry.unity` to the top of the enabled scenes to build
the login-first version. Move `MenuScene.unity` back to the top for the standard
build. You can also open `PlaytestEntry` directly and enter Play mode.

Registration signs the player in immediately. **Play** joins the oldest active
playtest lobby with a free seat or opens one while the player waits. A waiting
lobby expires after 30 seconds without a poll. Once two players pair up, the
API makes one weighted random choice and records both players' assignments.
Both clients read their assignment from PHP before starting a game.

The playtest scene shows elapsed wait time and a spinning wheel while searching.
Edit **Wheel Entries** on the **Playtest Entry** object to change the wedge labels.
The wheel uses at least two wedges and pads odd lists with a blank wedge. It
stops on the first entry before the match starts.

- **Human** starts one human-vs-human game through Unity Relay.
- **Bot** gives each player a separate game against the Eager bot. The two
  lobby seats are closed to new players as soon as the pair is assigned.

The API gives more weight to the mode with fewer completed games. Wins and
draws count as samples. Pending, abandoned and disputed games are excluded.
When the sample counts are equal, a pairing has a two-thirds chance of a human
match because a bot pairing produces two games.

Playtest players use the bundled Combo Matematik deck and the bot uses the
bundled Zvíře Fyzik deck. The existing Lobby screen continues to serve the
standard menu. Playtest Relay connections use WebSockets through the Unity
project's existing Authentication and Relay services. The playtest bearer
token lives in memory across games until it expires. Email serves as the
account name and registration accepts it without mailbox verification.
[Unity Relay for Netcode and WebGL](https://docs.unity.com/relay/relay-and-ngo-standalone)

## Add the tables to Broker's database

1. In FORPSI WebMySQL, select the existing MySQL database from Broker's private
   server configuration. For a fresh install, import [database/schema.sql](database/schema.sql)
   followed by [database/matchmaking.sql](database/matchmaking.sql) and
   [database/opponent-guesses.sql](database/opponent-guesses.sql). Import any
   migrations you have yet to apply in that order. The opponent guesses
   migration adds `tmmstone_playtest_opponent_guesses` with one row per match
   and player.
2. Use a MySQL login with `SELECT` and `INSERT` on
   `tmmstone_playtest_users`, `SELECT`, `INSERT` and `DELETE` on
   `tmmstone_playtest_sessions`, and `SELECT`, `INSERT`, `UPDATE` and
   `DELETE` on `tmmstone_playtest_rate_limits`. For matchmaking, add
   `SELECT`, `INSERT` and `UPDATE` on `tmmstone_playtest_matches` and
   `SELECT`, `INSERT`, `UPDATE` and `DELETE` on
   `tmmstone_playtest_queue`. Add `SELECT` and `INSERT` on
   `tmmstone_playtest_opponent_guesses`. Use a separate login scoped to these
   tables if the hosting account supports it.

Each match row records the player accounts, the bot identifier when applicable,
and which seat won. The nullable JSON `stats` field is available for future
telemetry. Bot results come from the human player's client. Online matches
record a winner when the two clients agree. A conflicting pair of reports is
marked `disputed`, and a disconnect is recorded as `abandoned`. A row without
an outcome is still in progress or missing reports.

The results screen requires a **Human** or **Bot** choice before players
leave. For signed-in playtest matches, the API keeps the first saved guess
for each player. Standard menu games use the same prompt and keep the choice
local. Join the guesses to the matches to check accuracy.

```sql
SELECT g.match_id, g.player_id, g.choice,
       CASE WHEN m.bot IS NULL THEN 'human' ELSE 'bot' END AS actual_opponent,
       g.choice = (CASE WHEN m.bot IS NULL THEN 'human' ELSE 'bot' END) AS correct
FROM tmmstone_playtest_opponent_guesses AS g
JOIN tmmstone_playtest_matches AS m ON m.id = g.match_id;
```

## Deploy the PHP API

1. Upload the contents of [public/tmmstone-auth](public/tmmstone-auth) to
   `ACCOUNT_HOME/www/tmmstone-auth/`, including `.htaccess`, which forwards
   the bearer header to PHP. Use PHP 8.1 or later with `pdo_mysql` and
   Argon2id support. Broker's hosting setup uses PHP 8.5.
2. Upload [matchmaking.php](tmmstone-auth-private/matchmaking.php) to
   `ACCOUNT_HOME/tmmstone-auth-private/` and copy
   [config.example.php](tmmstone-auth-private/config.example.php) to
   `ACCOUNT_HOME/tmmstone-auth-private/config.php`, alongside `www`. Enter
   the MySQL connection settings there. Broker's server configuration provides
   the database host, port and name.
3. If the WebGL build and API share an origin, leave **Auth Endpoint** blank
   in the Unity scene. The player uses `/tmmstone-auth/index.php` on its web
   origin. For a build served elsewhere, set **Auth Endpoint** on the
   **Playtest Entry** object to the full HTTPS URL of the deployed `index.php`
   and add the player's exact origin to `allowed_origins` in the PHP config.
   Include the scheme and any non-default port, without a path or trailing
   slash. The TMMStone itch.io build runs inside an iframe at
   `https://html-classic.itch.zone`. Add that origin to the
   `allowed_origins` array in the live `ACCOUNT_HOME/tmmstone-auth-private/config.php`.
   The browser's Network tab shows this value under the request's `Origin`
   header. [Unity WebGL networking](https://docs.unity3d.com/2022.3/Documentation/Manual/webgl-networking.html)

The API uses Argon2id password hashes and accepts any password length, including
an empty string, within the hosting environment's request limits. It issues
random bearer tokens that expire after eight hours and stores their SHA-256 digests in MySQL. The
API receives credentials in the JSON body and bearer tokens in the
Authorization header over HTTPS. [OWASP password storage](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html) ·
[OWASP session management](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html)

## Check the connection

If the itch.io build reports that it cannot reach the service, check the login
`OPTIONS` request in the browser's Network tab. A successful preflight returns
`204` and `Access-Control-Allow-Origin: https://html-classic.itch.zone`. A
`403` with `This origin is not allowed.` calls for the allowlist change above.
Reload the existing build after saving the server config.

| Method and query | Input | Success |
| --- | --- | --- |
| `POST ?action=register` | JSON with `email` and `password` | `201` with `email`, `account` and `token` |
| `POST ?action=login` | JSON with `email` and `password` | `200` with `email`, `account` and `token` |
| `GET ?action=session` | `Authorization: Bearer <token>` | `200` with `email` |
| `POST ?action=queue` | Bearer token and JSON with a random 32-character lowercase hex `ticket` per Play press | `200` with `state` (`waiting`, `pvp`, or `bot`) and match details once paired |
| `POST ?action=assignment` | Bearer token and JSON with the same `ticket` | `200` with the current waiting or assigned state. An expired ticket returns `409` |
| `POST ?action=cancel` | Bearer token and JSON with the same `ticket` | `200` |
| `POST ?action=relay` | Host bearer token and JSON with `match` and `relay` | `200` |
| `POST ?action=result` | Participant bearer token and JSON with `match` and `outcome` (`win`, `loss`, `draw`, or `abandoned`) | `200` |
| `POST ?action=guess` | Participant bearer token and JSON with `match` and `choice` (`human` or `bot`) | `200` with the player's saved `choice` |

Open the alternate scene in two clients and sign in with distinct test accounts.
Press Play on the first client, then on the second. Complete the match or
matches, select **Human** or **Bot** on each results screen, and check the new
rows in the matches and guesses tables. Play again to exercise the other
match type. A request to matchmaking without a token returns `401`.

For local development with a local MySQL database, copy the example to
`TestAuth/tmmstone-auth-private/config.php`, enter local connection settings,
import the migrations above, and set `allow_local_http` to `true`. From the repository
root, run `php -S 127.0.0.1:8082 -t TestAuth/public`. Set **Auth Endpoint** to
`http://127.0.0.1:8082/tmmstone-auth/index.php`. For this local run, set
**Allow downloads over HTTP** to **Allowed in Development Builds** in Unity's
Player Settings. A hosted HTTPS WebGL build should use HTTPS for API requests.
