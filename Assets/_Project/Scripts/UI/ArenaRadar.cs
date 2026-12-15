using UnityEngine;
using UnityEngine.UI;

namespace ColiseumGame
{
    // Один UI-меш без второй камеры. Верх карты совпадает с направлением взгляда.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArenaRadar : Graphic
    {
        private static readonly Color Brass = new Color(1f, .77f, .43f);
        private static readonly Color Alert = new Color(1f, .17f, .12f);
        private Vector2 forward, right;
        private float refresh;

        private void LateUpdate()
        {
            if (Time.unscaledTime < refresh) return;
            refresh = Time.unscaledTime + .05f;
            SetVerticesDirty();
        }

        private Vector2 Map(Vector3 position)
        {
            Vector2 flat = new Vector2(position.x, position.z);
            return new Vector2(Vector2.Dot(right, flat), Vector2.Dot(forward, flat)) * 2.45f;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var player = PlayerController.Instance;
            if (!player || !Camera.main || UIState.GameplayBlocked) return;
            var view = AimUtil.CameraForwardFlat();
            forward = new Vector2(view.x, view.z).normalized;
            right = new Vector2(forward.y, -forward.x);
            Disc(mesh, Vector2.zero, 120, Brass, 64);
            Disc(mesh, Vector2.zero, 118, new Color(.035f,.07f,.11f,.94f), 64);
            foreach (var radius in radii)
            {
                Disc(mesh, Vector2.zero, radius, new Color(.42f,.47f,.49f), 64);
                Disc(mesh, Vector2.zero, radius - 1.6f, new Color(.08f,.13f,.18f), 64);
            }
            Disc(mesh, Vector2.zero, 7, Color.cyan, 6);
            Disc(mesh, Vector2.zero, 4, Color.black, 6);
            foreach (var tower in Tower.All)
                if (tower) Disc(mesh, Map(tower.transform.position), 4, Brass, 4);

            var origin = Map(player.transform.position);
            float best = float.PositiveInfinity;
            Vector2 target = default;
            foreach (var enemy in Enemy.All)
            {
                if (!enemy || !enemy.IsAlive) continue;
                var point = Map(enemy.transform.position);
                Disc(mesh, point, enemy.IsBoss ? 7 : 4, enemy.IsFlying ? new Color(1,.49f,.2f) : Alert, enemy.IsBoss ? 4 : 8);
                float distance = (point - origin).sqrMagnitude;
                if (distance < best) { best = distance; target = point; }
            }
            Arrow(mesh, origin, Vector2.up, 8, Color.white);
            if (best < float.PositiveInfinity && best > 1)
            {
                var dir = (target - origin).normalized;
                Arrow(mesh, origin + dir * 21, dir, 10, Alert);
                Disc(mesh, target, 2, Color.white, 6);
            }
        }

        private static readonly float[] radii = { 110, 93, 73 };

        private static void Arrow(VertexHelper mesh, Vector2 center, Vector2 dir, float size, Color color)
        {
            Vector2 side = new Vector2(-dir.y, dir.x) * size * .72f;
            int n = mesh.currentVertCount;
            mesh.AddVert(center + dir * size, color, Vector2.zero);
            mesh.AddVert(center - dir * size + side, color, Vector2.zero);
            mesh.AddVert(center - dir * size - side, color, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
        }

        private static void Disc(VertexHelper mesh, Vector2 center, float radius, Color color, int sides)
        {
            int n = mesh.currentVertCount;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                mesh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, color, Vector2.zero);
                if (i > 1) mesh.AddTriangle(n, n + i - 1, n + i);
            }
        }
    }
}
