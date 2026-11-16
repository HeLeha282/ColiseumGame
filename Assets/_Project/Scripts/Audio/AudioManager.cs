using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ColiseumGame
{
    /// <summary>
    /// Весь звук игры: эффекты (Sfx), музыка по фазам и актам, реплики с субтитрами.
    /// Создаётся сам при загрузке сцены (ничего ставить в сцену не нужно), клипы берёт из SoundLibrary по имени файла.
    /// Нет файла — звук просто молчит, а реплика показывается только субтитром.
    /// Варианты: sword_swing_01, sword_swing_02… — Play("sword_swing") берёт случайный.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public static float SfxVolume = 0.85f, MusicVolume = 0.45f, VoiceVolume = 1f;

        private const int PoolSize = 24;
        private static readonly Regex Variant = new Regex(@"^(.*)_\d\d$");

        private readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        private readonly Dictionary<AudioClip, float> silence = new Dictionary<AudioClip, float>();
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        private readonly Dictionary<string, (string who, string text)> lines = new Dictionary<string, (string, string)>();

        private AudioSource[] pool;
        private float[] stopAt;
        private int next;

        private AudioSource musicA, musicB;
        private string musicName;
        private float musicLevel, musicTarget;

        private AudioSource voice;
        private readonly Queue<string> voiceQueue = new Queue<string>();
        private float lineEnd;
        private bool speaking;
        private CanvasGroup subtitleGroup;
        private TextMeshProUGUI subtitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => Create();
            Create();
        }

        private static void Create()
        {
            if (Instance != null) return;
            var lib = Resources.Load<SoundLibrary>("Audio/SoundLibrary");
            var go = new GameObject("AudioManager");
            go.AddComponent<AudioManager>().Init(lib);
            go.AddComponent<Narrator>();
        }

        private void Init(SoundLibrary lib)
        {
            Instance = this;
            if (lib != null)
                foreach (var e in lib.entries)
                {
                    if (e.clip == null) continue;
                    Add(e.name, e.clip);
                    var m = Variant.Match(e.name);
                    if (m.Success) Add(m.Groups[1].Value, e.clip);
                }
            var txt = Resources.Load<TextAsset>("Audio/VoiceLines");
            if (txt != null)
                foreach (var raw in txt.text.Split('\n'))
                {
                    if (raw.StartsWith("#")) continue;
                    var c = raw.TrimEnd('\r').Split('\t');
                    if (c.Length >= 3) lines[c[0]] = (c[1], c[2]);
                }

            pool = new AudioSource[PoolSize];
            stopAt = new float[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("Sfx" + i);
                child.transform.SetParent(transform, false);
                var s = pool[i] = child.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 4f;
                s.maxDistance = 70f;
                s.dopplerLevel = 0f;
            }
            musicA = NewSource("MusicA", true);
            musicB = NewSource("MusicB", true);
            voice = NewSource("Voice", false);
            BuildSubtitles();
        }

        private void Add(string key, AudioClip clip)
        {
            if (!clips.TryGetValue(key, out var list)) clips[key] = list = new List<AudioClip>();
            if (!list.Contains(clip)) list.Add(clip);
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        public bool Has(string name) => clips.ContainsKey(name);

        public AudioClip Get(string name) =>
            name != null && clips.TryGetValue(name, out var list) && list.Count > 0 ? list[Random.Range(0, list.Count)] : null;

        // ================================================================ эффекты

        /// <summary>Звук героя/интерфейса (без позиции) или 3D-звук в точке.</summary>
        public static void Sfx(string name, float volume = 1f, float pitchJitter = 0.06f, float maxLength = 0f) =>
            Instance?.PlayAt(name, null, volume, pitchJitter, maxLength);

        public static void Sfx(string name, Vector3 position, float volume = 1f, float pitchJitter = 0.06f, float maxLength = 0f) =>
            Instance?.PlayAt(name, position, volume, pitchJitter, maxLength);

        private void PlayAt(string name, Vector3? position, float volume, float pitchJitter, float maxLength)
        {
            var clip = Get(name);
            if (clip == null) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(name, out float t) && now - t < 0.04f) return;   // не складывать одинаковые в один кадр
            lastPlayed[name] = now;

            int i = next;
            next = (next + 1) % PoolSize;
            var s = pool[i];
            s.Stop();
            s.clip = clip;
            s.volume = volume * SfxVolume;
            s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            s.spatialBlend = position.HasValue ? 1f : 0f;
            if (position.HasValue) s.transform.position = position.Value;
            s.time = Mathf.Min(LeadingSilence(clip), clip.length - 0.05f);
            stopAt[i] = maxLength > 0f ? now + maxLength : 0f;
            s.Play();
        }

        /// <summary>Тишина в начале клипа (ElevenLabs часто её оставляет) — срезаем, чтобы звук совпадал с действием.</summary>
        private float LeadingSilence(AudioClip clip)
        {
            if (silence.TryGetValue(clip, out float t)) return t;
            t = 0f;
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.channels > 0)
            {
                int frames = Mathf.Min(clip.samples, clip.frequency);   // смотрим первую секунду
                var data = new float[frames * clip.channels];
                if (clip.GetData(data, 0))
                    for (int k = 0; k < data.Length; k++)
                        if (Mathf.Abs(data[k]) > 0.02f)
                        {
                            t = Mathf.Max(0f, (float)(k / clip.channels) / clip.frequency - 0.01f);
                            break;
                        }
            }
            silence[clip] = t;
            return t;
        }

        // ================================================================ музыка

        /// <summary>Сменить трек (плавно). level — громкость 0..1 относительно MusicVolume. null — тишина.</summary>
        public void SetMusic(string name, float level = 1f)
        {
            musicTarget = level;
            if (name == musicName) return;
            musicName = name;
            var clip = Get(name);
            (musicA, musicB) = (musicB, musicA);   // старый трек гаснет в musicB, новый — в musicA
            musicA.Stop();
            musicA.volume = 0f;
            musicLevel = 0f;
            if (clip == null) return;
            musicA.clip = clip;
            musicA.Play();
        }

        public string FirstExisting(params string[] names)
        {
            foreach (var n in names)
                if (Has(n)) return n;
            return null;
        }

        // ================================================================ реплики

        public bool Speaking => speaking || voiceQueue.Count > 0;
        public int Queued => voiceQueue.Count + (speaking ? 1 : 0);
        public bool HasLine(string name) => Has(name) || lines.ContainsKey(name);

        /// <summary>Поставить реплики в очередь. Без файла — только субтитр.</summary>
        public void Say(params string[] names)
        {
            foreach (var n in names)
                if (HasLine(n)) voiceQueue.Enqueue(n);
        }

        public void ClearVoice()
        {
            voiceQueue.Clear();
            voice.Stop();
            speaking = false;
        }

        private void StartLine(string name)
        {
            var clip = Get(name);
            lines.TryGetValue(name, out var line);
            float length;
            if (clip != null)
            {
                voice.clip = clip;
                voice.volume = VoiceVolume;
                voice.pitch = 1f;
                voice.Play();
                length = clip.length;
            }
            else length = Mathf.Clamp(1.2f + (line.text?.Length ?? 0) * 0.055f, 2.2f, 9f);
            lineEnd = Time.unscaledTime + length + 0.3f;
            speaking = true;
            if (!string.IsNullOrEmpty(line.text))
            {
                subtitle.text = $"<color=#{WhoColor(line.who)}><b>{WhoName(line.who)}:</b></color> {line.text}";
                subtitleGroup.alpha = 1f;
            }
            else subtitleGroup.alpha = 0f;
        }

        private static string WhoName(string who) => who switch
        {
            "Hero" => "Рэн", "Janus" => "Янус", "Announcer" => "Глашатай", "Minotaur" => "Минотавр",
            "Cerberus" => "Цербер", "Hydra" => "Гидра", "Medusa" => "Медуза", "HarpyQueen" => "Королева гарпий",
            "Titan" => "Титан", _ => who
        };

        private static string WhoColor(string who) => who switch
        {
            "Hero" => "8FD3FF", "Janus" => "FFD27A", "Announcer" => "FF9C6B", _ => "FF6B6B"
        };

        private void BuildSubtitles()
        {
            var canvasGo = new GameObject("Subtitles", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = UIFactory.Panel("Panel", canvasGo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 150f), new Vector2(1100f, 96f), new Color(0f, 0f, 0f, 0.55f));
            subtitleGroup = panel.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            subtitleGroup.blocksRaycasts = false;
            subtitle = UIFactory.Text("Text", panel.transform, "", 26f, TextAlignmentOptions.Center, Color.white);
            subtitle.margin = new Vector4(24f, 8f, 24f, 8f);
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 16f;
            subtitle.fontSizeMax = 26f;
            var hint = UIFactory.Text("Hint", panel.transform, "Enter — пропустить", 14f, TextAlignmentOptions.BottomRight, new Color(1f, 1f, 1f, 0.45f));
            hint.margin = new Vector4(0f, 0f, 10f, 4f);
        }

        // ================================================================ кадр

        private void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            // обрезка длинных звуков (шаги) с коротким затуханием
            for (int i = 0; i < PoolSize; i++)
                if (stopAt[i] > 0f && pool[i].isPlaying)
                {
                    float left = stopAt[i] - now;
                    if (left <= 0f) { pool[i].Stop(); stopAt[i] = 0f; }
                    else if (left < 0.06f) pool[i].volume *= 0.7f;
                }

            // реплики; Enter — пропустить текущую (InputReader не трогаем: пропуск работает и в меню)
            if (speaking && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame) lineEnd = 0f;
            if (speaking && now >= lineEnd)
            {
                voice.Stop();
                speaking = false;
                subtitleGroup.alpha = 0f;
            }
            if (!speaking && voiceQueue.Count > 0) StartLine(voiceQueue.Dequeue());

            // музыка: плавная смена, приглушаем под реплики
            float duck = voice.isPlaying ? 0.55f : 1f;
            musicLevel = Mathf.MoveTowards(musicLevel, musicTarget, dt * 0.5f);
            musicA.volume = musicLevel * duck * MusicVolume;
            musicB.volume = Mathf.MoveTowards(musicB.volume, 0f, dt * 0.5f);
            if (musicB.isPlaying && musicB.volume <= 0f) musicB.Stop();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
