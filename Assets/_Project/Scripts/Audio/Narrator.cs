using System.Collections.Generic;
using UnityEngine;

namespace ColiseumGame
{
    /// <summary>
    /// Кто и когда говорит (ArtSource/Audio/AUDIO_PROMPTS.md, часть 2) и какая музыка играет.
    /// Вступление и обучение звучат один раз за запуск игры (после «Заново» не повторяются).
    /// Сюжетные реплики без файла показываются субтитром; случайные реплики без файла — пропускаются.
    /// </summary>
    public class Narrator : MonoBehaviour
    {
        private static readonly HashSet<string> Played = new HashSet<string>();
        private static AudioManager A => AudioManager.Instance;

        private GameManager gm;
        private PlayerProgression progression;
        private PlayerController player;
        private Portal portal;
        private float portalHp, bossCheck;
        private bool playerWasAlive = true, portalLowSaid, bossAlive, titanAlive;

        // ---------------------------------------------------------------- вызовы из игры

        /// <summary>Реплики key звучат один раз за запуск.</summary>
        public static void Once(string key, params string[] names)
        {
            if (A == null || !Played.Add(key)) return;
            A.Say(names);
        }

        /// <summary>Случайная реплика из группы (group_01, group_02… или group), только если есть файл и никто не говорит.</summary>
        public static void Chatter(string group, int maxQueued = 1)
        {
            if (A == null || A.Queued >= maxQueued) return;
            var options = new List<string>();
            if (A.Has(group) && !A.Has(group + "_01")) options.Add(group);
            for (int i = 1; i <= 9; i++)
                if (A.Has($"{group}_{i:00}")) options.Add($"{group}_{i:00}");
            if (options.Count > 0) A.Say(options[Random.Range(0, options.Count)]);
        }

        public static void TowerBuilt()
        {
            if (Played.Contains("tut_build")) Chatter("hero_build", 0);
            Once("tut_build", "tut_build_janus", "tut_build_hero");
        }

        public static void HeroHit() => Once("tut_mark", "tut_mark_janus");
        public static void ReactionHappened() => Once("tut_elements", "tut_elements_hero");

        // ---------------------------------------------------------------- подписки

        private void OnEnable()
        {
            Enemy.FirstSeen += OnFirstSeen;
            Enemy.Killed += OnKilled;
        }

        private void OnDisable()
        {
            Enemy.FirstSeen -= OnFirstSeen;
            Enemy.Killed -= OnKilled;
            if (gm != null)
            {
                gm.PhaseChanged -= OnPhase;
                gm.WaveStarted -= OnWaveStarted;
                gm.WaveCleared -= OnWaveCleared;
            }
            if (progression != null) progression.LeveledUp -= OnLevelUp;
        }

        private void Bind()
        {
            if (gm == null && GameManager.Instance != null)
            {
                gm = GameManager.Instance;
                gm.PhaseChanged += OnPhase;
                gm.WaveStarted += OnWaveStarted;
                gm.WaveCleared += OnWaveCleared;
                OnPhase();
            }
            if (progression == null && PlayerProgression.Instance != null)
            {
                progression = PlayerProgression.Instance;
                progression.LeveledUp += OnLevelUp;
            }
            if (player == null) player = PlayerController.Instance;
            if (portal == null && Portal.Instance != null)
            {
                portal = Portal.Instance;
                portalHp = portal.Health.Current;
            }
        }

