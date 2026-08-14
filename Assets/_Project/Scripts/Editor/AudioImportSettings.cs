using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Applies sane import settings to every clip under Resources/Audio.
    ///
    /// WHY: the recorded library arrived as uncompressed WAV — `Menu_Theme_Neon_Arcade`
    /// and `Race_Track_Intensity` are 10.5 MB EACH. Everything under a `Resources/` folder
    /// is force-included in the build, so left alone this adds ~40 MB to an APK that is
    /// already 143 MB. Vorbis at the right quality gets that back with no audible loss on
    /// a phone speaker.
    ///
    /// The three tiers match how the clips are used:
    ///   • MUSIC (long, looping)      → Streaming, Vorbis q0.55 — never fully in RAM
    ///   • ENGINE (looping, gapless)  → CompressedInMemory, Vorbis q0.7 — loops need to be
    ///                                  resident, but not decompressed
    ///   • SFX / VOICE (short, snappy)→ DecompressOnLoad — zero latency when fired
    ///
    /// Run: Tools → Racing Project → 61 · Fix Audio Import Settings
    /// </summary>
    public static class AudioImportSettings
    {
        private const string Root = "Assets/_Project/Resources/Audio";

        [MenuItem(RacingProjectMenuOrder.Root + "61 · Fix Audio Import Settings", priority = 610)]
        public static void Apply()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { Root });
            int changed = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                bool isMusic  = path.Contains("/Music/");
                bool isEngine = path.Contains("/Engine/");

                var s = importer.defaultSampleSettings;
                s.compressionFormat = AudioCompressionFormat.Vorbis;

                if (isMusic)
                {
                    // NOT Streaming (Boaz 2026-08-05: "the race music must never have a gap").
                    // A streamed clip re-buffers at the loop point, so `loop = true` on a
                    // 2-minute streamed track ticks audibly every time it wraps — which on a
                    // 3-lap race happens mid-race. CompressedInMemory decodes from RAM and
                    // loops sample-accurately. Cost: music_race.wav is 7.7 MB on disk, well
                    // under 2 MB in memory at Vorbis q0.55 — cheap against the 1 GB budget
                    // in TEST_LAB §6.
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.quality = 0.55f;
                }
                else if (isEngine)
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.quality = 0.7f;
                }
                else // SFX, Voice, UI — short and must fire instantly
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.quality = 0.7f;
                }

                importer.defaultSampleSettings = s;
                importer.forceToMono = !isMusic; // mono for everything but the music beds
                importer.loadInBackground = isMusic;

                importer.SaveAndReimport();
                changed++;
                Debug.Log($"[AUDIO-IMPORT] {path} → {s.loadType}, Vorbis q{s.quality:F2}" +
                          $"{(importer.forceToMono ? ", mono" : "")}");
            }

            AssetDatabase.Refresh();
            Debug.Log($"[AUDIO-IMPORT] Done — {changed} clip(s) reimported.");
        }
    }
}
