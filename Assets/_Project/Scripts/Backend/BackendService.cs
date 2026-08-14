using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

#if BACKEND_FIREBASE
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using Firebase.Analytics;
using Firebase.Functions;
#endif

namespace RacingProject.Backend
{
    /// <summary>
    /// Single cloud gateway — Auth + Firestore ghost storage + Analytics + Callable Functions.
    /// Compile guard: add BACKEND_FIREBASE to Project Settings → Player → Scripting Define Symbols
    /// AFTER importing the Firebase Unity SDK (.unitypackage files).
    /// Without the define the class compiles as a no-op so the build never breaks.
    /// </summary>
    public static class BackendService
    {
        public static bool IsReady   { get; private set; }
        public static string PlayerUID { get; private set; } = "local";

        /// <summary>Opponent ghost fetched at race-start; read by RaceAnalytics at race-end.</summary>
        public static GhostRecord? CurrentOpponent { get; private set; }

        public struct GhostRecord
        {
            public string PlayerUID;
            public int    Elo;
            public float  LapTime;
            public string TrackName;
            public byte[] ReplayBytes;
        }

#if BACKEND_FIREBASE
        static FirebaseAuth      _auth;
        static FirebaseFirestore _db;
        static FirebaseFunctions _fn;
#endif

        // ── Boot ────────────────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInit() => _ = InitAndSignInAsync();

        static async Task InitAndSignInAsync()
        {
            await InitializeAsync();
            await SignInAsync();
        }

        public static async Task InitializeAsync()
        {
#if BACKEND_FIREBASE
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available)
                {
                    Debug.LogError($"[BACKEND] Firebase unavailable: {status}");
                    return;
                }
                _auth = FirebaseAuth.DefaultInstance;
                _db   = FirebaseFirestore.DefaultInstance;
                _fn   = FirebaseFunctions.DefaultInstance;
                IsReady = true;
                Debug.Log("[BACKEND] Firebase ready.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[BACKEND] Init error: {e.Message}");
            }
#else
            await Task.CompletedTask;
            Debug.Log("[BACKEND] Stub mode — define BACKEND_FIREBASE after SDK import.");
#endif
        }

        // ── Auth ─────────────────────────────────────────────────────────────

        public static async Task SignInAsync()
        {
#if BACKEND_FIREBASE
            if (!IsReady) return;
            try
            {
                if (_auth.CurrentUser != null)
                {
                    PlayerUID = _auth.CurrentUser.UserId;
                    Debug.Log($"[BACKEND] Session resumed: {PlayerUID}");
                    await TouchPlayerDocAsync();
                    return;
                }
                var result = await _auth.SignInAnonymouslyAsync();
                PlayerUID = result.User.UserId;
                await EnsurePlayerDocAsync();
                Debug.Log($"[BACKEND] New anonymous account: {PlayerUID}");
                LogEvent("install_source", ("method", "anonymous"));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] SignIn failed: {e.Message}");
            }
#else
            await Task.CompletedTask;
#endif
        }

        // ── Ghost storage ────────────────────────────────────────────────────

        /// <summary>Upload a new personal-best ghost to Firestore.</summary>
        public static async Task UploadGhostAsync(string trackName, float lapTime, byte[] replayBytes)
        {
#if BACKEND_FIREBASE
            if (!IsReady || PlayerUID == "local") return;
            try
            {
                int elo = GameFlow.FtueDirector.GetElo();
                var doc = _db.Collection("ghosts").Document(trackName)
                             .Collection("records").Document(PlayerUID);
                await doc.SetAsync(new Dictionary<string, object>
                {
                    ["uid"]        = PlayerUID,
                    ["elo"]        = elo,
                    ["lapTime"]    = (double)lapTime,
                    ["trackName"]  = trackName,
                    ["replayB64"]  = Convert.ToBase64String(replayBytes),
                    ["uploadedAt"] = FieldValue.ServerTimestamp
                });
                Debug.Log($"[BACKEND] Ghost uploaded: {trackName} {lapTime:F2}s Elo{elo}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] UploadGhost failed: {e.Message}");
            }
#else
            await Task.CompletedTask;
#endif
        }

        /// <summary>
        /// Pull an opponent ghost from Firestore — player within ±150 Elo on this track.
        /// Stores the result in CurrentOpponent for RaceAnalytics to read at race-end.
        /// Returns null if no opponent found (first users, offline).
        /// </summary>
        public static async Task<GhostRecord?> FetchOpponentGhostAsync(string trackName)
        {
            CurrentOpponent = null;
#if BACKEND_FIREBASE
            if (!IsReady || PlayerUID == "local") return null;
            try
            {
                int myElo = GameFlow.FtueDirector.GetElo();
                var snap = await _db.Collection("ghosts").Document(trackName)
                                    .Collection("records")
                                    .WhereGreaterThanOrEqualTo("elo", myElo - 150)
                                    .WhereLessThanOrEqualTo("elo", myElo + 150)
                                    .Limit(20)
                                    .GetSnapshotAsync();

                // Pick the fastest ghost that isn't the local player
                DocumentSnapshot best = null;
                double bestTime = double.MaxValue;
                foreach (var doc in snap.Documents)
                {
                    if (doc.GetValue<string>("uid") == PlayerUID) continue;
                    double t = doc.GetValue<double>("lapTime");
                    if (t < bestTime) { bestTime = t; best = doc; }
                }

                if (best == null) return null;

                var record = new GhostRecord
                {
                    PlayerUID   = best.GetValue<string>("uid"),
                    Elo         = (int)best.GetValue<long>("elo"),
                    LapTime     = (float)best.GetValue<double>("lapTime"),
                    TrackName   = trackName,
                    ReplayBytes = Convert.FromBase64String(best.GetValue<string>("replayB64"))
                };
                CurrentOpponent = record;
                Debug.Log($"[BACKEND] Opponent ghost fetched: Elo{record.Elo} {record.LapTime:F2}s");
                return record;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] FetchOpponentGhost failed: {e.Message}");
                return null;
            }