        private void Update()
        {
            if (A == null) return;
            Bind();
            if (gm == null) return;

            if (player != null)
            {
                bool alive = player.IsAlive;
                if (playerWasAlive && !alive) Once("tut_death", "tut_death_janus");
                if (!playerWasAlive && alive) Once("tut_respawn", "tut_death_hero");
                if (alive && player.Health.Fraction < 0.25f) OncePerWave("low_hp", "hero_low_hp");
                playerWasAlive = alive;
            }

            if (portal != null)
            {
                float hp = portal.Health.Current;
                if (hp < portalHp - 0.01f && gm.Phase == GamePhase.Wave)
                {
                    Once("tut_portal_hit", "tut_portal_hit_janus");
                    if (!portalLowSaid && portal.Health.Fraction < 0.3f)
                    {
                        portalLowSaid = true;
                        Chatter(Random.value < 0.5f ? "hero_portal_low" : "janus_portal_low", 2);
                    }
                }
                portalHp = hp;
            }

            if (gm.CanCallEarly) Once("tut_early", "tut_early_janus");

            bossCheck -= Time.unscaledDeltaTime;
            if (bossCheck <= 0f)
            {
                bossCheck = 0.5f;
                bossAlive = titanAlive = false;
                foreach (var e in Enemy.All)
                    if (e != null && e.IsAlive && e.IsBoss)
                    {
                        bossAlive = true;
                        if (e.Config.name.Contains("Titan")) titanAlive = true;
                    }
                UpdateMusic();
            }
        }

        private readonly HashSet<string> waveOnce = new HashSet<string>();

        private void OncePerWave(string key, string group)
        {
            if (waveOnce.Add(key)) Chatter(group, 1);
        }

        // ---------------------------------------------------------------- музыка

        private void UpdateMusic()
        {
            int wave = gm.DisplayWave;
            int act = wave <= 10 ? 1 : wave <= 20 ? 2 : 3;
            string battle = gm.Endless && wave > gm.WaveCount
                ? A.FirstExisting("music_endless", "music_battle_3", "music_battle_2", "music_battle_1")
                : A.FirstExisting($"music_battle_{act}", "music_battle_2", "music_battle_1");
            switch (gm.Phase)
            {
                case GamePhase.Setup:
                    A.SetMusic(A.FirstExisting("music_menu"));
                    break;
                case GamePhase.Preparation:
                    string prep = A.FirstExisting("music_prepare");
                    if (prep != null) A.SetMusic(prep);
                    else A.SetMusic(battle, 0.5f);   // пока нет своей музыки подготовки — тише боевая
                    break;
                case GamePhase.Wave:
                    string boss = titanAlive ? A.FirstExisting("music_titan", "music_boss") : bossAlive ? A.FirstExisting("music_boss") : null;
                    A.SetMusic(boss ?? battle);
                    break;
                case GamePhase.Victory:
                    A.SetMusic(A.FirstExisting("music_victory"));
                    break;
                case GamePhase.Defeat:
                    A.SetMusic(A.FirstExisting("music_defeat"));
                    break;
            }
        }

        // ---------------------------------------------------------------- события

        private void OnPhase()
        {
            bossCheck = 0f;
            switch (gm.Phase)
            {
                case GamePhase.Preparation:
                    if (gm.WaveIndex == 0)
                    {
                        Once("intro", "intro_01", "intro_02", "intro_03", "intro_04", "intro_05", "intro_06",
                            "intro_07", "intro_08", "intro_09", "intro_10", "intro_11");
                        Once("tut_prepare", "tut_prepare_janus", "tut_prepare_hero");
                    }
                    else if (gm.WaveIndex == 10) Once("act2", "act2_janus", "act2_hero");
                    else if (gm.WaveIndex == 20) Once("act3", "act3_janus", "act3_hero");
                    if (gm.Endless && !Played.Contains("endless")) Once("endless", "janus_offer_endless", "hero_endless", "ann_endless");
                    break;
                case GamePhase.Victory:
                    A.ClearVoice();
                    A.Say("ann_victory", "janus_victory", "hero_victory");
                    break;
                case GamePhase.Defeat:
                    A.ClearVoice();
                    A.Say("ann_defeat", "janus_defeat", "hero_defeat");
                    break;
            }
        }

