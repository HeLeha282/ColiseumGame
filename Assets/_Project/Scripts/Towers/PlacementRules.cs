using UnityEngine;

namespace ColiseumGame
{
    /// <summary>
    /// Где можно ставить башню. Башня встаёт на ровные площадки арены и ярусов, но не на путь врагов,
    /// не у портала, не на баррикады и не вплотную к другим башням. Числа — в GameBalance.
    /// </summary>
    public static class PlacementRules
    {
        // Геометрия постоянна в течение матча. Подбираем площадки под самую широкую башню.
        public static Vector3[] BuildSites(GameBalance balance)
        {
            var routes = Object.FindObjectsOfType<Route>();
            var spots = Object.FindObjectsOfType<BarricadeSpot>();
            var sites = new System.Collections.Generic.List<Vector3>();
            float footprint = 0f;
            foreach (var type in balance.towerTypes) footprint = Mathf.Max(footprint, type.footprint);

            void Ring(float r, float y, int count, float offset)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (offset + i * 360f / count) * Mathf.Deg2Rad;
                    var point = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                    if (y == 0 && r < balance.portalClearance) continue;
                    if (System.Array.Exists(spots, spot => Vector3.Distance(spot.transform.position, point)
                        < balance.barricadeClearance + footprint)) continue;
                    if (System.Array.Exists(routes, route => DistanceToRoute(route, point)
                        < balance.routeClearance + footprint * .5f)) continue;
                    sites.Add(point);
                }
            }
            Ring(9, 0, 8, 0);
            Ring(15, 0, 12, 0);
            Ring(22, 0, 16, 0);
            Ring(27, 0, 20, 0);
            Ring(35, 3, 24, 0);
            Ring(39.6f, 6, 24, 0);
            return sites.ToArray();
        }

        /// <param name="checkReach">false — не проверять «далеко от игрока» (для бота).</param>
        public static bool Check(TowerConfig cfg, Vector3 point, Vector3 normal, Vector3 playerPos, out string reason, bool checkReach = true)
        {
            var gm = GameManager.Instance;
            var b = gm.Balance;
            reason = "";
            if (!gm.CanManage) { reason = "Сейчас строить нельзя"; return false; }
            int limit = PlayerProgression.Instance != null ? PlayerProgression.Instance.TowerLimit : b.hero.baseTowerLimit;
            if (Tower.All.Count >= limit) { reason = $"Достигнут лимит башен ({limit}). Увеличивается при повышении уровня героя"; return false; }
            if (!gm.CanAfford(cfg.levels[0].cost)) { reason = "Не хватает эссенции"; return false; }
            if (normal.y < 0.92f) { reason = "Нужна ровная площадка"; return false; }

            if (System.Array.IndexOf(TowerPlacer.Instance.Sites, point) < 0)
            { reason = "Выбери отмеченную площадку"; return false; }
            Vector3 pp = playerPos; pp.y = point.y;
            float dist = Vector3.Distance(pp, point);
            if (checkReach && dist > b.maxBuildDistance) { reason = "Слишком далеко — подойди ближе"; return false; }

            // Во время боя место должно быть свободно: не ставим башню на себя и на врагов
            float free = cfg.footprint * 0.5f + 0.8f;
            if (dist < free) { reason = "Отойди — башня встанет прямо на тебя"; return false; }
            foreach (var e in Enemy.All)
                if (e != null && e.IsAlive && !e.IsFlying && Mathf.Abs(e.transform.position.y - point.y) < 2f &&
                    Vector3.Distance(new Vector3(e.transform.position.x, point.y, e.transform.position.z), point) < free + e.Radius)
                { reason = "Здесь враг"; return false; }

            foreach (var t in Tower.All)
            {
                float min = Mathf.Max(b.minTowerDistance, cfg.footprint + t.Config.footprint + 0.5f);
                if (Vector3.Distance(t.transform.position, point) < min) { reason = $"Слишком близко к другой башне (нужно {min:0.#} м)"; return false; }
            }

            return true;
        }

        /// <summary>Расстояние от точки до ломаной маршрута (только сегменты примерно на той же высоте).</summary>
        public static float DistanceToRoute(Route route, Vector3 point)
        {
            float best = float.MaxValue;
            int n = route.Count;
            var portal = Portal.Instance;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = route.GetPoint(i);
                Vector3 c = i + 1 < n ? route.GetPoint(i + 1) : (portal != null ? portal.transform.position : a);
                if (Mathf.Abs(point.y - a.y) > 1.6f && Mathf.Abs(point.y - c.y) > 1.6f) continue;
                Vector3 a2 = new Vector3(a.x, 0f, a.z), c2 = new Vector3(c.x, 0f, c.z), p2 = new Vector3(point.x, 0f, point.z);
                Vector3 ac = c2 - a2;
                float t = ac.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector3.Dot(p2 - a2, ac) / ac.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector3.Distance(p2, a2 + ac * t));
            }
            return best;
        }
    }
}