#else
            await Task.CompletedTask;
            return null;
#endif
        }

        // ── Race result + Elo ────────────────────────────────────────────────

        /// <summary>
        /// Send race result to the Cloud Function which validates, updates Elo, and
        /// updates the leaderboard server-side. Writes new Elo back to PlayerPrefs on success.
        /// </summary>
        public static async Task SubmitRaceResultAsync(
            string trackName, float lapTime, int opponentElo, bool playerWon)
        {
#if BACKEND_FIREBASE
            if (!IsReady || PlayerUID == "local") return;
            try
            {
                var payload = new Dictionary<string, object>
                {
                    ["uid"]         = PlayerUID,
                    ["trackName"]   = trackName,
                    ["lapTime"]     = (double)lapTime,
                    ["opponentElo"] = opponentElo,
                    ["playerWon"]   = playerWon,
                    ["kRaces"]      = GameFlow.FtueDirector.GetKRaces()
                };
                var result = await _fn.GetHttpsCallable("onRaceResult").CallAsync(payload);
                if (result.Data is Dictionary<string, object> data &&
                    data.TryGetValue("newElo", out var raw))
                {
                    int newElo = Convert.ToInt32(raw);
                    PlayerPrefs.SetInt("rq_elo", newElo);
                    PlayerPrefs.SetInt("rq_elo_races",
                        GameFlow.FtueDirector.GetKRaces() + 1);
                    PlayerPrefs.Save();
                    Debug.Log($"[BACKEND] Elo → {newElo} (was {opponentElo})");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] SubmitRaceResult failed: {e.Message}");
            }
#else
            await Task.CompletedTask;
#endif
        }

        // ── Analytics ────────────────────────────────────────────────────────

        /// <summary>Fire a Firebase Analytics event. Safe to call before IsReady.</summary>
        public static void LogEvent(string eventName,
            params (string key, object value)[] parameters)
        {
#if BACKEND_FIREBASE
            try
            {
                if (parameters == null || parameters.Length == 0)
                {
                    FirebaseAnalytics.LogEvent(eventName);
                    return;
                }
                var fbParams = new Firebase.Analytics.Parameter[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    var (key, val) = parameters[i];
                    fbParams[i] = val switch
                    {
                        string s  => new Firebase.Analytics.Parameter(key, s),
                        int    n  => new Firebase.Analytics.Parameter(key, (long)n),
                        long   l  => new Firebase.Analytics.Parameter(key, l),
                        float  f  => new Firebase.Analytics.Parameter(key, (double)f),
                        double d  => new Firebase.Analytics.Parameter(key, d),
                        bool   b  => new Firebase.Analytics.Parameter(key, b ? 1L : 0L),
                        _         => new Firebase.Analytics.Parameter(key, val.ToString())
                    };
                }
                FirebaseAnalytics.LogEvent(eventName, fbParams);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] LogEvent '{eventName}' failed: {e.Message}");
            }
#endif
        }

        // ── Firestore player-doc helpers ─────────────────────────────────────

#if BACKEND_FIREBASE
        static async Task EnsurePlayerDocAsync()
        {
            try
            {
                var docRef = _db.Collection("players").Document(PlayerUID);
                var snap   = await docRef.GetSnapshotAsync();
                if (!snap.Exists)
                {
                    await docRef.SetAsync(new Dictionary<string, object>
                    {
                        ["elo"]        = 1200,
                        ["races"]      = 0,
                        ["createdAt"]  = FieldValue.ServerTimestamp,
                        ["lastActive"] = FieldValue.ServerTimestamp
                    });
                }
                else
                {
                    await docRef.UpdateAsync("lastActive", FieldValue.ServerTimestamp);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BACKEND] EnsurePlayerDoc failed: {e.Message}");
            }
        }

        static async Task TouchPlayerDocAsync()
        {
            try
            {
                await _db.Collection("players").Document(PlayerUID)
                          .UpdateAsync("lastActive", FieldValue.ServerTimestamp);
            }
            catch { /* offline — safe to swallow */ }
        }
#endif
    }
}