        private void OnWaveStarted(int number, WaveConfig wave)
        {
            waveOnce.Clear();
            portalLowSaid = false;
            AudioManager.Sfx("wave_start", 0.8f, 0f);
            bool boss = false;
            if (wave != null && wave.groups != null)
                foreach (var g in wave.groups)
                    if (g.enemy != null && g.enemy.IsBoss) boss = true;
            if (boss) AudioManager.Sfx("boss_warning", 0.8f, 0f);
            Chatter(boss ? "ann_boss" : "ann_wave", 3);
            if (number == 1) Once("tut_wave1", "tut_wave1_janus", "tut_wave1_hero");
            else if (!boss) Chatter("hero_wave_start", 1);
        }

        private void OnWaveCleared(bool clean)
        {
            AudioManager.Sfx("wave_clear", 0.8f, 0f);
            if (gm.WaveIndex == 1) Once("tut_wave1_clear", "tut_wave1_clear_hero", "tut_wave1_clear_janus");
            Chatter(clean && A.Has("ann_clean_wave") ? "ann_clean_wave" : "ann_wave_clear", 3);
            if (gm.WaveIndex > 1) Chatter(Random.value < 0.6f ? "hero_wave_clear" : "janus_wave_clear", 1);
        }

        private void OnLevelUp()
        {
            AudioManager.Sfx("level_up", 0.8f, 0f);
            if (Played.Contains("tut_levelup")) Chatter("hero_levelup", 0);
            Once("tut_levelup", "tut_levelup_janus", "tut_levelup_hero");
        }

        private void OnFirstSeen(EnemyConfig cfg)
        {
            if (cfg == null || A == null) return;
            string n = cfg.name;
            if (cfg.IsBoss)
            {
                string b = BossKey(n);
                if (b == null) return;
                if (b == "titan") Once("boss_titan", "ann_titan", "titan_intro", "hero_vs_titan", "titan_reply");
                else Once("boss_" + b, "ann_" + b, b + "_intro", "hero_vs_" + b);
                return;
            }
            if (n.Contains("ShieldBearer")) Once("tut_shield", "tut_shield_janus");
            else if (n.Contains("Harpy")) Once("tut_flyer", "tut_flyer_janus", "tut_flyer_hero");
            else if (n.Contains("Satyr")) Once("tut_satyr", "tut_satyr_janus");
            else if (n.Contains("Pyromancer") || n.Contains("Cryomancer")) Once("tut_mage", "tut_mage_janus");
            else if (!n.Contains("Walker")) Chatter("ann_new_enemy", 2);
        }

        private void OnKilled(Enemy e)
        {
            if (e == null || !e.IsBoss) return;
            switch (BossKey(e.Config.name))
            {
                case "minotaur": Once("boss_minotaur_death", "minotaur_death", "janus_after_minotaur"); break;
                case "cerberus": Once("boss_cerberus_death", "cerberus_death", "janus_after_cerberus", "hero_ask_janus_1", "janus_avoid_1"); break;
                case "hydra": Once("boss_hydra_death", "hydra_death", "janus_after_hydra", "hero_halfway"); break;
                case "medusa": Once("boss_medusa_death", "medusa_death", "hero_ask_janus_2", "janus_avoid_2"); break;
                case "harpy_queen": Once("boss_harpy_death", "harpy_queen_death", "janus_after_harpy", "hero_realize", "janus_answer"); break;
                case "titan": Once("boss_titan_death", "titan_death"); break;
            }
        }

        private static string BossKey(string assetName)
        {
            if (assetName.Contains("Minotaur")) return "minotaur";
            if (assetName.Contains("Cerberus")) return "cerberus";
            if (assetName.Contains("HarpyQueen")) return "harpy_queen";
            if (assetName.Contains("Hydra") && !assetName.Contains("Hydraling")) return "hydra";
            if (assetName.Contains("Medusa")) return "medusa";
            if (assetName.Contains("Titan")) return "titan";
            return null;
        }
    }
}
