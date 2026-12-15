using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ColiseumGame.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string SmokeKey = "Coliseum.ValidateArena";
        static double deadline;
        static int step;
        static float nextStep;
        static bool failed;

        public static void CheckArena()
        {
            ValidatePaths();
            SessionState.SetBool(SmokeKey, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void OnReload()
        {
            if (!SessionState.GetBool(SmokeKey, false)) return;
            SessionState.SetBool(SmokeKey, false);
            deadline = EditorApplication.timeSinceStartup + 180;
            Application.logMessageReceived += (msg, trace, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) failed = true;
            };
            EditorApplication.update += CheckGame;
        }

        // Снимки для проверки в пакетном режиме с графическим устройством.
        static void CaptureHud(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var cam = Camera.main;
            var canvas = Object.FindObjectOfType<HUD>().GetComponent<Canvas>();
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var active = RenderTexture.active;
            var original = cam.targetTexture;
            var mode = canvas.renderMode;
            var previous = canvas.worldCamera;
            float distance = canvas.planeDistance;
            try
            {
                cam.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = cam.nearClipPlane + .1f;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                System.IO.File.WriteAllBytes("Logs/" + name + ".png", texture.EncodeToPNG());
                Object.Destroy(texture);
            }
            finally
            {
                cam.targetTexture = original;
                canvas.renderMode = mode;
                canvas.worldCamera = previous;
                canvas.planeDistance = distance;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static void CheckGame()
        {
            if (failed || EditorApplication.timeSinceStartup > deadline)
            {
                Debug.LogError($"ARENA_FAIL step {step}");
                EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || !GameManager.Instance || Time.time < nextStep) return;
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            if (!player || !TowerPlacer.Instance || TowerPlacer.Instance.Sites == null) return;
            nextStep = Time.time + .2f;
            if (step == 0)
            {
                gm.SelectDifficulty(1);
                step++;
            }
            else if (step == 1)
            {
                var sites = TowerPlacer.Instance.Sites;
                foreach (float y in new float[] {0,3,6})
                    Debug.Log($"ARENA_SITES y={y}: {System.Array.FindAll(sites, p => p.y == y).Length}");
                if (!GameObject.Find("Guide") || !Object.FindObjectOfType<ArenaRadar>() ||
                    !Object.FindObjectOfType<HitVignette>() || sites.Length == 0 || gm.Balance.UpgradePrice(100) != 125)
                    throw new System.Exception("Missing HUD, sites or balance");
                CaptureHud("guide");
                player.Health.Damage(player.Health.Max * .5f);
                TowerPlacer.Instance.SetActive(true);
                step++;
            }
            else if (step == 2)
            {
                if (!GameObject.Find("TowerSite")) throw new System.Exception("No placement markers");
                var hp = GameObject.Find("PlayerHP").transform.Find("Fill").GetComponent<Image>();
                if (hp.color.g < .7f || hp.color.r < .9f) throw new System.Exception("50% HP");
                CaptureHud("build");
                player.Health.Damage(player.Health.Max * .25f);
                step++;
            }
            else if (step == 3)
            {
                var hp = GameObject.Find("PlayerHP").transform.Find("Fill").GetComponent<Image>();
                if (hp.color.g > .2f || hp.color.r < .9f) throw new System.Exception("25% HP");
                player.Health.Heal(player.Health.Max);
                TowerPlacer.Instance.SetActive(false);
                player.gameObject.AddComponent<PlaytestBot>().speed = 8;
                step++;
            }
            else if (step == 4 && Enemy.All.Count > 1)
            {
                CaptureHud("wave");
                step++;
            }
            else if (gm.Phase == GamePhase.Defeat) failed = true;
            else if (gm.WaveIndex >= 3 && Tower.All.Count > 0 && gm.Kills > 0)
            {
                Debug.Log($"ARENA_PLAY_OK towers={Tower.All.Count} kills={gm.Kills}");
                EditorApplication.Exit(0);
            }
        }
    }
}
