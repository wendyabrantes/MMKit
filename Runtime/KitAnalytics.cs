using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MightyMinds.Kit
{
    /// <summary>
    /// Anonymous, privacy-safe usage events sent to a PostHog project (plain HTTPS, no SDK) so you can build
    /// dashboards outside the stores: most-played games, completion, and which game leads to the paid unlock.
    ///
    /// Kids-app rules followed here: no advertising ID and no device ID (never IDFA, IDFV or SystemInfo.deviceUniqueIdentifier).
    /// Events carry a random id made by the app: a new one every launch, or, with <see cref="MMKitConfig.AnalyticsIdDays"/>,
    /// one per install that is replaced after that many days (or never, with <see cref="MMKitConfig.AnalyticsIdForever"/>), stored only on the device and removed on uninstall. Each launch
    /// still has its own session id. No person profiles, no geo-IP lookup unless <see cref="MMKitConfig.AnalyticsCountry"/> is on,
    /// nothing is sent while a parent has turned <see cref="KitSettings.AnalyticsEnabled"/> off, and nothing at all unless
    /// <see cref="MMKitConfig.AnalyticsKey"/> is set.
    /// </summary>
    public static class KitAnalytics
    {
        const int FlushAt = 15;
        const float FlushSeconds = 5f;   // events leave within a few seconds, so short sessions are not lost
        const int MaxQueued = 300;

        static readonly List<string> queue = new List<string>();
        static string sessionId;
        static string environment;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern bool MMKit_IsTestFlight();
#endif

        /// <summary>"editor", "development", "testflight" or "production" (or the config override). Added to every event
        /// as the "environment" property so test data can be filtered out of the dashboards.</summary>
        public static string Environment
        {
            get
            {
                if (environment != null) return environment;
                if (!string.IsNullOrEmpty(MMKit.Config.AnalyticsEnvironment))
                    return environment = MMKit.Config.AnalyticsEnvironment;
#if UNITY_EDITOR
                return environment = "editor";
#else
                if (Debug.isDebugBuild) return environment = "development";
#if UNITY_IOS
                try { if (MMKit_IsTestFlight()) return environment = "testflight"; } catch { }
#endif
                return environment = "production";
#endif
            }
        }
        static Runner runner;

        /// <summary>False when no key is configured: events are only logged in the editor.</summary>
        public static bool IsConfigured =>
            MMKit.Config != null && !string.IsNullOrEmpty(MMKit.Config.AnalyticsKey);

        // ── The install id ────────────────────────────────────────────────────
        // These key names must never change: a new name would give every install a new id
        const string IdKey = "mmkit.analytics_id";
        const string IdBornKey = "mmkit.analytics_id_born";   // UTC day the id was made, as yyyy-MM-dd
        static string installId;

        /// <summary>The id events are counted under: the install id (renewed every AnalyticsIdDays, never with AnalyticsIdForever) or, when that is 0,
        /// this launch's session id.</summary>
        static string DistinctId => installId ?? sessionId;

        static void LoadInstallId()
        {
            installId = null;
            int days = MMKit.Config != null ? MMKit.Config.AnalyticsIdDays : 0;
            if (days <= 0 || !KitSettings.AnalyticsEnabled) { ForgetInstallId(); return; }

            string id = PlayerPrefs.GetString(IdKey, "");
            bool fresh = days == MMKitConfig.AnalyticsIdForever
                         || DateTime.TryParseExact(PlayerPrefs.GetString(IdBornKey, ""), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                             DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var born)
                         && (DateTime.UtcNow.Date - born.Date).TotalDays < days;
            if (string.IsNullOrEmpty(id) || !fresh)
            {
                id = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(IdKey, id);
                PlayerPrefs.SetString(IdBornKey, DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }
            installId = id;
        }

        static void ForgetInstallId()
        {
            installId = null;
            if (!PlayerPrefs.HasKey(IdKey) && !PlayerPrefs.HasKey(IdBornKey)) return;
            PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.DeleteKey(IdBornKey);
            PlayerPrefs.Save();
        }

        // A parent turned usage stats off: drop the id and anything not yet sent. Turned back on: a brand new id
        static void OnSettingsChanged()
        {
            if (KitSettings.AnalyticsEnabled)
            {
                if (installId == null) LoadInstallId();
            }
            else
            {
                ForgetInstallId();
                queue.Clear();
            }
        }

        internal static void Initialize()
        {
            sessionId = Guid.NewGuid().ToString("N");
            LoadInstallId();
            KitSettings.Changed -= OnSettingsChanged;
            KitSettings.Changed += OnSettingsChanged;
            if (runner == null)
            {
                var go = new GameObject("MMKit_Analytics");
                UnityEngine.Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
            Track("app_open");

            if (MMKit.Config.AnalyticsErrors)
            {
                Application.logMessageReceived -= OnLog;
                Application.logMessageReceived += OnLog;
            }
        }

        // ── Error tracking ────────────────────────────────────────────────────

        const int MaxErrorsPerSession = 25;
        static readonly HashSet<string> seenErrors = new HashSet<string>();
        static int errorCount;
        static bool inErrorHandler;
        static readonly Regex FrameWithFile = new Regex(@"^(?<fn>.+?)\s*\(at (?<file>.+?):(?<line>\d+)\)\s*$", RegexOptions.Compiled);

        /// <summary>Error messages that are never sent: Unity engine noise that is not a bug in the game. Matched against the
        /// start of the message. "Touch was already deallocated" is logged by Unity's own iOS runtime when iOS ends a touch it
        /// has already let go of (fast multi-finger taps); play goes on normally.</summary>
        public static readonly List<string> IgnoredErrors = new List<string>
        {
            "Touch was already deallocated",
        };

        static bool IsIgnored(string message)
        {
            if (string.IsNullOrEmpty(message)) return false;
            foreach (var prefix in IgnoredErrors)
                if (!string.IsNullOrEmpty(prefix) && message.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Extra properties added to every error event (for example the game being played).</summary>
        public static Func<(string key, object value)[]> ErrorContext;

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (inErrorHandler || !IsConfigured) return;
            if (IsIgnored(condition)) return;

            // The same error repeating every frame must not flood the project: send each once, capped per session
            string fingerprint = (condition ?? "") + "|" + FirstLine(stackTrace);
            if (errorCount >= MaxErrorsPerSession || !seenErrors.Add(fingerprint)) return;
            errorCount++;

            inErrorHandler = true;
            try
            {
                string name = "LogError";
                string message = condition ?? "";
                if (type == LogType.Exception)
                {
                    // Unity formats exceptions as "TypeName: message"
                    int colon = message.IndexOf(':');
                    if (colon > 0 && colon < 80) { name = message.Substring(0, colon).Trim(); message = message.Substring(colon + 1).Trim(); }
                    else name = "Exception";
                }
                if (message.Length > 500) message = message.Substring(0, 500);

                var frames = new StringBuilder("[");
                bool first = true;
                foreach (var raw in (stackTrace ?? "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    var m = FrameWithFile.Match(line);
                    if (!first) frames.Append(',');
                    first = false;
                    frames.Append("{\"platform\":\"custom\",\"lang\":\"csharp\",\"resolved\":true,\"in_app\":")
                          .Append(line.StartsWith("UnityEngine.") || line.StartsWith("UnityEditor.") || line.StartsWith("System.") ? "false" : "true")
                          .Append(",\"function\":").Append(Quote(m.Success ? m.Groups["fn"].Value : line));
                    if (m.Success)
                        frames.Append(",\"filename\":").Append(Quote(m.Groups["file"].Value))
                              .Append(",\"lineno\":").Append(m.Groups["line"].Value);
                    frames.Append('}');
                }
                frames.Append(']');

                string list = "[{\"type\":" + Quote(name) + ",\"value\":" + Quote(message) +
                              ",\"mechanism\":{\"handled\":false,\"synthetic\":false}" +
                              // "raw": PostHog resolves the frames itself. "resolved" frames must carry PostHog's own
                              // internal ids (raw_id) and are rejected without them, so issues were never grouped.
                              ",\"stacktrace\":{\"type\":\"raw\",\"frames\":" + frames + "}}]";

                var extra = new List<(string, object)>
                {
                    ("$exception_list", new Raw(list)),
                    ("$exception_level", type == LogType.Exception ? "error" : "warning"),
                    ("scene", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name),
                };
                var context = ErrorContext?.Invoke();
                if (context != null) extra.AddRange(context);
                Track("$exception", extra.ToArray());
            }
            catch { /* error reporting must never throw */ }
            finally { inErrorHandler = false; }
        }

        static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf('\n');
            return i < 0 ? s : s.Substring(0, i);
        }

        /// <summary>Pre-serialised JSON, passed through untouched.</summary>
        sealed class Raw { public readonly string Json; public Raw(string json) { Json = json; } }

        // ── Events the games call ─────────────────────────────────────────────

        /// <summary>A mini game (round) began. <paramref name="game"/> is the stable id, e.g. the map node name.</summary>
        public static void GameStarted(string game, int round, string roundName = null)
            => Track("game_started", ("game", game), ("round", round), ("round_name", roundName), FreeFlag(game));

        /// <summary>A round was finished.</summary>
        public static void GameCompleted(string game, int round, float seconds, string roundName = null, bool? finalRound = null)
            => Track("game_completed", ("game", game), ("round", round), ("round_name", roundName),
                ("seconds", Mathf.Round(seconds)), ("final_round", finalRound), FreeFlag(game));

        /// <summary>The child restarted a round. <paramref name="midRound"/> is true when it was not yet won (a sign of being stuck).</summary>
        public static void GameRetried(string game, int round, float seconds, bool midRound, string roundName = null)
            => Track("game_retried", ("game", game), ("round", round), ("round_name", roundName), ("seconds", Mathf.Round(seconds)),
                ("mid_round", midRound), FreeFlag(game));

        /// <summary>The child left a round for the map before winning it (back button).</summary>
        public static void GameExited(string game, int round, float seconds, string roundName = null)
            => Track("game_exited", ("game", game), ("round", round), ("round_name", roundName), ("seconds", Mathf.Round(seconds)),
                ("mid_round", true), FreeFlag(game));

        /// <summary>The unlock screen was shown; <paramref name="sourceGame"/> is the game that led to it.</summary>
        public static void PaywallShown(string sourceGame)
            => Track("paywall_shown", ("source_game", sourceGame));

        /// <summary>The full game was bought; <paramref name="sourceGame"/> is the game that led to the paywall.</summary>
        public static void PurchaseCompleted(string sourceGame, string productId)
            => Track("purchase_completed", ("source_game", sourceGame), ("product_id", productId));

        /// <summary>Any other event. Property values may be string, bool or a number.</summary>
        public static void Track(string name, params (string key, object value)[] properties)
        {
            var cfg = MMKit.Config;
            if (cfg == null || !KitSettings.AnalyticsEnabled) return;

            var sb = new StringBuilder(256);
            sb.Append("{\"event\":").Append(Quote(name));
            sb.Append(",\"timestamp\":").Append(Quote(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)));
            sb.Append(",\"properties\":{");
            sb.Append("\"distinct_id\":").Append(Quote(DistinctId ?? "unknown"));
            sb.Append(",\"$session_id\":").Append(Quote(sessionId ?? "unknown"));
            sb.Append(",\"$process_person_profile\":false");
            if (!cfg.AnalyticsCountry) sb.Append(",\"$geoip_disable\":true");
            sb.Append(",\"app\":").Append(Quote(cfg.AppName));
            sb.Append(",\"app_version\":").Append(Quote(Application.version));
            sb.Append(",\"platform\":").Append(Quote(Application.platform.ToString()));
            sb.Append(",\"environment\":").Append(Quote(Environment));
            if (properties != null)
                foreach (var (key, value) in properties)
                    if (!string.IsNullOrEmpty(key) && value != null)
                        sb.Append(',').Append(Quote(key)).Append(':').Append(Value(value));
            sb.Append("}}");

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[MMKit Analytics] " + sb);
#endif
            if (!IsConfigured) return;

            queue.Add(sb.ToString());
            if (queue.Count > MaxQueued) queue.RemoveAt(0);
            if (queue.Count >= FlushAt && runner != null) runner.FlushNow();
        }

        static (string, object) FreeFlag(string game)
        {
            var isFree = MMKit.Config.IsGameFree;
            return isFree == null ? (null, null) : ("free", (object)isFree(game));
        }

        // ── Sending ───────────────────────────────────────────────────────────

        static IEnumerator Send()
        {
            if (queue.Count == 0 || !IsConfigured) yield break;

            int count = queue.Count;
            var cfg = MMKit.Config;
            var body = new StringBuilder();
            body.Append("{\"api_key\":").Append(Quote(cfg.AnalyticsKey)).Append(",\"batch\":[");
            for (int i = 0; i < count; i++)
            {
                if (i > 0) body.Append(',');
                body.Append(queue[i]);
            }
            body.Append("]}");

            string host = (cfg.AnalyticsHost ?? "https://eu.i.posthog.com").TrimEnd('/');
            using (var request = new UnityWebRequest(host + "/batch/", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString()));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 15;
                yield return request.SendWebRequest();

                // On success drop what was sent; on failure keep it for the next flush
                if (request.result == UnityWebRequest.Result.Success)
                    queue.RemoveRange(0, Mathf.Min(count, queue.Count));
            }
        }

        // ── JSON helpers ──────────────────────────────────────────────────────

        static string Value(object v)
        {
            switch (v)
            {
                case Raw raw: return raw.Json;
                case bool b: return b ? "true" : "false";
                case int i: return i.ToString(CultureInfo.InvariantCulture);
                case long l: return l.ToString(CultureInfo.InvariantCulture);
                case float f: return f.ToString("R", CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                default: return Quote(v.ToString());
            }
        }

        static string Quote(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2).Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"':  sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n");  break;
                    case '\r': sb.Append("\\r");  break;
                    case '\t': sb.Append("\\t");  break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // ── Flush timer ───────────────────────────────────────────────────────

        sealed class Runner : MonoBehaviour
        {
            bool sending;
            float timer;

            public void FlushNow()
            {
                if (!sending) StartCoroutine(Run());
            }

            void Update()
            {
                // Send whatever is waiting once it has been queued for a few seconds
                if (queue.Count == 0) { timer = 0f; return; }
                timer += Time.unscaledDeltaTime;
                if (timer >= FlushSeconds) { timer = 0f; FlushNow(); }
            }

            void OnApplicationQuit() => FlushNow();

            void OnApplicationPause(bool paused)
            {
                if (paused) FlushNow();
            }

            IEnumerator Run()
            {
                sending = true;
                yield return Send();
                sending = false;
            }
        }
    }
}
