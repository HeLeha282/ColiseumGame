using UnityEngine;
using UnityEngine.UI;

namespace ColiseumGame
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HitVignette : Graphic
    {
        private float pulse, nextSound;
        private Health health;

        protected override void Start()
        {
            base.Start();
            health = PlayerController.Instance.Health;
            health.Damaged += Flash;
            canvasRenderer.SetAlpha(0);
        }

        protected override void OnDestroy()
        {
            if (health) health.Damaged -= Flash;
            base.OnDestroy();
        }

        private void Flash(float amount)
        {
            pulse = Mathf.Clamp(.43f + amount / health.Max, .45f, .85f);
            if (Time.unscaledTime < nextSound) return;
            AudioManager.Sfx("player_hurt", .9f, .055f);
            nextSound = Time.unscaledTime + .23f;
        }

        private void Update()
        {
            if (pulse <= 0) return;
            pulse = Mathf.MoveTowards(pulse, 0, Time.unscaledDeltaTime * 1.9f);
            canvasRenderer.SetAlpha(pulse);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            Vector3[] corners = new Vector3[4];
            rectTransform.GetLocalCorners(corners);
            for (int i = 0; i < 4; i++)
            {
                mesh.AddVert(corners[i], Color.red, Vector2.zero);
                mesh.AddVert(Vector3.Lerp(corners[i], r.center, .32f), new Color(1,0,0,0), Vector2.zero);
            }
            for (int i = 0; i < 8; i += 2)
            {
                int j = (i + 2) % 8;
                mesh.AddTriangle(i, i + 1, j);
                mesh.AddTriangle(i + 1, j + 1, j);
            }
        }
    }
}
