using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ColiseumGame.EditorTools
{
    /// <summary>
    /// Следит за папкой Assets/_Project/Audio: настраивает импорт звуков и пересобирает SoundLibrary
    /// (Resources/Audio/SoundLibrary.asset), как только там что-то добавили/удалили. Руками: ColiseumGame → Rebuild Sound Library.
    /// </summary>
    public class SoundLibraryBuilder : AssetPostprocessor
    {
        private const string AudioDir = "Assets/_Project/Audio";
        private const string LibraryPath = "Assets/_Project/Resources/Audio/SoundLibrary.asset";

        // Звуки — распаковать сразу (короткие, нужен доступ к сэмплам для обрезки тишины), реплики — сжатыми в памяти,
        // музыка — потоком с диска.
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioDir + "/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            bool music = assetPath.StartsWith(AudioDir + "/Music/");
            bool voice = assetPath.StartsWith(AudioDir + "/Voice/");
            s.loadType = music ? AudioClipLoadType.Streaming : voice ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.6f : 0.75f;
            s.preloadAudioData = !music;
            importer.defaultSampleSettings = s;
            importer.forceToMono = !music;
            importer.loadInBackground = music;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Touches(imported) || Touches(deleted) || Touches(moved) || Touches(movedFrom))
                EditorApplication.delayCall += Rebuild;
        }

        private static bool Touches(string[] paths)
        {
            foreach (var p in paths)
                if (p.StartsWith(AudioDir + "/")) return true;
            return false;
        }

        [MenuItem("ColiseumGame/Rebuild Sound Library")]
        public static void Rebuild()
        {
            var entries = new List<SoundLibrary.Entry>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                string folder = Path.GetDirectoryName(path).Replace('\\', '/').Substring(AudioDir.Length).TrimStart('/');
                entries.Add(new SoundLibrary.Entry { name = Path.GetFileNameWithoutExtension(path), folder = folder, clip = clip });
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
                lib = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            if (Same(lib.entries, entries)) return;
            lib.entries = entries.ToArray();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"SoundLibrary: {entries.Count} звуков");
        }

        private static bool Same(SoundLibrary.Entry[] a, List<SoundLibrary.Entry> b)
        {
            if (a == null || a.Length != b.Count) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i].name != b[i].name || a[i].folder != b[i].folder || a[i].clip != b[i].clip) return false;
            return true;
        }
    }
}
